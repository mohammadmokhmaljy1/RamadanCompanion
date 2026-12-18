using System.Windows;
using RamadanCompanion.Views;

namespace RamadanCompanion.Services
{
    // التنقل بين النوافذ الرئيسية للتطبيق: الدخول، النافذة الرئيسية
    public static class WindowService
    {
        private static void SwitchTo(Window next)
        {
            Window? current = Application.Current.MainWindow;
            Application.Current.MainWindow = next;
            next.Show();

            if (current is not null && current != next)
            {
                current.Close();
            }
        }

        public static void ShowAuth() => SwitchTo(new AuthWindow());

        public static void ShowMain() => SwitchTo(new MainWindow());
    }
}
