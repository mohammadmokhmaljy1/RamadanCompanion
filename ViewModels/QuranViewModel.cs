using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public enum JuzState
    {
        Pending,
        Current,
        Done
    }

    // خانة جزء في شبكة تقدّم الختمة
    public record JuzCell(int Number, JuzState State);

    // سطر في «سجل القراءة»
    public record ReadingLogRow(int LogId, short FromPage, short ToPage, string WhenText, string RangeText, string PagesText);

    public partial class QuranViewModel : PageViewModel
    {
        private const int MaxKhatmas = 10;
        private const int RecentLogsCount = 5;

        private readonly QuranPlanRepository _plans = new();
        private readonly QuranReadingLogRepository _logs = new();
        private readonly QuranProgressService _progressService = new();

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

        private QuranProgress? _progress;

        private RamadanSeason? Season => AppState.Instance.Season;
        private int CurrentDay => QuranProgressService.CurrentDay(AppState.Instance.DayInfo);
        private int DaysCount => Season?.DaysCount ?? 30;

        // التسجيل بيوم رمضان فقط، فقبل رمضان وبعده يتوقف
        public bool CanLogToday => AppState.Instance.DayInfo.Phase == RamadanPhase.During;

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
                await LoadAsync();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        // ---------- عرض الخطة ----------

        [ObservableProperty] private string _completedText = string.Empty;
        [ObservableProperty] private string _currentKhatmaText = string.Empty;
        [ObservableProperty] private string _pagesReadText = string.Empty;
        [ObservableProperty] private string _khatmaPercentText = string.Empty;
        [ObservableProperty] private string _todayText = string.Empty;
        [ObservableProperty] private string _todayHint = string.Empty;
        [ObservableProperty] private string _remainingDaysText = string.Empty;
        [ObservableProperty] private string _planSummary = string.Empty;

        // تقدّم الختمة الحالية
        [ObservableProperty] private string _khatmaTitle = string.Empty;
        [ObservableProperty] private string _khatmaPagesText = string.Empty;
        [ObservableProperty] private double _khatmaProgress;

        public ObservableCollection<JuzCell> Juz { get; } = new();
        public ObservableCollection<ReadingLogRow> RecentLogs { get; } = new();

        [ObservableProperty] private string _recentLogsBadge = string.Empty;

        public override void OnActivated()
        {
            RefreshTitles();
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            ErrorMessage = string.Empty;
            NoSeason = Season is null || SessionService.CurrentUser is null;
            OnPropertyChanged(nameof(CanLogToday));
            if (NoSeason)
            {
                return;
            }

            IsLoading = Plan is null;
            try
            {
                SetupDays = QuranPlanCalculator.RemainingDays(DaysCount, CurrentDay);
                _progress = await _progressService.LoadAsync();
                Plan = _progress?.Plan;
                await LoadRecentLogsAsync();
                BuildStats();

                if (string.IsNullOrEmpty(FromPage) && _progress is not null && EditingLogId is null)
                {
                    FromPage = _progress.NextPage.ToString();
                }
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
            if (_progress is null)
            {
                return;
            }

            var p = _progress;
            var (khatma, inKhatma) = QuranPlanCalculator.CurrentKhatma(p.PagesRead);
            int percent = (int)Math.Round(inKhatma * 100.0 / QuranPlanCalculator.PagesPerKhatma);

            CompletedText = $"{p.CompletedKhatmas} / {p.Plan.TargetKhatmas}";
            CurrentKhatmaText = LanguageService.Format("Quran_CurrentKhatma", Ordinal(khatma));
            PagesReadText = $"{inKhatma} / {QuranPlanCalculator.PagesPerKhatma}";
            KhatmaPercentText = LanguageService.Format("Quran_PercentOfKhatma", percent);

            TodayText = $"{p.ReadToday} / {p.TodayTarget}";
            TodayHint = p.WirdDone
                ? LanguageService.Get("Quran_WirdDone")
                : LanguageService.Format("Quran_PagesLeftToday", LanguageService.Count(p.LeftToday, "Count_Pages"));
            RemainingDaysText = LanguageService.Count(p.RemainingDays, "Count_Days");
            PlanSummary = LanguageService.Format("Quran_PlanSummary", KhatmasText(p.Plan.TargetKhatmas), p.Plan.StartDay);

            KhatmaTitle = LanguageService.Format("Quran_KhatmaProgress", Ordinal(khatma));
            KhatmaPagesText = LanguageService.Format("Quran_PagesOf", inKhatma, QuranPlanCalculator.PagesPerKhatma);
            KhatmaProgress = percent;

            Juz.Clear();
            int currentJuz = inKhatma >= QuranPlanCalculator.PagesPerKhatma ? 0 : QuranPlanCalculator.JuzOf(inKhatma + 1);
            for (int j = 1; j <= 30; j++)
            {
                var state = inKhatma >= QuranPlanCalculator.JuzEndPage(j) ? JuzState.Done
                    : j == currentJuz ? JuzState.Current
                    : JuzState.Pending;
                Juz.Add(new JuzCell(j, state));
            }

            UpdatePreview();
        }

        private async Task LoadRecentLogsAsync()
        {
            RecentLogs.Clear();
            if (Plan is null)
            {
                return;
            }

            var logs = await _logs.GetRecentAsync(Plan.PlanId, RecentLogsCount);
            foreach (var log in logs)
            {
                RecentLogs.Add(new ReadingLogRow(
                    log.ReadingLogId,
                    log.FromPage,
                    log.ToPage,
                    WhenText(log),
                    LanguageService.Format("Quran_LogRange", log.FromPage, log.ToPage),
                    LanguageService.Count(log.PagesCount, "Count_Pages")));
            }

            RecentLogsBadge = LanguageService.Format("Quran_LastLogs", RecentLogs.Count);
        }

        // اليوم 6:10 ص / أمس 9:40 م / 10 رمضان
        private static string WhenText(QuranReadingLog log)
        {
            string time = Helpers.TimeFormat.WithPeriod(log.CreatedAt.TimeOfDay);
            if (log.CreatedAt.Date == DateTime.Today)
            {
                return LanguageService.Format("Quran_TodayAt", time);
            }

            if (log.CreatedAt.Date == DateTime.Today.AddDays(-1))
            {
                return LanguageService.Format("Quran_YesterdayAt", time);
            }

            return LanguageService.Format("Quran_RamadanDay", log.RamadanDay);
        }

        // ---------- تسجيل قراءة ----------

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(SaveLogText))]
        private int? _editingLogId;

        public string SaveLogText => EditingLogId is null
            ? LanguageService.Get("Quran_SaveReading")
            : LanguageService.Get("Quran_SaveEdit");

        [ObservableProperty] private string _fromPage = string.Empty;
        [ObservableProperty] private string _toPage = string.Empty;
        [ObservableProperty] private string _fromError = string.Empty;
        [ObservableProperty] private string _toError = string.Empty;
        [ObservableProperty] private string _formError = string.Empty;
        [ObservableProperty] private string _previewText = string.Empty;
        [ObservableProperty] private string _savedMessage = string.Empty;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveLogCommand))]
        private bool _isRangeValid;

        partial void OnFromPageChanged(string value) => Validate(showErrors: false);
        partial void OnToPageChanged(string value) => Validate(showErrors: false);

        // الأرقام بين 1 و 604، و«إلى» أكبر من «من» أو يساويها
        private bool Validate(bool showErrors)
        {
            FromError = ToError = FormError = string.Empty;
            bool fromOk = int.TryParse(FromPage, NumberStyles.Integer, CultureInfo.InvariantCulture, out int from)
                          && from is >= 1 and <= QuranPlanCalculator.PagesPerKhatma;
            bool toOk = int.TryParse(ToPage, NumberStyles.Integer, CultureInfo.InvariantCulture, out int to)
                        && to is >= 1 and <= QuranPlanCalculator.PagesPerKhatma;

            bool bothTyped = !string.IsNullOrWhiteSpace(FromPage) && !string.IsNullOrWhiteSpace(ToPage);
            bool orderOk = fromOk && toOk && to >= from;

            if (bothTyped && !orderOk)
            {
                if (!fromOk)
                {
                    FromError = LanguageService.Get("Quran_PageRange");
                }
                else if (!toOk)
                {
                    ToError = LanguageService.Get("Quran_PageRange");
                }
                else
                {
                    ToError = LanguageService.Get("Quran_ToAfterFrom");
                }

                FormError = LanguageService.Get("Quran_PagesInvalid");
            }
            else if (showErrors && !bothTyped)
            {
                FormError = LanguageService.Get("Quran_PagesInvalid");
            }

            IsRangeValid = orderOk;
            UpdatePreview();
            return orderOk;
        }

        // «ستُسجَّل 8 صفحات، ويكتمل بها ورد اليوم»
        private void UpdatePreview()
        {
            if (!IsRangeValid || _progress is null
                || !int.TryParse(FromPage, out int from) || !int.TryParse(ToPage, out int to))
            {
                PreviewText = string.Empty;
                return;
            }

            int pages = to - from + 1;
            int oldPages = 0;
            if (EditingLogId is int id && RecentLogs.FirstOrDefault(l => l.LogId == id) is ReadingLogRow row)
            {
                oldPages = row.ToPage - row.FromPage + 1;
            }

            int left = _progress.TodayTarget - (_progress.ReadToday - oldPages + pages);
            string count = LanguageService.Count(pages, "Count_Pages");
            PreviewText = left <= 0
                ? LanguageService.Format("Quran_PreviewComplete", count)
                : LanguageService.Format("Quran_PreviewLeft", count, LanguageService.Count(left, "Count_Pages"));
        }

        private bool CanSaveLog() => IsRangeValid && CanLogToday;

        [RelayCommand(CanExecute = nameof(CanSaveLog))]
        private async Task SaveLogAsync()
        {
            SavedMessage = string.Empty;
            if (Plan is null || !Validate(showErrors: true))
            {
                return;
            }

            short from = short.Parse(FromPage, CultureInfo.InvariantCulture);
            short to = short.Parse(ToPage, CultureInfo.InvariantCulture);
            int pages = to - from + 1;

            try
            {
                if (EditingLogId is int id)
                {
                    await _logs.UpdateAsync(id, from, to);
                }
                else
                {
                    await _logs.AddAsync(new QuranReadingLog
                    {
                        PlanId = Plan.PlanId,
                        RamadanDay = (byte)AppState.Instance.DayInfo.Day,
                        FromPage = from,
                        ToPage = to
                    });
                    await _plans.UpdateLastPageAsync(Plan.PlanId, to);
                }

                EditingLogId = null;
                ToPage = string.Empty;
                FromPage = string.Empty;
                await LoadAsync();
                await CheckKhatmaCompletedAsync(to);

                SavedMessage = _progress is { WirdDone: true }
                    ? LanguageService.Get("Quran_SavedComplete")
                    : LanguageService.Format("Quran_Saved", LanguageService.Count(pages, "Count_Pages"),
                        LanguageService.Count(_progress?.TodayTarget ?? 0, "Count_Pages"));
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        [RelayCommand]
        private void EditLog(ReadingLogRow? row)
        {
            if (row is null)
            {
                return;
            }

            SavedMessage = string.Empty;
            EditingLogId = row.LogId;
            FromPage = row.FromPage.ToString();
            ToPage = row.ToPage.ToString();
        }

        [RelayCommand]
        private void CancelEdit()
        {
            EditingLogId = null;
            ToPage = string.Empty;
            FromPage = _progress?.NextPage.ToString() ?? string.Empty;
        }

        [RelayCommand]
        private async Task DeleteLogAsync(ReadingLogRow? row)
        {
            if (row is null)
            {
                return;
            }

            var answer = MessageBox.Show(
                LanguageService.Format("Quran_DeleteConfirm", row.RangeText),
                LanguageService.Get("Quran_DeleteTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                await _logs.DeleteAsync(row.LogId);
                if (EditingLogId == row.LogId)
                {
                    CancelEdit();
                }

                SavedMessage = string.Empty;
                await LoadAsync();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        // ---------- تعديل الخطة ----------

        [ObservableProperty] private bool _isEditingPlan;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(EditNewWirdText))]
        [NotifyCanExecuteChangedFor(nameof(DecreaseEditKhatmasCommand), nameof(IncreaseEditKhatmasCommand), nameof(SavePlanEditCommand))]
        private int _editKhatmas = 1;

        public string EditCurrentWirdText => _progress is null ? string.Empty : LanguageService.Count(_progress.TodayTarget, "Count_Pages");

        // (الصفحات المطلوبة كلها - المقروءة قبل اليوم) ÷ الأيام المتبقية
        public string EditNewWirdText => _progress is null ? string.Empty
            : LanguageService.Count(QuranPlanCalculator.TodayTarget(EditKhatmas, _progress.PagesRead - _progress.ReadToday, _progress.RemainingDays), "Count_Pages");

        public string EditRemainingDaysText => _progress is null ? string.Empty : LanguageService.Count(_progress.RemainingDays, "Count_Days");

        public string EditNoteText => LanguageService.Format("Quran_EditNote", _progress?.PagesRead ?? 0);

        // لا يقل العدد عن الختمات المكتملة
        private int MinEditKhatmas => Math.Max(1, _progress?.CompletedKhatmas ?? 1);

        [RelayCommand]
        private void OpenEditPlan()
        {
            if (Plan is null)
            {
                return;
            }

            EditKhatmas = Plan.TargetKhatmas;
            OnPropertyChanged(nameof(EditCurrentWirdText));
            OnPropertyChanged(nameof(EditNewWirdText));
            OnPropertyChanged(nameof(EditRemainingDaysText));
            OnPropertyChanged(nameof(EditNoteText));
            IsEditingPlan = true;
        }

        [RelayCommand]
        private void CloseEditPlan() => IsEditingPlan = false;

        [RelayCommand(CanExecute = nameof(CanDecreaseEdit))]
        private void DecreaseEditKhatmas() => EditKhatmas--;

        private bool CanDecreaseEdit() => EditKhatmas > MinEditKhatmas;

        [RelayCommand(CanExecute = nameof(CanIncreaseEdit))]
        private void IncreaseEditKhatmas() => EditKhatmas++;

        private bool CanIncreaseEdit() => EditKhatmas < MaxKhatmas;

        private bool CanSavePlanEdit() => Plan is not null && EditKhatmas != Plan.TargetKhatmas;

        [RelayCommand(CanExecute = nameof(CanSavePlanEdit))]
        private async Task SavePlanEditAsync()
        {
            await ChangeTargetAsync(EditKhatmas);
            IsEditingPlan = false;
        }

        private async Task ChangeTargetAsync(int khatmas)
        {
            if (Plan is null)
            {
                return;
            }

            try
            {
                if (await _plans.UpdateTargetAsync(Plan.PlanId, (byte)khatmas))
                {
                    await LoadAsync();
                    SavedMessage = LanguageService.Format("Quran_PlanUpdated", KhatmasText(khatmas))
                                   + " " + LanguageService.Format("Quran_NewWird", LanguageService.Count(_progress?.TodayTarget ?? 0, "Count_Pages"));
                }
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        // ---------- إتمام الختمة ----------

        [ObservableProperty] private bool _showKhatmaDone;
        [ObservableProperty] private string _khatmaDoneTitle = string.Empty;
        [ObservableProperty] private string _khatmaDoneText = string.Empty;
        [ObservableProperty] private bool _allKhatmasDone;

        // تظهر مرة واحدة لكل ختمة: نقارن بما حفظناه في CompletedKhatmas
        private async Task CheckKhatmaCompletedAsync(int lastPage)
        {
            if (_progress is null || Plan is null)
            {
                return;
            }

            int completed = _progress.CompletedKhatmas;
            if (completed <= Plan.CompletedKhatmas)
            {
                return;
            }

            await _plans.UpdateCompletedAsync(Plan.PlanId, (byte)Math.Min(completed, byte.MaxValue));
            Plan.CompletedKhatmas = (byte)completed;

            AllKhatmasDone = completed >= Plan.TargetKhatmas;
            KhatmaDoneTitle = LanguageService.Get(completed == 1 ? "Quran_DoneTitle" : "Quran_DoneTitleMore");
            string reached = LanguageService.Format("Quran_DoneReached", lastPage, _progress.CurrentDay);
            KhatmaDoneText = AllKhatmasDone
                ? reached + " " + LanguageService.Get("Quran_DoneAll")
                : reached + " " + LanguageService.Format("Quran_DoneLeft", KhatmasText(Plan.TargetKhatmas - completed));
            ShowKhatmaDone = true;
        }

        [RelayCommand]
        private void CloseKhatmaDone() => ShowKhatmaDone = false;

        // «إضافة ختمة جديدة»: نزيد الهدف ختمة ويُعاد حساب الورد
        [RelayCommand]
        private async Task AddKhatmaAsync()
        {
            ShowKhatmaDone = false;
            if (Plan is not null && Plan.TargetKhatmas < MaxKhatmas)
            {
                await ChangeTargetAsync(Plan.TargetKhatmas + 1);
            }
        }

        // ---------- نصوص ----------

        public static string KhatmasText(int n) => LanguageService.Count(n, "Count_Khatmas");

        // الأولى، الثانية... وبعد الخامسة نكتب الرقم
        public static string Ordinal(int n) =>
            n is >= 1 and <= 5 ? LanguageService.Get("Ordinal_" + n) : n.ToString();
    }
}
