using System.Globalization;

namespace HobbyPlatform.Client.Converters;

public sealed class PercentToProgressConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is IConvertible convertible
            ? Math.Clamp(convertible.ToDouble(culture) / 100d, 0d, 1d)
            : 0d;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
