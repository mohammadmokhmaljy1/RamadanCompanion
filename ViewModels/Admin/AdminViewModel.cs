using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // نافذة المشرف: قائمة جانبية خاصة وخمس شاشات
    public partial class AdminViewModel : ObservableObject
    {
        private readonly AdminDashboardViewModel _dashboard = new();
        private readonly AdminSeasonsViewModel _seasons = new();
        private readonly AdminDuasViewModel _duas = new();
        private readonly AdminUsersViewModel _users = new();
        private readonly AdminRemindersViewModel _reminders = new();

        [ObservableProperty] private PageViewModel? _currentViewModel;
        [ObservableProperty] private string _currentPage = "Dashboard";
        [ObservableProperty] private string _dateText = string.Empty;

        public SessionLockViewModel SessionLock { get; }

        public AdminViewModel()
        {
            SessionLock = new SessionLockViewModel(Logout);
            SessionLock.Start();
            LanguageService.Instance.PropertyChanged += Language_PropertyChanged;
            UpdateDate();
            Navigate("Dashboard");
        }

        [RelayCommand]
        private void Navigate(string? destination)
        {
            PageViewModel next = destination switch
            {
                "Seasons" => _seasons,
                "Duas" => _duas,
                "Users" => _users,
                "Reminders" => _reminders,
                _ => _dashboard
            };

            CurrentViewModel?.OnDeactivated();
            CurrentPage = destination ?? "Dashboard";
            CurrentViewModel = next;
            next.OnActivated();
        }

        private void UpdateDate() => DateText = LanguageService.LongDate(DateTime.Today);

        private void Language_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LanguageService.CurrentLanguage))
            {
                UpdateDate();
                CurrentViewModel?.OnActivated();
            }
        }

        public string UserName => SessionService.CurrentUser?.FullName ?? string.Empty;

        public string UserEmail => SessionService.CurrentUser?.Email ?? string.Empty;

        public string UserInitials
        {
            get
            {
                string name = UserName.Trim();
                return name.Length <= 2 ? name : name[..2];
            }
        }

        // المشرف ليس له شاشة إعدادات، فزر اللغة في قائمته الجانبية ويُحفظ في حسابه
        [RelayCommand]
        private async Task ToggleLanguageAsync()
        {
            LanguageService.Instance.Toggle();
            if (SessionService.CurrentUser is { } user)
            {
                user.PreferredLanguage = LanguageService.Instance.CurrentLanguage;
                try
                {
                    await new Data.UserRepository().UpdateProfileAsync(user.UserId, user.FullName, user.Email, user.PreferredLanguage);
                }
                catch (Exception)
                {
                    // اللغة تتغيّر في هذه الجلسة حتى لو فشل الحفظ
                }
            }
        }

        [RelayCommand]
        private void Logout()
        {
            CurrentViewModel?.OnDeactivated();
            LanguageService.Instance.PropertyChanged -= Language_PropertyChanged;
            SessionLock.Stop();
            WindowService.Logout();
        }
    }
}
