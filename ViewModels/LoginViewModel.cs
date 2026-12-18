using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.SqlClient;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class LoginViewModel : ObservableObject
    {
        private readonly AuthViewModel _shell;
        private readonly AuthService _auth = new();

        [ObservableProperty] private string _email = string.Empty;
        [ObservableProperty] private string _password = string.Empty;
        [ObservableProperty] private bool _rememberMe = true;

        [ObservableProperty] private string _errorMessage = string.Empty;
        [ObservableProperty] private string _infoMessage = string.Empty;

        // حالة «لا يوجد اتصال» من Figma: قاعدة البيانات غير متاحة
        [ObservableProperty] private string _connectionError = string.Empty;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
        private bool _isBusy;

        // دخول المشرفين: نفس المنطق، لكن يُرفض أي حساب ليس Admin
        public bool AdminOnly { get; }

        public LoginViewModel(AuthViewModel shell, string? email = null, bool adminOnly = false)
        {
            _shell = shell;
            _email = email ?? string.Empty;
            AdminOnly = adminOnly;
        }

        partial void OnEmailChanged(string value) => ErrorMessage = string.Empty;
        partial void OnPasswordChanged(string value) => ErrorMessage = string.Empty;

        private bool CanLogin() => !IsBusy;

        [RelayCommand(CanExecute = nameof(CanLogin))]
        private async Task LoginAsync()
        {
            ErrorMessage = string.Empty;
            InfoMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrEmpty(Password))
            {
                ErrorMessage = LanguageService.Get("Login_Required");
                return;
            }

            IsBusy = true;
            try
            {
                var (result, user) = await _auth.LoginAsync(Email, Password);
                ConnectionError = string.Empty;

                switch (result)
                {
                    case LoginResult.InvalidCredentials:
                        ErrorMessage = LanguageService.Get("Login_Invalid");
                        break;
                    case LoginResult.Disabled:
                        ErrorMessage = LanguageService.Get("Login_Disabled");
                        break;
                    default:
                        if (AdminOnly && user!.Role != "Admin")
                        {
                            ErrorMessage = LanguageService.Get("Login_NotAdmin");
                            break;
                        }

                        await _shell.OnLoggedInAsync(user!, RememberMe && !AdminOnly);
                        break;
                }
            }
            catch (SqlException)
            {
                ConnectionError = LanguageService.Get("Login_NoConnection");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private void ForgotPassword() => InfoMessage = LanguageService.Get("Login_ForgotInfo");

        [RelayCommand]
        private void GoToSignUp() => _shell.ShowSignUp();

        [RelayCommand]
        private void GoToAdminLogin() => _shell.ShowAdminLogin();

        [RelayCommand]
        private void GoToUserLogin() => _shell.ShowLogin();
    }
}
