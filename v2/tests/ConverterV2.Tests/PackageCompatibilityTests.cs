using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.AspNetCore.SignalR.Client;
using OpenTK.Windowing.Desktop;
using OpenTK.Wpf;
using Svg;

namespace ConverterV2.Tests;

public sealed class PackageCompatibilityTests
{
    [Fact]
    public void OpenTK_and_GLWpfControl_versions_remain_paired()
    {
        Assert.Equal("4.9.4.0", typeof(GameWindow).Assembly.GetName().Version?.ToString());
        Assert.Equal("4.3.6.0", typeof(GLWpfControl).Assembly.GetName().Version?.ToString());
    }

    [Fact]
    public void Audited_runtime_assemblies_are_loaded()
    {
        Assert.Equal("3.4.0.0", typeof(SvgDocument).Assembly.GetName().Version?.ToString());
        Assert.Equal("8.4.0.0", typeof(ObservableObject).Assembly.GetName().Version?.ToString());
        Assert.Equal("10.0.16.0", typeof(HubConnection).Assembly.GetName().Version?.ToString());
    }
}
