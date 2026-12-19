using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;
using SkiaSharp;

namespace RamadanCompanion.ViewModels
{
    public enum ReportPeriod
    {
        Daily,
        Weekly,
        Monthly
    }

    public enum CellState
    {
        None,
        Partial,
        Complete
    }

    // صف في «خريطة الالتزام»: اسم العبادة وخانة لكل يوم
    public record HeatRow(string Name, IReadOnlyList<CellState> Cells);

    public record ReportNote(string Text, string Kind);

    public record GoalBar(string Title, string ValueText, double Percent);

    public partial class ReportsViewModel : PageViewModel
    {
        // ألوان الـ Design System (Colors.xaml)
        private static readonly SKColor Primary400 = SKColor.Parse("#3FA580");
        private static readonly SKColor Primary700 = SKColor.Parse("#16523F");
        private static readonly SKColor Gold500 = SKColor.Parse("#D2A747");
        private static readonly SKColor TextMuted = SKColor.Parse("#6F8C81");
        private static readonly SKColor TextPrimary = SKColor.Parse("#F4EFE1");
        private static readonly SKColor BorderSubtle = SKColor.Parse("#21463C");

        private readonly ReportRepository _reports = new();
        private readonly DailyWorshipLogRepository _worship = new();
        private readonly GoalRepository _goals = new();
        private readonly QuranPlanRepository _plans = new();

        private List<DailyWorshipLog> _logs = new();
        private Dictionary<int, int> _pages = new();
        private (List<Goal> Goals, List<GoalProgress> Progress) _goalData = (new(), new());
        private QuranPlan? _plan;
        private int _currentDay;
        private int _daysCount = 30;

        public override string Title => LanguageService.Get("Menu_Reports");
        public override string Subtitle => LanguageService.Get("Reports_Subtitle");

        [ObservableProperty] private ReportPeriod _period = ReportPeriod.Weekly;

        // آخر يوم في الفترة المعروضة (التنقّل بالأسهم يغيّره)
        [ObservableProperty] private int _endDay;

        [ObservableProperty] private string _rangeText = string.Empty;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _infoMessage = string.Empty;
        [ObservableProperty] private bool _hasData;
        [ObservableProperty] private bool _isEmpty;

        // بطاقات الأرقام
        [ObservableProperty] private string _fastingValue = string.Empty;
        [ObservableProperty] private string _fastingHint = string.Empty;
        [ObservableProperty] private string _pagesValue = string.Empty;
        [ObservableProperty] private string _pagesHint = string.Empty;
        [ObservableProperty] private string _congregationValue = string.Empty;
        [ObservableProperty] private string _congregationHint = string.Empty;
        [ObservableProperty] private string _tarawihValue = string.Empty;
        [ObservableProperty] private string _tarawihHint = string.Empty;

        [ObservableProperty] private string _notesTitle = string.Empty;
        [ObservableProperty] private string _goalsTitle = string.Empty;

        public ObservableCollection<HeatRow> HeatMap { get; } = new();
        public ObservableCollection<ReportNote> Notes { get; } = new();
        public ObservableCollection<GoalBar> GoalBars { get; } = new();

        [ObservableProperty] private ISeries[] _pagesSeries = Array.Empty<ISeries>();
        [ObservableProperty] private Axis[] _xAxes = Array.Empty<Axis>();
        [ObservableProperty] private Axis[] _yAxes = Array.Empty<Axis>();

        public string ChartTitle => LanguageService.Get("Reports_PagesChart");

        partial void OnPeriodChanged(ReportPeriod value)
        {
            EndDay = _currentDay;
            Build();
        }

