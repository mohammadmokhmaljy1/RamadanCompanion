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
    // سطر مستخدم في الجدول
    public partial class AdminUserRow : ObservableObject
    {
        public AdminUserRow(AdminUser user)
        {
            User = user;
            _isActive = user.IsActive;
        }

        public AdminUser User { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StatusText))]
        private bool _isActive;

        public string Name => User.FullName;
        public string Email => User.Email;
        public string Initials => User.FullName.Trim().Length <= 2 ? User.FullName.Trim() : User.FullName.Trim()[..2];
        public string CityText => AdminDashboardViewModel.CityName(User.City);
        public string JoinedText => AdminSeasonsViewModel.DateText(User.CreatedAt);
        public string LastSeenText => User.LastLoginAt is DateTime at ? AdminDashboardViewModel.Ago(at) : "—";
        public string StatusText => LanguageService.Get(IsActive ? "Admin_UserActive" : "Admin_UserDisabled");
    }

    // مدينة في فلتر «كل المدن»
    public record CityFilter(string? NameEn, string Name)
    {
        public override string ToString() => Name;
    }

    // قائمة المستخدمين: بحث بالاسم أو البريد، فلتر بالمدينة، وتفاصيل المستخدم في لوحة جانبية
    public partial class AdminUsersViewModel : PageViewModel
    {
        private readonly UserRepository _users = new();
        private readonly AdminRepository _admin = new();
        private readonly RamadanSeasonRepository _seasons = new();

        public override string Title => LanguageService.Get("Admin_Users");

        public override string Subtitle => LanguageService.Count(Rows.Count, "Count_Users");

        public ObservableCollection<AdminUserRow> Rows { get; } = new();

        public ICollectionView RowsView { get; }

        public ObservableCollection<CityFilter> Cities { get; } = new();

        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private CityFilter? _selectedCity;
        [ObservableProperty] private string _countText = string.Empty;
        [ObservableProperty] private bool _hasNoResults;
        [ObservableProperty] private bool _hasNoUsers;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _successMessage = string.Empty;

        // ===== لوحة التفاصيل =====
        [ObservableProperty] private AdminUserRow? _selectedUser;
        [ObservableProperty] private string _detailCity = string.Empty;
        [ObservableProperty] private string _detailMethod = string.Empty;
        [ObservableProperty] private string _detailLanguage = string.Empty;
        [ObservableProperty] private string _detailAdjustment = string.Empty;
        [ObservableProperty] private string _detailSeason = string.Empty;
        [ObservableProperty] private string _detailPages = "0";
        [ObservableProperty] private string _detailFasting = "0";
        [ObservableProperty] private string _detailGoals = "0";
        [ObservableProperty] private string _detailGoalsHint = string.Empty;
        [ObservableProperty] private bool _hasSeason;

        public AdminUsersViewModel()
        {
            RowsView = CollectionViewSource.GetDefaultView(Rows);
            RowsView.Filter = FilterRow;
        }

        public override void OnActivated()
        {
            ErrorMessage = string.Empty;
            SuccessMessage = string.Empty;
            SelectedUser = null;
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            IsBusy = true;
            try
            {
                var users = await _users.GetUsersForAdminAsync();
                Rows.Clear();
                foreach (var user in users)
                {
                    Rows.Add(new AdminUserRow(user));
                }

                string? keep = SelectedCity?.NameEn;
                Cities.Clear();
                Cities.Add(new CityFilter(null, LanguageService.Get("Admin_AllCities")));
                foreach (string city in users.Where(u => u.City is not null).Select(u => u.City!).Distinct().OrderBy(c => c))
                {
                    Cities.Add(new CityFilter(city, AdminDashboardViewModel.CityName(city)));
                }

                SelectedCity = Cities.FirstOrDefault(c => c.NameEn == keep) ?? Cities[0];
                HasNoUsers = Rows.Count == 0;
                RefreshTitles();
                ApplyFilter();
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

        // ---------- البحث والفلتر ----------
        private bool FilterRow(object item)
        {
            if (item is not AdminUserRow row)
            {
                return false;
            }

            if (SelectedCity?.NameEn is string city && row.User.City != city)
            {
                return false;
            }

            string text = SearchText.Trim();
            return text.Length == 0
                || row.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || row.Email.Contains(text, StringComparison.OrdinalIgnoreCase);
        }

        partial void OnSearchTextChanged(string value) => ApplyFilter();

        partial void OnSelectedCityChanged(CityFilter? value) => ApplyFilter();

        private void ApplyFilter()
        {
            RowsView.Refresh();
            int shown = RowsView.Cast<object>().Count();
            bool filtered = SearchText.Trim().Length > 0 || SelectedCity?.NameEn is not null;
            CountText = filtered ? LanguageService.Count(shown, "Count_Results") : LanguageService.Count(Rows.Count, "Count_Users");
            HasNoResults = Rows.Count > 0 && shown == 0;
        }

        [RelayCommand]
        private void ClearSearch()
        {
            SearchText = string.Empty;
            SelectedCity = Cities.FirstOrDefault();
        }

        // ---------- التفاصيل ----------
        [RelayCommand]
        private async Task OpenDetailsAsync(AdminUserRow? row)
        {
            if (row is null)
            {
                return;
            }

            SuccessMessage = string.Empty;
            AdminUser user = row.User;
            Country? country = Locations.FindCountry(user.Country);
            DetailCity = user.City is null ? LanguageService.Get("Admin_NoCity")
                : $"{AdminDashboardViewModel.CityName(user.City)}{LanguageService.Get("Common_Comma")}{country?.DisplayName ?? user.Country}";
            DetailMethod = user.CalculationMethod is byte method ? Locations.FindMethod(method).DisplayName : "—";
            DetailLanguage = user.PreferredLanguage == LanguageService.English ? "English" : "العربية";
            DetailAdjustment = user.HijriAdjustment is short adj ? (adj > 0 ? "+" + adj : adj.ToString()) : "—";
            DetailPages = "0";
            DetailFasting = "0";
            DetailGoals = "0";
            DetailGoalsHint = string.Empty;
            SelectedUser = row;

            try
            {
                RamadanSeason? season = await _seasons.GetCurrentOrNextAsync(DateTime.Today);
                HasSeason = season is not null;
                if (season is null)
                {
                    return;
                }

                DetailSeason = LanguageService.Format("Admin_UserSeasonActivity", season.HijriYear);
                UserSeasonSummary summary = await _admin.GetUserSummaryAsync(user.UserId, season.SeasonId);
                RamadanDayInfo info = RamadanCalendarService.Calculate(DateTime.Now, null, season, user.HijriAdjustment ?? 0);
                int daysSoFar = info.Phase switch
                {
                    RamadanPhase.During => info.Day,
                    RamadanPhase.After => season.DaysCount,
                    _ => 0
                };

                DetailPages = summary.Pages.ToString("N0");
                DetailFasting = $"{summary.FastedDays}/{daysSoFar}";
                DetailGoals = summary.Goals.ToString();
                DetailGoalsHint = LanguageService.Format("Admin_UserGoalsCompleted", summary.CompletedGoals);
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }

        [RelayCommand]
        private void CloseDetails() => SelectedUser = null;

        // تعطيل الحساب يمنع الدخول (انظر AuthService.LoginAsync و SessionService.TryRestoreAsync)
        [RelayCommand]
        private async Task ToggleActiveAsync()
        {
            if (SelectedUser is not AdminUserRow row)
            {
                return;
            }

            bool active = !row.IsActive;
            try
            {
                await _users.SetActiveAsync(row.User.UserId, active);
                row.IsActive = active;
                row.User.IsActive = active;
                SuccessMessage = LanguageService.Format(active ? "Admin_UserEnabledMsg" : "Admin_UserDisabledMsg", row.Name);
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
        }
    }
}
