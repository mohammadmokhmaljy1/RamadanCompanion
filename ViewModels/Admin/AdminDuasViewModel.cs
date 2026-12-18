using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public enum DuaState
    {
        Complete,
        Today,
        Missing
    }

    // سطر لكل يوم من أيام الموسم (فيه دعاء أو لا)
    public class DuaRow
    {
        public DuaRow(byte day, DailyDua? dua, bool isToday)
        {
            Day = day;
            Dua = dua;
            State = dua is null ? DuaState.Missing : isToday ? DuaState.Today : DuaState.Complete;
        }

        public byte Day { get; }
        public DailyDua? Dua { get; }
        public DuaState State { get; }

        public bool HasDua => Dua is not null;
        public string TextAr => Dua?.TextAr ?? LanguageService.Get("Admin_DuaMissingText");
        public string TextEn => string.IsNullOrWhiteSpace(Dua?.TextEn) ? "—" : Dua!.TextEn!;
        public string StateText => LanguageService.Get("Dua_State" + State);
    }

    // اسم الموسم في القائمة المنسدلة
    public record SeasonOption(RamadanSeason Season)
    {
        public string Name => LanguageService.Format("Admin_SeasonName", Season.HijriYear);
    }

    // إدارة الأدعية اليومية: دعاء لكل يوم من أيام الموسم بالعربية والإنكليزية
    public partial class AdminDuasViewModel : PageViewModel
    {
        public const int MaxLength = 500;

        private readonly RamadanSeasonRepository _seasons = new();
        private readonly DailyDuaRepository _duas = new();
        private bool _isLoadingSeasons;

        public override string Title => LanguageService.Get("Admin_Duas");

        public override string Subtitle => LanguageService.Get("Admin_DuasSubtitle");

        public ObservableCollection<SeasonOption> Seasons { get; } = new();

        public ObservableCollection<DuaRow> Rows { get; } = new();

        public ICollectionView RowsView { get; }

        [ObservableProperty] private SeasonOption? _selectedSeason;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private bool _showMissingOnly;
        [ObservableProperty] private string _allTabText = string.Empty;
        [ObservableProperty] private string _missingTabText = string.Empty;
        [ObservableProperty] private string _countText = string.Empty;
        [ObservableProperty] private bool _hasNoResults;
        [ObservableProperty] private bool _hasNoSeason;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _successMessage = string.Empty;

        // ===== نافذة التعديل =====
        [ObservableProperty] private DuaRow? _editingRow;
        [ObservableProperty] private string _editTextAr = string.Empty;
        [ObservableProperty] private string _editTextEn = string.Empty;
        [ObservableProperty] private string _textArError = string.Empty;
        [ObservableProperty] private string _editorError = string.Empty;

        public string EditorTitle => EditingRow is null ? string.Empty
            : LanguageService.Format(EditingRow.HasDua ? "Admin_DuaEditTitle" : "Admin_DuaAddTitle", EditingRow.Day);

        public string PreviewLabel => EditingRow is null ? string.Empty : LanguageService.Format("Admin_DuaPreview", EditingRow.Day);

        public string PreviewText => string.IsNullOrWhiteSpace(EditTextAr) ? LanguageService.Get("Admin_DuaMissingText") : EditTextAr.Trim();

        public AdminDuasViewModel()
        {
            RowsView = CollectionViewSource.GetDefaultView(Rows);
            RowsView.Filter = FilterRow;
        }

        public override void OnActivated()
        {
            RefreshTitles();
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;
            _ = LoadSeasonsAsync();
        }

        private async Task LoadSeasonsAsync()
        {
            try
            {
                _isLoadingSeasons = true;
                int? keep = SelectedSeason?.Season.SeasonId;
                var all = await _seasons.GetAllAsync();
                var current = await _seasons.GetCurrentOrNextAsync(DateTime.Today);

                Seasons.Clear();
                foreach (var season in all)
                {
                    Seasons.Add(new SeasonOption(season));
                }

                HasNoSeason = Seasons.Count == 0;
                SelectedSeason = Seasons.FirstOrDefault(s => s.Season.SeasonId == (keep ?? current?.SeasonId)) ?? Seasons.FirstOrDefault();
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
            finally
            {
                _isLoadingSeasons = false;
            }

            await LoadDuasAsync();
        }

        partial void OnSelectedSeasonChanged(SeasonOption? value)
        {
            if (!_isLoadingSeasons)
            {
                _ = LoadDuasAsync();
            }
        }

        private async Task LoadDuasAsync()
        {
            Rows.Clear();
            if (SelectedSeason is not { Season: var season })
            {
                UpdateCounts();
                return;
            }

            try
            {
                var duas = (await _duas.GetSeasonAsync(season.SeasonId)).ToDictionary(d => d.RamadanDay);
                RamadanDayInfo info = RamadanCalendarService.Calculate(DateTime.Now, null, season);
                int today = info.Phase == RamadanPhase.During ? info.Day : 0;

                for (byte day = 1; day <= season.DaysCount; day++)
                {
                    Rows.Add(new DuaRow(day, duas.GetValueOrDefault(day), day == today));
                }
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }

            UpdateCounts();
        }

        // ---------- البحث والتبويبات ----------
        private bool FilterRow(object item)
        {
            if (item is not DuaRow row)
            {
                return false;
            }

            if (ShowMissingOnly && row.HasDua)
            {
                return false;
            }

            string text = SearchText.Trim();
            return text.Length == 0
                || row.Day.ToString() == text
                || (row.Dua?.TextAr.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
                || (row.Dua?.TextEn?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        partial void OnSearchTextChanged(string value) => UpdateCounts();

        partial void OnShowMissingOnlyChanged(bool value) => UpdateCounts();

        private void UpdateCounts()
        {
            RowsView.Refresh();
            int shown = RowsView.Cast<object>().Count();
            int missing = Rows.Count(r => !r.HasDua);
            AllTabText = LanguageService.Format("Admin_DuasTabAll", Rows.Count);
            MissingTabText = LanguageService.Format("Admin_DuasTabMissing", missing);
            CountText = LanguageService.Format("Admin_DuasShown", shown, Rows.Count);
            HasNoResults = Rows.Count > 0 && shown == 0;
        }

        // ---------- التعديل ----------
        [RelayCommand]
        private void OpenEdit(DuaRow? row)
        {
            if (row is null)
            {
                return;
            }

            EditingRow = row;
            EditTextAr = row.Dua?.TextAr ?? string.Empty;
            EditTextEn = row.Dua?.TextEn ?? string.Empty;
            TextArError = string.Empty;
            EditorError = string.Empty;
            SuccessMessage = string.Empty;
            OnPropertyChanged(nameof(EditorTitle));
            OnPropertyChanged(nameof(PreviewLabel));
        }

        partial void OnEditTextArChanged(string value)
        {
            TextArError = string.Empty;
            OnPropertyChanged(nameof(PreviewText));
        }

        [RelayCommand]
        private void CloseEditor() => EditingRow = null;

        [RelayCommand]
        private async Task SaveDuaAsync()
        {
            if (EditingRow is not DuaRow row || SelectedSeason is null)
            {
                return;
            }

            string textAr = EditTextAr.Trim();
            string textEn = EditTextEn.Trim();
            TextArError = textAr.Length == 0 ? LanguageService.Get("Admin_DuaArRequired")
                : textAr.Length > MaxLength || textEn.Length > MaxLength ? LanguageService.Format("Admin_DuaTooLong", MaxLength)
                : string.Empty;

            if (TextArError.Length > 0)
            {
                return;
            }

            try
            {
                await _duas.SaveAsync(new DailyDua
                {
                    SeasonId = SelectedSeason.Season.SeasonId,
                    RamadanDay = row.Day,
                    TextAr = textAr,
                    TextEn = textEn.Length == 0 ? null : textEn
                });

                EditingRow = null;
                SuccessMessage = LanguageService.Format("Admin_DuaSaved", row.Day);
                await LoadDuasAsync();
            }
            catch (Exception)
            {
                EditorError = LanguageService.Get("Error_Database");
            }
        }
    }
}
