using Avalonia.Data.Converters;

namespace v2rayN.Desktop.Converters;

public class HexToBrushConverter : IValueConverter
{
    public static readonly HexToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                return SolidColorBrush.Parse(hex);
            }
            catch
            {
                // fallback
            }
        }
        return Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class IntEqualsConverter : IValueConverter
{
    public static readonly IntEqualsConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int intVal && parameter is string strParam && int.TryParse(strParam, out var target))
        {
            return intVal == target;
        }
        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class IntToBrushConverter : IValueConverter
{
    public static readonly IntToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int intVal && parameter is string param)
        {
            // format: "<targetInt>:<mode>" where mode is tabFg | segBg | segFg
            var parts = param.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out var target))
            {
                var active = intVal == target;
                return parts[1] switch
                {
                    "tabFg" => active ? SolidColorBrush.Parse("#5856D6") : SolidColorBrush.Parse("#8E8E93"),
                    "segBg" => active ? SolidColorBrush.Parse("#5856D6") : Brushes.Transparent,
                    "segFg" => active ? Brushes.White : SolidColorBrush.Parse("#6E6E73"),
                    _ => active ? SolidColorBrush.Parse("#5856D6") : Brushes.Gray
                };
            }
        }
        return Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class BoolToAccentBrushConverter : IValueConverter
{
    public static readonly BoolToAccentBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var active = value is true;
        var mode = parameter as string;

        if (mode == "tab")
        {
            return active ? SolidColorBrush.Parse("#5856D6") : SolidColorBrush.Parse("#8E8E93");
        }

        if (mode == "segBg")
        {
            return active ? SolidColorBrush.Parse("#5856D6") : Brushes.Transparent;
        }

        if (mode == "segFg")
        {
            return active ? Brushes.White : SolidColorBrush.Parse("#6E6E73");
        }

        if (mode == "dot")
        {
            return active ? SolidColorBrush.Parse("#5856D6") : Brushes.Transparent;
        }

        return active ? SolidColorBrush.Parse("#5856D6") : SolidColorBrush.Parse("#C7C7CC");
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
