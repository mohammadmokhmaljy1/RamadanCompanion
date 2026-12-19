using System.Windows;
using RamadanCompanion.ViewModels;

namespace RamadanCompanion.Views
{
    public partial class OnboardingWindow : Window
    {
        public OnboardingWindow()
        {
            InitializeComponent();
            DataContext = new OnboardingViewModel();
        }
    }
}
