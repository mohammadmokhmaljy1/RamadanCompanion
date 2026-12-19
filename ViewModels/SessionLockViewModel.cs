using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Data;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // انتهاء الجلسة: إذا بقي التطبيق بلا استعمال 30 دقيقة نقفل النافذة ونطلب كلمة المرور من جديد
    public partial class SessionLockViewModel : ObservableObject
    {
        public static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(30);

        private readonly UserRepository _users = new();
        private readonly Action _logout;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
        private DateTime _lastInput = DateTime.Now;
        private bool _started;

        [ObservableProperty] private bool _isLocked;
        [ObservableProperty] private string _password = string.Empty;
        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(UnlockCommand))]
        private bool _isBusy;

        public SessionLockViewModel(Action logout)
        {
            _logout = logout;
            _timer.Tick += Timer_Tick;
        }

        public string UserName => SessionService.CurrentUser?.FullName ?? string.Empty;

        public string UserEmail => SessionService.CurrentUser?.Email ?? string.Empty;

        public void Start()
        {
            if (_started)
            {
                return;
            }

            _started = true;
            _lastInput = DateTime.Now;
            InputManager.Current.PreProcessInput += Input_PreProcess;
            _timer.Start();
        }

        public void Stop()
        {
            if (!_started)
            {
                return;
            }

            _started = false;
            InputManager.Current.PreProcessInput -= Input_PreProcess;
            _timer.Stop();
            IsLocked = false;
        }

        // أي حركة فأرة أو ضغطة مفتاح تعني أن المستخدم ما زال موجوداً
        private void Input_PreProcess(object sender, PreProcessInputEventArgs e)
        {
            if (!IsLocked && e.StagingItem.Input is MouseEventArgs or KeyboardEventArgs or TouchEventArgs)
            {
                _lastInput = DateTime.Now;
            }
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (!IsLocked && DateTime.Now - _lastInput >= IdleLimit)
            {
                Lock();
            }
        }

        public void Lock()
        {
            Password = string.Empty;
            ErrorMessage = string.Empty;
            OnPropertyChanged(nameof(UserName));
            OnPropertyChanged(nameof(UserEmail));
            IsLocked = true;
        }

        private bool CanUnlock() => !IsBusy;

        [RelayCommand(CanExecute = nameof(CanUnlock))]
        private async Task UnlockAsync()
        {
            ErrorMessage = string.Empty;

            if (string.IsNullOrEmpty(Password))
            {
                ErrorMessage = LanguageService.Get("SessionLock_PasswordRequired");
                return;
            }

            if (SessionService.CurrentUser is null)
            {
                SignInAgain();
                return;
            }

            IsBusy = true;
            try
            {
                // نقرأ الحساب من قاعدة البيانات من جديد: ربما غيّر كلمة المرور أو عطّل المشرف الحساب
                var user = await _users.GetByIdAsync(SessionService.CurrentUser.UserId);
                if (user is null || !user.IsActive)
                {
                    ErrorMessage = LanguageService.Get("Login_Disabled");
                    return;
                }

                if (!AuthService.VerifyPassword(Password, user.PasswordHash))
                {
                    ErrorMessage = LanguageService.Get("SessionLock_WrongPassword");
                    return;
                }

                Password = string.Empty;
                _lastInput = DateTime.Now;
                IsLocked = false;
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex, nameof(SessionLockViewModel));
                ErrorMessage = LanguageService.Get("Error_Database");
            }
            finally
            {
                IsBusy = false;
            }
        }

        // «تسجيل الدخول بحساب آخر»: إنهاء الجلسة والرجوع إلى شاشة الدخول
        [RelayCommand]
        private void SignInAgain()
        {
            Stop();
            _logout();
        }
    }
}
