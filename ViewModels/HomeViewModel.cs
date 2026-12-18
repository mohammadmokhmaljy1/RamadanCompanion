using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Helpers;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // سطر في بطاقة «مواقيت اليوم»
    public partial class PrayerRowViewModel : ObservableObject
    {
        public required string Key { get; init; }
        public required string Name { get; init; }
        public required string Time { get; init; }
        public required Geometry Icon { get; init; }
        public required DateTime At { get; init; }

        [ObservableProperty] private bool _isNext;
        [ObservableProperty] private bool _isPast;
    }

    public record PrepareItem(string Title, string Subtitle, bool IsDone);

    // سطر في بطاقة «عبادات اليوم»
    public record WorshipSummaryRow(string Name, string Value, bool IsDone);

    public partial class HomeViewModel : PageViewModel
    {
        private readonly DailyDuaRepository _duas = new();
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private DateTime _nextPrayerAt;

        public AppState State => AppState.Instance;

        public override string Title => LanguageService.Get("Menu_Home");

        public override string Subtitle
        {
            get
            {
                string firstName = SessionService.CurrentUser?.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
                return LanguageService.Format("Home_Greeting", firstName);
            }
        }

        public ObservableCollection<PrayerRowViewModel> Prayers { get; } = new();

        // بطاقة اليوم
        [ObservableProperty] private int _ramadanDay;
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SeasonDaysText))]
        private int _seasonDays = 30;

        public string SeasonDaysText => LanguageService.Format("Home_OfDays", SeasonDays);
        [ObservableProperty] private string _daysLeftText = string.Empty;
        [ObservableProperty] private string _dayBadge = string.Empty;

        // العدّ التنازلي للصلاة القادمة
        [ObservableProperty] private string _nextPrayerTitle = string.Empty;
        [ObservableProperty] private TimeSpan _countdown;
        [ObservableProperty] private string _iftarText = string.Empty;
        [ObservableProperty] private string _imsakTomorrowText = string.Empty;

        [ObservableProperty] private string _duaText = string.Empty;

        // بطاقة ورد اليوم
        [ObservableProperty] private bool _hasQuranPlan;
        [ObservableProperty] private string _wirdText = string.Empty;
        [ObservableProperty] private string _wirdHint = string.Empty;
        [ObservableProperty] private double _wirdProgress;

        // بطاقة عبادات اليوم
        public ObservableCollection<WorshipSummaryRow> WorshipRows { get; } = new();
        [ObservableProperty] private string _worshipDoneText = string.Empty;
        [ObservableProperty] private double _worshipPercent;

        // حالة «قبل رمضان»
        private RamadanDayInfo? _dayInfo;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsBeforeRamadan))]
        private RamadanPhase _phase;

        public bool IsBeforeRamadan => Phase == RamadanPhase.BeforeRamadan;

        [ObservableProperty] private int _startDays;
        [ObservableProperty] private int _startHours;
        [ObservableProperty] private int _startMinutes;
        [ObservableProperty] private int _startSeconds;
        [ObservableProperty] private string _expectedStartText = string.Empty;

        public ObservableCollection<PrepareItem> PrepareItems { get; } = new();
        [ObservableProperty] private string _prayerCardTitle = string.Empty;

        public string CountdownText => TimeFormat.Countdown(Countdown);

        partial void OnCountdownChanged(TimeSpan value) => OnPropertyChanged(nameof(CountdownText));

        public HomeViewModel()
        {
            _timer.Tick += (_, _) => Tick();
            AppState.Instance.Loaded += (_, _) => Application.Current.Dispatcher.Invoke(Rebuild);
        }

        public override void OnActivated()
        {
            Rebuild();
            _timer.Start();
        }

        // نوقف المؤقت عند مغادرة الشاشة
        public override void OnDeactivated() => _timer.Stop();

        [RelayCommand]
        private Task RetryAsync() => AppState.Instance.LoadAsync();

        private void Rebuild()
        {
            var state = AppState.Instance;
            RefreshTitles();
            PrayerCardTitle = LanguageService.Format("Home_TodayTimesIn", state.CityDisplay);
            BuildDay();
            BuildPrayers();
            _ = LoadDuaAsync();
            _ = LoadWirdAsync();
            _ = LoadWorshipAsync();
        }

        private async Task LoadWorshipAsync()
        {
            var state = AppState.Instance;
            var info = state.DayInfo;
            WorshipRows.Clear();
            if (SessionService.CurrentUser is null || state.Season is null || info.Phase != RamadanPhase.During)
            {
                return;
            }

            Models.DailyWorshipLog? log = null;
            try
            {
                log = await new DailyWorshipLogRepository().GetAsync(SessionService.CurrentUser.UserId, state.Season.SeasonId, info.Day);
            }
            catch (Exception)
            {
            }

            int done = WorshipSummary.DoneCount(log);
            WorshipDoneText = LanguageService.Format("Worship_DoneOf", done, WorshipSummary.ItemsCount);
            WorshipPercent = done * 100.0 / WorshipSummary.ItemsCount;

            int cong = log is null ? 0 : WorshipSummary.CongregationCount(log);
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Fasting"), string.Empty, log?.Fasted == true));
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Congregation"), $"{cong} / 5", cong > 0));
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Tarawih"), Rakats(log?.TarawihRakats), log?.TarawihRakats > 0));
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Qiyam"), Rakats(log?.QiyamRakats), log?.QiyamRakats > 0));
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Nawafil"), Rakats(log?.NawafilRakats), log?.NawafilRakats > 0));
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Adhkar"), string.Empty, log is not null && (log.MorningAdhkar || log.EveningAdhkar)));
            WorshipRows.Add(new WorshipSummaryRow(LanguageService.Get("Worship_Sadaqah"), string.Empty, log?.Sadaqah == true));
        }

        private static string Rakats(byte? n) => n is > 0 ? n.Value.ToString() : string.Empty;

        private async Task LoadWirdAsync()
        {
            try
            {
                var progress = await new QuranProgressService().LoadAsync();
                HasQuranPlan = progress is not null;
                if (progress is null)
                {
                    return;
                }

                WirdText = LanguageService.Format("Home_WirdPages", progress.ReadToday, progress.TodayTarget);
                WirdProgress = progress.TodayTarget == 0 ? 100 : Math.Min(100, progress.ReadToday * 100.0 / progress.TodayTarget);
                WirdHint = progress.WirdDone
                    ? LanguageService.Get("Quran_WirdDone")
                    : LanguageService.Format("Quran_PagesLeftToday", LanguageService.Count(progress.LeftToday, "Count_Pages"));
            }
            catch (Exception)
            {
                HasQuranPlan = false;
            }
        }

        // يوم رمضان الحقيقي (بعد أذان العشاء يبدأ اليوم التالي) وحالة «قبل رمضان»
        private void BuildDay()
        {
            var info = AppState.Instance.DayInfo;
            _dayInfo = info;
            Phase = info.Phase;
            SeasonDays = info.DaysCount;
            RamadanDay = info.Phase == RamadanPhase.BeforeRamadan ? 0 : info.Day;

            int hijriYear = AppState.Instance.Season?.HijriYear ?? 0;
            switch (info.Phase)
            {
                case RamadanPhase.During:
                    DaysLeftText = LanguageService.Format("Home_DaysLeft", info.DaysLeft);
                    DayBadge = LanguageService.Format("Home_DayBadge", info.Day, hijriYear);
                    break;
                case RamadanPhase.BeforeRamadan:
                    DaysLeftText = LanguageService.Get("Home_NotStarted");
                    DayBadge = LanguageService.Format("Home_SeasonBadge", hijriYear);
                    ExpectedStartText = LanguageService.Format("Home_ExpectedStart", LanguageService.LongDate(info.FirstFastingDay));
                    _ = BuildPrepareListAsync();
                    break;
                case RamadanPhase.After:
                    DaysLeftText = LanguageService.Get("Home_RamadanEnded");
                    DayBadge = LanguageService.Format("Home_SeasonBadge", hijriYear);
                    break;
                default:
                    DaysLeftText = string.Empty;
                    DayBadge = string.Empty;
                    break;
            }

            UpdateStartCountdown();
        }

        private void UpdateStartCountdown()
        {
            if (_dayInfo is null || Phase != RamadanPhase.BeforeRamadan)
            {
                return;
            }

            TimeSpan left = _dayInfo.TimeUntilStart(DateTime.Now);
            StartDays = (int)left.TotalDays;
            StartHours = left.Hours;
            StartMinutes = left.Minutes;
            StartSeconds = left.Seconds;

            if (left == TimeSpan.Zero)
            {
                // بدأ رمضان الآن
                BuildDay();
            }
        }

        // «استعد لرمضان»: ما أنجزه المستخدم من التجهيزات
        private async Task BuildPrepareListAsync()
        {
            int reminders = 0;
            bool hasPlan = false;
            try
            {
                if (SessionService.CurrentUser is not null)
                {
                    reminders = (await new NotificationSettingsRepository().GetForUserAsync(SessionService.CurrentUser.UserId))
                        .Count(s => s.IsEnabled);

                    if (AppState.Instance.Season is not null)
                    {
                        hasPlan = await new QuranPlanRepository().GetAsync(SessionService.CurrentUser.UserId, AppState.Instance.Season.SeasonId) is not null;
                    }
                }
            }
            catch (Exception)
            {
            }

            PrepareItems.Clear();
            PrepareItems.Add(new PrepareItem(LanguageService.Get("Prepare_City"), LanguageService.Get("Prepare_CityDone"), AppState.Instance.SettingsRecord is not null));
            PrepareItems.Add(new PrepareItem(LanguageService.Get("Prepare_Reminders"), LanguageService.Format("Onboarding_RemindersEnabled", reminders), reminders > 0));
            PrepareItems.Add(new PrepareItem(LanguageService.Get("Prepare_Khatma"), LanguageService.Get("Prepare_KhatmaHint"), hasPlan));
            PrepareItems.Add(new PrepareItem(LanguageService.Get("Prepare_Goals"), LanguageService.Get("Prepare_GoalsHint"), false));
        }

        private void BuildPrayers()
        {
            var state = AppState.Instance;
            Prayers.Clear();
            if (state.Today is null)
            {
                return;
            }

            var today = state.Today;
            Prayers.Add(Row("Imsak", today.Imsak, "IconMoon"));
            Prayers.Add(Row("Fajr", today.Fajr, "IconSunrise"));
            Prayers.Add(Row("Dhuhr", today.Dhuhr, "IconSun"));
            Prayers.Add(Row("Asr", today.Asr, "IconSun"));
            Prayers.Add(Row("Maghrib", today.Maghrib, "IconSunset"));
            Prayers.Add(Row("Isha", today.Isha, "IconMoon"));

            IftarText = LanguageService.Format("Home_Iftar", TimeFormat.WithPeriod(today.Maghrib));
            TimeSpan imsakTomorrow = state.Tomorrow?.Imsak ?? today.Imsak;
            ImsakTomorrowText = LanguageService.Format("Home_ImsakTomorrow", TimeFormat.WithPeriod(imsakTomorrow));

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
            NextPrayerTitle = LanguageService.Format("Home_TimeLeftTo", LanguageService.Get("Prayer_" + next.Key));

            foreach (var row in Prayers)
            {
                row.IsPast = row.At <= now;
                row.IsNext = row.Key == next.Key && row.At == next.At;
            }

            Countdown = _nextPrayerAt - now;
        }

        private void Tick()
        {
            UpdateStartCountdown();

            if (AppState.Instance.Today is null)
            {
                return;
            }

            // عند انتهاء العدّ ننتقل للصلاة التالية وحدنا
            if (DateTime.Now >= _nextPrayerAt)
            {
                if (DateTime.Today > AppState.Instance.Today.Date)
                {
                    _ = AppState.Instance.LoadAsync();
                    return;
                }

                // بعد أذان العشاء يتغيّر يوم رمضان والدعاء
                BuildDay();
                _ = LoadDuaAsync();
                FindNextPrayer();
                return;
            }

            Countdown = _nextPrayerAt - DateTime.Now;
        }

        private async Task LoadDuaAsync()
        {
            var season = AppState.Instance.Season;
            if (season is null || RamadanDay < 1)
            {
                DuaText = string.Empty;
                return;
            }

            try
            {
                var dua = await _duas.GetAsync(season.SeasonId, RamadanDay);
                DuaText = dua is null ? string.Empty
                    : !LanguageService.Instance.IsArabic && !string.IsNullOrEmpty(dua.TextEn) ? dua.TextEn : dua.TextAr;
            }
            catch (Exception)
            {
                DuaText = string.Empty;
            }
        }
    }
}
