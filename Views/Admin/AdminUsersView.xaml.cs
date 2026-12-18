using System.Windows.Controls;
using System.Windows.Input;
using RamadanCompanion.ViewModels;

namespace RamadanCompanion.Views.Admin
{
    public partial class AdminUsersView : UserControl
    {
        public AdminUsersView()
        {
            InitializeComponent();
        }

        // الضغط المزدوج على مستخدم يفتح تفاصيله
        private void UsersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (UsersGrid.SelectedItem is AdminUserRow row && DataContext is AdminUsersViewModel vm)
            {
                vm.OpenDetailsCommand.Execute(row);
            }
        }
    }
}
