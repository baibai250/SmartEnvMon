using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SmartEnvMon.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableObject? _currentViewModel;

    [ObservableProperty]
    private string _windowTitle = "SmartEnvMon - 实时数据监控";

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
        SettingsViewModel settingsVM)
    {
        DeviceManagementVM = deviceManagementVM;
        RealTimeDataVM = realTimeDataVM;
        AlarmVM = alarmVM;
        HistoryQueryVM = historyQueryVM;
        SettingsVM = settingsVM;

        NavigateToDeviceManagementCommand = new RelayCommand(OnNavigateToDeviceManagement);
        NavigateToRealTimeDataCommand = new RelayCommand(OnNavigateToRealTime);
        NavigateToAlarmCommand = new RelayCommand(OnNavigateToAlarm);
        NavigateToHistoryQueryCommand = new RelayCommand(OnNavigateToHistoryQuery);
        NavigateToSettingsCommand = new RelayCommand(() => CurrentViewModel = SettingsVM);

        CurrentViewModel = RealTimeDataVM;
    }

    private void OnNavigateToRealTime()
    {
        CurrentViewModel = RealTimeDataVM;
        WindowTitle = "SmartEnvMon - 实时数据监控";
        RealTimeDataVM.OnActivated();
    }

    private void OnNavigateToDeviceManagement()
    {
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
