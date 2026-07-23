using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;

namespace SmartEnvMon.Services;

/// <summary>
/// 应用程序配置服务 - 从 appsettings.json 读取配置
/// </summary>
public class SettingsService : ISettingsService
{
    private readonly string _configPath;
    private readonly IConfiguration _configuration;

    public SettingsService(IConfiguration configuration)
    {
        _configuration = configuration;
        _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
    }

    public string ConnectionString =>
        _configuration.GetSection("Database")["ConnectionString"] ?? "Data Source=data.db";

    public int ModbusTimeoutMs =>
        int.TryParse(_configuration.GetSection("Modbus")["TimeoutMs"], out var t) ? t : 2000;

    public int ModbusRetryCount =>
        int.TryParse(_configuration.GetSection("Modbus")["RetryCount"], out var r) ? r : 3;

    public int ReconnectIntervalMs =>
        int.TryParse(_configuration.GetSection("Modbus")["ReconnectIntervalMs"], out var ri) ? ri : 5000;

    public bool AlarmSoundEnabled =>
        bool.TryParse(_configuration.GetSection("Alarm")["SoundEnabled"], out var s) ? s : true;

    public string AlarmSoundFile =>
        _configuration.GetSection("Alarm")["SoundFile"] ?? "alarm.wav";

    public int MaxDisplayPoints =>
        int.TryParse(_configuration.GetSection("History")["MaxDisplayPoints"], out var m) ? m : 1000;

    public int RetentionDays =>
        int.TryParse(_configuration.GetSection("History")["RetentionDays"], out var rd) ? rd : 30;

    public int ScanIntervalMs => TryReadScanInterval();

    private int TryReadScanInterval()
    {
        try
        {
            var json = File.ReadAllText(_configPath);
            var root = JsonNode.Parse(json);
            if (root?["Acquisition"]?["ScanIntervalMs"] is JsonValue val && val.TryGetValue(out int si))
                return si;
        }
        catch { }
        return 200;
    }

    public T GetValue<T>(string section, string key, T defaultValue)
    {
        var val = _configuration.GetSection(section)[key];
        if (val == null) return defaultValue;
        try { return (T)Convert.ChangeType(val, typeof(T)); }
        catch { return defaultValue; }
    }

    public void SaveSettings(int modbusTimeoutMs, int modbusRetryCount, int reconnectIntervalMs,
        bool alarmSoundEnabled, string alarmSoundFile, int retentionDays, int scanIntervalMs)
    {
        var json = File.ReadAllText(_configPath);
        var root = JsonNode.Parse(json)!.AsObject();
        root["Modbus"]!["TimeoutMs"] = modbusTimeoutMs;
        root["Modbus"]!["RetryCount"] = modbusRetryCount;
        root["Modbus"]!["ReconnectIntervalMs"] = reconnectIntervalMs;
        root["Alarm"]!["SoundEnabled"] = alarmSoundEnabled;
        root["Alarm"]!["SoundFile"] = alarmSoundFile;
        root["History"]!["RetentionDays"] = retentionDays;
        if (root["Acquisition"] == null) root["Acquisition"] = new JsonObject();
        root["Acquisition"]!["ScanIntervalMs"] = scanIntervalMs;
        File.WriteAllText(_configPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
