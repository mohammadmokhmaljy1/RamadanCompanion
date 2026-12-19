using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Helpers;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // سطر في جدول الإمساكية
    public record ImsakiyaRow(int Day, string DateText, string Imsak, string Fajr, string Dhuhr,
        string Asr, string Maghrib, string Isha, bool IsToday);

    public partial class PrayerTimesViewModel : PageViewModel
    {
        private readonly PrayerTimesService _service = new();
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private DateTime _nextPrayerAt;

        public AppState State => AppState.Instance;

        public override string Title => LanguageService.Get("Menu_PrayerTimes");

        public override string Subtitle => LanguageService.Get("PrayerTimes_Subtitle");

        public ObservableCollection<PrayerRowViewModel> Prayers { get; } = new();
        public ObservableCollection<ImsakiyaRow> Imsakiya { get; } = new();

        [ObservableProperty] private string _todayTitle = string.Empty;
        [ObservableProperty] private string _imsakiyaTitle = string.Empty;
        [ObservableProperty] private string _hijriAdjustmentText = string.Empty;

        // الصلاة القادمة
        [ObservableProperty] private string _nextPrayerName = string.Empty;
        [ObservableProperty] private Geometry? _nextPrayerIcon;
        [ObservableProperty] private string _countdownText = string.Empty;
        [ObservableProperty] private string _nextPrayerDetails = string.Empty;

        // الحالات: تحميل، فشل الجلب لأول مرة (لا توجد نسخة محفوظة)، أو البيانات جاهزة
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasData), nameof(IsFailed))]
        private bool _isBusy;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasData), nameof(IsFailed))]
        private bool _loadFailed;

        [ObservableProperty] private string _failedMessage = string.Empty;

        public bool HasData => !IsBusy && !LoadFailed;
        public bool IsFailed => !IsBusy && LoadFailed;

        public PrayerTimesViewModel()
        {
            _timer.Tick += (_, _) => Tick();
            AppState.Instance.Loaded += (_, _) => Application.Current.Dispatcher.Invoke(BuildToday);
        }

        public override void OnActivated()
        {
            RefreshTitles();
            BuildToday();
            _ = LoadImsakiyaAsync(false);
            _timer.Start();
        }

        public override void OnDeactivated() => _timer.Stop();

        // زر «تحديث المواقيت» وزر «إعادة المحاولة» في حالة الفشل
        [RelayCommand(CanExecute = nameof(CanRefresh))]
        private async Task RefreshAsync()
        {
            await LoadImsakiyaAsync(true);
            await AppState.Instance.LoadAsync();
        }

        private bool CanRefresh() => !IsBusy;

        partial void OnIsBusyChanged(bool value) => RefreshCommand.NotifyCanExecuteChanged();

        private void BuildToday()
        {
            var state = AppState.Instance;
            int adjustment = state.SettingsRecord?.HijriAdjustment ?? 0;
            HijriAdjustmentText = adjustment == 0
                ? LanguageService.Get("PrayerTimes_HijriNoAdjust")
                : LanguageService.Format("PrayerTimes_HijriAdjust", adjustment.ToString("+0;-0", CultureInfo.InvariantCulture));

            Prayers.Clear();
            if (state.Today is null)
            {
                TodayTitle = LanguageService.Get("PrayerTimes_Today");
                return;
            }

            var today = state.Today;
            var culture = LanguageService.Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            string weekday = culture.DateTimeFormat.GetDayName(today.Date.DayOfWeek);
            string hijriMonth = LanguageService.Instance.IsArabic ? today.HijriMonthAr : today.HijriMonthEn;
            TodayTitle = LanguageService.Format("PrayerTimes_TodayOf", weekday, today.HijriDay, hijriMonth);

            Prayers.Add(Row("Imsak", today.Imsak, "IconMoon"));
            Prayers.Add(Row("Fajr", today.Fajr, "IconSunrise"));
            Prayers.Add(Row("Sunrise", today.Sunrise, "IconSunrise"));
            Prayers.Add(Row("Dhuhr", today.Dhuhr, "IconSun"));
            Prayers.Add(Row("Asr", today.Asr, "IconSun"));
            Prayers.Add(Row("Maghrib", today.Maghrib, "IconSunset"));
            Prayers.Add(Row("Isha", today.Isha, "IconMoon"));

            FindNextPrayer();
        }

        private static PrayerRowViewModel Row(string key, TimeSpan time, string icon) => new()
        {
            Key = key,
            Name = LanguageService.Get("Prayer_" + key),
            Time = TimeFormat.WithPeriod(time),
            Icon = (Geometry)Application.Current.FindResource(icon),
            At = DateTime.Today.Add(time)
        };

        private void FindNextPrayer()
        {
            DateTime now = DateTime.Now;
            var next = AppState.Instance.UpcomingPrayers().FirstOrDefault(p => p.At > now);
            if (next.Key is null)
            {
                return;
            }

            _nextPrayerAt = next.At;
            NextPrayerName = LanguageService.Get("Prayer_" + next.Key);
            NextPrayerIcon = Prayers.FirstOrDefault(p => p.Key == next.Key)?.Icon;

            foreach (var row in Prayers)
            {
                row.IsPast = row.At <= now;
                row.IsNext = row.Key == next.Key && row.At == next.At;
            }

            UpdateCountdown(now);
        }

        private void UpdateCountdown(DateTime now)
        {
            CountdownText = TimeFormat.Countdown(_nextPrayerAt - now);
            string clock = $"{now.ToString("h:mm:ss", CultureInfo.InvariantCulture)} {(now.Hour < 12 ? LanguageService.Get("Time_AM") : LanguageService.Get("Time_PM"))}";
            NextPrayerDetails = LanguageService.Format("PrayerTimes_AdhanAt", TimeFormat.WithPeriod(_nextPrayerAt.TimeOfDay), clock);
        }

        private void Tick()
        {
            if (AppState.Instance.Today is null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            if (now >= _nextPrayerAt)
            {
                FindNextPrayer();
                return;
            }

            UpdateCountdown(now);
        }

        // الإمساكية: أيام رمضان القادم أو الحالي، وإن لم يوجد موسم نعرض الشهر الميلادي الحالي
        private async Task LoadImsakiyaAsync(bool forceRefresh)
        {
            var state = AppState.Instance;
            if (state.Location is not PrayerLocation location)
            {
                return;
            }

            DateTime from;
            int count;
            if (state.Season is RamadanSeason season)
            {
                from = RamadanCalendarService.FirstFastingDay(season, location.HijriAdjustment);
                count = season.DaysCount;
                ImsakiyaTitle = LanguageService.Format("PrayerTimes_Imsakiya", season.HijriYear);
            }
            else
            {
                from = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                count = DateTime.DaysInMonth(from.Year, from.Month);
                ImsakiyaTitle = LanguageService.Format("PrayerTimes_MonthTimes", LanguageService.MonthName(from));
            }

            IsBusy = Imsakiya.Count == 0 || forceRefresh;
            try
            {
                var result = await _service.GetRangeAsync(from, count, location, forceRefresh);
                Fill(result.Days, from, state.Season is not null);
                LoadFailed = result.Days.Count == 0;
                FailedMessage = LoadFailed ? LanguageService.Get("PrayerTimes_FailedText") : string.Empty;
            }
            catch (PrayerTimesException ex)
            {
                // عند فشل التحديث مع وجود جدول معروض نُبقي الجدول كما هو
                if (Imsakiya.Count == 0)
                {
                    LoadFailed = true;
                    FailedMessage = ex.IsConnectionError ? LanguageService.Get("PrayerTimes_FailedText") : ex.Message;
                }

                AppState.Instance.IsOffline = ex.IsConnectionError;
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void Fill(IEnumerable<DayPrayerTimes> days, DateTime from, bool isRamadan)
        {
            var culture = LanguageService.Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            culture.DateTimeFormat.Calendar = new GregorianCalendar();

            Imsakiya.Clear();
            foreach (var d in days)
            {
                int day = isRamadan ? (d.Date.Date - from.Date).Days + 1 : d.Date.Day;
                Imsakiya.Add(new ImsakiyaRow(
                    day,
                    d.Date.ToString("d MMMM", culture),
                    TimeFormat.Short(d.Imsak),
                    TimeFormat.Short(d.Fajr),
                    TimeFormat.Short(d.Dhuhr),
                    TimeFormat.Short(d.Asr),
                    TimeFormat.Short(d.Maghrib),
                    TimeFormat.Short(d.Isha),
                    d.Date.Date == DateTime.Today));
            }
        }
    }
}
