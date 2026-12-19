using System.Windows;
using System.Windows.Media;

namespace RamadanCompanion.Helpers
{
    // خصائص مرفقة (Attached Properties) لحقول الإدخال: أيقونة، نص توضيحي، وحالة خطأ
    public static class InputHelper
    {
        public static readonly DependencyProperty IconProperty =
            DependencyProperty.RegisterAttached("Icon", typeof(Geometry), typeof(InputHelper), new PropertyMetadata(null));

        public static Geometry? GetIcon(DependencyObject obj) => (Geometry?)obj.GetValue(IconProperty);
        public static void SetIcon(DependencyObject obj, Geometry? value) => obj.SetValue(IconProperty, value);

        public static readonly DependencyProperty PlaceholderProperty =
            DependencyProperty.RegisterAttached("Placeholder", typeof(string), typeof(InputHelper), new PropertyMetadata(string.Empty));

        public static string GetPlaceholder(DependencyObject obj) => (string)obj.GetValue(PlaceholderProperty);
        public static void SetPlaceholder(DependencyObject obj, string value) => obj.SetValue(PlaceholderProperty, value);

        public static readonly DependencyProperty HasErrorProperty =
            DependencyProperty.RegisterAttached("HasError", typeof(bool), typeof(InputHelper), new PropertyMetadata(false));

        public static bool GetHasError(DependencyObject obj) => (bool)obj.GetValue(HasErrorProperty);
        public static void SetHasError(DependencyObject obj, bool value) => obj.SetValue(HasErrorProperty, value);
    }
}