        public override void OnActivated()
        {
            RefreshTitles();
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            ErrorMessage = string.Empty;
            var state = AppState.Instance;
            var info = state.DayInfo;
            if (SessionService.CurrentUser is null || state.Season is null
                || info.Phase is RamadanPhase.NoSeason or RamadanPhase.BeforeRamadan)
            {
                HasData = false;
                IsEmpty = false;
                InfoMessage = LanguageService.Get(state.Season is null ? "Quran_NoSeason" : "Reports_BeforeRamadan");
                return;
            }

            InfoMessage = string.Empty;
            _currentDay = QuranProgressService.CurrentDay(info);
            _daysCount = state.Season.DaysCount;
            int userId = SessionService.CurrentUser.UserId;
            int seasonId = state.Season.SeasonId;

            try
            {
                _logs = await _worship.GetSeasonAsync(userId, seasonId);
                _pages = await _reports.GetPagesByDayAsync(userId, seasonId);
                _goalData = await _goals.GetSeasonAsync(userId, seasonId);
                _plan = await _plans.GetAsync(userId, seasonId);

                EndDay = _currentDay;
                await BuildAsync();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        private void Build() => _ = BuildAsync();

        // الفترة: يوم واحد، أو 7 أيام تنتهي بـ EndDay، أو الشهر كله حتى اليوم
        private (int From, int To) Range() => Period switch
        {
            ReportPeriod.Daily => (EndDay, EndDay),
            ReportPeriod.Weekly => (Math.Max(1, EndDay - 6), EndDay),
            _ => (1, _currentDay)
        };

        [RelayCommand(CanExecute = nameof(CanGoPrevious))]
        private Task PreviousAsync()
        {
            EndDay = Math.Max(1, EndDay - (Period == ReportPeriod.Weekly ? 7 : 1));
            return BuildAsync();
        }

        private bool CanGoPrevious() => Period != ReportPeriod.Monthly && Range().From > 1;

        [RelayCommand(CanExecute = nameof(CanGoNext))]
        private Task NextAsync()
        {
            EndDay = Math.Min(_currentDay, EndDay + (Period == ReportPeriod.Weekly ? 7 : 1));
            return BuildAsync();
        }

        private bool CanGoNext() => Period != ReportPeriod.Monthly && EndDay < _currentDay;

        [RelayCommand]
        private void SetPeriod(string? period) =>
            Period = Enum.TryParse(period, out ReportPeriod p) ? p : ReportPeriod.Weekly;

        private async Task BuildAsync()
        {
            if (AppState.Instance.Season is null || SessionService.CurrentUser is null || _currentDay < 1)
            {
                return;
            }

            var (from, to) = Range();
            int days = to - from + 1;
            int hijriYear = AppState.Instance.Season.HijriYear;
            RangeText = Period switch
            {
                ReportPeriod.Daily => LanguageService.Format("Quran_RamadanDay", from),
                ReportPeriod.Weekly => LanguageService.Format("Reports_WeekRange", from, to),
                _ => LanguageService.Format(_currentDay >= _daysCount ? "Reports_MonthFull" : "Reports_MonthSoFar", hijriYear)
            };
            PreviousCommand.NotifyCanExecuteChanged();
            NextCommand.NotifyCanExecuteChanged();

            var logs = _logs.Where(l => l.RamadanDay >= from && l.RamadanDay <= to).ToList();
            var pages = Enumerable.Range(from, days).ToDictionary(d => d, d => _pages.GetValueOrDefault(d));

            bool any = logs.Count > 0 || pages.Values.Any(v => v > 0)
                       || _goalData.Progress.Any(p => p.RamadanDay >= from && p.RamadanDay <= to);
            HasData = any;
            IsEmpty = !any;
            if (!any)
            {
                return;
            }

            WorshipTotals totals = await _reports.GetWorshipTotalsAsync(SessionService.CurrentUser.UserId,
                AppState.Instance.Season.SeasonId, from, to);
            BuildCards(totals, pages, days, from, to);
            BuildHeatMap(from, to);
            BuildChart(pages);
            BuildNotes(from, to, pages, totals);
            BuildGoals(from, to);
        }

        private void BuildCards(WorshipTotals t, Dictionary<int, int> pages, int days, int from, int to)
        {
            FastingValue = $"{t.FastedDays} / {days}";
            FastingHint = t.MissedFastDays > 0
                ? LanguageService.Format("Reports_QadaDays", LanguageService.Count(t.MissedFastDays, "Count_Days"))
                : t.FastedDays == days ? LanguageService.Get("Reports_FullCommitment") : LanguageService.Get("Reports_SomeNotLogged");

            int totalPages = pages.Values.Sum();
            PagesValue = LanguageService.Count(totalPages, "Count_Pages");
            int khatmas = QuranPlanCalculator.CompletedKhatmas(totalPages);
            PagesHint = Period == ReportPeriod.Monthly && khatmas > 0
                ? LanguageService.Format("Reports_Khatmas", LanguageService.Count(khatmas, "Count_Khatmas"))
                : LanguageService.Format("Reports_AvgPages", (int)Math.Round(totalPages / (double)days));

            int possible = days * 5;
            CongregationValue = $"{t.CongregationPrayers} / {possible}";
            CongregationHint = LanguageService.Format("Reports_PercentPrayers", (int)Math.Round(t.CongregationPrayers * 100.0 / possible));

            TarawihValue = Period == ReportPeriod.Monthly
                ? LanguageService.Count(t.TarawihNights, "Count_Nights")
                : LanguageService.Format("Reports_NightsOf", t.TarawihNights, days);
            var missed = Enumerable.Range(from, days)
                .Where(d => (_logs.FirstOrDefault(l => l.RamadanDay == d)?.TarawihRakats ?? 0) == 0)
                .ToList();
            TarawihHint = Period == ReportPeriod.Monthly && t.TarawihNights > 0
                ? LanguageService.Format("Reports_UsualRakats", MostCommonRakats(from, to))
                : missed.Count == 0 ? LanguageService.Get("Reports_FullCommitment")
                : LanguageService.Format("Reports_MissedNights", string.Join("، ", missed.Take(4)));
        }

        private int MostCommonRakats(int from, int to) =>
            _logs.Where(l => l.RamadanDay >= from && l.RamadanDay <= to && l.TarawihRakats > 0)
                 .GroupBy(l => l.TarawihRakats)
                 .OrderByDescending(g => g.Count())
                 .Select(g => (int)g.Key)
                 .FirstOrDefault();

        // سبع عبادات × أيام الفترة
        private void BuildHeatMap(int from, int to)
        {
            HeatMap.Clear();
            var days = Enumerable.Range(from, to - from + 1).ToList();
            DailyWorshipLog? Log(int d) => _logs.FirstOrDefault(l => l.RamadanDay == d);
            static CellState Bool(bool v) => v ? CellState.Complete : CellState.None;

            HeatRow Row(string key, Func<DailyWorshipLog, CellState> state) =>
                new(LanguageService.Get(key), days.Select(d => Log(d) is DailyWorshipLog l ? state(l) : CellState.None).ToList());

            HeatMap.Add(Row("Worship_Fasting", l => Bool(l.Fasted)));
            HeatMap.Add(Row("Worship_Congregation", l => WorshipSummary.CongregationCount(l) switch
            {
                5 => CellState.Complete,
                0 => CellState.None,
                _ => CellState.Partial
            }));
            HeatMap.Add(Row("Worship_Tarawih", l => Bool(l.TarawihRakats > 0)));
            HeatMap.Add(Row("Worship_Qiyam", l => Bool(l.QiyamRakats > 0)));
            HeatMap.Add(Row("Worship_Morning", l => Bool(l.MorningAdhkar)));
            HeatMap.Add(Row("Worship_Evening", l => Bool(l.EveningAdhkar)));
            HeatMap.Add(Row("Worship_Sadaqah", l => Bool(l.Sadaqah)));
        }

        // أعمدة الصفحات اليومية + خط الورد المستهدف
        private void BuildChart(Dictionary<int, int> pages)
        {
            int target = _plan is null ? 0 : QuranPlanCalculator.DailyPages(_plan.TargetKhatmas, _daysCount);
            var values = pages.Values.ToArray();

            var series = new List<ISeries>
            {
                new ColumnSeries<int>
                {
                    Name = LanguageService.Get("Reports_Read"),
                    Values = values,
                    Fill = new SolidColorPaint(Primary400),
                    Rx = 6,
                    Ry = 6,
                    MaxBarWidth = 36,
                    DataLabelsPaint = Period == ReportPeriod.Monthly ? null : new SolidColorPaint(TextPrimary),
                    DataLabelsSize = 11,
                    DataLabelsPosition = DataLabelsPosition.Top
                }
            };

            if (target > 0)
            {
                series.Add(new LineSeries<int>
                {
                    Name = LanguageService.Get("Reports_Target"),
                    Values = values.Select(_ => target).ToArray(),
                    Stroke = new SolidColorPaint(Gold500, 2),
                    Fill = null,
                    GeometrySize = 0,
                    LineSmoothness = 0
                });
            }

            PagesSeries = series.ToArray();

            // في العربية يبدأ المحور من اليمين
            XAxes = new[]
            {
                new Axis
                {
                    Labels = pages.Keys.Select(d => d.ToString()).ToArray(),
                    LabelsPaint = new SolidColorPaint(TextMuted),
                    TextSize = 11,
                    IsInverted = LanguageService.Instance.IsArabic,
                    SeparatorsPaint = null,
                    MinStep = 1
                }
            };
            YAxes = new[]
            {
                new Axis
                {
                    MinLimit = 0,
                    LabelsPaint = new SolidColorPaint(TextMuted),
                    TextSize = 11,
                    SeparatorsPaint = new SolidColorPaint(BorderSubtle, 1)
                }
            };
        }

        // ملاحظات تلقائية: أفضل يوم، أيام التأخر في الورد، القضاء، أقل العبادات التزاماً
        private void BuildNotes(int from, int to, Dictionary<int, int> pages, WorshipTotals totals)
        {
            Notes.Clear();
            NotesTitle = LanguageService.Get(Period switch
            {
                ReportPeriod.Daily => "Reports_NotesDay",
                ReportPeriod.Weekly => "Reports_NotesWeek",
                _ => "Reports_NotesMonth"
            });

            var periodLogs = _logs.Where(l => l.RamadanDay >= from && l.RamadanDay <= to).ToList();
            var best = periodLogs.OrderByDescending(WorshipSummary.DoneCount).ThenByDescending(l => l.RamadanDay).FirstOrDefault();
            if (best is not null && Period != ReportPeriod.Daily)
            {
                int done = WorshipSummary.DoneCount(best);
                Notes.Add(new ReportNote(done == WorshipSummary.ItemsCount
                    ? LanguageService.Format("Reports_BestDayAll", best.RamadanDay)
                    : LanguageService.Format("Reports_BestDay", best.RamadanDay, done, WorshipSummary.ItemsCount), "Star"));
            }

            if (Period == ReportPeriod.Monthly && _plan is not null && pages.Values.Sum() >= QuranPlanCalculator.PagesPerKhatma)
            {
                // اليوم الذي اكتملت فيه الختمة الأولى
                int sum = 0;
                foreach (var (day, count) in pages)
                {
                    sum += count;
                    if (sum >= QuranPlanCalculator.PagesPerKhatma)
                    {
                        Notes.Add(new ReportNote(LanguageService.Format("Reports_FirstKhatma", day), "Star"));
                        break;
                    }
                }
            }

            int target = _plan is null ? 0 : QuranPlanCalculator.DailyPages(_plan.TargetKhatmas, _daysCount);
            var behind = pages.Where(p => target > 0 && p.Key < _currentDay && p.Value < target)
                              .OrderBy(p => p.Value).FirstOrDefault();
            if (behind.Key > 0)
            {
                Notes.Add(new ReportNote(LanguageService.Format("Reports_BehindWird", behind.Key,
                    LanguageService.Count(target - behind.Value, "Count_Pages")), "Warning"));
            }

            if (totals.MissedFastDays > 0)
            {
                Notes.Add(new ReportNote(LanguageService.Format("Reports_FastNote", totals.FastedDays,
                    LanguageService.Count(totals.MissedFastDays, "Count_Days")), "Check"));
            }

            if (HeatMap.Count > 0 && to > from)
            {
                var weakest = HeatMap.OrderBy(r => r.Cells.Count(c => c == CellState.Complete)).First();
                int count = weakest.Cells.Count(c => c == CellState.Complete);
                if (count < weakest.Cells.Count)
                {
                    Notes.Add(new ReportNote(LanguageService.Format("Reports_Weakest", weakest.Name, count, weakest.Cells.Count), "Warning"));
                }
            }

            if (Notes.Count == 0)
            {
                Notes.Add(new ReportNote(LanguageService.Get("Reports_KeepGoing"), "Check"));
            }
        }

        private void BuildGoals(int from, int to)
        {
            GoalBars.Clear();
            GoalsTitle = LanguageService.Get(Period == ReportPeriod.Monthly ? "Reports_GoalsMonth" : "Reports_Goals");
            foreach (var goal in _goalData.Goals.Where(g => !g.IsArchived).Take(5))
            {
                var progress = _goalData.Progress.Where(p => p.GoalId == goal.GoalId).ToList();
                if (goal.GoalType == GoalRepository.DailyType)
                {
                    // اليومي: كم يوماً وصل فيه للهدف من أيام الفترة
                    int days = to - from + 1;
                    int achieved = progress.Count(p => p.RamadanDay >= from && p.RamadanDay <= to && p.Value >= goal.TargetValue);
                    GoalBars.Add(new GoalBar(goal.Title, LanguageService.Format("Reports_DaysOf", achieved, days), achieved * 100.0 / days));
                }
                else
                {
                    decimal total = progress.Where(p => p.RamadanDay <= to).Sum(p => p.Value);
                    GoalBars.Add(new GoalBar(goal.Title,
                        $"{GoalItemViewModel.Num(total)} / {GoalItemViewModel.Num(goal.TargetValue)} {goal.Unit}",
                        Math.Min(100, (double)(total / goal.TargetValue) * 100)));
                }
            }
        }
    }
}
