using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace RamadanCompanion.Views
{
    /// <summary>
    /// Interaction logic for SplashWindow.xaml
    /// </summary>
    public partial class SplashWindow : Window
    {

        private Storyboard? _loadingStoryboard;
        public SplashWindow()
        {
                 

        InitializeComponent();
        Loaded += SplashWindow_Loaded;
        }
        private void SplashWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var workArea = SystemParameters.WorkArea;

            if (Width > workArea.Width)
                Width = Math.Max(MinWidth, workArea.Width - 40);

            if (Height > workArea.Height)
                Height = Math.Max(MinHeight, workArea.Height - 40);

            Left = workArea.Left + Math.Max(0, (workArea.Width - Width) / 2);
            Top = workArea.Top + Math.Max(0, (workArea.Height - Height) / 2);
        }

        public void StartLoadingAnimation()
        {
            PART_ProgressFill.Width = 0;

            var animation = new DoubleAnimation
            {
                From = 0,
                To = 240,
                Duration = TimeSpan.FromMilliseconds(1200),
                AutoReverse = false,
                RepeatBehavior = new RepeatBehavior(1),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            Storyboard.SetTarget(animation, PART_ProgressFill);
            Storyboard.SetTargetProperty(animation, new PropertyPath(FrameworkElement.WidthProperty));

            _loadingStoryboard = new Storyboard();
            _loadingStoryboard.Children.Add(animation);
            _loadingStoryboard.Begin(this, true);
        }

        public async Task CompleteLoadingAnimationAsync()
        {
            // نقرأ العرض الحالي قبل إيقاف الحركة، لأن Stop يعيد العرض إلى 0 فيقفز الشريط إلى البداية
            double current = PART_ProgressFill.ActualWidth;
            if (current >= 239)
                return;

            _loadingStoryboard?.Stop(this);

            var finishAnimation = new DoubleAnimation
            {
                From = current,
                To = 240,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };

            PART_ProgressFill.BeginAnimation(FrameworkElement.WidthProperty, finishAnimation);
            await Task.Delay(210);
        }
    }
}
