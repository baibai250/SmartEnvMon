using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;
using SmartEnvMon.Services;

namespace SmartEnvMon.ViewModels;

public partial class RealTimeDataViewModel : ObservableObject
{
    private readonly IDataAcquisitionService _acquisitionService;
    private readonly ILogger<RealTimeDataViewModel> _logger;

    [ObservableProperty]
    private ObservableCollection<RealTimeDataPoint> _dataPoints = new();

    [ObservableProperty]
    private ObservableCollection<DeviceStatusInfo> _deviceStatuses = new();

    [ObservableProperty]
    private string _statusText = "就绪";

    [ObservableProperty]
    private bool _isRunning;

    public RealTimeDataViewModel(
        IDataAcquisitionService acquisitionService,
        ILogger<RealTimeDataViewModel> logger)
    {
        _acquisitionService = acquisitionService;
        _logger = logger;

        _acquisitionService.DataUpdated += OnDataUpdated;
        _acquisitionService.DeviceStatusChanged += OnDeviceStatusChanged;

        IsRunning = _acquisitionService.IsRunning;
    }

    public void OnActivated()
    {
        if (!IsRunning)
            _ = StartAcquisitionAsync();
    }

    private void OnDataUpdated(object? sender, List<RealTimeDataPoint> data)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var seenKeys = new HashSet<string>();
            var newList = new List<RealTimeDataPoint>();

            foreach (var dp in data)
            {
                var key = $"{dp.DeviceId}_{dp.RegisterId}";
                var existing = DataPoints.FirstOrDefault(p =>
                    p.DeviceId == dp.DeviceId && p.RegisterId == dp.RegisterId);
                if (existing != null)
                {
                    var idx = DataPoints.IndexOf(existing);
                    DataPoints[idx] = dp;
                }
                else
                {
                    DataPoints.Add(dp);
                }
                seenKeys.Add(key);
                newList.Add(dp);
            }

            StatusText = $"最后更新: {DateTime.Now:HH:mm:ss} | 数据点: {DataPoints.Count}";
        });
    }

    private void OnDeviceStatusChanged(object? sender, DeviceStatusInfo info)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var existing = DeviceStatuses.FirstOrDefault(s => s.DeviceId == info.DeviceId);
            if (existing != null)
            {
                var idx = DeviceStatuses.IndexOf(existing);
                DeviceStatuses[idx] = info;
            }
            else
            {
                DeviceStatuses.Add(info);
            }
        });
    }

    [RelayCommand]
    public async Task StartAcquisitionAsync()
    {
        try
        {
            // Load initial device statuses
            var statuses = _acquisitionService.GetDeviceStatusInfos();
            DeviceStatuses = new ObservableCollection<DeviceStatusInfo>(statuses);

            await _acquisitionService.StartAsync();
            IsRunning = true;
            StatusText = "采集运行中...";
            _logger.LogInformation("数据采集已启动");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "启动数据采集失败");
            StatusText = $"启动失败: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task StopAcquisitionAsync()
    {
        try
        {
            await _acquisitionService.StopAsync();
            IsRunning = false;
            StatusText = "已停止";
            _logger.LogInformation("数据采集已停止");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "停止数据采集失败");
        }
    }

    [RelayCommand]
    public async Task TriggerSingleScanAsync()
    {
        try
        {
            await _acquisitionService.TriggerSingleScanAsync();
            StatusText = $"手动触发采集: {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "手动触发采集失败");
        }
    }
}
