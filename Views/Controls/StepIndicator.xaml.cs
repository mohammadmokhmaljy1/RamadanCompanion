using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RamadanCompanion.Views.Controls
{
    public partial class StepIndicator : UserControl
    {
        public static readonly DependencyProperty CurrentStepProperty =
            DependencyProperty.Register(nameof(CurrentStep), typeof(int), typeof(StepIndicator), new PropertyMetadata(1, OnChanged));

        public static readonly DependencyProperty Step1TextProperty =
            DependencyProperty.Register(nameof(Step1Text), typeof(string), typeof(StepIndicator), new PropertyMetadata("", OnChanged));

        public static readonly DependencyProperty Step2TextProperty =
            DependencyProperty.Register(nameof(Step2Text), typeof(string), typeof(StepIndicator), new PropertyMetadata("", OnChanged));

        public static readonly DependencyProperty Step3TextProperty =
            DependencyProperty.Register(nameof(Step3Text), typeof(string), typeof(StepIndicator), new PropertyMetadata("", OnChanged));

        public int CurrentStep { get => (int)GetValue(CurrentStepProperty); set => SetValue(CurrentStepProperty, value); }
        public string Step1Text { get => (string)GetValue(Step1TextProperty); set => SetValue(Step1TextProperty, value); }
        public string Step2Text { get => (string)GetValue(Step2TextProperty); set => SetValue(Step2TextProperty, value); }
        public string Step3Text { get => (string)GetValue(Step3TextProperty); set => SetValue(Step3TextProperty, value); }

        public StepIndicator()
        {
            InitializeComponent();
            Build();
        }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((StepIndicator)d).Build();

        private Brush R(string key) => (Brush)FindResource(key);

        private void Build()
        {
            if (PART_Panel is null)
            {
                return;
            }

            PART_Panel.Children.Clear();
            string[] texts = { Step1Text, Step2Text, Step3Text };

            for (int i = 1; i <= texts.Length; i++)
            {
                bool done = i < CurrentStep;
                bool current = i == CurrentStep;

                if (i > 1)
                {
                    PART_Panel.Children.Add(new Rectangle
                    {
                        Width = 40,
                        Height = 2,
                        Margin = new Thickness(12, 0, 12, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Fill = R(i <= CurrentStep ? "Primary500Brush" : "BorderStrongBrush")
                    });
                }

                var circle = new Border
                {
                    Width = 24,
                    Height = 24,
                    CornerRadius = new CornerRadius(12),
                    Background = R(done ? "Primary500Brush" : current ? "Gold500Brush" : "SurfaceHoverBrush"),
                    Margin = new Thickness(0, 0, 8, 0)
                };

                if (done)
                {
                    circle.Child = new Viewbox
                    {
                        Width = 12,
                        Height = 12,
                        Child = new Path
                        {
                            Data = (Geometry)FindResource("IconCheck"),
                            Stroke = R("TextOnPrimaryBrush"),
                            StrokeThickness = 3,
                            StrokeStartLineCap = PenLineCap.Round,
                            StrokeEndLineCap = PenLineCap.Round,
                            StrokeLineJoin = PenLineJoin.Round,
                            Width = 24,
                            Height = 24
                        }
                    };
                }
                else
                {
                    circle.Child = new TextBlock
                    {
                        Text = i.ToString(),
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = R(current ? "TextOnGoldBrush" : "TextMutedBrush")
                    };
                }

                var item = new StackPanel { Orientation = Orientation.Horizontal };
                item.Children.Add(circle);
                item.Children.Add(new TextBlock
                {
                    Text = texts[i - 1],
                    FontSize = 13,
                    FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = R(current ? "Gold400Brush" : done ? "TextPrimaryBrush" : "TextMutedBrush")
                });

                PART_Panel.Children.Add(item);
            }
        }
    }
}
