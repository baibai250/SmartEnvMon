# SmartEnvMon 开发手册

## 一、项目概述

SmartEnvMon（智能环境监控系统）是一个基于 **.NET 8 WPF** 的工业 SCADA 桌面应用，采用 **MVVM 架构**，通过 **Modbus TCP** 协议采集环境监控数据，提供实时监控、设备管理、报警管理、历史查询、用户权限管理等功能。

| 项目      | 内容                              |
| --------- | --------------------------------- |
| 框架      | .NET 8.0-windows, WPF             |
| 架构模式  | MVVM（CommunityToolkit.Mvvm 8.4） |
| 通信协议  | Modbus TCP（NModbus 3.0）         |
| 数据库    | SQLite（Microsoft.Data.Sqlite）   |
| 日志      | Serilog（文件滚动）               |
| 图表库    | LiveCharts.Wpf.NetCore            |
| DI 容器   | Microsoft.Extensions.DI           |

---

## 二、目录结构

```
SmartEnvMon/
├── App.xaml / .cs           # 应用入口、DI 注册、Serilog 初始化
├── MainWindow.xaml / .cs    # 主窗口：左侧导航 + 右侧内容区 + 登录/报警覆盖层
├── appsettings.json         # 应用配置（DB/Modbus/报警/历史）
├── SmartEnvMon.csproj       # 项目文件（NuGet 依赖）
├── .gitignore
├── Models/
│   ├── DeviceConfig.cs      # 7 个模型类（设备/寄存器/数据点/报警等）
│   └── UserInfo.cs          # 用户模型 + 角色枚举
├── Converters/
│   └── ValueConverters.cs   # 6 个值转换器
├── Services/                # 服务层：接口 + 实现
│   ├── ISettingsService.cs / SettingsService.cs
│   ├── IModbusService.cs / ModbusService.cs
│   ├── IDatabaseService.cs / DatabaseService.cs
│   ├── IDataAcquisitionService.cs / DataAcquisitionService.cs
│   ├── IAlarmService.cs / AlarmService.cs
│   └── IUserService.cs / UserService.cs
├── ViewModels/              # ViewModel 层
│   ├── MainViewModel.cs
│   ├── RealTimeDataViewModel.cs
│   ├── DeviceManagementViewModel.cs
│   ├── AlarmViewModel.cs
│   ├── HistoryQueryViewModel.cs
│   └── SettingsViewModel.cs
└── Views/                   # XAML 视图层
    ├── RealTimeDataView.xaml / .cs
    ├── DeviceManagementView.xaml / .cs
    ├── AlarmView.xaml / .cs
    ├── HistoryQueryView.xaml / .cs
    └── SettingsView.xaml / .cs
```

---

## 三、全局 UI 样式（App.xaml）

所有全局样式在 `App.xaml` 的 `ResourceDictionary` 中定义，各 View 通过 `{StaticResource}` 引用。

### 3.1 按钮样式

| 样式名       | 颜色    | 用途                   |
| ------------ | ------- | ---------------------- |
| `BtnPrimary` | #2196F3 | 查询、添加、确认       |
| `BtnSuccess` | #4CAF50 | 保存、启动、导出       |
| `BtnDanger`  | #F44336 | 删除、停止             |
| `BtnWarning` | #FF9800 | 手动采集、测试报警     |
| `BtnDefault` | #9E9E9E | 取消                   |
| `BtnInfo`    | #607D8B | 快捷时间范围           |
| `NavButton`  | 透明    | 左侧导航栏按钮         |

所有按钮共用 `BtnTemplate` 控件模板，统一 3px 圆角和 hover/pressed 透明度效果。

### 3.2 容器与文字样式

| 样式名         | 用途                   |
| -------------- | ---------------------- |
| `CardBorder`   | 页面内白色卡片容器     |
| `PageTitle`    | 页面标题（18px 粗体）  |
| `SectionTitle` | 区块标题（14px 蓝色）  |
| `StatusText`   | 状态栏文字（12px 灰色） |
| `DataGridStyle`| 统一定制的 DataGrid    |

### 3.3 转换器

`BoolToVisibilityConverter`（x:Key="BoolToVis"）在 App.xaml 全局注册，各 View 可直接使用。支持 `ConverterParameter=Invert` 反转逻辑。

---

## 四、数据模型

### 4.1 DeviceConfig
Modbus TCP 设备配置。

