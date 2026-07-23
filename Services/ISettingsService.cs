namespace SmartEnvMon.Services;

/// <summary>
/// 应用程序配置服务接口
/// </summary>
public interface ISettingsService
{
    string ConnectionString { get; }
    int ModbusTimeoutMs { get; }
    int ModbusRetryCount { get; }
    int ReconnectIntervalMs { get; }
    bool AlarmSoundEnabled { get; }
    string AlarmSoundFile { get; }
    int MaxDisplayPoints { get; }
    int RetentionDays { get; }
    int ScanIntervalMs { get; }
    T GetValue<T>(string section, string key, T defaultValue);
    void SaveSettings(int modbusTimeoutMs, int modbusRetryCount, int reconnectIntervalMs, bool alarmSoundEnabled, string alarmSoundFile, int retentionDays, int scanIntervalMs);
}
