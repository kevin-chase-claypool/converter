using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ConverterV2.Host.Controls;

public partial class SplitActionMenu : UserControl
{
    public static readonly DependencyProperty PrimaryLabelProperty =
        DependencyProperty.Register(
            nameof(PrimaryLabel),
            typeof(string),
            typeof(SplitActionMenu),
            new PropertyMetadata("Action"));

    public static readonly DependencyProperty PrimaryCommandProperty =
        DependencyProperty.Register(
            nameof(PrimaryCommand),
            typeof(ICommand),
            typeof(SplitActionMenu));

    public static readonly DependencyProperty PrimaryToolTipProperty =
        DependencyProperty.Register(
            nameof(PrimaryToolTip),
            typeof(string),
            typeof(SplitActionMenu),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SecondaryLabelProperty =
        DependencyProperty.Register(
            nameof(SecondaryLabel),
            typeof(string),
            typeof(SplitActionMenu),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SecondaryCommandProperty =
        DependencyProperty.Register(
            nameof(SecondaryCommand),
            typeof(ICommand),
            typeof(SplitActionMenu));

    public static readonly DependencyProperty SecondaryToolTipProperty =
        DependencyProperty.Register(
            nameof(SecondaryToolTip),
            typeof(string),
            typeof(SplitActionMenu),
            new PropertyMetadata(string.Empty));

    public SplitActionMenu()
    {
        InitializeComponent();
        ActionPopup.DataContext = this;
    }

    public string PrimaryLabel
    {
        get => (string)GetValue(PrimaryLabelProperty);
        set => SetValue(PrimaryLabelProperty, value);
    }

    public ICommand? PrimaryCommand
    {
        get => (ICommand?)GetValue(PrimaryCommandProperty);
        set => SetValue(PrimaryCommandProperty, value);
    }

    public string PrimaryToolTip
    {
        get => (string)GetValue(PrimaryToolTipProperty);
        set => SetValue(PrimaryToolTipProperty, value);
    }

    public string SecondaryLabel
    {
        get => (string)GetValue(SecondaryLabelProperty);
        set => SetValue(SecondaryLabelProperty, value);
    }

    public ICommand? SecondaryCommand
    {
        get => (ICommand?)GetValue(SecondaryCommandProperty);
        set => SetValue(SecondaryCommandProperty, value);
    }

    public string SecondaryToolTip
    {
        get => (string)GetValue(SecondaryToolTipProperty);
        set => SetValue(SecondaryToolTipProperty, value);
    }

    private void ActionToggle_Click(
        object sender,
        RoutedEventArgs e)
    {
        ActionPopup.IsOpen = ActionToggle.IsChecked == true;
    }

    private void MenuItem_Click(
        object sender,
        RoutedEventArgs e)
    {
        // Let Button finish command dispatch before the popup visual tree is
        // detached; closing synchronously from Click can suppress the command.
        Dispatcher.BeginInvoke(
            new Action(() => ActionPopup.IsOpen = false));
    }

    private void ActionPopup_Closed(
        object? sender,
        EventArgs e)
    {
        ActionToggle.IsChecked = false;
    }
}
