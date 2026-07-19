namespace SmartEnvMon.Models;

/// <summary>
/// Modbus TCP 从站设备配置
/// </summary>
public class DeviceConfig
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string IpAddress { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 502;
    public byte SlaveId { get; set; } = 1;
    public int IntervalMs { get; set; } = 1000;
    public bool IsEnabled { get; set; } = true;
}

/// <summary>
/// 寄存器配置
/// </summary>
public class RegisterConfig
{
    public int Id { get; set; }
    public int DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ushort Address { get; set; }
    public string DataType { get; set; } = "Int16";
    public string? Unit { get; set; }
    public double? LowAlarm { get; set; }
    public double? HighAlarm { get; set; }
    public double Deadband { get; set; } = 0.5;
}

/// <summary>
/// 实时数据点（用于 ViewModel 绑定）
/// </summary>
public class RealTimeDataPoint : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private double _value;
    private string _status = "未知";
    private DateTime _timestamp;

    public int DeviceId { get; set; }
    public int RegisterId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string RegisterName { get; set; } = string.Empty;
    public string? Unit { get; set; }

    public double Value
    {
        get => _value;
        set => SetProperty(ref _value, value);
    }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public DateTime Timestamp
    {
        get => _timestamp;
        set => SetProperty(ref _timestamp, value);
    }

    public double? HighAlarm { get; set; }
    public double? LowAlarm { get; set; }
    public bool IsAlarm => (HighAlarm.HasValue && Value > HighAlarm.Value) || (LowAlarm.HasValue && Value < LowAlarm.Value);

    public string DisplayValue => $"{Value:F2} {Unit ?? ""}";
}

/// <summary>
/// 设备连接状态
/// </summary>
public enum DeviceConnectionStatus
{
    离线,
    在线,
    重连中
}

/// <summary>
/// 设备状态信息（用于 UI 显示）
/// </summary>
public class DeviceStatusInfo : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private DeviceConnectionStatus _status = DeviceConnectionStatus.离线;
    private DateTime _lastConnected;
    private string _errorMessage = string.Empty;
    private bool _isRunning;

    public int DeviceId { get; set; }
    public string DeviceName { get; set; } = string.Empty;

    public DeviceConnectionStatus Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public DateTime LastConnected
    {
        get => _lastConnected;
        set => SetProperty(ref _lastConnected, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        set => SetProperty(ref _isRunning, value);
    }
}

/// <summary>
/// 历史数据记录
/// </summary>
public class HistoryDataRecord
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public int RegisterId { get; set; }
    public double Value { get; set; }
    public DateTime Timestamp { get; set; }
    public bool IsAlarm { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string RegisterName { get; set; } = string.Empty;
    public string? Unit { get; set; }
}

/// <summary>
/// 报警记录
/// </summary>
public class AlarmRecordInfo
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public int RegisterId { get; set; }
    public double Value { get; set; }
    public string AlarmType { get; set; } = string.Empty;
    public DateTime TriggerTime { get; set; }
    public DateTime? AcknowledgeTime { get; set; }
    public DateTime? RecoveryTime { get; set; }
    public bool IsAcknowledged { get; set; }
    public bool IsRecovered { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string RegisterName { get; set; } = string.Empty;
    public string? Unit { get; set; }
}

/// <summary>
/// 报警记录 ViewModel（带 UI 状态）
/// </summary>
public class AlarmRecordViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private bool _isAcknowledged;
    private bool _isRecovered;
    private bool _isFlashing;

    public long Id { get; set; }
    public int DeviceId { get; set; }
    public int RegisterId { get; set; }
    public double Value { get; set; }
    public string AlarmType { get; set; } = string.Empty;
    public DateTime TriggerTime { get; set; }
    public DateTime? AcknowledgeTime { get; set; }
    public DateTime? RecoveryTime { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string RegisterName { get; set; } = string.Empty;
    public string? Unit { get; set; }

    public bool IsAcknowledged
    {
        get => _isAcknowledged;
        set
        {
            if (SetProperty(ref _isAcknowledged, value))
                OnPropertyChanged(nameof(StatusDisplay));
        }
    }

    public bool IsRecovered
    {
        get => _isRecovered;
        set
        {
            if (SetProperty(ref _isRecovered, value))
                OnPropertyChanged(nameof(StatusDisplay));
        }
    }

    public bool IsFlashing
    {
        get => _isFlashing;
        set => SetProperty(ref _isFlashing, value);
    }

    public string StatusDisplay => IsRecovered ? "已恢复" : IsAcknowledged ? "已确认" : "未确认";
    public string AlarmTypeDisplay => AlarmType == "High" ? "上限" : "下限";
    public string ValueDisplay => $"{Value:F2} {Unit ?? ""}";
}
