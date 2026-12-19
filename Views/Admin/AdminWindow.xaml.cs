using System.Windows;
using RamadanCompanion.ViewModels;

namespace RamadanCompanion.Views.Admin
{
    // نافذة المشرف (تُفتح فقط لحساب Role = 'Admin'، انظر WindowService.ShowAdmin)
    public partial class AdminWindow : Window
    {
        public AdminWindow()
        {
            InitializeComponent();
            DataContext = new AdminViewModel();
            Loaded += (_, _) => FitToWorkArea();
        }

        private void FitToWorkArea()
        {
            Rect workArea = SystemParameters.WorkArea;

            if (Width > workArea.Width)
            {
                Width = Math.Max(MinWidth, workArea.Width - 40);
            }

            if (Height > workArea.Height)
            {
                Height = Math.Max(MinHeight, workArea.Height - 40);
            }

            Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
            Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);
        }
    }
}
