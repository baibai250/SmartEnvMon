using Microsoft.Extensions.DependencyInjection;
using SmartEnvMon.ViewModels;
using System.Windows;

namespace SmartEnvMon;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = App.ServiceProvider.GetRequiredService<MainViewModel>();
    }
}
