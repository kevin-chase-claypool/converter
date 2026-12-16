using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConverterV2.NativePlanning;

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
    public const string YellowReference = "yellow";

    private const long MaximumFileBytes = 65_536;
    private const double ReferenceToleranceMm = 1e-6;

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
        return ToFixedAngleCorrections(
            measurement,
            CmykSetContract.FixedParkedBedAnglesDegrees);
    }

    public static CmykWorkspaceRegistrationSettings
        ToFixedAngleCorrections(
            CmykPenAlignmentMeasurement measurement,
            IReadOnlyDictionary<CmykChannel, double>
                bedAnglesDegrees)
    {
        Validate(measurement);
        ArgumentNullException.ThrowIfNull(bedAnglesDegrees);
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!bedAnglesDegrees.TryGetValue(
                    channel,
                    out var angle) ||
                !double.IsFinite(angle))
            {
                throw new InvalidDataException(
                    $"The fixed bed angle for {CmykSetContract.Label(channel)} is missing or invalid.");
            }
        }
        var measured =
            measurement.MeasuredDisplacementsMm;
        var reference = ReferenceChannel(measurement);
        return new CmykWorkspaceRegistrationSettings
        {
            Cyan = reference == CmykChannel.Cyan
                ? new CmykWorkspacePenOffset(0.0, 0.0)
                : FixedAngleOpposite(
                    measured.Cyan,
                    bedAnglesDegrees[CmykChannel.Cyan]),
            Magenta = reference == CmykChannel.Magenta
                ? new CmykWorkspacePenOffset(0.0, 0.0)
                : FixedAngleOpposite(
                    measured.Magenta,
                    bedAnglesDegrees[CmykChannel.Magenta]),
            Yellow = reference == CmykChannel.Yellow
                ? new CmykWorkspacePenOffset(0.0, 0.0)
                : FixedAngleOpposite(
                    measured.Yellow,
                    bedAnglesDegrees[CmykChannel.Yellow]),
            Black = reference == CmykChannel.Black
                ? new CmykWorkspacePenOffset(0.0, 0.0)
                : FixedAngleOpposite(
                    measured.Black,
                    bedAnglesDegrees[CmykChannel.Black])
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
        var reference = ReferenceChannel(measurement);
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
        var referenceDisplacement = reference switch
        {
            CmykChannel.Cyan => measured.Cyan,
            CmykChannel.Magenta => measured.Magenta,
            CmykChannel.Yellow => measured.Yellow,
            CmykChannel.Black => measured.Black,
            _ => throw new ArgumentOutOfRangeException(
                nameof(measurement))
        };
        if (Math.Abs(referenceDisplacement.Xmm) >
                ReferenceToleranceMm ||
            Math.Abs(referenceDisplacement.Ymm) >
                ReferenceToleranceMm)
        {
            throw new InvalidDataException(
                "The alignment reference channel must measure 0,0 mm.");
        }
    }

    private static CmykChannel ReferenceChannel(
        CmykPenAlignmentMeasurement measurement)
    {
        if (string.Equals(
                measurement.ReferenceChannel,
                CyanReference,
                StringComparison.OrdinalIgnoreCase))
        {
            return CmykChannel.Cyan;
        }
        if (string.Equals(
                measurement.ReferenceChannel,
                YellowReference,
                StringComparison.OrdinalIgnoreCase))
        {
            return CmykChannel.Yellow;
        }
        throw new InvalidDataException(
            "CMYK pen-alignment referenceChannel must be \"cyan\" or \"yellow\".");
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

    private static CmykWorkspacePenOffset FixedAngleOpposite(
        CmykPenAlignmentDisplacement measured,
        double bedAngleDegrees)
    {
        var radians = bedAngleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new CmykWorkspacePenOffset(
            (-cosine * measured.Xmm) -
                (sine * measured.Ymm),
            (sine * measured.Xmm) -
                (cosine * measured.Ymm));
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
