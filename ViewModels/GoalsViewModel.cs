using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class GoalsViewModel : PageViewModel
    {
        private readonly GoalRepository _goals = new();
        private List<GoalItemViewModel> _all = new();

        public override string Title => LanguageService.Get("Menu_Goals");
        public override string Subtitle => LanguageService.Get("Goals_Subtitle");

        public ObservableCollection<GoalItemViewModel> Items { get; } = new();

        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _infoMessage = string.Empty;
        [ObservableProperty] private string _successMessage = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        private bool _isLoading;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsEmpty))]
        private bool _canUse;

        // التبويب: النشطة أو المؤرشفة
        [ObservableProperty] private bool _showArchived;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private string _activeTabText = string.Empty;
        [ObservableProperty] private string _archivedTabText = string.Empty;

        public bool IsEmpty => CanUse && !IsLoading && Items.Count == 0;
        public bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

        partial void OnShowArchivedChanged(bool value) => ApplyFilter();

        partial void OnSearchTextChanged(string value)
        {
            OnPropertyChanged(nameof(IsSearching));
            ApplyFilter();
        }

        protected int CurrentDay => QuranProgressService.CurrentDay(AppState.Instance.DayInfo);
        protected int DaysCount => AppState.Instance.Season?.DaysCount ?? 30;

        public override void OnActivated()
        {
            RefreshTitles();
            _ = LoadAsync();
        }

        protected async Task LoadAsync()
        {
            ErrorMessage = string.Empty;
            var state = AppState.Instance;
            CanUse = SessionService.CurrentUser is not null && state.Season is not null;
            InfoMessage = CanUse ? string.Empty : LanguageService.Get("Quran_NoSeason");
            if (!CanUse)
            {
                return;
            }

            IsLoading = _all.Count == 0;
            try
            {
                var (goals, progress) = await _goals.GetSeasonAsync(SessionService.CurrentUser!.UserId, state.Season!.SeasonId);
                _all = goals
                    .Select(g => new GoalItemViewModel(g, progress.Where(p => p.GoalId == g.GoalId), CurrentDay, DaysCount))
                    .ToList();
                ApplyFilter();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void ApplyFilter()
        {
            ActiveTabText = LanguageService.Format("Goals_TabActive", _all.Count(g => !g.Goal.IsArchived));
            ArchivedTabText = LanguageService.Format("Goals_TabArchived", _all.Count(g => g.Goal.IsArchived));

            Items.Clear();
            foreach (var item in _all.Where(g => g.Goal.IsArchived == ShowArchived
                                                 && (!IsSearching || g.Title.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase))))
            {
                Items.Add(item);
            }

            OnPropertyChanged(nameof(IsEmpty));
        }

        // ---------- إضافة هدف ----------

        [ObservableProperty] private bool _isAddOpen;

        // null = إضافة، وإلا تعديل هذا الهدف
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DialogTitle))]
        private GoalItemViewModel? _editingGoal;

        public string DialogTitle => LanguageService.Get(EditingGoal is null ? "Goals_AddTitle" : "Goals_EditTitle");
        [ObservableProperty] private string _newTitle = string.Empty;
        [ObservableProperty] private string _newDescription = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(NewTargetHint))]
        private byte _newType = GoalRepository.CumulativeType;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(NewTargetHint))]
        private string _newUnit = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(NewTargetHint))]
        private string _newTarget = string.Empty;

        [ObservableProperty] private string _titleError = string.Empty;
        [ObservableProperty] private string _unitError = string.Empty;
        [ObservableProperty] private string _targetError = string.Empty;

        // «تقريباً 15 صفحة يومياً» للهدف التراكمي
        public string NewTargetHint
        {
            get
            {
                if (NewType != GoalRepository.CumulativeType || !TryParseTarget(out decimal target))
                {
                    return string.Empty;
                }

                int days = QuranPlanCalculator.RemainingDays(DaysCount, CurrentDay);
                return LanguageService.Format("Goals_PerDayHint", GoalItemViewModel.Num(Math.Ceiling(target / days)),
                    string.IsNullOrWhiteSpace(NewUnit) ? string.Empty : NewUnit.Trim());
            }
        }

        private bool TryParseTarget(out decimal target) =>
            decimal.TryParse(NewTarget, NumberStyles.Number, CultureInfo.InvariantCulture, out target) && target > 0 && target < 100_000_000;

        [RelayCommand]
        private void OpenAdd()
        {
            NewTitle = NewDescription = NewUnit = NewTarget = string.Empty;
            NewType = GoalRepository.CumulativeType;
            TitleError = UnitError = TargetError = string.Empty;
            EditingGoal = null;
            IsAddOpen = true;
        }

        [RelayCommand]
        private void CloseAdd() => IsAddOpen = false;

        [RelayCommand]
        private void SetType(string? type) => NewType = type == "1" ? GoalRepository.DailyType : GoalRepository.CumulativeType;

        [RelayCommand]
        private async Task SaveGoalAsync()
        {
            TitleError = string.IsNullOrWhiteSpace(NewTitle) ? LanguageService.Get("Goals_TitleRequired") : string.Empty;
            UnitError = string.IsNullOrWhiteSpace(NewUnit) ? LanguageService.Get("Goals_UnitRequired") : string.Empty;
            TargetError = TryParseTarget(out decimal target) ? string.Empty : LanguageService.Get("Goals_TargetInvalid");
            if (TitleError.Length > 0 || UnitError.Length > 0 || TargetError.Length > 0)
            {
                return;
            }

            var goal = new Goal
            {
                UserId = SessionService.CurrentUser!.UserId,
                SeasonId = AppState.Instance.Season!.SeasonId,
                Title = NewTitle.Trim(),
                Description = string.IsNullOrWhiteSpace(NewDescription) ? null : NewDescription.Trim(),
                GoalType = NewType,
                Unit = NewUnit.Trim(),
                TargetValue = target
            };

            try
            {
                if (EditingGoal is not null)
                {
                    goal.GoalId = EditingGoal.Goal.GoalId;
                    goal.IsArchived = EditingGoal.Goal.IsArchived;
                    goal.CreatedAt = EditingGoal.Goal.CreatedAt;
                    await _goals.UpdateAsync(goal);
                    int index = _all.IndexOf(EditingGoal);
                    _all[index] = new GoalItemViewModel(goal, EditingGoal.Progress, CurrentDay, DaysCount);
                    SuccessMessage = LanguageService.Format("Goals_Updated", goal.Title);
                }
                else
                {
                    await _goals.AddAsync(goal);
                    _all.Insert(0, new GoalItemViewModel(goal, Array.Empty<GoalProgress>(), CurrentDay, DaysCount));
                    ShowArchived = false;
                    SearchText = string.Empty;
                }

                ApplyFilter();
                IsAddOpen = false;
                EditingGoal = null;
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        [RelayCommand]
        private void OpenEdit(GoalItemViewModel? item)
        {
            if (item is null)
            {
                return;
            }

            var g = item.Goal;
            NewTitle = g.Title;
            NewDescription = g.Description ?? string.Empty;
            NewType = g.GoalType;
            NewUnit = g.Unit;
            NewTarget = GoalItemViewModel.Num(g.TargetValue);
            TitleError = UnitError = TargetError = string.Empty;
            EditingGoal = item;
            IsAddOpen = true;
        }

        // ---------- تسجيل تقدّم ----------

        public record QuickAdd(string Text, int Value);

        public ObservableCollection<QuickAdd> QuickAdds { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ProgressPreviewText), nameof(ProgressPreviewPercent), nameof(ProgressLabel))]
        private GoalItemViewModel? _progressGoal;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ProgressPreviewText), nameof(ProgressPreviewPercent))]
        [NotifyCanExecuteChangedFor(nameof(SaveProgressCommand), nameof(DecreaseAmountCommand))]
        private int _progressAmount = 1;

        [ObservableProperty] private string _progressError = string.Empty;

        public string ProgressLabel => ProgressGoal is null ? string.Empty
            : LanguageService.Get(ProgressGoal.IsDaily ? "Goals_AddToday" : "Goals_AddTotal");

        public string ProgressGoalSubtitle => ProgressGoal is null ? string.Empty
            : $"{ProgressGoal.TypeText} · " + LanguageService.Format("Goals_TargetIs",
                GoalItemViewModel.Num(ProgressGoal.Goal.TargetValue), ProgressGoal.Goal.Unit);

        private decimal AfterSave => (ProgressGoal?.Current ?? 0) + ProgressAmount;

        public double ProgressPreviewPercent => ProgressGoal is null || ProgressGoal.Goal.TargetValue <= 0 ? 0
            : Math.Min(100, (double)(AfterSave / ProgressGoal.Goal.TargetValue) * 100);

        public string ProgressPreviewText
        {
            get
            {
                if (ProgressGoal is null)
                {
                    return string.Empty;
                }

                string value = $"{GoalItemViewModel.Num(AfterSave)} / {GoalItemViewModel.Num(ProgressGoal.Goal.TargetValue)}";
                return AfterSave >= ProgressGoal.Goal.TargetValue
                    ? value + " · " + LanguageService.Get(ProgressGoal.IsDaily ? "Goals_WillCompleteToday" : "Goals_WillComplete")
                    : value;
            }
        }

        [RelayCommand]
        private void OpenProgress(GoalItemViewModel? item)
        {
            if (item is null)
            {
                return;
            }

            if (AppState.Instance.DayInfo.Phase != RamadanPhase.During)
            {
                ErrorMessage = LanguageService.Get("Goals_OnlyInRamadan");
                return;
            }

            ProgressGoal = item;
            OnPropertyChanged(nameof(ProgressGoalSubtitle));
            ProgressError = string.Empty;

            // أزرار سريعة تناسب حجم الهدف
            QuickAdds.Clear();
            int[] steps = item.Goal.TargetValue >= 100 ? new[] { 10, 33, 100 } : item.Goal.TargetValue >= 20 ? new[] { 1, 5, 10 } : new[] { 1, 2, 5 };
            foreach (int step in steps)
            {
                QuickAdds.Add(new QuickAdd($"+{step}", step));
            }

            ProgressAmount = steps[0];
        }

        [RelayCommand]
        private void CloseProgress() => ProgressGoal = null;

        [RelayCommand]
        private void IncreaseAmount() => ProgressAmount = Math.Min(ProgressAmount + 1, 99_999);

        [RelayCommand(CanExecute = nameof(CanDecreaseAmount))]
        private void DecreaseAmount() => ProgressAmount--;

        private bool CanDecreaseAmount() => ProgressAmount > 1;

        [RelayCommand]
        private void AddQuick(QuickAdd? quick)
        {
            if (quick is not null)
            {
                ProgressAmount = quick.Value;
            }
        }

        private bool CanSaveProgress() => ProgressAmount > 0;

        [RelayCommand(CanExecute = nameof(CanSaveProgress))]
        private async Task SaveProgressAsync()
        {
            if (ProgressGoal is null)
            {
                return;
            }

            try
            {
                string title = ProgressGoal.Title;
                bool completes = AfterSave >= ProgressGoal.Goal.TargetValue;
                await _goals.AddProgressAsync(ProgressGoal.Goal.GoalId, AppState.Instance.DayInfo.Day, ProgressAmount);
                ProgressGoal = null;
                await LoadAsync();
                SuccessMessage = LanguageService.Format(completes ? "Goals_ProgressSavedDone" : "Goals_ProgressSaved", title);
            }
            catch (Exception)
            {
                ProgressError = LanguageService.Get("Error_Database");
            }
        }

        // ---------- الأرشفة والحذف ----------

        [RelayCommand]
        private async Task ToggleArchiveAsync(GoalItemViewModel? item)
        {
            if (item is null)
            {
                return;
            }

            try
            {
                bool archive = !item.Goal.IsArchived;
                await _goals.SetArchivedAsync(item.Goal.GoalId, archive);
                item.Goal.IsArchived = archive;
                ApplyFilter();
                SuccessMessage = LanguageService.Format(archive ? "Goals_Archived" : "Goals_Restored", item.Title);
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(DeleteText))]
        private GoalItemViewModel? _deletingGoal;

        public string DeleteText => DeletingGoal is null ? string.Empty
            : LanguageService.Format("Goals_DeleteText", DeletingGoal.Title);

        [RelayCommand]
        private void AskDelete(GoalItemViewModel? item) => DeletingGoal = item;

        [RelayCommand]
        private void CancelDelete() => DeletingGoal = null;

        [RelayCommand]
        private async Task ConfirmDeleteAsync()
        {
            if (DeletingGoal is null)
            {
                return;
            }

            var item = DeletingGoal;
            DeletingGoal = null;
            try
            {
                await _goals.DeleteAsync(item.Goal.GoalId);
                _all.Remove(item);
                ApplyFilter();
                SuccessMessage = LanguageService.Format("Goals_Deleted", item.Title);
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }
    }
}
