using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveCharts;
using LiveCharts.Wpf;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;
using SmartEnvMon.Services;

namespace SmartEnvMon.ViewModels;

public partial class RealTimeDataViewModel : ObservableObject
{
    private readonly IDataAcquisitionService _acquisitionService;
    private readonly ILogger<RealTimeDataViewModel> _logger;
    private readonly Dictionary<string, ChartValues<double>> _chartDataMap = new();
    private const int MaxChartPoints = 60;

    private static readonly Brush[] ChartColors =
    [
        Brushes.Red, Brushes.DodgerBlue, Brushes.Orange, Brushes.Green,
        Brushes.Purple, Brushes.Teal, Brushes.DeepPink, Brushes.Brown,
        Brushes.Gold, Brushes.LimeGreen, Brushes.Indigo, Brushes.SteelBlue,
        Brushes.Coral, Brushes.SlateBlue, Brushes.Olive
    ];

    [ObservableProperty]
    private ObservableCollection<RealTimeDataPoint> _dataPoints = new();

    [ObservableProperty]
    private ObservableCollection<DeviceStatusInfo> _deviceStatuses = new();

    [ObservableProperty]
    private string _statusText = "就绪";

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private SeriesCollection _chartSeries = new();

    [ObservableProperty]
    private ObservableCollection<string> _chartDeviceOptions = new();

    [ObservableProperty]
    private string _selectedChartDevice = "";

    [ObservableProperty]
    private ObservableCollection<string> _chartRegisterOptions = new();

    [ObservableProperty]
    private string _selectedChartRegister = "全部参数";

    [ObservableProperty]
    private string _chartTitle = "请选择系统查看参数曲线";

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

            UpdateChartData(data);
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

    private void UpdateChartData(List<RealTimeDataPoint> data)
    {
        var deviceNames = new HashSet<string>();
        foreach (var dp in data)
        {
            deviceNames.Add(dp.DeviceName);
            var key = $"{dp.DeviceId}_{dp.RegisterId}";
            if (!_chartDataMap.ContainsKey(key))
                _chartDataMap[key] = new ChartValues<double>();
            var values = _chartDataMap[key];
            values.Add(dp.Value);
            if (values.Count > MaxChartPoints)
                values.RemoveAt(0);
        }

        ChartDeviceOptions = new ObservableCollection<string>(deviceNames);
        if (string.IsNullOrEmpty(SelectedChartDevice) && ChartDeviceOptions.Count > 0)
            SelectedChartDevice = ChartDeviceOptions[0];
        else
            RefreshChartSeries();
    }

    partial void OnSelectedChartDeviceChanged(string value)
    {
        ChartTitle = $"{value} - 参数曲线";
        var regs = DataPoints
            .Where(p => p.DeviceName == value)
            .Select(p => p.RegisterName)
            .Distinct()
            .ToList();
        var options = new ObservableCollection<string> { "全部参数" };
        foreach (var r in regs) options.Add(r);
        ChartRegisterOptions = options;
        SelectedChartRegister = "全部参数";
        RefreshChartSeries();
    }

    partial void OnSelectedChartRegisterChanged(string value)
    {
        RefreshChartSeries();
    }

    private void RefreshChartSeries()
    {
        ChartSeries = new SeriesCollection();
        if (string.IsNullOrEmpty(SelectedChartDevice)) return;

        var colorIdx = 0;
        var showAll = SelectedChartRegister == "全部参数";

        foreach (var kvp in _chartDataMap)
        {
            var key = kvp.Key;
            var parts = key.Split('_');
            if (parts.Length < 2) continue;
            var devId = parts[0];
            var regId = parts[1];

            var dp = DataPoints.FirstOrDefault(p =>
                p.DeviceId.ToString() == devId && p.RegisterId.ToString() == regId);
            if (dp == null || dp.DeviceName != SelectedChartDevice) continue;
            if (!showAll && dp.RegisterName != SelectedChartRegister) continue;

            var color = ChartColors[colorIdx % ChartColors.Length];
            colorIdx++;

            ChartSeries.Add(new LineSeries
            {
                Title = $"{dp.RegisterName} ({dp.Unit})",
                Values = kvp.Value,
                Stroke = color,
                Fill = null,
                PointGeometry = null,
                StrokeThickness = 2,
                LineSmoothness = 0.3
            });
        }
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
