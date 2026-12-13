using System.IO;

namespace ConverterV2.Host;

public sealed record StartupOptions(
    string FixturePath,
    string? RenderEvidencePath,
    string DeviceUrl,
    string SenderUrl,
    string SenderProfileId)
{
    public const string DefaultDeviceUrl = "http://127.0.0.1:8766/";
    public const string DefaultSenderProfileId = "converter-v2-python-bridge";

    public bool IsRenderSelfTest => RenderEvidencePath is not null;

    public static StartupOptions Parse(
        IReadOnlyList<string> arguments,
        string applicationDirectory,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        var fixturePath = Path.Combine(applicationDirectory, "Assets", "sample.svg");
        string? renderEvidencePath = null;
        var deviceUrl =
            ReadEnvironment("CONVERTER_V2_DEVICE_URL", environment) ??
            DefaultDeviceUrl;
        var senderUrl =
            ReadEnvironment("CONVERTER_V2_SENDER_URL", environment) ??
            "http://127.0.0.1:8767";
        var senderProfileId =
            ReadEnvironment("CONVERTER_V2_SENDER_PROFILE_ID", environment) ??
            DefaultSenderProfileId;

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
                case "--sender-url":
                    senderUrl = ReadValue(arguments, ref index, "--sender-url");
                    break;
                case "--sender-profile-id":
                    senderProfileId = ReadValue(arguments, ref index, "--sender-profile-id");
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

        if (string.IsNullOrWhiteSpace(senderProfileId))
        {
            throw new ArgumentException("Sender profile id must not be empty.");
        }

        return new StartupOptions(
            fixturePath,
            renderEvidencePath,
            deviceUrl,
            senderUrl,
            senderProfileId.Trim());
    }

    private static string? ReadEnvironment(
        string name,
        IReadOnlyDictionary<string, string?>? environment)
    {
        if (environment is not null)
        {
            return environment.TryGetValue(name, out var value) ? value : null;
        }

        return Environment.GetEnvironmentVariable(name);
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
