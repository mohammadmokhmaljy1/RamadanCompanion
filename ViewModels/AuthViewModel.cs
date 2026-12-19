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

        public void ShowSignUp() => CurrentViewModel = new SignUpViewModel(this);

        public void ShowLogin(string? email = null) => CurrentViewModel = new LoginViewModel(this, email);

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
