using System.IO;
using System.Xml.Linq;

namespace ConverterV2.Tests;

public sealed class DeviceServiceActionsLayoutTests
{
    [Fact]
    public void Service_actions_expose_both_guarded_commissioning_macros()
    {
        var document = XDocument.Load(
            Path.Combine(
                RepositoryPaths.Root,
                "v2",
                "src",
                "ConverterV2.Host",
                "MainWindow.xaml"));
        XNamespace presentation =
            "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var heading = document
            .Descendants(presentation + "TextBlock")
            .Single(element =>
                (string?)element.Attribute("Text") == "SERVICE ACTIONS");
        var card = heading
            .Ancestors(presentation + "Border")
            .First(element =>
                (string?)element.Attribute("Style") ==
                "{StaticResource CardBorderStyle}");
        var buttons = card.Descendants(presentation + "Button").ToArray();

        Assert.Collection(
            buttons,
            home =>
            {
                Assert.Equal(
                    "{Binding HomeAndRegisterCommand}",
                    (string?)home.Attribute("Command"));
                Assert.Equal(
                    "Home & Register (G65 P113)",
                    (string?)home.Attribute("Content"));
            },
            park =>
            {
                Assert.Equal(
                    "{Binding PenUpAndParkCommand}",
                    (string?)park.Attribute("Command"));
                Assert.Equal(
                    "Pen Up & Park (G65 P116)",
                    (string?)park.Attribute("Content"));
            });
    }
}
