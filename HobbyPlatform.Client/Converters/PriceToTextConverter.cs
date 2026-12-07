using System.Globalization;

namespace HobbyPlatform.Client.Converters;

public sealed class PriceToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null)
            return string.Empty;

        var amount = System.Convert.ToDecimal(value, culture);
        return amount <= 0 ? "Безкоштовно" : $"{amount:N0} грн";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
