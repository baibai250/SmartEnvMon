using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;
using SmartEnvMon.Services;

namespace SmartEnvMon.ViewModels;

public partial class DeviceManagementViewModel : ObservableObject
{
    private readonly IDatabaseService _db;
    private readonly ILogger<DeviceManagementViewModel> _logger;

    [ObservableProperty]
    private ObservableCollection<DeviceConfig> _devices = new();

    [ObservableProperty]
    private ObservableCollection<RegisterConfig> _registers = new();

    [ObservableProperty]
    private DeviceConfig? _selectedDevice;

    [ObservableProperty]
    private RegisterConfig? _selectedRegister;

    [ObservableProperty]
    private DeviceConfig? _editingDevice = new()
    {
        Name = "", IpAddress = "127.0.0.1", Port = 5021, SlaveId = 1, IntervalMs = 1000
    };

    [ObservableProperty]
    private RegisterConfig? _editingRegister = new()
    {
        Name = "", Address = 0, DataType = "Int16", Unit = "", Deadband = 0.5
    };

    [ObservableProperty]
    private bool _isDeviceDialogOpen;

    [ObservableProperty]
    private bool _isRegisterDialogOpen;

    [ObservableProperty]
    private bool _isEditingDeviceMode;

    [ObservableProperty]
    private bool _isEditingRegisterMode;

    [ObservableProperty]
    private string _deviceDialogTitle = "添加设备";

    [ObservableProperty]
    private string _registerDialogTitle = "添加寄存器";

    [ObservableProperty]
    private string _statusText = "";

    public DeviceManagementViewModel(IDatabaseService db, ILogger<DeviceManagementViewModel> logger)
    {
        _db = db;
        _logger = logger;
    }

    [RelayCommand]
    public async Task LoadDevicesAsync()
    {
        try
        {
            var devices = await _db.GetAllDevicesAsync();
            Devices = new ObservableCollection<DeviceConfig>(devices);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "加载设备列表失败");
        }
    }

    [RelayCommand]
    public async Task AddDeviceAsync()
    {
        EditingDevice = new DeviceConfig
        {
            Name = "", IpAddress = "127.0.0.1", Port = 5021, SlaveId = 1, IntervalMs = 1000, IsEnabled = true
        };
        IsEditingDeviceMode = false;
        DeviceDialogTitle = "添加设备";
        IsDeviceDialogOpen = true;
    }

    [RelayCommand]
    public async Task EditDeviceAsync()
    {
        if (SelectedDevice == null) return;
        EditingDevice = new DeviceConfig
        {
            Id = SelectedDevice.Id,
            Name = SelectedDevice.Name,
            IpAddress = SelectedDevice.IpAddress,
            Port = SelectedDevice.Port,
            SlaveId = SelectedDevice.SlaveId,
            IntervalMs = SelectedDevice.IntervalMs,
            IsEnabled = SelectedDevice.IsEnabled
        };
        IsEditingDeviceMode = true;
        DeviceDialogTitle = "编辑设备";
        IsDeviceDialogOpen = true;
    }

    [RelayCommand]
    public async Task SaveDeviceAsync()
    {
        if (EditingDevice == null || string.IsNullOrWhiteSpace(EditingDevice.Name)) return;
        try
        {
            if (IsEditingDeviceMode)
                await _db.UpdateDeviceAsync(EditingDevice);
            else
                await _db.AddDeviceAsync(EditingDevice);
            IsDeviceDialogOpen = false;
            await LoadDevicesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存设备失败");
        }
    }

    [RelayCommand]
    public async Task DeleteDeviceAsync()
    {
        if (SelectedDevice == null) return;
        var result = MessageBox.Show(
            $"确定要删除设备 \"{SelectedDevice.Name}\" 吗？\n相关的所有寄存器配置将被级联删除。",
            "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;
        try
        {
            await _db.DeleteDeviceAsync(SelectedDevice.Id);
            await LoadDevicesAsync();
            Registers.Clear();
            StatusText = $"设备 \"{SelectedDevice.Name}\" 已删除";
            _logger.LogInformation("设备已删除: {Dev}", SelectedDevice.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "删除设备失败");
            StatusText = "删除设备失败";
        }
    }

    [RelayCommand]
    public async Task LoadRegistersAsync()
    {
        if (SelectedDevice == null) return;
        try
        {
            var regs = await _db.GetRegistersByDeviceIdAsync(SelectedDevice.Id);
            Registers = new ObservableCollection<RegisterConfig>(regs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "加载寄存器列表失败");
        }
    }

    [RelayCommand]
    public async Task AddRegisterAsync()
    {
        if (SelectedDevice == null) return;
        EditingRegister = new RegisterConfig
        {
            DeviceId = SelectedDevice.Id, Name = "", Address = 0, DataType = "Int16", Unit = "", Deadband = 0.5
        };
        IsEditingRegisterMode = false;
        RegisterDialogTitle = "添加寄存器";
        IsRegisterDialogOpen = true;
    }

    [RelayCommand]
    public async Task EditRegisterAsync()
    {
        if (SelectedRegister == null) return;
        EditingRegister = new RegisterConfig
        {
            Id = SelectedRegister.Id,
            DeviceId = SelectedRegister.DeviceId,
            Name = SelectedRegister.Name,
            Address = SelectedRegister.Address,
            DataType = SelectedRegister.DataType,
            Unit = SelectedRegister.Unit,
            LowAlarm = SelectedRegister.LowAlarm,
            HighAlarm = SelectedRegister.HighAlarm,
            Deadband = SelectedRegister.Deadband
        };
        IsEditingRegisterMode = true;
        RegisterDialogTitle = "编辑寄存器";
        IsRegisterDialogOpen = true;
    }

    [RelayCommand]
    public async Task SaveRegisterAsync()
    {
        if (EditingRegister == null || string.IsNullOrWhiteSpace(EditingRegister.Name)) return;
        try
        {
            if (IsEditingRegisterMode)
                await _db.UpdateRegisterAsync(EditingRegister);
            else
                await _db.AddRegisterAsync(EditingRegister);
            IsRegisterDialogOpen = false;
            await LoadRegistersAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存寄存器失败");
        }
    }

    [RelayCommand]
    public async Task DeleteRegisterAsync()
    {
        if (SelectedRegister == null) return;
        var result = MessageBox.Show(
            $"确定要删除寄存器 \"{SelectedRegister.Name}\" 吗？",
            "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;
        try
        {
            await _db.DeleteRegisterAsync(SelectedRegister.Id);
            await LoadRegistersAsync();
            StatusText = $"寄存器 \"{SelectedRegister.Name}\" 已删除";
            _logger.LogInformation("寄存器已删除: {Reg}", SelectedRegister.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "删除寄存器失败");
            StatusText = "删除寄存器失败";
        }
    }

    partial void OnSelectedDeviceChanged(DeviceConfig? value)
    {
        if (value != null)
            _ = LoadRegistersAsync();
        else
            Registers.Clear();
    }
}
