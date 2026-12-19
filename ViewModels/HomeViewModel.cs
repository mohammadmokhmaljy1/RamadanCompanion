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
        }

        // مؤقتاً: رقم اليوم من تاريخ بداية الموسم (المهمة 26 تحسبه بعد أذان العشاء)
        private void BuildDay()
        {
            var season = AppState.Instance.Season;
            if (season is null)
            {
                return;
            }

            SeasonDays = season.DaysCount;
            RamadanDay = Math.Clamp((DateTime.Today - season.StartDate.Date).Days + 1, 0, season.DaysCount);
            DaysLeftText = LanguageService.Format("Home_DaysLeft", season.DaysCount - RamadanDay);
            DayBadge = LanguageService.Format("Home_DayBadge", RamadanDay, season.HijriYear);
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
