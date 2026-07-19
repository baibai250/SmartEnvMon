using System.Net.Sockets;
using System.IO;
using Microsoft.Extensions.Logging;
using NModbus;

namespace SmartEnvMon.Services;

public class ModbusService : IModbusService, IDisposable
{
    private readonly ILogger<ModbusService> _logger;
    private readonly Dictionary<string, (IModbusMaster master, TcpClient client)> _connections = new();
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private readonly IModbusFactory _factory = new ModbusFactory();
    private bool _disposed;

    public ModbusService(ILogger<ModbusService> logger)
    {
        _logger = logger;
    }

    private string GetConnectionKey(string ip, int port) => $"{ip}:{port}";

    private async Task<IModbusMaster?> TryGetOrCreateMasterAsync(string ip, int port, int timeoutMs)
    {
        var key = GetConnectionKey(ip, port);
        if (_connections.TryGetValue(key, out var existing) && existing.client.Connected)
            return existing.master;

        await _connectionLock.WaitAsync();
        try
        {
            if (_connections.TryGetValue(key, out var recheck) && recheck.client.Connected)
                return recheck.master;

            var tcpClient = new TcpClient();
            var connectTask = tcpClient.ConnectAsync(ip, port);
            if (await Task.WhenAny(connectTask, Task.Delay(timeoutMs)) != connectTask)
            {
                tcpClient.Close();
                _logger.LogWarning("Modbus 连接超时 ({Ip}:{Port}, {Timeout}ms)", ip, port, timeoutMs);
                return null;
            }
            if (connectTask.IsFaulted)
            {
                tcpClient.Close();
                _logger.LogWarning("Modbus 连接失败 ({Ip}:{Port}): {Msg}",
                    ip, port, connectTask.Exception?.InnerException?.Message ?? "未知错误");
                return null;
            }

            tcpClient.ReceiveTimeout = timeoutMs;
            tcpClient.SendTimeout = timeoutMs;

            var master = _factory.CreateMaster(tcpClient);
            _connections[key] = (master, tcpClient);
            _logger.LogDebug("Modbus 连接建立: {Ip}:{Port}", ip, port);
            return master;
        }
        finally { _connectionLock.Release(); }
    }

    public async Task<ushort[]> ReadHoldingRegistersAsync(string ip, int port, byte slaveId, ushort startAddress, ushort count, int timeoutMs)
    {
        ushort[] result;
        try
        {
            var master = await TryGetOrCreateMasterAsync(ip, port, timeoutMs);
            if (master == null)
                return Array.Empty<ushort>();

            result = await master.ReadHoldingRegistersAsync(slaveId, startAddress, count);
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or IOException)
        {
            var key = GetConnectionKey(ip, port);
            if (_connections.TryGetValue(key, out var conn))
            {
                conn.client.Close();
                _connections.Remove(key);
            }
            _logger.LogWarning("Modbus 读取失败 ({Ip}:{Port}, Addr={Addr}, Cnt={Cnt}): {Msg}",
                ip, port, startAddress, count, ex.Message);
            return Array.Empty<ushort>();
        }
        return result;
    }

    public async Task WriteHoldingRegistersAsync(string ip, int port, byte slaveId, ushort startAddress, ushort[] values, int timeoutMs)
    {
        try
        {
            var master = await TryGetOrCreateMasterAsync(ip, port, timeoutMs);
            if (master == null)
                return;

            await master.WriteMultipleRegistersAsync(slaveId, startAddress, values);
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException or IOException)
        {
            var key = GetConnectionKey(ip, port);
            if (_connections.TryGetValue(key, out var conn))
            {
                conn.client.Close();
                _connections.Remove(key);
            }
            _logger.LogWarning("Modbus 写入失败 ({Ip}:{Port}): {Msg}", ip, port, ex.Message);
        }
    }

    public async Task<bool> TestConnectionAsync(string ip, int port, byte slaveId, int timeoutMs)
    {
        var result = await ReadHoldingRegistersAsync(ip, port, slaveId, 0, 1, timeoutMs);
        return result.Length > 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var (_, (_, client)) in _connections)
        {
            try { client.Close(); } catch { }
        }
        _connections.Clear();
        _connectionLock.Dispose();
    }
}