| 属性        | 类型   | 默认值      | 说明       |
| ----------- | ------ | ----------- | ---------- |
| Id          | int    | -           | 主键       |
| Name        | string | ""          | 设备名称   |
| IpAddress   | string | 127.0.0.1   | IP 地址    |
| Port        | int    | 502         | 端口       |
| SlaveId     | byte   | 1           | 从站 ID    |
| IntervalMs  | int    | 1000        | 采集间隔   |
| IsEnabled   | bool   | true        | 是否启用   |

### 4.2 RegisterConfig
寄存器（数据点）配置。

| 属性      | 类型   | 默认值 | 说明                           |
| --------- | ------ | ------ | ------------------------------ |
| Id        | int    | -      | 主键                           |
| DeviceId  | int    | -      | 外键 → Devices                 |
| Name      | string | ""     | 变量名                         |
| Address   | ushort | -      | Modbus 寄存器地址              |
| DataType  | string | Int16  | 数据类型（Int16/UInt16/Int32/Float） |
| Unit      | string?| null   | 单位                           |
| LowAlarm  | double?| null   | 报警下限                       |
| HighAlarm | double?| null   | 报警上限                       |
| Deadband  | double | 0.5    | 死区（值变化超过此值才记录）   |

### 4.3 RealTimeDataPoint
实时数据点（继承 `ObservableObject`，支持 WPF 绑定）。

| 属性          | 类型     | 可观察 | 说明                 |
| ------------- | -------- | ------ | -------------------- |
| Value         | double   | 是     | 当前值               |
| Status        | string   | 是     | 状态描述             |
| Timestamp     | DateTime | 是     | 时间戳               |
| DeviceId      | int      | 否     | 设备 ID              |
| RegisterId    | int      | 否     | 寄存器 ID            |
| DeviceName    | string   | 否     | 设备名称             |
| RegisterName  | string   | 否     | 变量名               |
| Unit          | string?  | 否     | 单位                 |
| HighAlarm     | double?  | 否     | 报警上限（来自配置） |
| LowAlarm      | double?  | 否     | 报警下限             |
| **IsAlarm**   | bool     | 只读计算 | 是否超限（Value > HighAlarm 或 Value < LowAlarm） |
| DisplayValue  | string   | 只读计算 | 格式化显示值         |

### 4.4 DeviceConnectionStatus 枚举

| 值     | 说明       |
| ------ | ---------- |
| 离线   | Offline    |
| 在线   | Online     |
| 重连中 | Reconnecting |

### 4.5 DeviceStatusInfo
设备状态信息（可观察，用于顶部状态栏）。

| 属性        | 类型                  | 可观察 | 说明     |
| ----------- | --------------------- | ------ | -------- |
| Status      | DeviceConnectionStatus | 是     | 连接状态 |
| LastConnected | DateTime            | 是     | 最后连接 |
| ErrorMessage | string               | 是     | 错误信息 |
| IsRunning   | bool                  | 是     | 运行状态 |

### 4.6 HistoryDataRecord
历史数据记录（POCO，用于查询结果绑定）。

### 4.7 AlarmRecordInfo
报警记录（POCO，从数据库读取）。

### 4.8 AlarmRecordViewModel
报警记录 ViewModel（可观察，带 UI 闪烁状态）。

| 属性           | 类型   | 可观察 | 说明                                       |
| -------------- | ------ | ------ | ------------------------------------------ |
| IsAcknowledged | bool   | 是     | 是否已确认（变更时触发 StatusDisplay 更新）|
| IsRecovered    | bool   | 是     | 是否已恢复                                 |
| IsFlashing     | bool   | 是     | 是否闪烁（未确认且未恢复时为 true）         |
| StatusDisplay  | string | 只读计算 | "未确认"/"已确认"/"已恢复"                 |
| AlarmTypeDisplay | string | 只读计算 | "上限"/"下限"                             |

### 4.9 UserInfo + UserRole

```csharp
public enum UserRole { Viewer, Operator, Admin }
```

| 属性        | 类型     | 说明     |
| ----------- | -------- | -------- |
| Username    | string   | 用户名   |
| DisplayName | string   | 显示名   |
| Role        | UserRole | 角色     |

---

## 五、值转换器（Converters/ValueConverters.cs）

| 转换器                      | 说明                                           |
| --------------------------- | ---------------------------------------------- |
| `AlarmStatusToColorConverter` | 报警状态 → Brush（未确认=红，已确认=橙，已恢复=灰） |
| `AlarmTypeToColorConverter`  | 报警类型 → Brush（High=红，Low=蓝）              |
| `DeviceStatusToColorConverter` | 设备状态 → Brush（在线=绿，离线=红，重连中=橙）  |
| `InverseBoolConverter`       | bool 取反                                       |
| `BoolToVisibilityConverter`  | bool → Visibility，支持 `Invert` 参数            |
| `ValueToPercentConverter`    | double → 百分比（0-100），参数为最大值           |

