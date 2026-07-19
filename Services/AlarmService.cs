using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

/// <summary>
/// 报警服务 - 阈值检测与报警管理
/// </summary>
public class AlarmService : IAlarmService
{
    private readonly IDatabaseService _db;
    private readonly ILogger<AlarmService> _logger;
    private readonly object _alarmLock = new();

    public event EventHandler<AlarmRecordViewModel>? AlarmTriggered;
    public event EventHandler<AlarmRecordViewModel>? AlarmRecovered;

    public AlarmService(IDatabaseService db, ILogger<AlarmService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<string?> CheckAlarmAsync(int deviceId, int registerId, double value, double? lowAlarm, double? highAlarm)
    {
        string? triggeredType = null;

        if (highAlarm.HasValue && value > highAlarm.Value)
            triggeredType = "High";
        else if (lowAlarm.HasValue && value < lowAlarm.Value)
            triggeredType = "Low";

        lock (_alarmLock)
        {
            // This would be handled better in a real app, but for simplicity
            // the actual alarm creation is done by the DataAcquisitionService
            // after calling CheckAlarmAsync to avoid async-in-lock issues
        }

        return triggeredType;
    }

    public async Task AcknowledgeAlarmAsync(long alarmId)
    {
        await _db.UpdateAlarmAcknowledgeAsync(alarmId);
        _logger.LogInformation("报警已确认: AlarmId={AlarmId}", alarmId);
    }

    public async Task<List<AlarmRecordViewModel>> GetActiveAlarmsAsync(int? deviceId = null)
    {
        var records = await _db.GetAlarmsAsync(deviceId, false, 500);
        return records
            .Where(r => !r.IsRecovered)
            .Select(MapToViewModel)
            .ToList();
    }

    public async Task<List<AlarmRecordViewModel>> GetAlarmHistoryAsync(int? deviceId = null, bool? unacknowledgedOnly = false, int limit = 500)
    {
        var records = await _db.GetAlarmsAsync(deviceId, unacknowledgedOnly, limit);
        return records.Select(MapToViewModel).ToList();
    }

    /// <summary>
    /// 创建报警记录（由 DataAcquisitionService 调用）
    /// </summary>
    public async Task<AlarmRecordViewModel> CreateAlarmAsync(int deviceId, int registerId, double value, string alarmType,
        string deviceName, string registerName, string? unit)
    {
        var alarmInfo = new AlarmRecordInfo
        {
            DeviceId = deviceId,
            RegisterId = registerId,
            Value = value,
            AlarmType = alarmType,
            TriggerTime = DateTime.Now,
            DeviceName = deviceName,
            RegisterName = registerName,
            Unit = unit
        };

        var alarmId = await _db.InsertAlarmAsync(alarmInfo);
        var vm = new AlarmRecordViewModel
        {
            Id = alarmId,
            DeviceId = deviceId,
            RegisterId = registerId,
            Value = value,
            AlarmType = alarmType,
            TriggerTime = DateTime.Now,
            DeviceName = deviceName,
            RegisterName = registerName,
            Unit = unit,
            IsAcknowledged = false,
            IsRecovered = false,
            IsFlashing = true
        };

        _logger.LogWarning("报警触发: {DevName}/{RegName} - {Type} ({Value:F2}{Unit})",
            deviceName, registerName, alarmType == "High" ? "上限" : "下限", value, unit ?? "");

        AlarmTriggered?.Invoke(this, vm);
        return vm;
    }

    /// <summary>
    /// 恢复报警（由 DataAcquisitionService 调用）
    /// </summary>
    public async Task RecoverAlarmAsync(long alarmId, string deviceName, string registerName)
    {
        await _db.UpdateAlarmRecoveryAsync(alarmId);
        _logger.LogInformation("报警恢复: {DevName}/{RegName}", deviceName, registerName);

        var vm = new AlarmRecordViewModel { Id = alarmId, IsRecovered = true };
        AlarmRecovered?.Invoke(this, vm);
    }

    private static AlarmRecordViewModel MapToViewModel(AlarmRecordInfo r) => new()
    {
        Id = r.Id,
        DeviceId = r.DeviceId,
        RegisterId = r.RegisterId,
        Value = r.Value,
        AlarmType = r.AlarmType,
        TriggerTime = r.TriggerTime,
        AcknowledgeTime = r.AcknowledgeTime,
        RecoveryTime = r.RecoveryTime,
        IsAcknowledged = r.IsAcknowledged,
        IsRecovered = r.IsRecovered,
        DeviceName = r.DeviceName,
        RegisterName = r.RegisterName,
        Unit = r.Unit,
        IsFlashing = !r.IsAcknowledged && !r.IsRecovered
    };
}
