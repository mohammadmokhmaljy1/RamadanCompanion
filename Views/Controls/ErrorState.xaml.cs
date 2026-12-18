using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RamadanCompanion.Services;

namespace RamadanCompanion.Views.Controls
{
    public partial class ErrorState : UserControl
    {
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(nameof(Message), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty IconProperty =
            DependencyProperty.Register(nameof(Icon), typeof(Geometry), typeof(ErrorState), new PropertyMetadata(null));

        public static readonly DependencyProperty RetryTextProperty =
            DependencyProperty.Register(nameof(RetryText), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty RetryCommandProperty =
            DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(ErrorState), new PropertyMetadata(null));

        public static readonly DependencyProperty SecondaryTextProperty =
            DependencyProperty.Register(nameof(SecondaryText), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty, OnChanged));

        public static readonly DependencyProperty SecondaryCommandProperty =
            DependencyProperty.Register(nameof(SecondaryCommand), typeof(ICommand), typeof(ErrorState), new PropertyMetadata(null));

        public static readonly DependencyProperty CodeProperty =
            DependencyProperty.Register(nameof(Code), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty, OnChanged));

        private static readonly DependencyPropertyKey CodeTextPropertyKey =
            DependencyProperty.RegisterReadOnly(nameof(CodeText), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty CodeTextProperty = CodeTextPropertyKey.DependencyProperty;

        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
        public Geometry? Icon { get => (Geometry?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
        public string RetryText { get => (string)GetValue(RetryTextProperty); set => SetValue(RetryTextProperty, value); }
        public ICommand? RetryCommand { get => (ICommand?)GetValue(RetryCommandProperty); set => SetValue(RetryCommandProperty, value); }
        public string SecondaryText { get => (string)GetValue(SecondaryTextProperty); set => SetValue(SecondaryTextProperty, value); }
        public ICommand? SecondaryCommand { get => (ICommand?)GetValue(SecondaryCommandProperty); set => SetValue(SecondaryCommandProperty, value); }
        public string Code { get => (string)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }
        public string CodeText => (string)GetValue(CodeTextProperty);

        public ErrorState()
        {
            InitializeComponent();
            Icon ??= TryFindResource("IconDatabase") as Geometry;
            Apply();
        }

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((ErrorState)d).Apply();

        private void Apply()
        {
            if (PART_Secondary is null)
            {
                return;
            }

            PART_Secondary.Visibility = string.IsNullOrWhiteSpace(SecondaryText) ? Visibility.Collapsed : Visibility.Visible;
            PART_Code.Visibility = string.IsNullOrWhiteSpace(Code) ? Visibility.Collapsed : Visibility.Visible;
            SetValue(CodeTextPropertyKey, string.IsNullOrWhiteSpace(Code) ? string.Empty : LanguageService.Format("ErrorState_Code", Code));
        }
    }
}
