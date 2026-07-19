using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SmartEnvMon.Models;
namespace SmartEnvMon.Converters;

public class AlarmStatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string status)
        {
            return status switch
            {
                "未确认" => new SolidColorBrush(Colors.Red),
                "已确认" => new SolidColorBrush(Colors.Orange),
                "已恢复" => new SolidColorBrush(Colors.Gray),
                _ => new SolidColorBrush(Colors.Black)
            };
        }
        return new SolidColorBrush(Colors.Black);
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class AlarmTypeToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string alarmType)
        {
            return alarmType switch
            {
                "High" => new SolidColorBrush(Colors.Red),
                "Low" => new SolidColorBrush(Colors.Blue),
                _ => new SolidColorBrush(Colors.Gray)
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class DeviceStatusToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is DeviceConnectionStatus status)
        {
            return status switch
            {
                DeviceConnectionStatus.在线 => new SolidColorBrush(Color.FromRgb(0x4C, 0xAF, 0x50)),
                DeviceConnectionStatus.离线 => new SolidColorBrush(Color.FromRgb(0xF4, 0x43, 0x36)),
                DeviceConnectionStatus.重连中 => new SolidColorBrush(Color.FromRgb(0xFF, 0x98, 0x00)),
                _ => new SolidColorBrush(Colors.Gray)
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : value;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : value;
}

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var boolVal = value is bool b && b;
        var invert = parameter is string s && s == "Invert";
        return (boolVal ^ invert) ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public class ValueToPercentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double d)
        {
            var max = 200.0;
            if (parameter is string s && double.TryParse(s, out var p))
                max = p;
            return Math.Min(d / max * 100, 100);
        }
        return 0.0;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
