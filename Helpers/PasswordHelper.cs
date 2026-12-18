using System.Windows;
using System.Windows.Controls;

namespace RamadanCompanion.Helpers
{
    // PasswordBox لا يدعم Binding لخاصية Password، لذلك نستعمل خاصية مرفقة BoundPassword
    // تنسخ كلمة المرور إلى الـ ViewModel عند كل تغيير، وتحدّث HasText لإظهار/إخفاء النص التوضيحي
    public static class PasswordHelper
    {
        public static readonly DependencyProperty BoundPasswordProperty =
            DependencyProperty.RegisterAttached("BoundPassword", typeof(string), typeof(PasswordHelper),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundPasswordChanged));

        public static string GetBoundPassword(DependencyObject obj) => (string)obj.GetValue(BoundPasswordProperty);
        public static void SetBoundPassword(DependencyObject obj, string value) => obj.SetValue(BoundPasswordProperty, value);

        public static readonly DependencyProperty HasTextProperty =
            DependencyProperty.RegisterAttached("HasText", typeof(bool), typeof(PasswordHelper), new PropertyMetadata(false));

        public static bool GetHasText(DependencyObject obj) => (bool)obj.GetValue(HasTextProperty);
        public static void SetHasText(DependencyObject obj, bool value) => obj.SetValue(HasTextProperty, value);

        private static readonly DependencyProperty IsUpdatingProperty =
            DependencyProperty.RegisterAttached("IsUpdating", typeof(bool), typeof(PasswordHelper), new PropertyMetadata(false));

        private static readonly DependencyProperty IsAttachedProperty =
            DependencyProperty.RegisterAttached("IsAttached", typeof(bool), typeof(PasswordHelper), new PropertyMetadata(false));

        private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not PasswordBox box)
            {
                return;
            }

            if (!(bool)box.GetValue(IsAttachedProperty))
            {
                box.PasswordChanged += Box_PasswordChanged;
                box.SetValue(IsAttachedProperty, true);
            }

            if (!(bool)box.GetValue(IsUpdatingProperty))
            {
                box.Password = (string?)e.NewValue ?? string.Empty;
            }

            SetHasText(box, box.Password.Length > 0);
        }

        private static void Box_PasswordChanged(object sender, RoutedEventArgs e)
        {
            var box = (PasswordBox)sender;
            box.SetValue(IsUpdatingProperty, true);
            SetBoundPassword(box, box.Password);
            box.SetValue(IsUpdatingProperty, false);
            SetHasText(box, box.Password.Length > 0);
        }
    }
}
