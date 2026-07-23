using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

/// <summary>
/// 数据采集服务 - 并发采集所有设备，处理断线重连、死区检测、报警和历史存储
/// </summary>
public class DataAcquisitionService : IDataAcquisitionService
{
    private readonly IDatabaseService _db;
    private readonly IModbusService _modbus;
    private readonly IAlarmService _alarmService;
    private readonly ISettingsService _settings;
    private readonly ILogger<DataAcquisitionService> _logger;
    private CancellationTokenSource? _cts;
    private Task? _mainLoopTask;
    private readonly ConcurrentDictionary<int, DeviceStatusInfo> _deviceStatuses = new();
    private readonly ConcurrentDictionary<int, double> _lastValues = new();
    private readonly ConcurrentDictionary<int, DateTime> _disconnectedSince = new();
    private readonly ConcurrentDictionary<int, int> _retryCounts = new();

    public event EventHandler<List<RealTimeDataPoint>>? DataUpdated;
    public event EventHandler<DeviceStatusInfo>? DeviceStatusChanged;
    public bool IsRunning => _cts != null && !_cts.IsCancellationRequested;

    public DataAcquisitionService(
        IDatabaseService db,
        IModbusService modbus,
        IAlarmService alarmService,
        ISettingsService settings,
        ILogger<DataAcquisitionService> logger)
    {
        _db = db;
        _modbus = modbus;
        _alarmService = alarmService;
        _settings = settings;
        _logger = logger;
    }

    public async Task StartAsync()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _logger.LogInformation("数据采集服务启动");

        await InitializeDeviceStatusesAsync();
        _mainLoopTask = MainLoopAsync(token);

