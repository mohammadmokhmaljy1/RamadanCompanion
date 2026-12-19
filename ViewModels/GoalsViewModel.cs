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
                await _goals.AddAsync(goal);
                _all.Insert(0, new GoalItemViewModel(goal, Array.Empty<GoalProgress>(), CurrentDay, DaysCount));
                ShowArchived = false;
                SearchText = string.Empty;
                ApplyFilter();
                IsAddOpen = false;
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }
    }
}
