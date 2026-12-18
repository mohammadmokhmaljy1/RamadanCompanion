using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public enum SeasonStatus
    {
        Current,
        Upcoming,
        Ended
    }

    // سطر في جدول المواسم
    public class SeasonRow
    {
        public SeasonRow(RamadanSeason season, int usersCount, DateTime today)
        {
            Season = season;
            UsersCount = usersCount;
            DateTime end = season.StartDate.Date.AddDays(season.DaysCount);
            Status = today < season.StartDate.Date ? SeasonStatus.Upcoming
                : today < end ? SeasonStatus.Current
                : SeasonStatus.Ended;
        }

        public RamadanSeason Season { get; }
        public int UsersCount { get; }
        public SeasonStatus Status { get; }

        public bool IsLinked => UsersCount > 0;
        public bool IsEnded => Status == SeasonStatus.Ended;

        public string Name => LanguageService.Format("Admin_SeasonName", Season.HijriYear);
        public string StartText => AdminSeasonsViewModel.DateText(Season.StartDate);
        public string DaysText => LanguageService.Count(Season.DaysCount, "Count_Days");
        public string StatusText => LanguageService.Get("Season_Status" + Status);
        public string UsersText => UsersCount == 0 ? "—" : UsersCount.ToString("N0");
    }

    // إدارة مواسم رمضان: عرض، بحث بالسنة، إضافة، تعديل، وحذف محمي
    public partial class AdminSeasonsViewModel : PageViewModel
    {
        private const int SqlUniqueViolation = 2627;
        private const int SqlUniqueIndexViolation = 2601;
        private const int SqlForeignKeyViolation = 547;

        private readonly RamadanSeasonRepository _seasons = new();

        public override string Title => LanguageService.Get("Admin_Seasons");

        public override string Subtitle => LanguageService.Get("Admin_SeasonsSubtitle");

        public ObservableCollection<SeasonRow> Rows { get; } = new();

        public ICollectionView RowsView { get; }

        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _successMessage = string.Empty;
        [ObservableProperty] private bool _hasNoResults;

        // ===== نافذة الإضافة / التعديل =====
        [ObservableProperty] private bool _isEditorOpen;
        [ObservableProperty] private SeasonRow? _editingRow;
        [ObservableProperty] private bool _isReadOnly;
        [ObservableProperty] private string _yearText = string.Empty;
        [ObservableProperty] private DateTime? _startDate;
        [ObservableProperty] private bool _isThirtyDays = true;
        [ObservableProperty] private string _yearError = string.Empty;
        [ObservableProperty] private string _dateError = string.Empty;
        [ObservableProperty] private string _editorError = string.Empty;

        // ===== نافذة الحذف =====
        [ObservableProperty] private SeasonRow? _deletingRow;
        [ObservableProperty] private bool _isDeleteBlocked;
        [ObservableProperty] private string _deleteText = string.Empty;

        public string EditorTitle => IsReadOnly ? LanguageService.Format("Admin_SeasonViewTitle", EditingRow?.Season.HijriYear)
            : EditingRow is null ? LanguageService.Get("Admin_SeasonAddTitle")
            : LanguageService.Format("Admin_SeasonEditTitle", EditingRow.Season.HijriYear);

        // موسم مرتبط ببيانات: نسمح بتعديل تاريخ البداية فقط
        public bool CanEditYearAndDays => !IsReadOnly && EditingRow?.IsLinked != true;

        public bool IsTwentyNineDays
        {
            get => !IsThirtyDays;
            set => IsThirtyDays = !value;
        }

        public AdminSeasonsViewModel()
        {
            RowsView = CollectionViewSource.GetDefaultView(Rows);
            RowsView.Filter = FilterRow;
        }

        public override void OnActivated()
        {
            RefreshTitles();
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;
            _ = LoadAsync();
        }

        internal static string DateText(DateTime date)
        {
            var culture = LanguageService.Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            culture.DateTimeFormat.Calendar = new GregorianCalendar();
            return date.ToString("d MMMM yyyy", culture);
        }

        private async Task LoadAsync()
        {
            IsBusy = true;
            try
            {
                var items = await _seasons.GetAllWithUsageAsync();
                Rows.Clear();
                foreach (var (season, users) in items)
                {
                    Rows.Add(new SeasonRow(season, users, DateTime.Today));
                }

                UpdateNoResults();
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

        // ---------- البحث ----------
        private bool FilterRow(object item)
        {
            string text = SearchText.Trim();
            return text.Length == 0
                || (item is SeasonRow row && row.Season.HijriYear.ToString().Contains(text, StringComparison.Ordinal));
        }

        partial void OnSearchTextChanged(string value)
        {
            RowsView.Refresh();
            UpdateNoResults();
        }

        private void UpdateNoResults() => HasNoResults = !RowsView.Cast<object>().Any();

        // ---------- الإضافة والتعديل ----------
        [RelayCommand]
        private void OpenAdd()
        {
            var latest = Rows.MaxBy(r => r.Season.HijriYear)?.Season;
            EditingRow = null;
            IsReadOnly = false;
            YearText = latest is null ? string.Empty : (latest.HijriYear + 1).ToString();
            // السنة الهجرية أقصر بـ 11 يوماً تقريباً من الميلادية
            StartDate = latest?.StartDate.AddDays(354);
            IsThirtyDays = true;
            OpenEditor();
        }

        [RelayCommand]
        private void OpenEdit(SeasonRow? row)
        {
            if (row is null)
            {
                return;
            }

            EditingRow = row;
            IsReadOnly = row.IsEnded;
            YearText = row.Season.HijriYear.ToString();
            StartDate = row.Season.StartDate;
            IsThirtyDays = row.Season.DaysCount == 30;
            OpenEditor();
        }

        private void OpenEditor()
        {
            YearError = string.Empty;
            DateError = string.Empty;
            EditorError = string.Empty;
            SuccessMessage = string.Empty;
            OnPropertyChanged(nameof(EditorTitle));
            OnPropertyChanged(nameof(CanEditYearAndDays));
            IsEditorOpen = true;
        }

        [RelayCommand]
        private void CloseEditor() => IsEditorOpen = false;

        partial void OnIsThirtyDaysChanged(bool value) => OnPropertyChanged(nameof(IsTwentyNineDays));

        [RelayCommand]
        private async Task SaveSeasonAsync()
        {
            if (IsReadOnly)
            {
                IsEditorOpen = false;
                return;
            }

            EditorError = string.Empty;
            YearError = !short.TryParse(YearText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out short year) || year < 1400 || year > 1600
                ? LanguageService.Get("Admin_SeasonYearInvalid")
                : Rows.Any(r => r.Season.HijriYear == year && r != EditingRow)
                    ? LanguageService.Format("Admin_SeasonYearExists", year)
                    : string.Empty;
            DateError = StartDate is null ? LanguageService.Get("Admin_SeasonDateRequired") : string.Empty;

            if (YearError.Length > 0 || DateError.Length > 0)
            {
                return;
            }

            var season = new RamadanSeason
            {
                SeasonId = EditingRow?.Season.SeasonId ?? 0,
                HijriYear = year,
                StartDate = StartDate!.Value.Date,
                DaysCount = (byte)(IsThirtyDays ? 30 : 29)
            };

            try
            {
                if (EditingRow is null)
                {
                    await _seasons.AddAsync(season);
                    SuccessMessage = LanguageService.Format("Admin_SeasonAdded", year);
                }
                else
                {
                    await _seasons.UpdateAsync(season);
                    SuccessMessage = LanguageService.Format("Admin_SeasonUpdated", year);
                }

                IsEditorOpen = false;
                await LoadAsync();
            }
            catch (SqlException ex) when (ex.Number is SqlUniqueViolation or SqlUniqueIndexViolation)
            {
                // حماية إضافية: ربما أضاف مشرف آخر نفس السنة الآن
                YearError = LanguageService.Format("Admin_SeasonYearExists", year);
            }
            catch (Exception)
            {
                EditorError = LanguageService.Get("Error_Database");
            }
        }

        // ---------- الحذف ----------
        [RelayCommand]
        private async Task AskDeleteAsync(SeasonRow? row)
        {
            if (row is null)
            {
                return;
            }

            SuccessMessage = string.Empty;
            try
            {
                bool linked = await _seasons.HasLinkedDataAsync(row.Season.SeasonId);
                IsDeleteBlocked = linked;
                DeleteText = !linked
                    ? LanguageService.Format("Admin_SeasonDeleteText", row.Season.HijriYear)
                    : row.Status == SeasonStatus.Current
                        ? LanguageService.Format("Admin_SeasonLinkedCurrent", row.Season.HijriYear, row.UsersCount.ToString("N0"))
                        : LanguageService.Format("Admin_SeasonLinked", row.Season.HijriYear, row.UsersCount.ToString("N0"));
                DeletingRow = row;
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        [RelayCommand]
        private void CancelDelete() => DeletingRow = null;

        [RelayCommand]
        private async Task ConfirmDeleteAsync()
        {
            if (DeletingRow is not SeasonRow row || IsDeleteBlocked)
            {
                return;
            }

            try
            {
                await _seasons.DeleteAsync(row.Season.SeasonId);
                DeletingRow = null;
                SuccessMessage = LanguageService.Format("Admin_SeasonDeleted", row.Season.HijriYear);
                await LoadAsync();
            }
            catch (SqlException ex) when (ex.Number == SqlForeignKeyViolation)
            {
                // ارتبط بالموسم سجل بعد فتح النافذة
                IsDeleteBlocked = true;
                DeleteText = LanguageService.Format("Admin_SeasonLinked", row.Season.HijriYear, row.UsersCount.ToString("N0"));
            }
            catch (Exception)
            {
                DeletingRow = null;
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        // من نافذة «لا يمكن حذف هذا الموسم»: فتح التعديل (تاريخ البداية فقط)
        [RelayCommand]
        private void EditBlocked()
        {
            SeasonRow? row = DeletingRow;
            DeletingRow = null;
            if (row is not null)
            {
                OpenEdit(row);
                IsReadOnly = false;
                OnPropertyChanged(nameof(EditorTitle));
                OnPropertyChanged(nameof(CanEditYearAndDays));
            }
        }
    }
}
