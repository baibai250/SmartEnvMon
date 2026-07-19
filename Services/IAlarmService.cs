using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

public interface IAlarmService
{
    Task<string?> CheckAlarmAsync(int deviceId, int registerId, double value, double? lowAlarm, double? highAlarm);
    Task AcknowledgeAlarmAsync(long alarmId);
    Task<List<AlarmRecordViewModel>> GetActiveAlarmsAsync(int? deviceId = null);
    Task<List<AlarmRecordViewModel>> GetAlarmHistoryAsync(int? deviceId = null, bool? unacknowledgedOnly = false, int limit = 500);
    Task<AlarmRecordViewModel> CreateAlarmAsync(int deviceId, int registerId, double value, string alarmType, string deviceName, string registerName, string? unit);
    Task RecoverAlarmAsync(long alarmId, string deviceName, string registerName);
    event EventHandler<AlarmRecordViewModel>? AlarmTriggered;
    event EventHandler<AlarmRecordViewModel>? AlarmRecovered;
}
