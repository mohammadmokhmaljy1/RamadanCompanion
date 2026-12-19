using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // لغة في قائمة «لغة الواجهة»
    public record LanguageOption(string Code, string Name)
    {
        public override string ToString() => Name;
    }

    // الإعدادات بتبويبين: «الموقع والتذكيرات» و«الحساب»
    public partial class SettingsViewModel : PageViewModel
    {
        private readonly UserSettingsRepository _settingsRepository = new();
        private readonly ReminderTypeRepository _reminderTypes = new();
        private readonly NotificationSettingsRepository _notificationSettings = new();
        private readonly UserRepository _users = new();
        private readonly PrayerTimesService _prayerTimes = new();

        // أثناء تعبئة الحقول من القاعدة لا نريد أن يغيّر اختيار الدولة طريقة الحساب
        private bool _isFilling;
        private UserSetting? _saved;

        public override string Title => LanguageService.Get("Menu_Settings");

        public override string Subtitle => LanguageService.Get("Settings_Subtitle");

        [ObservableProperty] private bool _showAccount;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _successMessage = string.Empty;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _infoMessage = string.Empty;

        // ===== الموقع والمواقيت =====
        public IReadOnlyList<Country> Countries => Locations.Countries;
        public IReadOnlyList<CalculationMethod> Methods => Locations.Methods;

        [ObservableProperty] private Country _selectedCountry;
        [ObservableProperty] private ObservableCollection<City> _cities = new();
        [ObservableProperty] private City? _selectedCity;
        [ObservableProperty] private CalculationMethod _selectedMethod;
        [ObservableProperty] private int _hijriAdjustment;
        [ObservableProperty] private string _firstDayText = string.Empty;
        [ObservableProperty] private string _cacheText = string.Empty;
        [ObservableProperty] private bool _hasCache;
        [ObservableProperty] private bool _isRefetching;

        // ===== التذكيرات =====
        public ObservableCollection<ReminderItemViewModel> Reminders { get; } = new();

        [ObservableProperty] private bool _playSound = true;
        [ObservableProperty] private string _remindersBadge = string.Empty;

        // ===== الحساب =====
        public IReadOnlyList<LanguageOption> Languages { get; } = new[]
        {
            new LanguageOption(LanguageService.Arabic, "العربية"),
            new LanguageOption(LanguageService.English, "English")
        };

        [ObservableProperty] private string _fullName = string.Empty;
        [ObservableProperty] private string _email = string.Empty;
        [ObservableProperty] private LanguageOption? _selectedLanguage;
        [ObservableProperty] private string _nameError = string.Empty;
        [ObservableProperty] private string _emailError = string.Empty;
        [ObservableProperty] private string _profileName = string.Empty;
        [ObservableProperty] private string _initials = string.Empty;
        [ObservableProperty] private string _memberSince = string.Empty;

        [ObservableProperty] private string _currentPassword = string.Empty;
        [ObservableProperty] private string _newPassword = string.Empty;
        [ObservableProperty] private string _currentPasswordError = string.Empty;
        [ObservableProperty] private string _newPasswordError = string.Empty;

        [ObservableProperty] private bool _isLogoutOpen;

        public string PasswordHint => LanguageService.Format("Settings_PasswordHint", SignUpViewModel.MinPasswordLength);

        public string AppVersion
        {
            get
            {
                Version? version = Assembly.GetExecutingAssembly().GetName().Version;
                string text = version is null ? "1.0.0" : $"{version.Major}.{version.Minor}.{version.Build}";
                return $"{text} · WPF";
            }
        }

        public SettingsViewModel()
        {
            _selectedCountry = Locations.Countries[0];
            _selectedMethod = Locations.FindMethod(_selectedCountry.DefaultMethod);
        }

        public override void OnActivated()
        {
            SuccessMessage = string.Empty;
            ErrorMessage = string.Empty;
            InfoMessage = string.Empty;
            IsLogoutOpen = false;
            RefreshTitles();
            OnPropertyChanged(nameof(PasswordHint));
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            if (SessionService.CurrentUser is not User user)
            {
                return;
            }

            IsBusy = true;
            try
            {
                _saved = await _settingsRepository.GetAsync(user.UserId);
                FillLocation(_saved);

                var types = await _reminderTypes.GetAllAsync();
                var saved = await _notificationSettings.GetForUserAsync(user.UserId);
                FillReminders(types.Select(t => new ReminderItemViewModel(t, saved.FirstOrDefault(s => s.ReminderTypeId == t.ReminderTypeId))));
                PlaySound = Reminders.Count == 0 || Reminders.Any(r => r.PlaySound);

                FillAccount(user);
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

        private void FillLocation(UserSetting? settings)
        {
            _isFilling = true;
            try
            {
                Country country = Locations.FindCountry(settings?.Country) ?? Locations.Countries[0];
                SelectedCountry = country;
                Cities = new ObservableCollection<City>(country.Cities);
                SelectedCity = Cities.FirstOrDefault(c => c.NameEn == settings?.City) ?? Cities.FirstOrDefault();
                SelectedMethod = Locations.FindMethod(settings?.CalculationMethod ?? country.DefaultMethod);
                HijriAdjustment = settings?.HijriAdjustment ?? 0;
            }
            finally
            {
                _isFilling = false;
            }

            UpdateFirstDay();
            UpdateCacheText();
        }

        private void FillReminders(IEnumerable<ReminderItemViewModel> items)
        {
            foreach (var old in Reminders)
            {
                old.PropertyChanged -= Reminder_PropertyChanged;
            }

            Reminders.Clear();
            foreach (var item in items)
            {
                item.PropertyChanged += Reminder_PropertyChanged;
                Reminders.Add(item);
            }

            UpdateRemindersBadge();
        }

        private void Reminder_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ReminderItemViewModel.IsEnabled))
            {
                UpdateRemindersBadge();
            }
        }

        private void UpdateRemindersBadge() =>
            RemindersBadge = LanguageService.Format("Settings_RemindersBadge", Reminders.Count(r => r.IsEnabled), Reminders.Count);

        private void FillAccount(User user)
        {
            FullName = user.FullName;
            Email = user.Email;
            ProfileName = user.FullName;
            string name = user.FullName.Trim();
            Initials = name.Length <= 2 ? name : name[..2];
            SelectedLanguage = Languages.First(l => l.Code == LanguageService.Instance.CurrentLanguage);
            MemberSince = LanguageService.Format("Settings_MemberSince", ShortDate(user.CreatedAt));
            NameError = string.Empty;
            EmailError = string.Empty;
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            CurrentPasswordError = string.Empty;
            NewPasswordError = string.Empty;
        }

        private static string ShortDate(DateTime date)
        {
            var culture = LanguageService.Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            culture.DateTimeFormat.Calendar = new GregorianCalendar();
            return date.ToString("d MMMM yyyy", culture);
        }

        // ---------- الموقع ----------
        partial void OnSelectedCountryChanged(Country value)
        {
            if (_isFilling)
            {
                return;
            }

            SelectedMethod = Locations.FindMethod(value.DefaultMethod);
            Cities = new ObservableCollection<City>(value.Cities);
            SelectedCity = Cities.FirstOrDefault();
        }

        partial void OnHijriAdjustmentChanged(int value) => UpdateFirstDay();

        partial void OnIsRefetchingChanged(bool value)
        {
            if (value)
            {
                CacheText = LanguageService.Get("Settings_Refetching");
            }
        }

        [RelayCommand]
        private void IncreaseAdjustment()
        {
            if (HijriAdjustment < 1)
            {
                HijriAdjustment++;
            }
        }

        [RelayCommand]
        private void DecreaseAdjustment()
        {
            if (HijriAdjustment > -1)
            {
                HijriAdjustment--;
            }
        }

        // «اليوم الأول من رمضان: الاثنين 8 فبراير 2027» حسب التعديل المختار
        private void UpdateFirstDay()
        {
            RamadanSeason? season = AppState.Instance.Season;
            FirstDayText = season is null
                ? string.Empty
                : LanguageService.Format("Settings_FirstDay", LanguageService.LongDate(RamadanCalendarService.FirstFastingDay(season, HijriAdjustment)));
        }

        // «مواقيت فبراير ومارس محفوظة · آخر جلب 1 فبراير»
        private void UpdateCacheText()
        {
            var summary = _saved is null ? null : PrayerTimesCache.Summary(PrayerLocation.From(_saved));
            HasCache = summary is not null;
            if (summary is not { } s)
            {
                CacheText = LanguageService.Get("Settings_CacheEmpty");
                return;
            }

            var culture = LanguageService.Instance.IsArabic ? new CultureInfo("ar-EG") : new CultureInfo("en-US");
            culture.DateTimeFormat.Calendar = new GregorianCalendar();
            string updated = s.UpdatedAt.ToString("d MMMM", culture);

            bool sameMonth = s.First.Year == s.Last.Year && s.First.Month == s.Last.Month;
            CacheText = sameMonth
                ? LanguageService.Format("Settings_CacheOne", LanguageService.MonthName(s.First), updated)
                : LanguageService.Format("Settings_CacheTwo", LanguageService.MonthName(s.First), LanguageService.MonthName(s.Last), updated);
        }

        // إعادة جلب مواقيت الشهر الحالي وشهر رمضان للموقع المحفوظ
        [RelayCommand]
        private async Task RefetchAsync()
        {
            if (_saved is null)
            {
                return;
            }

            ClearMessages();
            IsRefetching = true;
            try
            {
                await FetchForLocationAsync(PrayerLocation.From(_saved));
                SuccessMessage = LanguageService.Get("Settings_Refetched");
            }
            catch (PrayerTimesException ex)
            {
                ErrorMessage = ex.IsConnectionError ? LanguageService.Get("Settings_RefetchOffline") : ex.Message;
            }
            finally
            {
                IsRefetching = false;
                UpdateCacheText();
            }
        }

        private async Task FetchForLocationAsync(PrayerLocation location)
        {
            DateTime today = DateTime.Today;
            DateTime monthStart = new(today.Year, today.Month, 1);
            await _prayerTimes.GetRangeAsync(monthStart, DateTime.DaysInMonth(today.Year, today.Month), location, forceRefresh: true);

            if (AppState.Instance.Season is RamadanSeason season && season.StartDate.AddDays(season.DaysCount) > today)
            {
                await _prayerTimes.GetRangeAsync(season.StartDate.AddDays(-1), season.DaysCount + 1, location, forceRefresh: true);
            }

            await AppState.Instance.LoadAsync();
        }

        // ---------- الحفظ ----------
        [RelayCommand]
        private async Task SaveAsync()
        {
            if (SessionService.CurrentUser is not User user || SelectedCity is null)
            {
                return;
            }

            ClearMessages();
            IsBusy = true;
            try
            {
                var settings = new UserSetting
                {
                    UserId = user.UserId,
                    Country = SelectedCountry.NameEn,
                    City = SelectedCity.NameEn,
                    CalculationMethod = (byte)SelectedMethod.Id,
                    HijriAdjustment = (short)HijriAdjustment
                };

                bool locationChanged = _saved is null
                    || !PrayerLocation.From(_saved).SameAs(PrayerLocation.From(settings));

                await _settingsRepository.SaveAsync(settings);
                _saved = settings;

                foreach (var reminder in Reminders)
                {
                    reminder.PlaySound = PlaySound;
                }

                await _notificationSettings.SaveAllAsync(user.UserId, Reminders.Select(r => r.ToSetting(user.UserId)));
                ReminderScheduler.Invalidate();

                SuccessMessage = LanguageService.Get("Settings_Saved");

                // المدينة أو طريقة الحساب تغيّرت: المواقيت المحفوظة لم تعد صالحة
                if (locationChanged)
                {
                    PrayerTimesCache.Clear();
                    IsRefetching = true;
                    try
                    {
                        await FetchForLocationAsync(PrayerLocation.From(settings));
                    }
                    catch (PrayerTimesException)
                    {
                        await AppState.Instance.LoadAsync();
                        InfoMessage = LanguageService.Get("Settings_SavedNoTimes");
                    }
                    finally
                    {
                        IsRefetching = false;
                    }
                }
            }
            catch (Exception)
            {
                ErrorMessage = LanguageService.Get("Error_Database");
            }
            finally
            {
                IsBusy = false;
                UpdateCacheText();
            }
        }

        // يعيد التذكيرات وطريقة الحساب والتعديل إلى القيم الافتراضية (لا تُحفظ حتى «حفظ الإعدادات»)
        [RelayCommand]
        private void RestoreDefaults()
        {
            ClearMessages();
            SelectedMethod = Locations.FindMethod(SelectedCountry.DefaultMethod);
            HijriAdjustment = 0;
            FillReminders(Reminders.Select(r => new ReminderItemViewModel(r.Type)).ToList());
            PlaySound = Reminders.Count == 0 || Reminders.Any(r => r.PlaySound);
            InfoMessage = LanguageService.Get("Settings_DefaultsRestored");
        }

        // ---------- الحساب ----------
        [RelayCommand]
        private async Task SaveProfileAsync()
        {
            if (SessionService.CurrentUser is not User user)
            {
                return;
            }

            ClearMessages();
            string name = FullName.Trim();
            string email = AuthService.NormalizeEmail(Email);
            NameError = name.Length == 0 ? LanguageService.Get("Val_NameRequired") : string.Empty;
            EmailError = email.Length == 0 ? LanguageService.Get("Val_EmailRequired")
                : !SignUpViewModel.EmailRegex.IsMatch(email) ? LanguageService.Get("Val_EmailInvalid")
                : string.Empty;

            if (NameError.Length > 0 || EmailError.Length > 0)
            {
                return;
            }

            string language = SelectedLanguage?.Code ?? LanguageService.Instance.CurrentLanguage;
            IsBusy = true;
            try
            {
                if (await _users.EmailTakenAsync(email, user.UserId))
                {
                    EmailError = LanguageService.Get("SignUp_EmailExists");
                    return;
                }

                await _users.UpdateProfileAsync(user.UserId, name, email, language);
                user.FullName = name;
                user.Email = email;
                user.PreferredLanguage = language;
                SessionService.UpdateCurrentUser(user);

                if (language != LanguageService.Instance.CurrentLanguage)
                {
                    // النافذة الرئيسية تستمع لتغيير اللغة وتعيد تحميل هذه الشاشة
                    LanguageService.Instance.SetLanguage(language);
                }
                else
                {
                    FillAccount(user);
                }

                SuccessMessage = LanguageService.Get("Settings_ProfileSaved");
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

        [RelayCommand]
        private async Task ChangePasswordAsync()
        {
            if (SessionService.CurrentUser is not User user)
            {
                return;
            }

            ClearMessages();
            CurrentPasswordError = CurrentPassword.Length == 0 ? LanguageService.Get("Settings_CurrentPasswordRequired") : string.Empty;
            NewPasswordError = NewPassword.Length < SignUpViewModel.MinPasswordLength
                ? LanguageService.Format("Val_PasswordMin", SignUpViewModel.MinPasswordLength)
                : NewPassword == CurrentPassword ? LanguageService.Get("Settings_PasswordSame")
                : string.Empty;

            if (CurrentPasswordError.Length > 0 || NewPasswordError.Length > 0)
            {
                return;
            }

            IsBusy = true;
            try
            {
                // نقرأ الـ Hash من القاعدة (قد يكون تغيّر من جهاز آخر)
                User? fresh = await _users.GetByIdAsync(user.UserId);
                if (fresh is null || !AuthService.VerifyPassword(CurrentPassword, fresh.PasswordHash))
                {
                    CurrentPasswordError = LanguageService.Get("Settings_CurrentPasswordWrong");
                    return;
                }

                string hash = AuthService.HashPassword(NewPassword);
                await _users.UpdatePasswordAsync(user.UserId, hash);
                user.PasswordHash = hash;
                CurrentPassword = string.Empty;
                NewPassword = string.Empty;
                SuccessMessage = LanguageService.Get("Settings_PasswordChanged");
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

        // ---------- تسجيل الخروج ----------
        [RelayCommand]
        private void AskLogout() => IsLogoutOpen = true;

        [RelayCommand]
        private void CancelLogout() => IsLogoutOpen = false;

        private void ClearMessages()
        {
            SuccessMessage = string.Empty;
            ErrorMessage = string.Empty;
            InfoMessage = string.Empty;
        }
    }
}
