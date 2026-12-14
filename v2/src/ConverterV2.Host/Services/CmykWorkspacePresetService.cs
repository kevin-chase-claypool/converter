using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConverterV2.NativePlanning;

namespace ConverterV2.Host.Services;

public sealed record CmykWorkspacePreset(
    string Name,
    CmykWorkspaceSettings Settings,
    [property: JsonRequired] int SchemaVersion = 1);

public static class CmykWorkspacePresetService
{
    public const int CurrentSchemaVersion = 1;
    public const string FileExtension = ".cmyk-preset.json";

    private const long MaximumFileBytes = 1_048_576;

    private static readonly JsonSerializerOptions JsonOptions =
        CreateJsonOptions();

    public static CmykWorkspacePreset Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "CMYK workspace preset was not found.",
                fullPath);
        }
        if (new FileInfo(fullPath).Length > MaximumFileBytes)
        {
            throw new InvalidDataException(
                $"CMYK workspace preset exceeds the {MaximumFileBytes:N0}-byte limit.");
        }
        CmykWorkspacePreset? preset;
        try
        {
            preset =
                JsonSerializer.Deserialize<CmykWorkspacePreset>(
                    File.ReadAllText(fullPath),
                    JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "CMYK workspace preset is not valid JSON: " +
                exception.Message,
                exception);
        }
        if (preset is null)
        {
            throw new InvalidDataException(
                "CMYK workspace preset was empty.");
        }
        Validate(preset);
        return preset;
    }

    public static void Save(
        CmykWorkspacePreset preset,
        string path)
    {
        Validate(preset);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        var directory =
            Path.GetDirectoryName(fullPath) ??
            throw new ArgumentException(
                "CMYK workspace preset path must include a directory.",
                nameof(path));
        Directory.CreateDirectory(directory);
        var temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(
                    preset,
                    JsonOptions) + "\n",
                new UTF8Encoding(
                    encoderShouldEmitUTF8Identifier: false));
            File.Move(
                temporaryPath,
                fullPath,
                overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public static string NameFromPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fileName = Path.GetFileName(path);
        if (fileName.EndsWith(
                FileExtension,
                StringComparison.OrdinalIgnoreCase))
        {
            fileName =
                fileName[..^FileExtension.Length];
        }
        else
        {
            fileName =
                Path.GetFileNameWithoutExtension(fileName);
        }
        return string.IsNullOrWhiteSpace(fileName)
            ? "CMYK preset"
            : fileName;
    }

    public static bool SupportsWorkspaceStyle(
        CmykFixedAngleScreenStyle style)
    {
        return style is
            CmykFixedAngleScreenStyle.Rectilinear or
            CmykFixedAngleScreenStyle.Lines or
            CmykFixedAngleScreenStyle.Crosshatch or
            CmykFixedAngleScreenStyle.Halftone or
            CmykFixedAngleScreenStyle.Gyroid or
            CmykFixedAngleScreenStyle.Contours or
            CmykFixedAngleScreenStyle.Stipple or
            CmykFixedAngleScreenStyle.Tsp or
            CmykFixedAngleScreenStyle.WavesEven or
            CmykFixedAngleScreenStyle.WavesFixed or
            CmykFixedAngleScreenStyle.WavesFidelity or
            CmykFixedAngleScreenStyle.WavesColor;
    }

    public static void Validate(
        CmykWorkspacePreset preset)
    {
        ArgumentNullException.ThrowIfNull(preset);
        if (preset.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"CMYK workspace preset schema {preset.SchemaVersion} is not supported; expected {CurrentSchemaVersion}.");
        }
        if (string.IsNullOrWhiteSpace(preset.Name) ||
            preset.Name.Length > 120 ||
            preset.Name.Any(char.IsControl))
        {
            throw new InvalidDataException(
                "CMYK workspace preset name must contain 1-120 printable characters.");
        }
        ArgumentNullException.ThrowIfNull(preset.Settings);
        if (!Enum.IsDefined(preset.Settings.MotionMode))
        {
            throw new InvalidDataException(
                "CMYK workspace preset motion mode is not supported.");
        }
        if (!SupportsWorkspaceStyle(
                preset.Settings.ScreenStyle))
        {
            throw new InvalidDataException(
                $"CMYK workspace preset screen style {preset.Settings.ScreenStyle} is not available in the desktop workspace.");
        }
        CmykWorkspaceExportService.ValidateSettings(
            preset.Settings);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling =
                JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true
        };
        options.Converters.Add(
            new JsonStringEnumConverter(
                JsonNamingPolicy.SnakeCaseLower));
        return options;
    }
}
