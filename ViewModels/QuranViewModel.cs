using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class QuranViewModel : PageViewModel
    {
        private const int MaxKhatmas = 10;

        private readonly QuranPlanRepository _plans = new();

        public override string Title => LanguageService.Get("Menu_Quran");

        public override string Subtitle => Plan is null
            ? LanguageService.Get("Quran_SetupSubtitle")
            : LanguageService.Format("Quran_PlanSubtitle", KhatmasText(Plan.TargetKhatmas));

        // ---------- الحالة ----------

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPlan), nameof(ShowSetup))]
        private QuranPlan? _plan;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowSetup), nameof(HasPlan))]
        private bool _isLoading;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowSetup), nameof(HasPlan))]
        private bool _noSeason;

        [ObservableProperty] private string _errorMessage = string.Empty;

        public bool HasPlan => !IsLoading && Plan is not null;
        public bool ShowSetup => !IsLoading && !NoSeason && Plan is null;

        private RamadanSeason? Season => AppState.Instance.Season;

        // اليوم الذي نحسب منه: يوم رمضان الحالي، أو اليوم الأول إن لم يبدأ بعد
        private int CurrentDay
        {
            get
            {
                var info = AppState.Instance.DayInfo;
                return info.Phase switch
                {
                    RamadanPhase.During => info.Day,
                    RamadanPhase.After => info.DaysCount,
                    _ => 1
                };
            }
        }

        private int DaysCount => Season?.DaysCount ?? 30;

        // ---------- إنشاء الخطة ----------

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SetupPagesText), nameof(SetupDailyText))]
        [NotifyCanExecuteChangedFor(nameof(DecreaseKhatmasCommand), nameof(IncreaseKhatmasCommand))]
        private int _newKhatmas = 1;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SetupDaysText), nameof(SetupDailyText))]
        private int _setupDays = 30;

        public string SetupPagesText => LanguageService.Count(QuranPlanCalculator.TotalPages(NewKhatmas), "Count_Pages");
        public string SetupDaysText => LanguageService.Count(SetupDays, "Count_Days");
        public string SetupDailyText => LanguageService.Count(QuranPlanCalculator.DailyPages(NewKhatmas, SetupDays), "Count_Pages");

        [RelayCommand(CanExecute = nameof(CanDecrease))]
        private void DecreaseKhatmas() => NewKhatmas--;

        private bool CanDecrease() => NewKhatmas > 1;

        [RelayCommand(CanExecute = nameof(CanIncrease))]
        private void IncreaseKhatmas() => NewKhatmas++;

        private bool CanIncrease() => NewKhatmas < MaxKhatmas;

        [RelayCommand]
        private async Task CreatePlanAsync()
        {
            if (Season is null || SessionService.CurrentUser is null)
            {
                return;
            }

            ErrorMessage = string.Empty;
            var plan = new QuranPlan
            {
                UserId = SessionService.CurrentUser.UserId,
                SeasonId = Season.SeasonId,
                TargetKhatmas = (byte)NewKhatmas,
                StartDay = (byte)CurrentDay
            };

            try
            {
                await _plans.AddAsync(plan);
                Plan = plan;
                RefreshTitles();
                BuildStats();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        // ---------- عرض الخطة ----------

        private int PagesRead { get; set; }
        private int ReadToday { get; set; }

        [ObservableProperty] private string _completedText = string.Empty;
        [ObservableProperty] private string _currentKhatmaText = string.Empty;
        [ObservableProperty] private string _pagesReadText = string.Empty;
        [ObservableProperty] private string _khatmaPercentText = string.Empty;
        [ObservableProperty] private string _todayText = string.Empty;
        [ObservableProperty] private string _todayHint = string.Empty;
        [ObservableProperty] private string _remainingDaysText = string.Empty;
        [ObservableProperty] private string _planSummary = string.Empty;
        [ObservableProperty] private int _todayTarget;

        public override void OnActivated()
        {
            RefreshTitles();
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            ErrorMessage = string.Empty;
            NoSeason = Season is null || SessionService.CurrentUser is null;
            if (NoSeason)
            {
                return;
            }

            IsLoading = true;
            try
            {
                Plan = await _plans.GetAsync(SessionService.CurrentUser!.UserId, Season!.SeasonId);
                SetupDays = QuranPlanCalculator.RemainingDays(DaysCount, CurrentDay);
                PagesRead = 0;
                ReadToday = 0;
                BuildStats();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
            finally
            {
                IsLoading = false;
                RefreshTitles();
            }
        }

        private void BuildStats()
        {
            if (Plan is null)
            {
                return;
            }

            int target = Plan.TargetKhatmas;
            int completed = QuranPlanCalculator.CompletedKhatmas(PagesRead);
            var (khatma, inKhatma) = QuranPlanCalculator.CurrentKhatma(PagesRead);
            int remaining = QuranPlanCalculator.RemainingDays(DaysCount, CurrentDay);

            CompletedText = $"{Math.Min(completed, 99)} / {target}";
            CurrentKhatmaText = LanguageService.Format("Quran_CurrentKhatma", Ordinal(khatma));
            PagesReadText = $"{inKhatma} / {QuranPlanCalculator.PagesPerKhatma}";
            KhatmaPercentText = LanguageService.Format("Quran_PercentOfKhatma",
                (int)Math.Round(inKhatma * 100.0 / QuranPlanCalculator.PagesPerKhatma));

            TodayTarget = QuranPlanCalculator.TodayTarget(target, PagesRead - ReadToday, remaining);
            TodayText = $"{ReadToday} / {TodayTarget}";
            int left = Math.Max(0, TodayTarget - ReadToday);
            TodayHint = left == 0
                ? LanguageService.Get("Quran_WirdDone")
                : LanguageService.Format("Quran_PagesLeftToday", LanguageService.Count(left, "Count_Pages"));
            RemainingDaysText = LanguageService.Count(remaining, "Count_Days");

            PlanSummary = LanguageService.Format("Quran_PlanSummary", KhatmasText(target), Plan.StartDay);
        }

        // ---------- نصوص ----------

        public static string KhatmasText(int n) => LanguageService.Count(n, "Count_Khatmas");

        // الأولى، الثانية... وبعد الخامسة نكتب الرقم
        public static string Ordinal(int n) =>
            n is >= 1 and <= 5 ? LanguageService.Get("Ordinal_" + n) : n.ToString();
    }
}