---

## 六、服务层

### 6.1 SettingsService
- 从 `appsettings.json` 读取配置
- `SaveSettings()` 将修改写回 `appsettings.json`（持久化）
- 提供 `GetValue<T>(section, key, defaultValue)` 通用读取方法
- 所有配置项有安全默认值

### 6.2 ModbusService
- 连接池（按 `ip:port` 缓存连接），使用 `SemaphoreSlim` 保证线程安全
- 超时处理：通过 `Task.WhenAny` 实现连接超时
- 错误时自动移除失效连接
- 支持 ReadHoldingRegisters / WriteHoldingRegisters / TestConnection

### 6.3 DatabaseService
- SQLite 数据库，WAL 模式，外键约束
- 5 张表：Devices / Registers / HistoryData / Alarms / Users
- 使用 `SemaphoreSlim` 保证写操作串行化
- 批量插入使用事务（InsertHistoryBatchAsync）
- 启动时自动创建种子数据

#### 数据库表结构

**Devices**
```sql
CREATE TABLE Devices (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL, IpAddress TEXT NOT NULL, Port INTEGER NOT NULL,
    SlaveId INTEGER NOT NULL, IntervalMs INTEGER NOT NULL DEFAULT 1000,
    IsEnabled INTEGER NOT NULL DEFAULT 1
)
```

**Registers**
```sql
CREATE TABLE Registers (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DeviceId INTEGER NOT NULL REFERENCES Devices(Id) ON DELETE CASCADE,
    Name TEXT NOT NULL, Address INTEGER NOT NULL,
    DataType TEXT NOT NULL DEFAULT 'Int16', Unit TEXT,
    LowAlarm REAL, HighAlarm REAL, Deadband REAL NOT NULL DEFAULT 0.5
)
```

**HistoryData**
```sql
CREATE TABLE HistoryData (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DeviceId INTEGER NOT NULL, RegisterId INTEGER NOT NULL,
    Value REAL NOT NULL, Timestamp TEXT NOT NULL, IsAlarm INTEGER NOT NULL DEFAULT 0
)
```

**Alarms**
```sql
CREATE TABLE Alarms (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    DeviceId INTEGER NOT NULL, RegisterId INTEGER NOT NULL,
    Value REAL NOT NULL, AlarmType TEXT NOT NULL CHECK(AlarmType IN ('High','Low')),
    TriggerTime TEXT NOT NULL, AcknowledgeTime TEXT, RecoveryTime TEXT,
    IsAcknowledged INTEGER NOT NULL DEFAULT 0, IsRecovered INTEGER NOT NULL DEFAULT 0
)
```

**Users**
```sql
CREATE TABLE Users (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Username TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    DisplayName TEXT NOT NULL,
    Role TEXT NOT NULL DEFAULT 'Viewer' CHECK(Role IN ('Viewer', 'Operator', 'Admin'))
)
```

### 6.4 DataAcquisitionService
核心数据采集服务。

**生命周期：**
```
StartAsync → 初始化状态 → MainLoopAsync → 每200ms执行ScanAllDevicesAsync
                                                     ↓
                                           Parallel.ForEachAsync 并发采集
                                                     ↓
                                           PollDeviceAsync (单个设备)
                                                     ↓
                                     ┌──────────────┼──────────────┐
                                     ↓              ↓              ↓
                                Modbus读取    报警检测(Alarm)   写入历史DB
                                     ↓                              ↓
                                 生成RealTimeDataPoint          批写入库
                                     ↓
                              DataUpdated 事件 → UI 更新
```

**关键机制：**

1. **并发采集**：使用 `Parallel.ForEachAsync` 同时采集所有已启用设备
2. **死区检测**：值与上次变化小于 `Deadband` 时不写入历史
3. **报警检测**：调用 `AlarmService.CheckAlarmAsync`，触发时创建报警记录
4. **断线重连**：指数退避策略 `min(间隔 * 2^min(重试次数,5), 30s)`，超过5次标记为"重连中"
5. **定期清理**：每 6 小时清理超出保留天数的历史数据

### 6.5 AlarmService

**报警生命周期：**
```
正常 → CheckAlarm → 超限 → CreateAlarm → AlarmTriggered 事件
                                              ↓
                                    AlarmViewModel 接收 (列表更新)
                                              ↓
                                    MainViewModel 接收 (弹窗+声音)
                                              ↓
                        确认 → AcknowledgeAlarm → 恢复 → RecoverAlarm
```

