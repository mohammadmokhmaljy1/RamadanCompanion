using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    public partial class SignUpViewModel : ObservableObject
    {
        internal static readonly Regex EmailRegex =
            new(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public const int MinPasswordLength = 8;

        private readonly AuthViewModel _shell;
        private readonly AuthService _auth = new();

        [ObservableProperty] private string _fullName = string.Empty;
        [ObservableProperty] private string _email = string.Empty;
        [ObservableProperty] private string _password = string.Empty;
        [ObservableProperty] private string _confirmPassword = string.Empty;

        [ObservableProperty] private string _fullNameError = string.Empty;
        [ObservableProperty] private string _emailError = string.Empty;
        [ObservableProperty] private string _passwordError = string.Empty;
        [ObservableProperty] private string _confirmPasswordError = string.Empty;

        // حالة «البريد مسجّل مسبقاً» من Figma
        [ObservableProperty] private bool _emailExists;
        [ObservableProperty] private string _generalError = string.Empty;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SignUpCommand))]
        private bool _isBusy;

        public SignUpViewModel(AuthViewModel shell)
        {
            _shell = shell;
        }

        partial void OnEmailChanged(string value)
        {
            EmailExists = false;
            EmailError = string.Empty;
        }

        partial void OnFullNameChanged(string value) => FullNameError = string.Empty;
        partial void OnPasswordChanged(string value) => PasswordError = string.Empty;
        partial void OnConfirmPasswordChanged(string value) => ConfirmPasswordError = string.Empty;

        private bool Validate()
        {
            FullNameError = string.IsNullOrWhiteSpace(FullName) ? LanguageService.Get("Val_NameRequired") : string.Empty;

            if (string.IsNullOrWhiteSpace(Email))
            {
                EmailError = LanguageService.Get("Val_EmailRequired");
            }
            else if (!EmailRegex.IsMatch(Email.Trim()))
            {
                EmailError = LanguageService.Get("Val_EmailInvalid");
            }
            else
            {
                EmailError = string.Empty;
            }

            PasswordError = Password.Length < MinPasswordLength
                ? LanguageService.Format("Val_PasswordMin", MinPasswordLength)
                : string.Empty;

            ConfirmPasswordError = ConfirmPassword != Password || ConfirmPassword.Length == 0
                ? LanguageService.Get("Val_PasswordMismatch")
                : string.Empty;

            return FullNameError.Length == 0 && EmailError.Length == 0
                && PasswordError.Length == 0 && ConfirmPasswordError.Length == 0;
        }

        private bool CanSignUp() => !IsBusy;

        [RelayCommand(CanExecute = nameof(CanSignUp))]
        private async Task SignUpAsync()
        {
            GeneralError = string.Empty;
            EmailExists = false;

            if (!Validate())
            {
                return;
            }

            IsBusy = true;
            try
            {
                var (result, user) = await _auth.SignUpAsync(FullName, Email, Password);

                if (result == SignUpResult.EmailExists)
                {
                    EmailExists = true;
                    EmailError = LanguageService.Get("SignUp_EmailExists");
                    return;
                }

                await _shell.OnSignedUpAsync(user!);
            }
            catch (Exception)
            {
                GeneralError = LanguageService.Get("Error_Database");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private void GoToLogin() => _shell.ShowLogin(EmailExists ? AuthService.NormalizeEmail(Email) : null);
    }
}
