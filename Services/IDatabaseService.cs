using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

/// <summary>
/// 数据库服务接口
/// </summary>
public interface IDatabaseService
{
    // 数据库初始化
    Task InitializeAsync();

    // 设备配置
    Task<List<DeviceConfig>> GetAllDevicesAsync();
    Task<DeviceConfig?> GetDeviceByIdAsync(int id);
    Task<int> AddDeviceAsync(DeviceConfig device);
    Task UpdateDeviceAsync(DeviceConfig device);
    Task DeleteDeviceAsync(int id);

    // 寄存器配置
    Task<List<RegisterConfig>> GetRegistersByDeviceIdAsync(int deviceId);
    Task<int> AddRegisterAsync(RegisterConfig register);
    Task UpdateRegisterAsync(RegisterConfig register);
    Task DeleteRegisterAsync(int id);
    Task<RegisterConfig?> GetRegisterByIdAsync(int id);

    // 历史数据
    Task InsertHistoryAsync(int deviceId, int registerId, double value, bool isAlarm);
    Task InsertHistoryBatchAsync(IEnumerable<(int deviceId, int registerId, double value, bool isAlarm)> records);
    Task<List<HistoryDataRecord>> QueryHistoryAsync(int deviceId, int registerId, DateTime from, DateTime to);
    Task CleanupHistoryAsync(int retentionDays);

    // 用户管理
    Task<UserInfo?> GetUserByUsernameAsync(string username);
    Task AddUserAsync(string username, string password, string displayName, string role);
    Task<UserInfo?> ValidateUserAsync(string username, string password);

    // 报警记录
    Task<long> InsertAlarmAsync(AlarmRecordInfo alarm);
    Task UpdateAlarmAcknowledgeAsync(long alarmId);
    Task UpdateAlarmRecoveryAsync(long alarmId);
    Task<List<AlarmRecordInfo>> GetAlarmsAsync(int? deviceId = null, bool? unacknowledgedOnly = false, int limit = 500);
    Task<AlarmRecordInfo?> GetActiveAlarmAsync(int deviceId, int registerId, string alarmType);
}
