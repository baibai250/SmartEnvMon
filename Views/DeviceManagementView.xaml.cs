using System.Windows;
using System.Windows.Controls;

namespace SmartEnvMon.Views;

public partial class DeviceManagementView : UserControl
{
    public DeviceManagementView()
    {
        InitializeComponent();
    }

    private void CancelDeviceDialog(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.DeviceManagementViewModel vm)
            vm.IsDeviceDialogOpen = false;
    }

    private void CancelRegisterDialog(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.DeviceManagementViewModel vm)
            vm.IsRegisterDialogOpen = false;
    }
}
