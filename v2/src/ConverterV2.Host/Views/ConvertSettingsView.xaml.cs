using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace ConverterV2.Host.Views;

public partial class ConvertSettingsView : UserControl
{
    public static readonly DependencyProperty GroupsProperty =
        DependencyProperty.Register(
            nameof(Groups),
            typeof(IEnumerable),
            typeof(ConvertSettingsView));

    public static readonly DependencyProperty ShowHeaderProperty =
        DependencyProperty.Register(
            nameof(ShowHeader),
            typeof(bool),
            typeof(ConvertSettingsView),
            new PropertyMetadata(true));

    public ConvertSettingsView()
    {
        InitializeComponent();
    }

    public IEnumerable? Groups
    {
        get => (IEnumerable?)GetValue(GroupsProperty);
        set => SetValue(GroupsProperty, value);
    }

    public bool ShowHeader
    {
        get => (bool)GetValue(ShowHeaderProperty);
        set => SetValue(ShowHeaderProperty, value);
    }
}
