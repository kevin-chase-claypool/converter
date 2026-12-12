using System.IO;

namespace ConverterV2.Host;

public sealed record StartupOptions(
    string FixturePath,
    string? RenderEvidencePath,
    string DeviceUrl)
{
    public const string DefaultDeviceUrl = "http://127.0.0.1:8766/?demo=1";

    public bool IsRenderSelfTest => RenderEvidencePath is not null;

    public static StartupOptions Parse(
        IReadOnlyList<string> arguments,
        string applicationDirectory)
    {
        var fixturePath = Path.Combine(applicationDirectory, "Assets", "sample.svg");
        string? renderEvidencePath = null;
        var deviceUrl = DefaultDeviceUrl;

        for (var index = 0; index < arguments.Count; index++)
        {
            switch (arguments[index])
            {
                case "--fixture":
                    fixturePath = ReadValue(arguments, ref index, "--fixture");
                    break;
                case "--render-test":
                    renderEvidencePath = ReadValue(arguments, ref index, "--render-test");
                    break;
                case "--device-url":
                    deviceUrl = ReadValue(arguments, ref index, "--device-url");
                    break;
                default:
                    throw new ArgumentException($"Unknown argument '{arguments[index]}'.");
            }
        }

        fixturePath = Path.GetFullPath(fixturePath);
        if (!File.Exists(fixturePath))
        {
            throw new FileNotFoundException("The requested SVG fixture was not found.", fixturePath);
        }

        if (renderEvidencePath is not null)
        {
            renderEvidencePath = Path.GetFullPath(renderEvidencePath);
        }

        return new StartupOptions(fixturePath, renderEvidencePath, deviceUrl);
    }

    private static string ReadValue(
        IReadOnlyList<string> arguments,
        ref int index,
        string option)
    {
        if (index + 1 >= arguments.Count)
        {
            throw new ArgumentException($"Option '{option}' requires a value.");
        }

        index++;
        return arguments[index];
    }
}
