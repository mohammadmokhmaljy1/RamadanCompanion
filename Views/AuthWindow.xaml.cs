using System.Windows;
using RamadanCompanion.Services;
using RamadanCompanion.ViewModels;

namespace RamadanCompanion.Views
{
    public partial class AuthWindow : Window
    {
        public AuthWindow()
        {
            InitializeComponent();
            DataContext = new AuthViewModel();
        }

        private void LanguageButton_Click(object sender, RoutedEventArgs e)
        {
            LanguageService.Instance.Toggle();
        }
    }
}
