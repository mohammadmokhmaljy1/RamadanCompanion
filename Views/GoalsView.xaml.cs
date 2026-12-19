using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace RamadanCompanion.Views
{
    public partial class GoalsView : UserControl
    {
        public GoalsView()
        {
            InitializeComponent();
        }

        // زر «…» يفتح قائمة الإجراءات تحته. القائمة ليست في الشجرة المرئية،
        // فنعطيها GoalsViewModel في Tag لتصل إلى أوامره، ويبقى الهدف هو الـ DataContext
        private void MoreButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { ContextMenu: ContextMenu menu } button)
            {
                menu.Tag = DataContext;
                menu.DataContext = button.DataContext;
                menu.PlacementTarget = button;
                menu.Placement = PlacementMode.Bottom;
                menu.IsOpen = true;
            }
        }
    }
}