- `CheckAlarmAsync`：比较值与 HighAlarm/LowAlarm 阈值，返回 "High"/"Low"/null
- `CreateAlarmAsync`：写入数据库，创建 `AlarmRecordViewModel`（IsFlashing=true），触发事件
- `PlayAlarmSound()`：在 `CreateAlarmAsync` 中调用，播放 `.wav` 声音文件（`SoundEnabled`/`SoundFile` 控制），找不到文件时回退到系统 Beep
- `RecoverAlarmAsync`：更新数据库恢复时间，触发事件
- `AcknowledgeAlarmAsync`：更新数据库确认时间

### 6.6 UserService

三角色权限系统，用户数据存储在 `Users` 表中，密码使用 SHA256 哈希。

| 角色     | 权限                                     |
| -------- | ---------------------------------------- |
| Admin    | 全部功能（设备管理、系统设置可见）       |
| Operator | 查看实时/报警/历史，导出 CSV             |
| Viewer   | 仅查看实时数据                           |

**默认账号：**

| 用户名     | 密码     | 角色     |
| ---------- | -------- | -------- |
| admin      | admin123 | 管理员   |
| operator   | oper123  | 操作员   |
| viewer     | view123  | 观察者   |

---

## 七、ViewModel 层

### 7.1 MainViewModel
- 管理页面导航：持有所有子 ViewModel 实例
- 登录覆盖层控制（`IsLoginVisible`）
- 报警弹窗覆盖层控制（`IsAlarmPopupVisible` / `IsAlarmMuted`）
- 通过 `CurrentViewModel` 属性驱动 `ContentControl` 切换页面
- 权限控制：设备管理和系统设置按钮仅对 Admin 可见
- `LogoutCommand` / `ShutdownCommand`

### 7.2 RealTimeDataViewModel
- 订阅 `DataAcquisitionService.DataUpdated` 和 `DeviceStatusChanged` 事件
- `OnActivated()` 自动启动采集
- 通过 `Dispatcher.Invoke` 将事件数据更新到 UI 线程的 `ObservableCollection`
- LiveCharts 趋势图：选择系统（设备）后显示该系统的所有参数曲线，支持单个参数筛选

### 7.3 DeviceManagementViewModel
- 设备和寄存器的 CRUD 操作
- 使用编辑副本模式（`EditingDevice`/`EditingRegister`）避免直接修改列表项
- 对话框通过 `IsDeviceDialogOpen`/`IsRegisterDialogOpen` 控制显示
- 选择设备时自动加载对应寄存器

### 7.4 AlarmViewModel
- 订阅 `AlarmService.AlarmTriggered` 和 `AlarmRecovered` 事件
- 使用 `DispatcherTimer`（500ms）实现未确认报警的闪烁效果
- 支持"未确认"筛选和全部确认
- 测试报警按钮：手动触发报警验证声音+弹窗
- 报警 CSV 导出（UTF-8 BOM）

### 7.5 HistoryQueryViewModel
- 按设备、寄存器、时间范围查询历史数据
- 3 个快捷时间按钮（1h/6h/24h）
- CSV 导出（UTF-8 BOM 编码，解决 Excel 中文乱码）

### 7.6 SettingsViewModel
- 读取 `ISettingsService` 显示当前配置
- `SaveSettingsCommand`：验证输入合法性 + 持久化到 `appsettings.json`
- `ResetDefaultsCommand`：恢复默认值

---

## 八、数据流

```
Modbus TCP 设备 (模拟器)
    ↓ raw ushort[]
ModbusService.ReadHoldingRegistersAsync
    ↓ rawValue / 10.0 = physicalValue
DataAcquisitionService.PollDeviceAsync
    ↓
    ├─ AlarmService.CheckAlarmAsync → 报警/恢复
    │     └─ CreateAlarmAsync → PlayAlarmSound(.wav/beep)
    │         └─ AlarmTriggered 事件
    │              ├─ AlarmViewModel → 列表插入
    │              └─ MainViewModel → 弹窗覆盖层
    ├─ DatabaseService.InsertHistoryBatchAsync
    └─ Event: DataUpdated
         ↓ (Dispatcher.Invoke)
    RealTimeDataViewModel.OnDataUpdated
         ↓ (ObservableCollection 更新)
    RealTimeDataView.xaml (数据绑定)
         ├─ 数值卡片: 正常=绿色(#4CAF50), 超限=红色(#F44336)
         ├─ 设备状态指示条: 在线/离线/重连中
         └─ 系统参数曲线 (LiveCharts): 选择系统→显示所有参数曲线
```

---

## 九、报警颜色规则

