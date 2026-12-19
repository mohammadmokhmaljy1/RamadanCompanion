using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly HomeViewModel _homeViewModel = new();
        private readonly PrayerTimesViewModel _prayerTimesViewModel = new();
        private readonly QuranViewModel _quranViewModel = new();
        private readonly WorshipViewModel _worshipViewModel = new();
        private readonly GoalsViewModel _goalsViewModel = new();
        private readonly ReportsViewModel _reportsViewModel = new();
        private readonly SettingsViewModel _settingsViewModel = new();

        [ObservableProperty]
        private PageViewModel? _currentViewModel;

        [ObservableProperty]
        private string _currentPage = "Home";

        public AppState State => AppState.Instance;

        public SessionLockViewModel SessionLock { get; }

        // رأس الصفحة: التاريخ الهجري والميلادي
        [ObservableProperty] private string _dateText = string.Empty;

        // بطاقة اليوم في القائمة الجانبية
        [ObservableProperty] private string _sidebarDayTitle = string.Empty;
        [ObservableProperty] private string _sidebarDaySubtitle = string.Empty;
        [ObservableProperty] private double _sidebarDayProgress;

        public MainViewModel()
        {
            SessionLock = new SessionLockViewModel(Logout);
            SessionLock.Start();
            AppState.Instance.Loaded += (_, _) => System.Windows.Application.Current.Dispatcher.Invoke(UpdateHeader);
            LanguageService.Instance.PropertyChanged += Language_PropertyChanged;
            SessionService.CurrentUserChanged += Session_CurrentUserChanged;
            NotificationService.OpenRequested += Notification_OpenRequested;
            Navigate("Home");

            // نحدّث بطاقة اليوم كل دقيقة (يتغيّر يوم رمضان بعد أذان العشاء)
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            timer.Tick += (_, _) => UpdateSidebarDay();
            timer.Start();
            _ = StartAsync();
        }

        // نحمّل المواقيت أولاً ثم نبدأ فحص التذكيرات كل دقيقة
        private async Task StartAsync()
        {
            await AppState.Instance.LoadAsync();
            ReminderScheduler.Start();
        }

        // الضغط على إشعار Windows: إظهار النافذة وفتح الصفحة المرتبطة
        private void Notification_OpenRequested(string? page)
        {
            if (System.Windows.Application.Current.MainWindow is System.Windows.Window window)
            {
                if (window.WindowState == System.Windows.WindowState.Minimized)
                {
                    window.WindowState = System.Windows.WindowState.Normal;
                }

                window.Activate();
            }

            if (!string.IsNullOrEmpty(page))
            {
                Navigate(page);
            }
        }

        [RelayCommand]
        private void Navigate(string? destination)
        {
            PageViewModel next = destination switch
            {
                "PrayerTimes" => _prayerTimesViewModel,
                "Quran" => _quranViewModel,
                "Worship" => _worshipViewModel,
                "Goals" => _goalsViewModel,
                "Reports" => _reportsViewModel,
                "Settings" => _settingsViewModel,
                _ => _homeViewModel
            };

            CurrentViewModel?.OnDeactivated();
            CurrentPage = destination ?? "Home";
            CurrentViewModel = next;
            next.OnActivated();
        }

        private void UpdateHeader()
        {
            var today = AppState.Instance.Today;
            if (today is not null)
            {
                var culture = LanguageService.Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
                culture.DateTimeFormat.Calendar = new GregorianCalendar();
                string weekday = today.Date.ToString("dddd", culture);
                string hijriMonth = LanguageService.Instance.IsArabic ? today.HijriMonthAr : today.HijriMonthEn;
                string gregorian = today.Date.ToString("d MMMM yyyy", culture);
                DateText = LanguageService.Format("Header_Date", weekday, today.HijriDay, hijriMonth, today.HijriYear, gregorian);
            }

            UpdateSidebarDay();

            CurrentViewModel?.RefreshTitles();
        }

        public void UpdateSidebarDay()
        {
            var info = AppState.Instance.DayInfo;
            switch (info.Phase)
            {
                case RamadanPhase.During:
                    SidebarDayTitle = LanguageService.Format("Sidebar_Day", info.Day);
                    SidebarDaySubtitle = LanguageService.Format("Sidebar_DaysToEid", info.DaysLeft);
                    SidebarDayProgress = (double)info.Day / info.DaysCount;
                    break;
                case RamadanPhase.BeforeRamadan:
                    SidebarDayTitle = LanguageService.Get("Sidebar_BeforeRamadan");
                    SidebarDaySubtitle = LanguageService.Format("Sidebar_DaysToRamadan", Math.Ceiling(info.TimeUntilStart(DateTime.Now).TotalDays));
                    SidebarDayProgress = 0;
                    break;
                case RamadanPhase.After:
                    SidebarDayTitle = LanguageService.Get("Sidebar_AfterRamadan");
                    SidebarDaySubtitle = LanguageService.Get("Sidebar_Eid");
                    SidebarDayProgress = 1;
                    break;
                default:
                    SidebarDayTitle = string.Empty;
                    break;
            }
        }

        public string UserName => SessionService.CurrentUser?.FullName ?? string.Empty;

        public string UserEmail => SessionService.CurrentUser?.Email ?? string.Empty;

        // أول حرفين من الاسم لصورة المستخدم
        public string UserInitials
        {
            get
            {
                string name = UserName.Trim();
                return name.Length <= 2 ? name : name[..2];
            }
        }

        [RelayCommand]
        private void Logout()
        {
            CurrentViewModel?.OnDeactivated();
            LanguageService.Instance.PropertyChanged -= Language_PropertyChanged;
            SessionService.CurrentUserChanged -= Session_CurrentUserChanged;
            NotificationService.OpenRequested -= Notification_OpenRequested;
            ReminderScheduler.Stop();
            SessionLock.Stop();
            WindowService.Logout();
        }

        // تغيير اللغة من الإعدادات: نعيد بناء نصوص الرأس والشاشة الحالية
        private void Language_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LanguageService.CurrentLanguage))
            {
                UpdateHeader();
                CurrentViewModel?.OnActivated();
            }
        }

        // تعديل الاسم أو البريد من الإعدادات يظهر في القائمة الجانبية
        private void Session_CurrentUserChanged(object? sender, EventArgs e)
        {
            OnPropertyChanged(nameof(UserName));
            OnPropertyChanged(nameof(UserEmail));
            OnPropertyChanged(nameof(UserInitials));
        }

        [RelayCommand]
        private Task RetryAsync() => AppState.Instance.LoadAsync();

        // «عرض البيانات المحفوظة» من شاشة خطأ قاعدة البيانات
        [RelayCommand]
        private void DismissDatabaseError() => AppState.Instance.IsDatabaseError = false;
    }
}
