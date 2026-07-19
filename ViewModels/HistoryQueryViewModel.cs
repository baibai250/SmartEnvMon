using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Unicode;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SmartEnvMon.Models;
using SmartEnvMon.Services;

namespace SmartEnvMon.ViewModels;

public partial class HistoryQueryViewModel : ObservableObject
{
    private readonly IDatabaseService _db;
    private readonly ILogger<HistoryQueryViewModel> _logger;

    [ObservableProperty]
    private ObservableCollection<DeviceConfig> _devices = new();

    [ObservableProperty]
    private ObservableCollection<RegisterConfig> _registers = new();

    [ObservableProperty]
    private DeviceConfig? _selectedDevice;

    [ObservableProperty]
    private RegisterConfig? _selectedRegister;

    [ObservableProperty]
    private DateTime _fromDate = DateTime.Now.AddHours(-1);

    [ObservableProperty]
    private DateTime _toDate = DateTime.Now;

    [ObservableProperty]
    private ObservableCollection<HistoryDataRecord> _queryResults = new();

    [ObservableProperty]
    private bool _isQuerying;

    [ObservableProperty]
    private string _statusText = "选择设备和时间范围后点击查询";

    public HistoryQueryViewModel(IDatabaseService db, ILogger<HistoryQueryViewModel> logger)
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

    partial void OnSelectedDeviceChanged(DeviceConfig? value)
    {
        if (value != null)
            _ = LoadRegistersForDeviceAsync(value.Id);
        else
            Registers.Clear();
    }

    private async Task LoadRegistersForDeviceAsync(int deviceId)
    {
        try
        {
            var regs = await _db.GetRegistersByDeviceIdAsync(deviceId);
            Registers = new ObservableCollection<RegisterConfig>(regs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "加载寄存器列表失败");
        }
    }

    [RelayCommand]
    public async Task QueryAsync()
    {
        if (SelectedDevice == null || SelectedRegister == null)
        {
            StatusText = "请选择设备和寄存器";
            return;
        }
        try
        {
            IsQuerying = true;
            StatusText = "正在查询...";
            var results = await _db.QueryHistoryAsync(
                SelectedDevice.Id, SelectedRegister.Id, FromDate, ToDate);
            QueryResults = new ObservableCollection<HistoryDataRecord>(results);
            StatusText = $"查询完成，共 {results.Count} 条记录";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "历史数据查询失败");
            StatusText = $"查询失败: {ex.Message}";
        }
        finally { IsQuerying = false; }
    }

    [RelayCommand]
    public async Task ExportToCsvAsync()
    {
        if (QueryResults.Count == 0) { StatusText = "没有数据可导出"; return; }
        try
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"历史数据_{SelectedDevice?.Name}_{SelectedRegister?.Name}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (dialog.ShowDialog() == true)
            {
                var lines = new List<string> { "时间,设备,变量,值,单位,是否报警" };
                foreach (var record in QueryResults)
                    lines.Add($"{record.Timestamp:yyyy-MM-dd HH:mm:ss},{record.DeviceName},{record.RegisterName},{record.Value:F2},{record.Unit ?? ""},{record.IsAlarm}");
                await File.WriteAllLinesAsync(dialog.FileName, lines,Encoding.UTF8);
                StatusText = $"导出完成: {dialog.FileName}";
                _logger.LogInformation("历史数据导出到 {File}", dialog.FileName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "导出 CSV 失败");
            StatusText = $"导出失败: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task QuickRange1HourAsync() { FromDate = DateTime.Now.AddHours(-1); ToDate = DateTime.Now; await QueryAsync(); }

    [RelayCommand]
    public async Task QuickRange6HoursAsync() { FromDate = DateTime.Now.AddHours(-6); ToDate = DateTime.Now; await QueryAsync(); }

    [RelayCommand]
    public async Task QuickRange24HoursAsync() { FromDate = DateTime.Now.AddHours(-24); ToDate = DateTime.Now; await QueryAsync(); }
}
