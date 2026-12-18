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

        // يُمرَّر إلى الأمرين، فيمكن لأمر واحد أن يخدم عدة عدّادات (مثل التراويح والقيام)
        public static readonly DependencyProperty CommandParameterProperty =
            DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(Counter));

        public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

        public object Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public ICommand? IncreaseCommand { get => (ICommand?)GetValue(IncreaseCommandProperty); set => SetValue(IncreaseCommandProperty, value); }
        public ICommand? DecreaseCommand { get => (ICommand?)GetValue(DecreaseCommandProperty); set => SetValue(DecreaseCommandProperty, value); }

        public Counter()
        {
            InitializeComponent();
        }
    }
}
