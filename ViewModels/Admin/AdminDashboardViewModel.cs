using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;
using SkiaSharp;

namespace RamadanCompanion.ViewModels
{
    // سطر في «أحدث المسجّلين»
    public record RecentUserRow(string Name, string Initials, string City, string When);

    // لوحة تحكم المشرف: أرقام من استعلامات COUNT، ونشاط الأيام، وأحدث المسجّلين
    public partial class AdminDashboardViewModel : PageViewModel
    {
        private static readonly SKColor Primary400 = SKColor.Parse("#3FA580");
        private static readonly SKColor Gold500 = SKColor.Parse("#D2A747");
        private static readonly SKColor TextMuted = SKColor.Parse("#6F8C81");
        private static readonly SKColor BorderSubtle = SKColor.Parse("#21463C");

        private readonly AdminRepository _admin = new();
        private readonly RamadanSeasonRepository _seasons = new();

        public override string Title => LanguageService.Get("Admin_Dashboard");

        public override string Subtitle => LanguageService.Get("Admin_DashboardSubtitle");

        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _duasWarning = string.Empty;

        [ObservableProperty] private string _usersText = "0";
        [ObservableProperty] private string _usersHint = string.Empty;
        [ObservableProperty] private string _activeText = "0";
        [ObservableProperty] private string _activeHint = string.Empty;
        [ObservableProperty] private string _seasonText = "—";
        [ObservableProperty] private string _seasonHint = string.Empty;
        [ObservableProperty] private string _duasText = "0";
        [ObservableProperty] private string _duasHint = string.Empty;
        [ObservableProperty] private string _seasonBadge = string.Empty;
        [ObservableProperty] private bool _hasChart;

        [ObservableProperty] private ISeries[] _activeSeries = Array.Empty<ISeries>();
        [ObservableProperty] private Axis[] _xAxes = Array.Empty<Axis>();
        [ObservableProperty] private Axis[] _yAxes = Array.Empty<Axis>();

        public ObservableCollection<RecentUserRow> RecentUsers { get; } = new();

