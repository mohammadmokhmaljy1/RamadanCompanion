using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RamadanCompanion.Views.Controls
{
    public partial class Counter : UserControl
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(object), typeof(Counter), new PropertyMetadata(0));

        public static readonly DependencyProperty IncreaseCommandProperty =
            DependencyProperty.Register(nameof(IncreaseCommand), typeof(ICommand), typeof(Counter));

        public static readonly DependencyProperty DecreaseCommandProperty =
            DependencyProperty.Register(nameof(DecreaseCommand), typeof(ICommand), typeof(Counter));

        public object Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public ICommand? IncreaseCommand { get => (ICommand?)GetValue(IncreaseCommandProperty); set => SetValue(IncreaseCommandProperty, value); }
        public ICommand? DecreaseCommand { get => (ICommand?)GetValue(DecreaseCommandProperty); set => SetValue(DecreaseCommandProperty, value); }

        public Counter()
        {
            InitializeComponent();
        }
    }
}
