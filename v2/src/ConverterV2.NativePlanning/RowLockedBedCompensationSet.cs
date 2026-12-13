using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public sealed class RowLockedBedCompensationSet
{
    private readonly RowLockedBedCompensation[] _projections;

    private RowLockedBedCompensationSet(
        string profileFingerprint,
        double[] screenAnglesDegrees,
        RowLockedBedCompensation[] projections,
        double translationDomainRadiusMm,
        int translationSampleCount)
    {
        ProfileFingerprint = profileFingerprint;
        ScreenAnglesDegrees = screenAnglesDegrees;
        _projections = projections;
        CommonTranslationMm = Point2.Origin;
        TranslationDomainRadiusMm = translationDomainRadiusMm;
        TranslationSamplesPerAxis =
            RowLockedBedCompensation.TranslationSamplesPerAxis;
        TranslationSampleCount = translationSampleCount;
        Fingerprint = ComputeFingerprint();
    }

    public string ProfileFingerprint { get; }

    public IReadOnlyList<double> ScreenAnglesDegrees { get; }

    public IReadOnlyList<RowLockedBedCompensation> Projections =>
        _projections;

    public Point2 CommonTranslationMm { get; }

    public double TranslationDomainRadiusMm { get; }

    public int TranslationSamplesPerAxis { get; }

    public int TranslationSampleCount { get; }

    public string Fingerprint { get; }

    public static RowLockedBedCompensationSet? Create(
        BedCompensationProfile? profile,
        IEnumerable<double> screenAnglesDegrees,
        int alongSamples = RowLockedBedCompensation.AlongSamples,
        int acrossSamples = RowLockedBedCompensation.AcrossSamples,
        double? bedAngleDegrees = null)
    {
        ArgumentNullException.ThrowIfNull(screenAnglesDegrees);
        if (profile is null || profile.Identity)
        {
            return null;
        }
        var angles = screenAnglesDegrees
            .Select(
                (angle, index) =>
                {
                    if (!double.IsFinite(angle))
                    {
                        throw new InvalidDataException(
                            $"Screen angle {index} must be finite.");
                    }
                    var normalized = NormalizeHalfTurn(angle);
                    return Math.Abs(normalized - 180.0) < 1e-12
                        ? 0.0
                        : normalized;
                })
            .Distinct()
            .OrderBy(angle => angle)
            .ToArray();
        if (angles.Length == 0)
        {
            throw new InvalidDataException(
                "Row-locked projection set needs at least one screen angle.");
        }
        var projections = angles
            .Select(
                angle => RowLockedBedCompensation.FromProfile(
                    profile,
                    angle,
                    alongSamples,
                    acrossSamples,
                    bedAngleDegrees))
            .ToArray();
        var first = projections[0];
        return new RowLockedBedCompensationSet(
            profile.Fingerprint,
            angles,
            projections,
            first.CoverageRadiusMm,
            first.TranslationSampleCount);
    }

    public RowLockedBedCompensation ForScreenAngle(
        double screenAngleDegrees)
    {
        if (!double.IsFinite(screenAngleDegrees))
        {
            throw new InvalidDataException(
                "Wave screen angle must be finite.");
        }
        var angle = NormalizeHalfTurn(screenAngleDegrees);
        if (Math.Abs(angle - 180.0) < 1e-12)
        {
            angle = 0.0;
        }
        foreach (var projection in _projections)
        {
            if (Math.Abs(projection.ScreenAngleDegrees - angle) <= 1e-9)
            {
                return projection;
            }
        }
        throw new InvalidDataException(
            $"No row-lock projection was prepared for {angle:F3} degrees.");
    }

    private string ComputeFingerprint()
    {
        var angles = string.Join(
            ",",
            ScreenAnglesDegrees.Select(
                angle => angle.ToString(
                    "0.000000000",
                    CultureInfo.InvariantCulture)));
        var projections = string.Join(
            ",",
            _projections.Select(projection => projection.Fingerprint));
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $"{ProfileFingerprint}|{angles}|{projections}");
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexStringLower(hash)[..12];
    }

    private static double NormalizeHalfTurn(double value)
    {
        var angle = value % 360.0;
        if (angle < 0.0)
        {
            angle += 360.0;
        }
        if (angle >= 180.0)
        {
            angle -= 180.0;
        }
        return angle;
    }
}
