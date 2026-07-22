using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;
using SmartEnvMon.Services;

namespace SmartEnvMon.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IAlarmService _alarmService;
    private readonly IUserService _userService;
    private readonly ILogger<MainViewModel> _logger;

    [ObservableProperty]
    private ObservableObject? _currentViewModel;

    [ObservableProperty]
    private string _windowTitle = "SmartEnvMon - 登录";

    [ObservableProperty]
    private bool _isAlarmPopupVisible;

    [ObservableProperty]
    private bool _isAlarmMuted;

    [ObservableProperty]
    private string _muteButtonText = "屏蔽报警";

    [ObservableProperty]
    private string _popupDeviceName = "";

    [ObservableProperty]
    private string _popupRegisterName = "";

    [ObservableProperty]
    private string _popupAlarmValue = "";

    [ObservableProperty]
    private string _popupAlarmType = "";

    [ObservableProperty]
    private string _popupTime = "";

    private long _popupAlarmId;

    // Login overlay
    [ObservableProperty]
    private bool _isLoginVisible = true;

    [ObservableProperty]
    private string _loginUsername = "admin";

    [ObservableProperty]
    private string _loginPassword = "";

    [ObservableProperty]
    private string _loginError = "";

    public ObservableCollection<string> LoginUserNames { get; } = ["admin", "operator", "viewer"];

    [ObservableProperty]
    private string _userDisplayName = "";

    [ObservableProperty]
    private string _userRoleText = "";

    [ObservableProperty]
    private bool _isAdmin;

    public DeviceManagementViewModel DeviceManagementVM { get; }
    public RealTimeDataViewModel RealTimeDataVM { get; }
    public AlarmViewModel AlarmVM { get; }
    public HistoryQueryViewModel HistoryQueryVM { get; }
    public SettingsViewModel SettingsVM { get; }

    public ICommand NavigateToDeviceManagementCommand { get; }
    public ICommand NavigateToRealTimeDataCommand { get; }
    public ICommand NavigateToAlarmCommand { get; }
    public ICommand NavigateToHistoryQueryCommand { get; }
    public ICommand NavigateToSettingsCommand { get; }

    public MainViewModel(
        DeviceManagementViewModel deviceManagementVM,
        RealTimeDataViewModel realTimeDataVM,
        AlarmViewModel alarmVM,
        HistoryQueryViewModel historyQueryVM,
        SettingsViewModel settingsVM,
        IAlarmService alarmService,
        IUserService userService,
        ILogger<MainViewModel> logger)
    {
        _alarmService = alarmService;
        _userService = userService;
        _logger = logger;

        DeviceManagementVM = deviceManagementVM;
        RealTimeDataVM = realTimeDataVM;
        AlarmVM = alarmVM;
        HistoryQueryVM = historyQueryVM;
        SettingsVM = settingsVM;

        NavigateToDeviceManagementCommand = new RelayCommand(OnNavigateToDeviceManagement);
        NavigateToRealTimeDataCommand = new RelayCommand(OnNavigateToRealTime);
        NavigateToAlarmCommand = new RelayCommand(OnNavigateToAlarm);
        NavigateToHistoryQueryCommand = new RelayCommand(OnNavigateToHistoryQuery);
        NavigateToSettingsCommand = new RelayCommand(OnNavigateToSettings);

        _alarmService.AlarmTriggered += OnAlarmTriggered;
    }

    [RelayCommand]
    private void DoLogin()
    {
        LoginError = "";
        if (string.IsNullOrWhiteSpace(LoginUsername) || string.IsNullOrWhiteSpace(LoginPassword))
        {
            LoginError = "请输入用户名和密码";
            return;
        }
        if (_userService.Login(LoginUsername, LoginPassword))
        {
            var user = _userService.CurrentUser;
            UserDisplayName = user?.DisplayName ?? "";
            UserRoleText = user?.Role switch
            {
                UserRole.Admin => "管理员",
                UserRole.Operator => "操作员",
                _ => "观察者"
            };
            IsAdmin = user?.Role == UserRole.Admin;
            IsLoginVisible = false;
            WindowTitle = "SmartEnvMon - 实时数据监控";
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();

            CurrentViewModel = RealTimeDataVM;
            RealTimeDataVM.OnActivated();
        }
        else
        {
            LoginError = "用户名或密码错误";
            LoginPassword = "";
        }
    }

    private void OnNavigateToRealTime()
    {
        CurrentViewModel = RealTimeDataVM;
        WindowTitle = "SmartEnvMon - 实时数据监控";
        RealTimeDataVM.OnActivated();
    }

    [RelayCommand]
    private void ToggleMute()
    {
        IsAlarmMuted = !IsAlarmMuted;
        MuteButtonText = IsAlarmMuted ? "恢复报警" : "屏蔽报警";
    }

    private void OnAlarmTriggered(object? sender, AlarmRecordViewModel alarm)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            PopupDeviceName = alarm.DeviceName;
            PopupRegisterName = alarm.RegisterName;
            PopupAlarmValue = alarm.ValueDisplay;
            PopupAlarmType = alarm.AlarmType == "High" ? "上限报警" : "下限报警";
            PopupTime = alarm.TriggerTime.ToString("yyyy-MM-dd HH:mm:ss");
            _popupAlarmId = alarm.Id;
            if (!IsAlarmMuted)
                IsAlarmPopupVisible = true;
        });
    }

    [RelayCommand]
    private void DismissAlarmPopup()
    {
        IsAlarmPopupVisible = false;
    }

    [RelayCommand]
    private async Task AcknowledgeAndNavigateAsync()
    {
        try
        {
            await _alarmService.AcknowledgeAlarmAsync(_popupAlarmId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "弹窗确认报警失败");
        }
        IsAlarmPopupVisible = false;
        OnNavigateToAlarm();
    }

    [RelayCommand]
    private void NavigateToAlarmFromPopup()
    {
        IsAlarmPopupVisible = false;
        OnNavigateToAlarm();
    }

    private void OnNavigateToDeviceManagement()
    {
        if (!IsAdmin) return;
        CurrentViewModel = DeviceManagementVM;
        WindowTitle = "SmartEnvMon - 设备管理";
        _ = DeviceManagementVM.LoadDevicesAsync();
    }

    private void OnNavigateToAlarm()
    {
        CurrentViewModel = AlarmVM;
        WindowTitle = "SmartEnvMon - 报警列表";
        _ = AlarmVM.LoadAlarmsAsync();
    }

    private void OnNavigateToHistoryQuery()
    {
        CurrentViewModel = HistoryQueryVM;
        WindowTitle = "SmartEnvMon - 历史查询";
        _ = HistoryQueryVM.LoadDevicesAsync();
    }

    private void OnNavigateToSettings()
    {
        if (!IsAdmin) return;
        CurrentViewModel = SettingsVM;
        WindowTitle = "SmartEnvMon - 系统设置";
    }

    [RelayCommand]
    private void Logout()
    {
        var result = MessageBox.Show("确定要退出登录吗？", "退出登录",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        _ = RealTimeDataVM.StopAcquisitionAsync();
        _userService.Logout();
        LoginUsername = "admin";
        LoginPassword = "";
        LoginError = "";
        IsLoginVisible = true;
        WindowTitle = "SmartEnvMon - 登录";
    }

    [RelayCommand]
    private async Task ShutdownAsync()
    {
        var result = MessageBox.Show("确定要退出 SmartEnvMon 吗？", "确认退出",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;
        await RealTimeDataVM.StopAcquisitionAsync();
        Application.Current.Shutdown();
    }
}
