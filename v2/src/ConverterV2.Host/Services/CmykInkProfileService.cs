using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConverterV2.Host.Services;

public static class CmykInkProfileService
{
    public const string ProfileKind =
        "cmyk-ink-profile";
    public const int CurrentProfileVersion = 1;
    public const double MaximumInputTransmittance = 1.5;

    private const long MaximumFileBytes = 1_048_576;

    private static readonly JsonSerializerOptions JsonOptions =
        new()
        {
            PropertyNamingPolicy =
                JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

    public static CmykWorkspaceInkProfile Load(
        string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "CMYK ink transmittance profile was not found.",
                fullPath);
        }
        if (new FileInfo(fullPath).Length >
            MaximumFileBytes)
        {
            throw new InvalidDataException(
                $"CMYK ink transmittance profile exceeds the {MaximumFileBytes:N0}-byte limit.");
        }

        InkProfileDocument? document;
        try
        {
            document =
                JsonSerializer.Deserialize<InkProfileDocument>(
                    File.ReadAllText(fullPath),
                    JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "CMYK ink transmittance profile is not valid JSON: " +
                exception.Message,
                exception);
        }
        if (document is null)
        {
            throw new InvalidDataException(
                "CMYK ink transmittance profile was empty.");
        }
        if (!string.Equals(
                document.Kind,
                ProfileKind,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"File is not a {ProfileKind} profile.");
        }
        if (document.Version !=
            CurrentProfileVersion)
        {
            throw new InvalidDataException(
                $"CMYK ink profile version {document.Version} is not supported; expected {CurrentProfileVersion}.");
        }
        if (document.Inks is null ||
            document.Inks.Count == 0)
        {
            throw new InvalidDataException(
                "CMYK ink profile has no transmittance values.");
        }

        CmykWorkspaceInkTransmittance? cyan = null;
        CmykWorkspaceInkTransmittance? magenta = null;
        CmykWorkspaceInkTransmittance? yellow = null;
        CmykWorkspaceInkTransmittance? black = null;
        foreach (var pair in document.Inks)
        {
            var channel =
                pair.Key.Trim().ToLowerInvariant();
            var transmittance =
                Transmittance(
                    pair.Value,
                    channel);
            switch (channel)
            {
                case "c":
                    cyan = NotDuplicate(
                        cyan,
                        channel);
                    cyan = transmittance;
                    break;
                case "m":
                    magenta = NotDuplicate(
                        magenta,
                        channel);
                    magenta = transmittance;
                    break;
                case "y":
                    yellow = NotDuplicate(
                        yellow,
                        channel);
                    yellow = transmittance;
                    break;
                case "k":
                    black = NotDuplicate(
                        black,
                        channel);
                    black = transmittance;
                    break;
                default:
                    throw new InvalidDataException(
                        $"CMYK ink profile contains unknown channel '{pair.Key}'.");
            }
        }

        var fileName = Path.GetFileName(fullPath);
        if (fileName.Length > 120)
        {
            fileName = fileName[..120];
        }
        var profile =
            new CmykWorkspaceInkProfile(
                fileName,
                cyan,
                magenta,
                yellow,
                black);
        Validate(profile);
        return profile;
    }

    public static void Validate(
        CmykWorkspaceInkProfile? profile)
    {
        if (profile is null)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(profile.Name) ||
            profile.Name.Length > 120 ||
            profile.Name.Any(char.IsControl))
        {
            throw new InvalidDataException(
                "CMYK ink profile name must contain 1-120 printable characters.");
        }
        if (profile.Cyan is null &&
            profile.Magenta is null &&
            profile.Yellow is null &&
            profile.Black is null)
        {
            throw new InvalidDataException(
                "CMYK ink profile must contain at least one ink transmittance.");
        }
        ValidateTransmittance(
            profile.Cyan,
            "cyan");
        ValidateTransmittance(
            profile.Magenta,
            "magenta");
        ValidateTransmittance(
            profile.Yellow,
            "yellow");
        ValidateTransmittance(
            profile.Black,
            "black");
    }

    private static CmykWorkspaceInkTransmittance
        Transmittance(
            double[]? values,
            string channel)
    {
        if (values is null || values.Length != 3)
        {
            throw new InvalidDataException(
                $"CMYK ink profile {channel} transmittance must contain exactly three RGB values.");
        }
        var transmittance =
            new CmykWorkspaceInkTransmittance(
                values[0],
                values[1],
                values[2]);
        ValidateTransmittance(
            transmittance,
            channel);
        return transmittance;
    }

    private static void ValidateTransmittance(
        CmykWorkspaceInkTransmittance? transmittance,
        string channel)
    {
        if (transmittance is null)
        {
            return;
        }
        if (!double.IsFinite(transmittance.Red) ||
            !double.IsFinite(transmittance.Green) ||
            !double.IsFinite(transmittance.Blue) ||
            transmittance.Red is < 0.0 or >
                MaximumInputTransmittance ||
            transmittance.Green is < 0.0 or >
                MaximumInputTransmittance ||
            transmittance.Blue is < 0.0 or >
                MaximumInputTransmittance)
        {
            throw new InvalidDataException(
                $"CMYK {channel} transmittance values must be between 0 and {MaximumInputTransmittance:0.0}.");
        }
    }

    private static CmykWorkspaceInkTransmittance?
        NotDuplicate(
            CmykWorkspaceInkTransmittance? existing,
            string channel)
    {
        if (existing is not null)
        {
            throw new InvalidDataException(
                $"CMYK ink profile contains duplicate {channel} transmittances.");
        }
        return existing;
    }

    private sealed class InkProfileDocument
    {
        [JsonRequired]
        public string? Kind { get; init; }

        [JsonRequired]
        public int Version { get; init; }

        [JsonRequired]
        public Dictionary<string, double[]?>? Inks
        {
            get;
            init;
        }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? Metadata
        {
            get;
            init;
        }
    }
}
