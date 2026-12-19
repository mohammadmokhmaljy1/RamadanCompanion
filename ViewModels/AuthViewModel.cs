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
            ShowSignUp();
        }

        public void ShowSignUp() => CurrentViewModel = new SignUpViewModel(this);

        public void ShowLogin(string? email = null)
        {
            // شاشة تسجيل الدخول تُضاف في المهمة 19
            ShowSignUp();
        }

        public Task OnSignedUpAsync(User user)
        {
            WindowService.ShowMain();
            return Task.CompletedTask;
        }
    }
}
