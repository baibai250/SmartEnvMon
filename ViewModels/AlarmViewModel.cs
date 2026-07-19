using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;
using SmartEnvMon.Services;
using System.Windows.Threading;

namespace SmartEnvMon.ViewModels;

public partial class AlarmViewModel : ObservableObject
{
    private readonly IAlarmService _alarmService;
    private readonly IDatabaseService _db;
    private readonly ISettingsService _settings;
    private readonly ILogger<AlarmViewModel> _logger;
    private DispatcherTimer? _flashTimer;

    [ObservableProperty]
    private ObservableCollection<AlarmRecordViewModel> _alarms = new();

    [ObservableProperty]
    private bool _showUnacknowledgedOnly;

    [ObservableProperty]
    private int _unacknowledgedCount;

    [ObservableProperty]
    private string _filterText = "全部";

    

    public AlarmViewModel(
        IAlarmService alarmService,
        IDatabaseService db,
        ISettingsService settings,
        ILogger<AlarmViewModel> logger)
    {
        _alarmService = alarmService;
        _db = db;
        _settings = settings;
        _logger = logger;

        _alarmService.AlarmTriggered += OnAlarmTriggered;
        _alarmService.AlarmRecovered += OnAlarmRecovered;

        // Flash timer for unacknowledged alarms
        _flashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _flashTimer.Tick += (_, _) =>
        {
            var flash = DateTime.Now.Millisecond < 250;
            foreach (var alarm in Alarms.Where(a => !a.IsAcknowledged && !a.IsRecovered))
                alarm.IsFlashing = flash;
        };
        _flashTimer.Start();
    }

    [RelayCommand]
    public async Task LoadAlarmsAsync()
    {
        try
        {
            var records = await _alarmService.GetAlarmHistoryAsync(
                null, ShowUnacknowledgedOnly ? true : null, 500);
            Alarms = new ObservableCollection<AlarmRecordViewModel>(records);
            UpdateUnacknowledgedCount();
            FilterText = ShowUnacknowledgedOnly ? "未确认" : "全部";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "加载报警列表失败");
        }
    }

    [RelayCommand]
    public async Task ToggleFilterAsync()
    {
        ShowUnacknowledgedOnly = !ShowUnacknowledgedOnly;
        await LoadAlarmsAsync();
    }

    [RelayCommand]
    public async Task AcknowledgeAlarmAsync(AlarmRecordViewModel? alarm)
    {
        if (alarm == null || alarm.IsAcknowledged) return;
        try
        {
            await _alarmService.AcknowledgeAlarmAsync(alarm.Id);
            alarm.IsAcknowledged = true;
            alarm.IsFlashing = false;
            alarm.AcknowledgeTime = DateTime.Now;
            UpdateUnacknowledgedCount();
            _logger.LogInformation("报警已确认: {Dev}/{Reg}", alarm.DeviceName, alarm.RegisterName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "确认报警失败");
        }
    }

    [RelayCommand]
    public async Task AcknowledgeAllAsync()
    {
        try
        {
            foreach (var alarm in Alarms.Where(a => !a.IsAcknowledged).ToList())
            {
                await _alarmService.AcknowledgeAlarmAsync(alarm.Id);
                alarm.IsAcknowledged = true;
                alarm.IsFlashing = false;
            }
            UpdateUnacknowledgedCount();
            _logger.LogInformation("已确认所有报警");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "批量确认报警失败");
        }
    }

    private void OnAlarmTriggered(object? sender, AlarmRecordViewModel alarm)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            Alarms.Insert(0, alarm);
            UpdateUnacknowledgedCount();
        });
    }

    private void OnAlarmRecovered(object? sender, AlarmRecordViewModel alarm)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var existing = Alarms.FirstOrDefault(a => a.Id == alarm.Id);
            if (existing != null)
            {
                existing.IsRecovered = true;
                existing.IsFlashing = false;
                existing.RecoveryTime = DateTime.Now;
            }
            UpdateUnacknowledgedCount();
        });
    }

    private void UpdateUnacknowledgedCount()
    {
        UnacknowledgedCount = Alarms.Count(a => !a.IsAcknowledged && !a.IsRecovered);
    }

    // Cleanup
    public void Cleanup()
    {
        _flashTimer?.Stop();
        _alarmService.AlarmTriggered -= OnAlarmTriggered;
        _alarmService.AlarmRecovered -= OnAlarmRecovered;
    }
}

