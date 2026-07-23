using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Services;

namespace SmartEnvMon.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly ILogger<SettingsViewModel> _logger;

    [ObservableProperty]
    private string _modbusTimeoutMs;

    [ObservableProperty]
    private string _modbusRetryCount;

    [ObservableProperty]
    private string _reconnectIntervalMs;

    [ObservableProperty]
    private bool _alarmSoundEnabled;

    [ObservableProperty]
    private string _alarmSoundFile;

    [ObservableProperty]
    private string _retentionDays;

    [ObservableProperty]
    private string _scanIntervalMs;

    [ObservableProperty]
    private string _connectionString;

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private string _modbusTimeoutError = "";

    [ObservableProperty]
    private string _modbusRetryError = "";

    [ObservableProperty]
    private string _reconnectIntervalError = "";

    [ObservableProperty]
    private string _retentionDaysError = "";

    [ObservableProperty]
    private string _scanIntervalError = "";

    public SettingsViewModel(ISettingsService settings, ILogger<SettingsViewModel> logger)
    {
        _settings = settings;
        _logger = logger;

        // Load current settings
        ModbusTimeoutMs = settings.ModbusTimeoutMs.ToString();
        ModbusRetryCount = settings.ModbusRetryCount.ToString();
        ReconnectIntervalMs = settings.ReconnectIntervalMs.ToString();
        AlarmSoundEnabled = settings.AlarmSoundEnabled;
        AlarmSoundFile = settings.AlarmSoundFile;
        RetentionDays = settings.RetentionDays.ToString();
        ScanIntervalMs = settings.ScanIntervalMs.ToString();
        ConnectionString = settings.ConnectionString;
    }

    [RelayCommand]
    private void SaveSettings()
    {
        // Validate numeric fields
        var errors = new List<string>();
        if (!int.TryParse(ModbusTimeoutMs, out var timeout) || timeout <= 0)
            errors.Add("超时时间必须为正整数");
        if (!int.TryParse(ModbusRetryCount, out var retry) || retry < 0)
            errors.Add("重试次数必须为非负整数");
        if (!int.TryParse(ReconnectIntervalMs, out var reconnect) || reconnect <= 0)
            errors.Add("重连间隔必须为正整数");
        if (!int.TryParse(RetentionDays, out var retention) || retention <= 0)
            errors.Add("保留天数必须为正整数");
        if (!int.TryParse(ScanIntervalMs, out var scanInterval) || scanInterval < 50)
            errors.Add("采集间隔不能小于50ms");

        if (errors.Count > 0)
        {
            StatusText = $"输入无效: {string.Join("; ", errors)}";
            return;
        }

        try
        {
            _settings.SaveSettings(timeout, retry, reconnect, AlarmSoundEnabled, AlarmSoundFile, retention, scanInterval);

            _logger.LogInformation("设置已保存: Timeout={Timeout}ms, Retry={Retry}, " +
                "Reconnect={Reconnect}ms, SoundEnabled={Sound}, Retention={Retention}天, Scan={Scan}ms",
                timeout, retry, reconnect, AlarmSoundEnabled, retention, scanInterval);

            StatusText = $"设置已保存 ({DateTime.Now:HH:mm:ss})";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存设置失败");
            StatusText = "保存失败";
        }
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        ModbusTimeoutMs = "2000";
        ModbusRetryCount = "3";
        ReconnectIntervalMs = "5000";
        AlarmSoundEnabled = true;
        AlarmSoundFile = "alarm.wav";
        RetentionDays = "30";
        ScanIntervalMs = "200";
        ModbusTimeoutError = "";
        ModbusRetryError = "";
        ReconnectIntervalError = "";
        RetentionDaysError = "";
        ScanIntervalError = "";
        StatusText = "已恢复默认值";
    }
}
