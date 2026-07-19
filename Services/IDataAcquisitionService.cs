using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

/// <summary>
/// 数据采集服务接口
/// </summary>
public interface IDataAcquisitionService
{
    /// <summary>
    /// 启动所有设备的采集
    /// </summary>
    Task StartAsync();

    /// <summary>
    /// 停止所有采集
    /// </summary>
    Task StopAsync();

    /// <summary>
    /// 手动触发单次采集
    /// </summary>
    Task TriggerSingleScanAsync();

    /// <summary>
    /// 实时数据点更新事件
    /// </summary>
    event EventHandler<List<RealTimeDataPoint>>? DataUpdated;

    /// <summary>
    /// 设备状态变更事件
    /// </summary>
    event EventHandler<DeviceStatusInfo>? DeviceStatusChanged;

    /// <summary>
    /// 获取所有设备当前状态
    /// </summary>
    List<DeviceStatusInfo> GetDeviceStatusInfos();

    /// <summary>
    /// 是否正在运行
    /// </summary>
    bool IsRunning { get; }
}
