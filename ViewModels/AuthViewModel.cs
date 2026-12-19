using CommunityToolkit.Mvvm.ComponentModel;
using RamadanCompanion.Models;
using RamadanCompanion.Services;

namespace RamadanCompanion.ViewModels
{
    // ViewModel نافذة الدخول: يبدّل بين شاشة إنشاء الحساب وشاشة تسجيل الدخول
    public partial class AuthViewModel : ObservableObject
    {
        [ObservableProperty]
        private object? _currentViewModel;

        public AuthViewModel()
        {
            ShowLogin();
        }

        public void ShowSignUp()
        {
            IsAdminLogin = false;
            CurrentViewModel = new SignUpViewModel(this);
        }

        // شاشة دخول المشرفين تأخذ النافذة كاملة (بدون اللوحة الزخرفية)
        [ObservableProperty]
        private bool _isAdminLogin;

        public void ShowLogin(string? email = null)
        {
            IsAdminLogin = false;
            CurrentViewModel = new LoginViewModel(this, email);
        }

        public void ShowAdminLogin()
        {
            IsAdminLogin = true;
            CurrentViewModel = new LoginViewModel(this, adminOnly: true);
        }

        // بعد إنشاء الحساب ندخل المستخدم مباشرة ونكمل إلى الإعداد الأولي
        public async Task OnSignedUpAsync(User user)
        {
            SessionService.Start(user, remember: true);
            await WindowService.ShowHomeForCurrentUserAsync();
        }

        public async Task OnLoggedInAsync(User user, bool remember)
        {
            SessionService.Start(user, remember);
            await WindowService.ShowHomeForCurrentUserAsync();
        }
    }
}
