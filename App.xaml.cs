using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using SmartEnvMon.Services;
using SmartEnvMon.ViewModels;
using System.Windows;

namespace SmartEnvMon;

public partial class App : Application
{
    public static IServiceProvider ServiceProvider { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File("logs/smartenvmon-.log",
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        try
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppDomain.CurrentDomain.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                .Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configuration);
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddLogging(b => { b.ClearProviders(); b.AddSerilog(dispose: true); });

            services.AddSingleton<IDatabaseService, DatabaseService>();
            services.AddSingleton<IModbusService, ModbusService>();
            services.AddSingleton<IAlarmService, AlarmService>();
            services.AddSingleton<IDataAcquisitionService, DataAcquisitionService>();

            services.AddTransient<DeviceManagementViewModel>();
            services.AddTransient<RealTimeDataViewModel>();
            services.AddTransient<AlarmViewModel>();
            services.AddTransient<HistoryQueryViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<MainViewModel>();

            ServiceProvider = services.BuildServiceProvider();

            var db = ServiceProvider.GetRequiredService<IDatabaseService>();
            await db.InitializeAsync();

            var mainWindow = new MainWindow();
            mainWindow.Show();
            Log.Information("SmartEnvMon 启动完成");
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "SmartEnvMon 启动失败");
            MessageBox.Show($"启动失败: {ex.Message}", "致命错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            ServiceProvider?.GetService<IDataAcquisitionService>()?.StopAsync();
        }
        catch { }
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
