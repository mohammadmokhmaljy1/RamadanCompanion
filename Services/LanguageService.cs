using System.Globalization;
using System.Resources;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using WPFLocalizeExtension.Engine;

namespace RamadanCompanion.Services
{
    // خدمة اللغة: تغيّر لغة الواجهة واتجاهها (عربي من اليمين لليسار، إنكليزي من اليسار لليمين)
    public partial class LanguageService : ObservableObject
    {
        public static LanguageService Instance { get; } = new();

        public const string Arabic = "ar";
        public const string English = "en";

        private static ResourceManager _strings => RamadanCompanion.Resources.Strings.ResourceManager;

        // لغة الواجهة الحالية. لا نعتمد على CultureInfo.CurrentUICulture لأن تغييرها داخل OnStartup (دالة async)
        // لا يبقى بعد أول await، فترجع الأوامر اللاحقة إلى لغة Windows
        private static CultureInfo _culture = new(Arabic);

        [ObservableProperty]
        private string _currentLanguage = Arabic;

        [ObservableProperty]
        private FlowDirection _flowDirection = FlowDirection.RightToLeft;

        private LanguageService()
        {
        }

        public bool IsArabic => CurrentLanguage == Arabic;

        // يُستدعى عند بدء التطبيق، اللغة الافتراضية هي العربية
        public void Initialize(string? language = null)
        {
            LocalizeDictionary.Instance.SetCurrentThreadCulture = true;
            SetLanguage(language ?? Arabic);
        }

        public void SetLanguage(string? language)
        {
            string lang = language == English ? English : Arabic;
            var culture = new CultureInfo(lang);
            _culture = culture;

            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            LocalizeDictionary.Instance.Culture = culture;

            CurrentLanguage = lang;
            FlowDirection = lang == Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            OnPropertyChanged(nameof(IsArabic));
        }

        public void Toggle() => SetLanguage(IsArabic ? English : Arabic);

        // عدد مع المعدود حسب قواعد العربية: 1 صفحة، 2 صفحتان، 3 إلى 10 صفحات، 11 فأكثر صفحة
        // المفاتيح: Base_One و Base_Two و Base_Few و Base_Many، وكلها تأخذ العدد في {0}
        public static string Count(int n, string baseKey)
        {
            int mod100 = Math.Abs(n) % 100;
            string suffix = n == 1 ? "_One"
                : n == 2 ? "_Two"
                : mod100 >= 3 && mod100 <= 10 ? "_Few"
                : "_Many";
            return Format(baseKey + suffix, n);
        }

        // لجلب نص مترجم من داخل الـ ViewModels
        public static string Get(string key)
        {
            return _strings.GetString(key, _culture) ?? key;
        }

        // اسم الشهر الميلادي بلغة الواجهة (شباط/فبراير...)
        public static string MonthName(DateTime date)
        {
            var culture = Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            culture.DateTimeFormat.Calendar = new GregorianCalendar();
            return date.ToString("MMMM", culture);
        }

        // الاثنين 8 فبراير 2027 / Monday, February 8, 2027
        public static string LongDate(DateTime date)
        {
            var culture = Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            culture.DateTimeFormat.Calendar = new GregorianCalendar();
            return Instance.IsArabic
                ? date.ToString("dddd d MMMM yyyy", culture)
                : date.ToString("dddd, MMMM d, yyyy", culture);
        }

        public static string Format(string key, params object?[] args)
        {
            return string.Format(Get(key), args);
        }
    }
}
