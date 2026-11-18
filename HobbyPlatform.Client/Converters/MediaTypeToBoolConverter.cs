using System.Globalization;

namespace HobbyPlatform.Client.Converters;

public class MediaTypeToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var mediaType = value as string;
        var expectedType = parameter as string;
        return string.Equals(mediaType, expectedType, StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}