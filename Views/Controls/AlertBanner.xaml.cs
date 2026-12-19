using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RamadanCompanion.Views.Controls
{
    public partial class AlertBanner : UserControl
    {
        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(nameof(Message), typeof(string), typeof(AlertBanner), new PropertyMetadata(string.Empty, OnChanged));

        public static readonly DependencyProperty KindProperty =
            DependencyProperty.Register(nameof(Kind), typeof(string), typeof(AlertBanner), new PropertyMetadata("Warning", OnChanged));

        public static readonly DependencyProperty IconProperty =
            DependencyProperty.Register(nameof(Icon), typeof(Geometry), typeof(AlertBanner), new PropertyMetadata(null));

        public static readonly DependencyProperty ActionTextProperty =
            DependencyProperty.Register(nameof(ActionText), typeof(string), typeof(AlertBanner), new PropertyMetadata(string.Empty, OnChanged));

        public static readonly DependencyProperty ActionCommandProperty =
            DependencyProperty.Register(nameof(ActionCommand), typeof(ICommand), typeof(AlertBanner), new PropertyMetadata(null));

        public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
        public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
        public Geometry? Icon { get => (Geometry?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
        public string ActionText { get => (string)GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }
        public ICommand? ActionCommand { get => (ICommand?)GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

        public static readonly DependencyProperty ActionCommandParameterProperty =
            DependencyProperty.Register(nameof(ActionCommandParameter), typeof(object), typeof(AlertBanner), new PropertyMetadata(null));

        public object? ActionCommandParameter { get => GetValue(ActionCommandParameterProperty); set => SetValue(ActionCommandParameterProperty, value); }

        public AlertBanner()
        {
            InitializeComponent();
            Apply();
        }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((AlertBanner)d).Apply();

        private void Apply()
        {
            if (PART_Border is null)
            {
                return;
            }

            Visibility = string.IsNullOrWhiteSpace(Message) ? Visibility.Collapsed : Visibility.Visible;
            PART_Action.Visibility = string.IsNullOrWhiteSpace(ActionText) ? Visibility.Collapsed : Visibility.Visible;

            string kind = Kind is "Danger" or "Info" or "Success" ? Kind : "Warning";
            PART_Border.Style = (Style)FindResource($"Banner{kind}Border");
            PART_Icon.Stroke = (Brush)FindResource($"{kind}500Brush");
            PART_Action.Foreground = PART_Icon.Stroke;

            if (Icon is null)
            {
                SetCurrentValue(IconProperty, (Geometry)FindResource(kind == "Success" ? "IconCheckCircle" : "IconAlert"));
            }
        }
    }
}
