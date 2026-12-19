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

        // بعد الدخول: من لم يكمل الإعداد الأولي يذهب إليه، وإلا إلى النافذة الرئيسية
        public static async Task ShowHomeForCurrentUserAsync()
        {
            if (SessionService.CurrentUser is null)
            {
                ShowAuth();
                return;
            }

            bool hasSettings = await new Data.UserSettingsRepository().ExistsAsync(SessionService.CurrentUser.UserId);

            if (!hasSettings && !SessionService.IsAdmin)
            {
                ShowOnboarding();
                return;
            }

            ShowMain();
        }

        // الإعداد الأولي يُضاف في المهمة 23
        public static void ShowOnboarding() => ShowMain();

        public static void Logout()
        {
            SessionService.End();
            ShowAuth();
        }
    }
}
