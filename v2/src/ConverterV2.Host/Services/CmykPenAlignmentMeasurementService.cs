using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConverterV2.Host.Services;

public sealed record CmykPenAlignmentDisplacement(
    [property: JsonRequired] double Xmm,
    [property: JsonRequired] double Ymm);

public sealed record CmykPenAlignmentDisplacements(
    [property: JsonRequired] CmykPenAlignmentDisplacement Cyan,
    [property: JsonRequired] CmykPenAlignmentDisplacement Magenta,
    [property: JsonRequired] CmykPenAlignmentDisplacement Yellow,
    [property: JsonRequired] CmykPenAlignmentDisplacement Black);

public sealed record CmykPenAlignmentMeasurement(
    string Name,
    string ReferenceChannel,
    CmykPenAlignmentDisplacements MeasuredDisplacementsMm,
    [property: JsonRequired] int SchemaVersion = 1);

public static class CmykPenAlignmentMeasurementService
{
    public const int CurrentSchemaVersion = 1;
    public const string FileExtension = ".cmyk-alignment.json";
    public const string CyanReference = "cyan";

    private const long MaximumFileBytes = 65_536;
    private const double CyanReferenceToleranceMm = 1e-6;

    private static readonly JsonSerializerOptions JsonOptions =
        CreateJsonOptions();

    public static CmykPenAlignmentMeasurement Load(
        string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "CMYK pen-alignment measurement was not found.",
                fullPath);
        }
        if (new FileInfo(fullPath).Length > MaximumFileBytes)
        {
            throw new InvalidDataException(
                $"CMYK pen-alignment measurement exceeds the {MaximumFileBytes:N0}-byte limit.");
        }
        CmykPenAlignmentMeasurement? measurement;
        try
        {
            measurement =
                JsonSerializer.Deserialize<CmykPenAlignmentMeasurement>(
                    File.ReadAllText(fullPath),
                    JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "CMYK pen-alignment measurement is not valid JSON: " +
                exception.Message,
                exception);
        }
        if (measurement is null)
        {
            throw new InvalidDataException(
                "CMYK pen-alignment measurement was empty.");
        }
        Validate(measurement);
        return measurement;
    }

    public static CmykWorkspaceRegistrationSettings
        ToCorrections(
            CmykPenAlignmentMeasurement measurement)
    {
        Validate(measurement);
        var measured =
            measurement.MeasuredDisplacementsMm;
        return new CmykWorkspaceRegistrationSettings
        {
            Cyan = new CmykWorkspacePenOffset(0.0, 0.0),
            Magenta = Opposite(measured.Magenta),
            Yellow = Opposite(measured.Yellow),
            Black = Opposite(measured.Black)
        };
    }

    public static void Validate(
        CmykPenAlignmentMeasurement measurement)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        if (measurement.SchemaVersion !=
            CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"CMYK pen-alignment schema {measurement.SchemaVersion} is not supported; expected {CurrentSchemaVersion}.");
        }
        if (string.IsNullOrWhiteSpace(measurement.Name) ||
            measurement.Name.Length > 120 ||
            measurement.Name.Any(char.IsControl))
        {
            throw new InvalidDataException(
                "CMYK pen-alignment name must contain 1-120 printable characters.");
        }
        if (!string.Equals(
                measurement.ReferenceChannel,
                CyanReference,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "CMYK pen-alignment referenceChannel must be \"cyan\".");
        }
        var measured =
            measurement.MeasuredDisplacementsMm ??
            throw new InvalidDataException(
                "CMYK pen-alignment measurements are missing.");
        if (measured.Cyan is null ||
            measured.Magenta is null ||
            measured.Yellow is null ||
            measured.Black is null)
        {
            throw new InvalidDataException(
                "CMYK pen-alignment measurements must contain cyan, magenta, yellow, and black.");
        }
        ValidateDisplacement(
            measured.Cyan,
            "cyan");
        ValidateDisplacement(
            measured.Magenta,
            "magenta");
        ValidateDisplacement(
            measured.Yellow,
            "yellow");
        ValidateDisplacement(
            measured.Black,
            "black");
        if (Math.Abs(measured.Cyan.Xmm) >
                CyanReferenceToleranceMm ||
            Math.Abs(measured.Cyan.Ymm) >
                CyanReferenceToleranceMm)
        {
            throw new InvalidDataException(
                "Cyan is the alignment reference and must measure 0,0 mm.");
        }
    }

    private static void ValidateDisplacement(
        CmykPenAlignmentDisplacement? displacement,
        string channel)
    {
        if (displacement is null ||
            !double.IsFinite(displacement.Xmm) ||
            !double.IsFinite(displacement.Ymm) ||
            Math.Abs(displacement.Xmm) >
                CmykWorkspaceRegistrationSettings
                    .MaximumOffsetMm ||
            Math.Abs(displacement.Ymm) >
                CmykWorkspaceRegistrationSettings
                    .MaximumOffsetMm)
        {
            throw new InvalidDataException(
                $"The measured {channel} displacement must contain finite X/Y values within +/-{CmykWorkspaceRegistrationSettings.MaximumOffsetMm:0} mm.");
        }
    }

    private static CmykWorkspacePenOffset Opposite(
        CmykPenAlignmentDisplacement measured)
    {
        return new CmykWorkspacePenOffset(
            -measured.Xmm,
            -measured.Ymm);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            UnmappedMemberHandling =
                JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true
        };
    }
}
