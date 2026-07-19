namespace SmartEnvMon.Services;

/// <summary>
/// Modbus TCP 通信服务接口
/// </summary>
public interface IModbusService
{
    /// <summary>
    /// 读取保持寄存器（功能码 03）
    /// </summary>
    Task<ushort[]> ReadHoldingRegistersAsync(string ip, int port, byte slaveId, ushort startAddress, ushort count, int timeoutMs);

    /// <summary>
    /// 写入保持寄存器（功能码 16）
    /// </summary>
    Task WriteHoldingRegistersAsync(string ip, int port, byte slaveId, ushort startAddress, ushort[] values, int timeoutMs);

    /// <summary>
    /// 测试连接是否正常
    /// </summary>
    Task<bool> TestConnectionAsync(string ip, int port, byte slaveId, int timeoutMs);
}