        // Start periodic database cleanup
        _ = PeriodicCleanupAsync(token);
    }

    public async Task StopAsync()
    {
        if (_cts == null) return;
        _cts.Cancel();
        try
        {
            if (_mainLoopTask != null)
                await _mainLoopTask;
        }
        catch (OperationCanceledException) { }
        _cts.Dispose();
        _cts = null;
        _logger.LogInformation("数据采集服务停止");
    }

    public async Task TriggerSingleScanAsync()
    {
        await ScanAllDevicesAsync();
    }

    public List<DeviceStatusInfo> GetDeviceStatusInfos()
    {
        return _deviceStatuses.Values.OrderBy(s => s.DeviceId).ToList();
    }

    private async Task InitializeDeviceStatusesAsync()
    {
        var devices = await _db.GetAllDevicesAsync();
        foreach (var device in devices.Where(d => d.IsEnabled))
        {
            _deviceStatuses[device.Id] = new DeviceStatusInfo
            {
                DeviceId = device.Id,
                DeviceName = device.Name,
                Status = DeviceConnectionStatus.离线,
                LastConnected = DateTime.MinValue
            };
        }
    }

    private async Task MainLoopAsync(CancellationToken ct)
    {
        try
        {
            // Initial seed data for simulators
            await SeedSimulatorConfigAsync();

            while (!ct.IsCancellationRequested)
            {
                var sw = Stopwatch.StartNew();
                await ScanAllDevicesAsync(ct);
                sw.Stop();
                var remaining = _settings.ScanIntervalMs - (int)sw.ElapsedMilliseconds;
                if (remaining > 0)
                    await Task.Delay(remaining, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "数据采集主循环异常");
        }
    }

    private async Task SeedSimulatorConfigAsync()
    {
        // Ensure devices exist in DB (they should from DatabaseService.InitializeAsync)
        // This is just a safety check
        _logger.LogDebug("检查模拟器设备配置");
    }

    private async Task ScanAllDevicesAsync(CancellationToken ct = default)
    {
        var devices = await _db.GetAllDevicesAsync();

        // 只采集已启用的设备
        var enabledDevices = devices.Where(d => d.IsEnabled).ToList();
        if (enabledDevices.Count == 0) return;

        var dataPoints = new ConcurrentBag<RealTimeDataPoint>();

        // 并发采集所有设备
        await Parallel.ForEachAsync(enabledDevices, new ParallelOptions
        {
            MaxDegreeOfParallelism = enabledDevices.Count,
            CancellationToken = ct
        }, async (device, _) =>
        {
            await PollDeviceAsync(device, dataPoints);
        });

        // 批量写入历史数据
        var historyBatch = new List<(int deviceId, int registerId, double value, bool isAlarm)>();
        foreach (var dp in dataPoints)
        {
            historyBatch.Add((dp.DeviceId, dp.RegisterId, dp.Value, false));
        }

        try
        {
            if (historyBatch.Count > 0)
                await _db.InsertHistoryBatchAsync(historyBatch);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "批量写入历史数据失败");
        }

        // 通知 UI 更新
        if (dataPoints.Count > 0)
        {
            DataUpdated?.Invoke(this, dataPoints.ToList());
        }
    }

    private async Task PollDeviceAsync(DeviceConfig device, ConcurrentBag<RealTimeDataPoint> dataPoints)
    {
        var registers = await _db.GetRegistersByDeviceIdAsync(device.Id);
        if (registers.Count == 0) return;

        // 跳过仍在退避期的设备
        if (_disconnectedSince.TryGetValue(device.Id, out var lastFail))
        {
            var retryCount = _retryCounts.GetValueOrDefault(device.Id, 0);
            var backoffMs = Math.Min(
                _settings.ReconnectIntervalMs * (int)Math.Pow(2, Math.Min(retryCount, 5)),
                30000);
            if ((DateTime.Now - lastFail).TotalMilliseconds < backoffMs)
                return;
        }

        try
        {
            // 批量读取所有寄存器（按连续地址分组）
            var sortedRegs = registers.OrderBy(r => r.Address).ToList();
            var firstAddr = sortedRegs[0].Address;
            var lastAddr = sortedRegs[^1].Address;
            var count = (ushort)(lastAddr - firstAddr + 1);

            var rawValues = await _modbus.ReadHoldingRegistersAsync(
                device.IpAddress, device.Port, device.SlaveId,
                firstAddr, count, _settings.ModbusTimeoutMs);

            if (rawValues.Length == 0)
            {
                _logger.LogWarning("采集设备 {DevName} ({Ip}:{Port}) 无响应，标记为离线",
                    device.Name, device.IpAddress, device.Port);
                UpdateDeviceStatus(device.Id, DeviceConnectionStatus.离线, "连接超时");
                return;
            }

            // 处理每个寄存器
            for (int i = 0; i < sortedRegs.Count; i++)
            {
                var reg = sortedRegs[i];
                var regIndex = reg.Address - firstAddr;
                if (regIndex >= rawValues.Length) continue;

                // Modbus 值转换为实际物理量（默认 /10）
                var rawValue = rawValues[regIndex];
                double physicalValue = rawValue / 10.0;

                var key = $"{device.Id}_{reg.Id}".GetHashCode();
                var lastKnownKey = $"{device.Id}_{reg.Id}".GetHashCode();
                _lastValues.TryGetValue(lastKnownKey, out var lastValue);

                // 死区检测
                if (Math.Abs(physicalValue - lastValue) < reg.Deadband)
                {
                    // 值未变化，跳过存储（只传用于 UI 更新）
                }

                _lastValues[lastKnownKey] = physicalValue;

                // 报警检测
                var alarmType = await _alarmService.CheckAlarmAsync(
                    device.Id, reg.Id, physicalValue, reg.LowAlarm, reg.HighAlarm);

                bool isAlarm = false;
                if (alarmType != null)
                {
                    isAlarm = true;
                    // 检查是否已有未恢复的报警
                    var existing = await _db.GetActiveAlarmAsync(device.Id, reg.Id, alarmType);
                    if (existing == null)
                    {
                        await _alarmService.CreateAlarmAsync(
                            device.Id, reg.Id, physicalValue, alarmType,
                            device.Name, reg.Name, reg.Unit);
                    }
                }
                else
                {
                    // 检查是否有未恢复的报警需要恢复
                    var highAlarm = await _db.GetActiveAlarmAsync(device.Id, reg.Id, "High");
                    if (highAlarm != null)
                        await _alarmService.RecoverAlarmAsync(highAlarm.Id, device.Name, reg.Name);

                    var lowAlarm = await _db.GetActiveAlarmAsync(device.Id, reg.Id, "Low");
                    if (lowAlarm != null)
                        await _alarmService.RecoverAlarmAsync(lowAlarm.Id, device.Name, reg.Name);
                }

                dataPoints.Add(new RealTimeDataPoint
                {
                    DeviceId = device.Id,
                    RegisterId = reg.Id,
                    DeviceName = device.Name,
                    RegisterName = reg.Name,
                    Unit = reg.Unit,
                    Value = physicalValue,
                    HighAlarm = reg.HighAlarm,
                    LowAlarm = reg.LowAlarm,
                    Status = "正常",
                    Timestamp = DateTime.Now
                });

                // 记录到历史（按变化存储）
                if (Math.Abs(physicalValue - lastValue) >= reg.Deadband || isAlarm)
                {
                    var hk = $"{device.Id}_{reg.Id}_hist".GetHashCode();
                    _ = _db.InsertHistoryAsync(device.Id, reg.Id, physicalValue, isAlarm);
                }
            }

            // 更新设备状态为在线
            UpdateDeviceStatus(device.Id, DeviceConnectionStatus.在线);
            _retryCounts.TryRemove(device.Id, out _);
            _disconnectedSince.TryRemove(device.Id, out _);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("采集设备 {DevName} ({Ip}:{Port}) 失败: {Msg}",
                device.Name, device.IpAddress, device.Port, ex.Message);

            // 指数退避重连
            var retryCount = _retryCounts.AddOrUpdate(device.Id, 1, (_, c) => c + 1);
            var delayMs = Math.Min(
                _settings.ReconnectIntervalMs * (int)Math.Pow(2, Math.Min(retryCount, 5)),
                30000);

            if (retryCount >= 5)
            {
                UpdateDeviceStatus(device.Id, DeviceConnectionStatus.重连中,
                    $"重连中 (第{retryCount}次, {delayMs / 1000}s后重试)");
            }
            else
            {
                UpdateDeviceStatus(device.Id, DeviceConnectionStatus.离线, ex.Message);
            }

            _disconnectedSince[device.Id] = DateTime.Now;
        }
    }

    private void UpdateDeviceStatus(int deviceId, DeviceConnectionStatus status, string? errorMessage = null)
    {
        if (_deviceStatuses.TryGetValue(deviceId, out var info))
        {
            info.Status = status;
            if (status == DeviceConnectionStatus.在线)
                info.LastConnected = DateTime.Now;
            if (errorMessage != null)
                info.ErrorMessage = errorMessage;
            DeviceStatusChanged?.Invoke(this, info);
        }
    }

    private async Task PeriodicCleanupAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromHours(6), ct);
                try
                {
                    await _db.CleanupHistoryAsync(_settings.RetentionDays);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "历史数据清理失败");
                }
            }
        }
        catch (OperationCanceledException) { }
    }
}
