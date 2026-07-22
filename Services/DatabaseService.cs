using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;

namespace SmartEnvMon.Services;

public class DatabaseService : IDatabaseService, IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseService> _logger;
    private SqliteConnection? _connection;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public DatabaseService(ISettingsService settings, ILogger<DatabaseService> logger)
    {
        _connectionString = settings.ConnectionString;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection(_connectionString);
        await _connection.OpenAsync();
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = @"
            PRAGMA journal_mode=WAL;
            PRAGMA foreign_keys=ON;

            CREATE TABLE IF NOT EXISTS Devices (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                IpAddress TEXT NOT NULL,
                Port INTEGER DEFAULT 502,
                SlaveId INTEGER DEFAULT 1,
                IntervalMs INTEGER DEFAULT 1000,
                IsEnabled INTEGER DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS Registers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER NOT NULL,
                Name TEXT NOT NULL,
                Address INTEGER NOT NULL,
                DataType TEXT DEFAULT 'Int16',
                Unit TEXT,
                LowAlarm REAL,
                HighAlarm REAL,
                Deadband REAL DEFAULT 0.5,
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS HistoryData (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER NOT NULL,
                RegisterId INTEGER NOT NULL,
                Value REAL NOT NULL,
                Timestamp DATETIME DEFAULT (datetime('now','localtime')),
                IsAlarm INTEGER DEFAULT 0,
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id),
                FOREIGN KEY (RegisterId) REFERENCES Registers(Id)
            );

            CREATE TABLE IF NOT EXISTS Alarms (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                DeviceId INTEGER NOT NULL,
                RegisterId INTEGER NOT NULL,
                Value REAL NOT NULL,
                AlarmType TEXT CHECK(AlarmType IN ('High', 'Low')),
                TriggerTime DATETIME DEFAULT (datetime('now','localtime')),
                AcknowledgeTime DATETIME,
                RecoveryTime DATETIME,
                IsAcknowledged INTEGER DEFAULT 0,
                IsRecovered INTEGER DEFAULT 0,
                FOREIGN KEY (DeviceId) REFERENCES Devices(Id),
                FOREIGN KEY (RegisterId) REFERENCES Registers(Id)
            );

            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                DisplayName TEXT NOT NULL,
                Role TEXT NOT NULL DEFAULT 'Viewer' CHECK(Role IN ('Viewer', 'Operator', 'Admin'))
            );

            CREATE INDEX IF NOT EXISTS IX_History_DeviceRegister ON HistoryData(DeviceId, RegisterId, Timestamp);
            CREATE INDEX IF NOT EXISTS IX_Alarms_Device ON Alarms(DeviceId, RegisterId);
            CREATE INDEX IF NOT EXISTS IX_Alarms_Time ON Alarms(TriggerTime);
        ";
        await cmd.ExecuteNonQueryAsync();
        await SeedDefaultDataAsync();
        await SeedDefaultUsersAsync();
        _logger.LogInformation("数据库初始化完成");
    }

    private async Task SeedDefaultDataAsync()
    {
        var devices = await GetAllDevicesAsync();
        if (devices.Count > 0) return;
        _logger.LogInformation("初始化默认设备数据...");

        int d1 = await AddDeviceAsync(new DeviceConfig
        {
            Name = "锅炉系统", IpAddress = "127.0.0.1", Port = 5021, SlaveId = 1, IntervalMs = 1000
        });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d1, Name = "温度", Address = 0, Unit = "C", HighAlarm = 150, LowAlarm = 0, Deadband = 0.5 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d1, Name = "压力", Address = 2, Unit = "MPa", HighAlarm = 2.5, LowAlarm = 0, Deadband = 0.05 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d1, Name = "液位", Address = 4, Unit = "%", HighAlarm = 95, LowAlarm = 5, Deadband = 0.5 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d1, Name = "流量", Address = 6, Unit = "m3/h", HighAlarm = 100, LowAlarm = 0, Deadband = 0.5 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d1, Name = "蒸汽温度", Address = 8, Unit = "C", HighAlarm = 300, LowAlarm = 0, Deadband = 0.5 });

        int d2 = await AddDeviceAsync(new DeviceConfig
        {
            Name = "冷却系统", IpAddress = "127.0.0.1", Port = 5022, SlaveId = 1, IntervalMs = 1000
        });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d2, Name = "进水温度", Address = 0, Unit = "C", HighAlarm = 40, LowAlarm = 0, Deadband = 0.3 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d2, Name = "出水温度", Address = 2, Unit = "C", HighAlarm = 60, LowAlarm = 0, Deadband = 0.3 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d2, Name = "冷却水压力", Address = 4, Unit = "MPa", HighAlarm = 1.0, LowAlarm = 0.1, Deadband = 0.05 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d2, Name = "冷却塔液位", Address = 6, Unit = "%", HighAlarm = 90, LowAlarm = 10, Deadband = 0.5 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d2, Name = "风扇转速", Address = 8, Unit = "RPM", HighAlarm = 3000, LowAlarm = 0, Deadband = 10 });

        int d3 = await AddDeviceAsync(new DeviceConfig
        {
            Name = "空压系统", IpAddress = "127.0.0.1", Port = 5023, SlaveId = 1, IntervalMs = 1500
        });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d3, Name = "出口压力", Address = 0, Unit = "MPa", HighAlarm = 1.6, LowAlarm = 0.4, Deadband = 0.05 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d3, Name = "出口温度", Address = 2, Unit = "C", HighAlarm = 120, LowAlarm = 0, Deadband = 0.5 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d3, Name = "运行电流", Address = 4, Unit = "A", HighAlarm = 50, LowAlarm = 0, Deadband = 0.5 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d3, Name = "振动", Address = 6, Unit = "mm/s", HighAlarm = 11, LowAlarm = 0, Deadband = 0.1 });
        await AddRegisterAsync(new RegisterConfig { DeviceId = d3, Name = "润滑油温", Address = 8, Unit = "C", HighAlarm = 90, LowAlarm = 0, Deadband = 0.5 });

        _logger.LogInformation("默认设备数据初始化完成: 3台设备, 15个寄存器");
    }

    private SqliteCommand CreateCommand(string sql, params (string name, object? value)[] parameters)
    {
        var cmd = _connection!.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    private async Task<int> ExecuteNonQueryAsync(string sql, params (string name, object? value)[] parameters)
    {
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand(sql, parameters);
            return await cmd.ExecuteNonQueryAsync();
        }
        finally { _lock.Release(); }
    }

    private async Task<T?> ExecuteScalarAsync<T>(string sql, params (string name, object? value)[] parameters) where T : struct
    {
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand(sql, parameters);
            var result = await cmd.ExecuteScalarAsync();
            if (result == null || result == DBNull.Value) return null;
            return (T)Convert.ChangeType(result, typeof(T));
        }
        finally { _lock.Release(); }
    }

    public async Task<List<DeviceConfig>> GetAllDevicesAsync()
    {
        var list = new List<DeviceConfig>();
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand("SELECT * FROM Devices ORDER BY Id");
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapDevice(reader));
        }
        finally { _lock.Release(); }
        return list;
    }

    public async Task<DeviceConfig?> GetDeviceByIdAsync(int id)
    {
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand("SELECT * FROM Devices WHERE Id = @id", ("@id", id));
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync()) return MapDevice(reader);
        }
        finally { _lock.Release(); }
        return null;
    }

    public async Task<int> AddDeviceAsync(DeviceConfig device)
    {
        var result = await ExecuteScalarAsync<int>(
            "INSERT INTO Devices (Name, IpAddress, Port, SlaveId, IntervalMs, IsEnabled) VALUES (@name, @ip, @port, @slave, @interval, @enabled); SELECT last_insert_rowid();",
            ("@name", device.Name), ("@ip", device.IpAddress), ("@port", device.Port),
            ("@slave", device.SlaveId), ("@interval", device.IntervalMs), ("@enabled", device.IsEnabled ? 1 : 0));
        return result ?? 0;
    }

    public async Task UpdateDeviceAsync(DeviceConfig device)
    {
        await ExecuteNonQueryAsync(
            "UPDATE Devices SET Name=@name, IpAddress=@ip, Port=@port, SlaveId=@slave, IntervalMs=@interval, IsEnabled=@enabled WHERE Id=@id",
            ("@id", device.Id), ("@name", device.Name), ("@ip", device.IpAddress),
            ("@port", device.Port), ("@slave", device.SlaveId), ("@interval", device.IntervalMs),
            ("@enabled", device.IsEnabled ? 1 : 0));
    }

    public async Task DeleteDeviceAsync(int id)
    {
        await ExecuteNonQueryAsync("DELETE FROM Devices WHERE Id = @id", ("@id", id));
    }

    public async Task<List<RegisterConfig>> GetRegistersByDeviceIdAsync(int deviceId)
    {
        var list = new List<RegisterConfig>();
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand("SELECT * FROM Registers WHERE DeviceId = @did ORDER BY Address", ("@did", deviceId));
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync()) list.Add(MapRegister(reader));
        }
        finally { _lock.Release(); }
        return list;
    }

    public async Task<RegisterConfig?> GetRegisterByIdAsync(int id)
    {
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand("SELECT * FROM Registers WHERE Id = @id", ("@id", id));
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync()) return MapRegister(reader);
        }
        finally { _lock.Release(); }
        return null;
    }

    public async Task<int> AddRegisterAsync(RegisterConfig reg)
    {
        var result = await ExecuteScalarAsync<int>(
            "INSERT INTO Registers (DeviceId, Name, Address, DataType, Unit, LowAlarm, HighAlarm, Deadband) VALUES (@did, @name, @addr, @dt, @unit, @la, @ha, @db); SELECT last_insert_rowid();",
            ("@did", reg.DeviceId), ("@name", reg.Name), ("@addr", reg.Address),
            ("@dt", reg.DataType), ("@unit", reg.Unit), ("@la", reg.LowAlarm),
            ("@ha", reg.HighAlarm), ("@db", reg.Deadband));
        return result ?? 0;
    }

    public async Task UpdateRegisterAsync(RegisterConfig reg)
    {
        await ExecuteNonQueryAsync(
            "UPDATE Registers SET Name=@name, Address=@addr, DataType=@dt, Unit=@unit, LowAlarm=@la, HighAlarm=@ha, Deadband=@db WHERE Id=@id",
            ("@id", reg.Id), ("@name", reg.Name), ("@addr", reg.Address), ("@dt", reg.DataType),
            ("@unit", reg.Unit), ("@la", reg.LowAlarm), ("@ha", reg.HighAlarm), ("@db", reg.Deadband));
    }

    public async Task DeleteRegisterAsync(int id)
    {
        await ExecuteNonQueryAsync("DELETE FROM Registers WHERE Id = @id", ("@id", id));
    }

    public async Task InsertHistoryAsync(int deviceId, int registerId, double value, bool isAlarm)
    {
        await ExecuteNonQueryAsync(
            "INSERT INTO HistoryData (DeviceId, RegisterId, Value, IsAlarm) VALUES (@did, @rid, @val, @alarm)",
            ("@did", deviceId), ("@rid", registerId), ("@val", value), ("@alarm", isAlarm ? 1 : 0));
    }

    public async Task InsertHistoryBatchAsync(IEnumerable<(int deviceId, int registerId, double value, bool isAlarm)> records)
    {
        var list = records.ToList();
        if (list.Count == 0) return;
        await _lock.WaitAsync();
        try
        {
            using var transaction = _connection!.BeginTransaction();
            using var cmd = _connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = "INSERT INTO HistoryData (DeviceId, RegisterId, Value, IsAlarm) VALUES (@did, @rid, @val, @alarm)";
            foreach (var (deviceId, registerId, value, isAlarm) in list)
            {
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@did", deviceId);
                cmd.Parameters.AddWithValue("@rid", registerId);
                cmd.Parameters.AddWithValue("@val", value);
                cmd.Parameters.AddWithValue("@alarm", isAlarm ? 1 : 0);
                await cmd.ExecuteNonQueryAsync();
            }
            transaction.Commit();
        }
        finally { _lock.Release(); }
    }

    public async Task<List<HistoryDataRecord>> QueryHistoryAsync(int deviceId, int registerId, DateTime from, DateTime to)
    {
        var list = new List<HistoryDataRecord>();
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand(@"
                SELECT h.*, d.Name as DevName, r.Name as RegName, r.Unit
                FROM HistoryData h
                JOIN Devices d ON h.DeviceId = d.Id
                JOIN Registers r ON h.RegisterId = r.Id
                WHERE h.DeviceId = @did AND h.RegisterId = @rid
                  AND h.Timestamp >= @from AND h.Timestamp <= @to
                ORDER BY h.Timestamp",
                ("@did", deviceId), ("@rid", registerId),
                ("@from", from.ToString("yyyy-MM-dd HH:mm:ss")),
                ("@to", to.ToString("yyyy-MM-dd HH:mm:ss")));
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new HistoryDataRecord
                {
                    Id = reader.GetInt64(0), DeviceId = reader.GetInt32(1), RegisterId = reader.GetInt32(2),
                    Value = reader.GetDouble(3), Timestamp = DateTime.Parse(reader.GetString(4)),
                    IsAlarm = reader.GetInt32(5) == 1, DeviceName = reader.GetString(6),
                    RegisterName = reader.GetString(7), Unit = reader.IsDBNull(8) ? null : reader.GetString(8)
                });
            }
        }
        finally { _lock.Release(); }
        return list;
    }

    public async Task CleanupHistoryAsync(int retentionDays)
    {
        var cutoff = DateTime.Now.AddDays(-retentionDays).ToString("yyyy-MM-dd HH:mm:ss");
        var deleted = await ExecuteNonQueryAsync("DELETE FROM HistoryData WHERE Timestamp < @cutoff", ("@cutoff", cutoff));
        if (deleted > 0)
            _logger.LogInformation("历史数据清理完成，删除 {Count} 条记录", deleted);
    }

    public async Task<long> InsertAlarmAsync(AlarmRecordInfo alarm)
    {
        var result = await ExecuteScalarAsync<long>(
            "INSERT INTO Alarms (DeviceId, RegisterId, Value, AlarmType) VALUES (@did, @rid, @val, @type); SELECT last_insert_rowid();",
            ("@did", alarm.DeviceId), ("@rid", alarm.RegisterId), ("@val", alarm.Value), ("@type", alarm.AlarmType));
        return result ?? 0;
    }

    public async Task UpdateAlarmAcknowledgeAsync(long alarmId)
    {
        await ExecuteNonQueryAsync(
            "UPDATE Alarms SET IsAcknowledged=1, AcknowledgeTime=datetime('now','localtime') WHERE Id=@id",
            ("@id", alarmId));
    }

    public async Task UpdateAlarmRecoveryAsync(long alarmId)
    {
        await ExecuteNonQueryAsync(
            "UPDATE Alarms SET IsRecovered=1, RecoveryTime=datetime('now','localtime') WHERE Id=@id",
            ("@id", alarmId));
    }

    public async Task<List<AlarmRecordInfo>> GetAlarmsAsync(int? deviceId = null, bool? unacknowledgedOnly = false, int limit = 500)
    {
        var list = new List<AlarmRecordInfo>();
        var sql = @"
            SELECT a.*, d.Name as DevName, r.Name as RegName, r.Unit
            FROM Alarms a
            JOIN Devices d ON a.DeviceId = d.Id
            JOIN Registers r ON a.RegisterId = r.Id
            WHERE 1=1";
        var parameters = new List<(string, object?)>();
        if (deviceId.HasValue) { sql += " AND a.DeviceId = @did"; parameters.Add(("@did", deviceId.Value)); }
        if (unacknowledgedOnly == true) { sql += " AND (a.IsAcknowledged = 0 OR a.IsRecovered = 0)"; }
        sql += " ORDER BY a.TriggerTime DESC LIMIT @limit";
        parameters.Add(("@limit", limit));

        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand(sql, parameters.ToArray());
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new AlarmRecordInfo
                {
                    Id = reader.GetInt64(0), DeviceId = reader.GetInt32(1), RegisterId = reader.GetInt32(2),
                    Value = reader.GetDouble(3), AlarmType = reader.GetString(4),
                    TriggerTime = DateTime.Parse(reader.GetString(5)),
                    AcknowledgeTime = reader.IsDBNull(6) ? null : DateTime.Parse(reader.GetString(6)),
                    RecoveryTime = reader.IsDBNull(7) ? null : DateTime.Parse(reader.GetString(7)),
                    IsAcknowledged = reader.GetInt32(8) == 1, IsRecovered = reader.GetInt32(9) == 1,
                    DeviceName = reader.GetString(10), RegisterName = reader.GetString(11),
                    Unit = reader.IsDBNull(12) ? null : reader.GetString(12)
                });
            }
        }
        finally { _lock.Release(); }
        return list;
    }

    public async Task<AlarmRecordInfo?> GetActiveAlarmAsync(int deviceId, int registerId, string alarmType)
    {
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand(@"
                SELECT a.*, d.Name as DevName, r.Name as RegName, r.Unit
                FROM Alarms a
                JOIN Devices d ON a.DeviceId = d.Id
                JOIN Registers r ON a.RegisterId = r.Id
                WHERE a.DeviceId = @did AND a.RegisterId = @rid AND a.AlarmType = @type AND a.IsRecovered = 0
                ORDER BY a.TriggerTime DESC LIMIT 1",
                ("@did", deviceId), ("@rid", registerId), ("@type", alarmType));
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new AlarmRecordInfo
                {
                    Id = reader.GetInt64(0), DeviceId = reader.GetInt32(1), RegisterId = reader.GetInt32(2),
                    Value = reader.GetDouble(3), AlarmType = reader.GetString(4),
                    TriggerTime = DateTime.Parse(reader.GetString(5)),
                    AcknowledgeTime = reader.IsDBNull(6) ? null : DateTime.Parse(reader.GetString(6)),
                    RecoveryTime = reader.IsDBNull(7) ? null : DateTime.Parse(reader.GetString(7)),
                    IsAcknowledged = reader.GetInt32(8) == 1, IsRecovered = reader.GetInt32(9) == 1,
                    DeviceName = reader.GetString(10), RegisterName = reader.GetString(11),
                    Unit = reader.IsDBNull(12) ? null : reader.GetString(12)
                };
            }
        }
        finally { _lock.Release(); }
        return null;
    }

    private static DeviceConfig MapDevice(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0), Name = reader.GetString(1), IpAddress = reader.GetString(2),
        Port = reader.GetInt32(3), SlaveId = (byte)reader.GetInt32(4),
        IntervalMs = reader.GetInt32(5), IsEnabled = reader.GetInt32(6) == 1
    };

    private async Task SeedDefaultUsersAsync()
    {
        var count = await ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Users");
        if (count > 0) return;
        _logger.LogInformation("初始化默认用户...");
        using var sha = System.Security.Cryptography.SHA256.Create();
        await AddUserAsync("admin", "admin123", "管理员", "Admin");
        await AddUserAsync("operator", "oper123", "操作员", "Operator");
        await AddUserAsync("viewer", "view123", "观察者", "Viewer");
        _logger.LogInformation("默认用户初始化完成");
    }

    public async Task<UserInfo?> GetUserByUsernameAsync(string username)
    {
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand("SELECT * FROM Users WHERE Username = @u", ("@u", username));
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return MapUser(reader);
        }
        finally { _lock.Release(); }
        return null;
    }

    public async Task<UserInfo?> ValidateUserAsync(string username, string password)
    {
        var hash = HashPassword(password);
        await _lock.WaitAsync();
        try
        {
            using var cmd = CreateCommand(
                "SELECT * FROM Users WHERE Username = @u AND PasswordHash = @p",
                ("@u", username), ("@p", hash));
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return MapUser(reader);
        }
        finally { _lock.Release(); }
        return null;
    }

    public async Task AddUserAsync(string username, string password, string displayName, string role)
    {
        var hash = HashPassword(password);
        await ExecuteNonQueryAsync(
            "INSERT INTO Users (Username, PasswordHash, DisplayName, Role) VALUES (@u, @p, @d, @r)",
            ("@u", username), ("@p", hash), ("@d", displayName), ("@r", role));
    }

    private static string HashPassword(string password)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes).ToLower();
    }

    private static UserInfo MapUser(SqliteDataReader reader) => new()
    {
        Username = reader.GetString(1),
        DisplayName = reader.GetString(3),
        Role = reader.GetString(4) switch
        {
            "Admin" => UserRole.Admin,
            "Operator" => UserRole.Operator,
            _ => UserRole.Viewer
        }
    };

    private static RegisterConfig MapRegister(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0), DeviceId = reader.GetInt32(1), Name = reader.GetString(2),
        Address = (ushort)reader.GetInt32(3), DataType = reader.GetString(4),
        Unit = reader.IsDBNull(5) ? null : reader.GetString(5),
        LowAlarm = reader.IsDBNull(6) ? null : reader.GetDouble(6),
        HighAlarm = reader.IsDBNull(7) ? null : reader.GetDouble(7),
        Deadband = reader.GetDouble(8)
    };

    public void Dispose()
    {
        _connection?.Close();
        _connection?.Dispose();
        _lock.Dispose();
    }
}
