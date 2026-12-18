using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace RamadanCompanion.Helpers
{
    // نص غير فارغ => true (لإظهار حالة الخطأ على الحقل)
    public class NotEmptyToBoolConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value switch
            {
                null => false,
                string s => !string.IsNullOrWhiteSpace(s),
                ICollection c => c.Count > 0,
                _ => true
            };

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    // قيمة غير فارغة/ true => Visible ، والعكس مع Invert=True
    public class VisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool visible = value switch
            {
                null => false,
                bool b => b,
                string s => !string.IsNullOrWhiteSpace(s),
                int i => i != 0,
                ICollection c => c.Count > 0,
                _ => true
            };

            if (Invert)
            {
                visible = !visible;
            }

            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    public class InverseBoolConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is bool b ? !b : true;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is bool b ? !b : false;
    }

    // يقارن القيمة بالمعامل (لاختيار RadioButton أو إظهار خطوة معيّنة)
    public class EqualsConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool equal = string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase) != Invert;
            return targetType == typeof(Visibility) ? (equal ? Visibility.Visible : Visibility.Collapsed) : equal;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? parameter ?? Binding.DoNothing : Binding.DoNothing;
    }
}

namespace RamadanCompanion.Helpers
{
    // true => نص مترجم (TrueKey) ، false => FalseKey أو فارغ
    public class BoolToTextConverter : IValueConverter
    {
        public string TrueKey { get; set; } = string.Empty;
        public string FalseKey { get; set; } = string.Empty;

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            string key = value is true ? TrueKey : FalseKey;
            return string.IsNullOrEmpty(key) ? string.Empty : Services.LanguageService.Get(key);
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
