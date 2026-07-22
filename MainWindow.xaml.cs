using System.Windows;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using SmartEnvMon.ViewModels;

namespace SmartEnvMon;

public partial class MainWindow : Window
{
    private MainViewModel? _vm;

    public MainWindow()
    {
        try
        {
            InitializeComponent();
            _vm = App.ServiceProvider.GetRequiredService<MainViewModel>();
            DataContext = _vm;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"MainWindow 构造失败: {ex.GetType().Name}\n消息: {ex.Message}\n内部: {ex.InnerException?.Message}",
                "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            throw;
        }
    }

    private void OnLoginClick(object sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        _vm.LoginPassword = LoginPasswordBox.Password;
        _vm.DoLoginCommand.Execute(null);
    }

    private void OnLoginPasswordKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            OnLoginClick(sender, e);
    }
}
