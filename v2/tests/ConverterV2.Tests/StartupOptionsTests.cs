using ConverterV2.Host;

namespace ConverterV2.Tests;

public sealed class StartupOptionsTests
{
    [Fact]
    public void Environment_configures_tailnet_device_and_sender_urls()
    {
        var environment = new Dictionary<string, string?>
        {
            ["CONVERTER_V2_DEVICE_URL"] =
                "https://rpi4-hmi.tail9c7564.ts.net/",
            ["CONVERTER_V2_SENDER_URL"] =
                "https://rpi4-hmi.tail9c7564.ts.net:8443",
            ["CONVERTER_V2_SENDER_PROFILE_ID"] = "plotter-profile",
        };

        var options = StartupOptions.Parse(
            ["--fixture", FixturePaths.Svg("sample.svg")],
            AppContext.BaseDirectory,
            environment);

        Assert.Equal(
            "https://rpi4-hmi.tail9c7564.ts.net/",
            options.DeviceUrl);
        Assert.Equal(
            "https://rpi4-hmi.tail9c7564.ts.net:8443",
            options.SenderUrl);
        Assert.Equal("plotter-profile", options.SenderProfileId);
    }

    [Fact]
    public void Command_line_urls_override_environment_values()
    {
        var environment = new Dictionary<string, string?>
        {
            ["CONVERTER_V2_DEVICE_URL"] = "https://environment-device/",
            ["CONVERTER_V2_SENDER_URL"] = "https://environment-sender/",
        };

        var options = StartupOptions.Parse(
            [
                "--fixture",
                FixturePaths.Svg("sample.svg"),
                "--device-url",
                "https://argument-device/",
                "--sender-url",
                "https://argument-sender/",
            ],
            AppContext.BaseDirectory,
            environment);

        Assert.Equal("https://argument-device/", options.DeviceUrl);
        Assert.Equal("https://argument-sender/", options.SenderUrl);
    }
}
