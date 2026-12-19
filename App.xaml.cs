using RamadanCompanion.Data;
using RamadanCompanion.Services;
using WPFLocalizeExtension.Providers;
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
            RegisterSafetyNets();

            // إعداد الترجمة: ملف Strings هو القاموس الافتراضي لكل الشاشات، والعربية هي اللغة الافتراضية
            ResxLocalizationProvider.Instance.FallbackAssembly = "RamadanCompanion";
            ResxLocalizationProvider.Instance.FallbackDictionary = "Strings";
            LanguageService.Instance.Initialize();

            var splashWindow = new SplashWindow();
            splashWindow.Show();
            splashWindow.StartLoadingAnimation();

            // إعطاء فرصة قصيرة لظهور الشاشة قبل بدء الفحص
            await Task.Delay(300);

            try
            {
                // فحص الاتصال بقاعدة البيانات والتأكد من جاهزية جدول ReminderTypes
                if (await DbHelper.TestReminderTypesCountAsync() == 0)
                {
                    throw new DatabaseNotSeededException();
                }

                await splashWindow.CompleteLoadingAnimationAsync();

                ShutdownMode = ShutdownMode.OnLastWindowClose;
                // إذا اختار المستخدم «تذكّرني» سابقاً ندخله مباشرة
                if (await SessionService.TryRestoreAsync())
                {
                    await WindowService.ShowHomeForCurrentUserAsync();
                }
                else
                {
                    WindowService.ShowAuth();
                }

                if (splashWindow.IsVisible)
                {
                    splashWindow.Close();
                }
            }
            catch (Exception ex)
            {
                splashWindow.Close();

                // رسالة تشرح السبب وخطوة الحل (تثبيت LocalDB، تشغيل السكربتات...)
                MessageBox.Show(
                    LanguageService.Format(DbHelper.StartupErrorKey(ex), ex.Message),
                    LanguageService.Get("Db_ErrorTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown();
            }

        }

        // شبكة الأمان الأخيرة: أي خطأ لم يُلتقط في مكانه يُسجَّل ويظهر للمستخدم بدل أن ينهار التطبيق
        private void RegisterSafetyNets()
        {
            DispatcherUnhandledException += (_, args) =>
            {
                ErrorLog.Write(args.Exception, "Dispatcher");
                args.Handled = true;

                MessageBox.Show(
                    LanguageService.Format("Unhandled_Message", ErrorLog.CodeOf(args.Exception)),
                    LanguageService.Get("Unhandled_Title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            };

            // مهمة async لم ينتظرها أحد (مثل _ = LoadAsync())
            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                ErrorLog.Write(args.Exception, "Task");
                args.SetObserved();
            };

            // خطأ في خيط آخر: لا يمكن إيقاف الإغلاق، لكن نسجّله على الأقل
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                {
                    ErrorLog.Write(ex, "AppDomain");
                }
            };
        }
    }
}