        public override void OnActivated()
        {
            RefreshTitles();
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                RamadanSeason? season = await _seasons.GetCurrentOrNextAsync(DateTime.Today);
                RamadanDayInfo info = RamadanCalendarService.Calculate(DateTime.Now, null, season);
                int day = info.Phase == RamadanPhase.During ? info.Day : 0;

                DashboardStats stats = await _admin.GetStatsAsync(season?.SeasonId, season?.DaysCount ?? 30, day,
                    DateTime.Today.ToUniversalTime());

                UsersText = stats.UsersCount.ToString("N0");
                UsersHint = LanguageService.Format("Admin_NewThisWeek", stats.NewThisWeek);
                ActiveText = stats.ActiveToday.ToString("N0");
                ActiveHint = stats.UsersCount == 0 ? string.Empty
                    : LanguageService.Format("Admin_ActivePercent", (int)Math.Round(100.0 * stats.ActiveToday / stats.UsersCount));

                FillSeason(season, info);
                FillDuas(season, stats);
                await FillChartAsync(season, day);
                await FillRecentAsync();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void FillSeason(RamadanSeason? season, RamadanDayInfo info)
        {
            if (season is null)
            {
                SeasonText = "—";
                SeasonHint = LanguageService.Get("Admin_NoSeason");
                SeasonBadge = string.Empty;
                return;
            }

            SeasonText = LanguageService.Format("Admin_SeasonName", season.HijriYear);
            SeasonBadge = SeasonText;
            SeasonHint = info.Phase switch
            {
                RamadanPhase.During => LanguageService.Format("Admin_SeasonDay", info.Day, season.DaysCount),
                RamadanPhase.BeforeRamadan => LanguageService.Format("Admin_SeasonStarts", LanguageService.LongDate(season.StartDate)),
                _ => LanguageService.Get("Admin_SeasonEnded")
            };
        }

        private void FillDuas(RamadanSeason? season, DashboardStats stats)
        {
            int days = season?.DaysCount ?? 30;
            DuasText = $"{stats.DuasCount} / {days}";
            int missing = stats.DaysWithoutDua.Count;
            DuasHint = season is null ? string.Empty
                : missing == 0 ? LanguageService.Get("Admin_DuasComplete")
                : LanguageService.Count(missing, "Admin_DaysWithoutDua");

            DuasWarning = season is null || missing == 0 ? string.Empty
                : LanguageService.Format("Admin_DuasWarning", DaysList(stats.DaysWithoutDua));
        }

        // «29 و30» أو «1، 2 و3» أو «من 1 إلى 30» عند كثرتها
        private static string DaysList(IReadOnlyList<byte> days)
        {
            if (days.Count > 5)
            {
                return LanguageService.Format("Admin_DaysRange", days.Count);
            }

            string and = LanguageService.Get("Common_And");
            return days.Count == 1
                ? days[0].ToString()
                : string.Join(LanguageService.Instance.IsArabic ? "، " : ", ", days.Take(days.Count - 1)) + and + days[^1];
        }

        private async Task FillChartAsync(RamadanSeason? season, int today)
        {
            HasChart = season is not null && today > 0;
            if (!HasChart)
            {
                ActiveSeries = Array.Empty<ISeries>();
                return;
            }

            Dictionary<int, int> byDay = await _admin.GetActiveByDayAsync(season!.SeasonId);
            int[] values = Enumerable.Range(1, today).Select(d => byDay.TryGetValue(d, out int v) ? v : 0).ToArray();

            // اليوم الحالي بالذهبي والباقي بالأخضر
            var columns = new ColumnSeries<int>
            {
                Values = values,
                Fill = new SolidColorPaint(Primary400),
                Rx = 6,
                Ry = 6,
                MaxBarWidth = 28
            };
            columns.PointMeasured += point =>
            {
                if (point.Visual is not null && point.Index == values.Length - 1)
                {
                    point.Visual.Fill = new SolidColorPaint(Gold500);
                }
            };
            ActiveSeries = new ISeries[] { columns };

            bool rtl = LanguageService.Instance.IsArabic;
            XAxes = new[]
            {
                new Axis
                {
                    Labels = Enumerable.Range(1, today).Select(d => d.ToString()).ToArray(),
                    LabelsPaint = new SolidColorPaint(TextMuted),
                    TextSize = 11,
                    SeparatorsPaint = null,
                    IsInverted = rtl
                }
            };
            YAxes = new[]
            {
                new Axis
                {
                    MinLimit = 0,
                    LabelsPaint = new SolidColorPaint(TextMuted),
                    TextSize = 11,
                    SeparatorsPaint = new SolidColorPaint(BorderSubtle, 1),
                    Position = rtl ? LiveChartsCore.Measure.AxisPosition.End : LiveChartsCore.Measure.AxisPosition.Start
                }
            };
        }

        private async Task FillRecentAsync()
        {
            var users = await _admin.GetRecentUsersAsync(5);
            RecentUsers.Clear();
            foreach (var user in users)
            {
                string name = user.FullName.Trim();
                RecentUsers.Add(new RecentUserRow(
                    name,
                    name.Length <= 2 ? name : name[..2],
                    CityName(user.City),
                    Ago(user.CreatedAt)));
            }
        }

        public static string CityName(string? city)
        {
            if (string.IsNullOrEmpty(city))
            {
                return LanguageService.Get("Admin_NoCity");
            }

            return Locations.Countries.SelectMany(c => c.Cities).FirstOrDefault(c => c.NameEn == city)?.DisplayName ?? city;
        }

        // «قبل 5 د» / «قبل ساعة» / «أمس» (CreatedAt محفوظ بتوقيت UTC)
        public static string Ago(DateTime createdUtc)
        {
            TimeSpan span = DateTime.UtcNow - createdUtc;
            if (span.TotalMinutes < 1)
            {
                return LanguageService.Get("Ago_Now");
            }

            if (span.TotalHours < 1)
            {
                return LanguageService.Format("Ago_Minutes", (int)span.TotalMinutes);
            }

            if (span.TotalDays < 1)
            {
                int hours = (int)span.TotalHours;
                return hours == 1 ? LanguageService.Get("Ago_Hour") : LanguageService.Format("Ago_Hours", hours);
            }

            int days = (DateTime.Today - createdUtc.ToLocalTime().Date).Days;
            return days <= 1 ? LanguageService.Get("Ago_Yesterday") : LanguageService.Format("Ago_Days", days);
        }
    }
}
