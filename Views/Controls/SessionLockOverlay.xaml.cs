using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RamadanCompanion.ViewModels;

namespace RamadanCompanion.Views.Controls
{
    public partial class SessionLockOverlay : UserControl
    {
        public SessionLockOverlay()
        {
            InitializeComponent();
            IsVisibleChanged += OnIsVisibleChanged;
        }

        // عند ظهور القفل: المؤشر في حقل كلمة المرور مباشرة
        private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                PART_Password.Clear();
                Dispatcher.BeginInvoke(() => PART_Password.Focus(), System.Windows.Threading.DispatcherPriority.Input);
            }
        }

        private void Password_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is SessionLockViewModel vm && vm.UnlockCommand.CanExecute(null))
            {
                vm.UnlockCommand.Execute(null);
            }
        }
    }
}
