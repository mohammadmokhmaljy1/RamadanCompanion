using Microsoft.Toolkit.Uwp.Notifications;

namespace RamadanCompanion.Services
{
    // إشعارات Windows (Toast) بزرّين: «فتح التطبيق» و«تذكير بعد 5 دقائق»
    public static class NotificationService
    {
        public const int SnoozeMinutes = 5;

        private const string ActionKey = "action";
        private const string OpenAction = "open";
        private const string SnoozeAction = "snooze";
        private const string TitleKey = "title";
        private const string MessageKey = "message";
        private const string PageKey = "page";
        private const string SoundKey = "sound";

        // يُستدعى عند الضغط على الإشعار أو أحد زرّيه: (الصفحة المطلوبة)
        public static event Action<string?>? OpenRequested;

        // «تذكير بعد 5 دقائق»: (العنوان، النص، الصفحة، الصوت)
        public static event Action<string, string, string?, bool>? SnoozeRequested;

        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            ToastNotificationManagerCompat.OnActivated += e =>
            {
                ToastArguments args = ToastArguments.Parse(e.Argument);
                args.TryGetValue(PageKey, out string? page);

                if (args.TryGetValue(ActionKey, out string? action) && action == SnoozeAction)
                {
                    args.TryGetValue(TitleKey, out string? title);
                    args.TryGetValue(MessageKey, out string? message);
                    bool sound = args.TryGetValue(SoundKey, out string? s) && s == "1";
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                        SnoozeRequested?.Invoke(title ?? string.Empty, message ?? string.Empty, page, sound));
                    return;
                }

                System.Windows.Application.Current?.Dispatcher.Invoke(() => OpenRequested?.Invoke(page));
            };
        }

        public static void Show(string title, string message, string? page = null, bool playSound = true)
        {
            var builder = new ToastContentBuilder()
                .AddArgument(ActionKey, OpenAction)
                .AddArgument(PageKey, page ?? string.Empty)
                .AddText(title)
                .AddText(message)
                .AddAttributionText(LanguageService.Get("App_Name"))
                .AddButton(new ToastButton()
                    .SetContent(LanguageService.Get("Notify_Open"))
                    .AddArgument(ActionKey, OpenAction)
                    .AddArgument(PageKey, page ?? string.Empty))
                .AddButton(new ToastButton()
                    .SetContent(LanguageService.Format("Notify_Snooze", SnoozeMinutes))
                    .AddArgument(ActionKey, SnoozeAction)
                    .AddArgument(TitleKey, title)
                    .AddArgument(MessageKey, message)
                    .AddArgument(PageKey, page ?? string.Empty)
                    .AddArgument(SoundKey, playSound ? "1" : "0")
                    .SetBackgroundActivation());

            if (!playSound)
            {
                builder.AddAudio(new ToastAudio { Silent = true });
            }

            try
            {
                builder.Show();
            }
            catch (Exception)
            {
                // Windows قديم أو الإشعارات معطّلة من النظام: لا نوقف التطبيق بسبب إشعار
            }
        }
    }
}
