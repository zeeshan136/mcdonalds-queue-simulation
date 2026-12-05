using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace QueueModelingGUI.Converters
{
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is bool isVisible)
                return isVisible; // Avalonia handles 'true' as Visible and 'false' as Collapsed
            return false;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}