实时数据监控页面的数据卡片：

| 状态   | 数值文字 | 变量名文字 | 卡片边框 |
| ------ | -------- | ---------- | -------- |
| 正常   | #4CAF50 绿 | #4CAF50 绿 | #4CAF50 绿 |
| 超上限 | #F44336 红 | #F44336 红 | #F44336 红 |
| 超下限 | #F44336 红 | #F44336 红 | #F44336 红 |

判断条件：`RealTimeDataPoint.IsAlarm` = `Value > HighAlarm || Value < LowAlarm`

报警列表行颜色：

| 状态     | 背景色   |
| -------- | -------- |
| 未确认   | #FFF0F0  |
| 闪烁中   | #FFE0E0  |
| 已恢复   | 灰色文字  |

---

## 十、扩展指南

### 10.1 添加新页面

1. 在 `ViewModels/` 下新建 ViewModel 类，继承 `ObservableObject`，使用 `[ObservableProperty]` 和 `[RelayCommand]`
2. 在 `Views/` 下新建 XAML 视图（UserControl），在 App.xaml 中使用共享样式
3. 在 `App.xaml.cs` 的 DI 容器中注册 ViewModel（Transient）
4. 在 `MainViewModel` 中添加导航命令和成员变量
5. 在 `MainWindow.xaml` 中添加 DataTemplate 映射和导航按钮

### 10.2 添加新的 Modbus 数据类型

1. 在 `RegisterConfig.DataType` 的 ComboBox 选项列表中添加新类型
2. 在 `DataAcquisitionService.PollDeviceAsync` 中根据 `reg.DataType` 进行值转换
3. 当前实现仅支持 Int16（rawValue / 10.0），需要扩展请修改值转换逻辑

### 10.3 添加新配置项

1. 在 `appsettings.json` 中新增配置项
2. 在 `ISettingsService` 接口中添加属性
3. 在 `SettingsService` 中实现读取逻辑
4. 在 `SettingsViewModel` 中添加对应的 ObservableProperty 和 UI 控件
5. 在 `SaveSettings` 方法中添加对应的写回逻辑

### 10.4 添加新用户

用户数据存储在 SQLite `Users` 表中，密码使用 SHA256 哈希。可以通过数据库工具直接插入，或通过代码调用 `DatabaseService.AddUserAsync()`。

---

## 十一、NuGet 依赖

| 包名                                     | 版本   | 用途               |
| ---------------------------------------- | ------ | ------------------ |
| CommunityToolkit.Mvvm                    | 8.4.2 | MVVM 源生成器       |
| Microsoft.Data.Sqlite                    | 10.0.10 | SQLite 数据库      |
| Microsoft.Extensions.Configuration.Json  | 10.0.10 | JSON 配置          |
| Microsoft.Extensions.DependencyInjection | 10.0.10 | DI 容器             |
| Microsoft.Extensions.Logging             | 10.0.0 | 日志抽象            |
| NModbus                                  | 3.0.83 | Modbus TCP 通信     |
| Prevu.LiveCharts.Wpf.NetCore             | 0.9.9.1 | 实时趋势图          |
| Serilog.Extensions.Hosting               | 8.0.0  | Serilog 集成        |
| Serilog.Sinks.File                       | 6.0.0  | 文件日志             |

---

## 十二、构建与运行

```bash
# 还原依赖
dotnet restore

# 构建（Release）
dotnet build -c Release

# 运行
dotnet run

# 发布为单文件
dotnet publish -c Release -r win-x64 --self-contained true
```

---

## 十三、常见问题

**Q: CSV 导出中文乱码？**
A: 使用了 `Encoding.UTF8`（带 BOM），确保 Excel 能正确识别 UTF-8 编码。

**Q: 报警没有声音？**
A: 检查系统设置中"报警音效"是否开启，以及 `alarm.wav` 文件是否存在于运行目录。没有 `.wav` 文件时会自动使用系统 Beep。

**Q: 报警弹窗不出现？**
A: 检查是否开启了"屏蔽报警"（侧边栏底部开关）。

**Q: 数据采集没有启动？**
A: 登录成功后自动启动采集。也可以手动点击实时数据页面的"启动采集"按钮。

**Q: 设备管理和系统设置按钮不见了？**
A: 只有 Admin 角色（admin/admin123）才能看到这些按钮。

**Q: 数据库在哪里？**
A: SQLite 文件 `data.db` 在运行目录下。首次启动自动创建表和种子数据。

**Q: 密码忘记了？**
A: 删除 `data.db` 文件后重启应用，会自动重建数据库并恢复默认用户。
