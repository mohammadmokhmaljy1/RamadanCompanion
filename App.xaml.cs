using RamadanCompanion.Data;
using RamadanCompanion.Views;
using System.Configuration;
using System.Data;
using System.Windows;

namespace RamadanCompanion
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var splashWindow = new SplashWindow();
            splashWindow.Show();
            splashWindow.StartLoadingAnimation();

            // إعطاء فرصة قصيرة لظهور الشاشة قبل بدء الفحص
            await Task.Delay(1000);

            try
            {
                // فحص الاتصال بقاعدة البيانات والتأكد من جاهزية جدول ReminderTypes
                _ = await DbHelper.TestReminderTypesCountAsync();

                await splashWindow.CompleteLoadingAnimationAsync();

                var mainWindow = new MainWindow();
                MainWindow = mainWindow;
                ShutdownMode = ShutdownMode.OnMainWindowClose;

                mainWindow.Show();
                splashWindow.Close();
            }
            catch (Exception ex)
            {
                splashWindow.Close();

                MessageBox.Show(
                    $"تعذّر الاتصال بقاعدة البيانات (RamadanCompanionDb).\n\nتفاصيل الخطأ:\n{ex.Message}",
                    "خطأ في الاتصال",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown();
            }

        }

    }

}
