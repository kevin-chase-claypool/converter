using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed class RowLockedBedCompensation : IBedCompensationMap
{
    public const int AlongSamples = 129;
    public const int AcrossSamples = 33;
    public const int TranslationSamplesPerAxis = 65;

    private readonly double[] _angles;
    private readonly double[] _rowCoordinates;
    private readonly Point2[][] _correctionsBed;
    private readonly Point2[] _rawTranslationMeans;

    private RowLockedBedCompensation(
        BedCompensationProfile profile,
        double screenAngleDegrees,
        double[] angles,
        double[] rowCoordinates,
        Point2[][] correctionsBed,
        Point2[] rawTranslationMeans,
        int translationSampleCount,
        int acrossSamples)
    {
        Profile = profile;
        ScreenAngleDegrees = screenAngleDegrees;
        _angles = angles;
        _rowCoordinates = rowCoordinates;
        _correctionsBed = correctionsBed;
        _rawTranslationMeans = rawTranslationMeans;
        TranslationSampleCount = translationSampleCount;
        AcrossSampleCount = acrossSamples;
        MaxCorrectionMm = correctionsBed
            .SelectMany(grid => grid)
            .Select(Radius)
            .DefaultIfEmpty(0.0)
            .Max();
        ReachReserveMm = Math.Max(
            MaxCorrectionMm,
            profile.MaxCorrectionMm);
        Identity = correctionsBed
            .SelectMany(grid => grid)
            .All(
                correction =>
                    Math.Abs(correction.X) <= 1e-12 &&
                    Math.Abs(correction.Y) <= 1e-12);
        Fingerprint = ComputeFingerprint();
    }

    public BedCompensationProfile Profile { get; }

    public double ScreenAngleDegrees { get; }

    public IReadOnlyList<double> AngleValuesDegrees => _angles;

    public IReadOnlyList<double> RowCoordinatesMm => _rowCoordinates;

    public int AcrossSampleCount { get; }

    public int TranslationSampleCount { get; }

    public IReadOnlyList<Point2> RawTranslationMeansMm =>
        _rawTranslationMeans;

    public Point2 CommonTranslationMm => Point2.Origin;

    public double CoverageRadiusMm => Profile.CoverageRadiusMm;

    public double MaxCorrectionMm { get; }

    public double ReachReserveMm { get; }

    public string FullProfileFingerprint => Profile.Fingerprint;

    public double FullMaxCorrectionMm => Profile.MaxCorrectionMm;

    public bool Identity { get; }

    public string Fingerprint { get; }

    public static RowLockedBedCompensation FromProfile(
        BedCompensationProfile profile,
        double screenAngleDegrees,
        int alongSamples = AlongSamples,
        int acrossSamples = AcrossSamples,
        double? bedAngleDegrees = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var screenAngle =
            NormalizeHalfTurn(screenAngleDegrees);
        alongSamples = Math.Max(3, alongSamples);
        acrossSamples = Math.Max(2, acrossSamples);
        var screenRadians = screenAngle * Math.PI / 180.0;
        var screenCosine = Math.Cos(screenRadians);
        var screenSine = Math.Sin(screenRadians);
        var radius = profile.CoverageRadiusMm;
        var angles = bedAngleDegrees.HasValue
            ? [NormalizeFullTurn(bedAngleDegrees.Value)]
            : profile.AngleValuesDegrees.ToArray();
        var rowCoordinates = Enumerable.Range(0, alongSamples)
            .Select(
                index =>
                    -radius +
                    (2.0 * radius * index / (alongSamples - 1)))
            .ToArray();
        var projected = new Point2[angles.Length][];
        for (var angleIndex = 0;
             angleIndex < angles.Length;
             angleIndex++)
        {
            var angle = angles[angleIndex];
            var angleRadians = angle * Math.PI / 180.0;
            var angleCosine = Math.Cos(angleRadians);
            var angleSine = Math.Sin(angleRadians);
            var rows = new Point2[alongSamples];
            for (var rowIndex = 0;
                 rowIndex < rowCoordinates.Length;
                 rowIndex++)
            {
                var along = rowCoordinates[rowIndex];
                var halfWidth = Math.Sqrt(
                    Math.Max(
                        0.0,
                        (radius * radius) -
                        (along * along)));
                var bedX = 0.0;
                var bedY = 0.0;
                for (var acrossIndex = 0;
                     acrossIndex < acrossSamples;
                     acrossIndex++)
                {
                    var fraction =
                        (double)acrossIndex /
                        (acrossSamples - 1);
                    var across =
                        -halfWidth +
                        (2.0 * halfWidth * fraction);
                    var sampleX =
                        (along * screenCosine) -
                        (across * screenSine);
                    var sampleY =
                        (along * screenSine) +
                        (across * screenCosine);
                    var correction = profile.Correction(
                        angle,
                        sampleX,
                        sampleY);
                    bedX +=
                        (angleCosine * correction.X) +
                        (angleSine * correction.Y);
                    bedY +=
                        (-angleSine * correction.X) +
                        (angleCosine * correction.Y);
                }
                bedX /= acrossSamples;
                bedY /= acrossSamples;
                rows[rowIndex] = new Point2(
                    (bedX * screenCosine) +
                    (bedY * screenSine),
                    (-bedX * screenSine) +
                    (bedY * screenCosine));
            }
            projected[angleIndex] = rows;
        }

        var translationPoints = TranslationPoints(
            radius,
            TranslationSamplesPerAxis);
        if (translationPoints.Count == 0)
        {
            throw new InvalidDataException(
                "Row-lock translation domain has no samples.");
        }
        var rawMeans = new Point2[angles.Length];
        for (var angleIndex = 0;
             angleIndex < projected.Length;
             angleIndex++)
        {
            var rows = projected[angleIndex];
            var meanX = 0.0;
            var meanY = 0.0;
            foreach (var point in translationPoints)
            {
                var along =
                    (point.X * screenCosine) +
                    (point.Y * screenSine);
                var correction = InterpolateRow(
                    rows,
                    rowCoordinates,
                    along);
                meanX += correction.X;
                meanY += correction.Y;
            }
            var mean = new Point2(
                meanX / translationPoints.Count,
                meanY / translationPoints.Count);
            rawMeans[angleIndex] = mean;
            projected[angleIndex] = rows
                .Select(
                    correction => new Point2(
                        correction.X - mean.X,
                        correction.Y - mean.Y))
                .ToArray();
        }

        return new RowLockedBedCompensation(
            profile,
            screenAngle,
            angles,
            rowCoordinates,
            projected,
            rawMeans,
            translationPoints.Count,
            acrossSamples);
    }

    public Point2 Correction(
        double angleDegrees,
        double xMm,
        double yMm)
    {
        ValidatePoint(xMm, yMm);
        var screenRadians =
            ScreenAngleDegrees * Math.PI / 180.0;
        var screenCosine = Math.Cos(screenRadians);
        var screenSine = Math.Sin(screenRadians);
        var along =
            (xMm * screenCosine) +
            (yMm * screenSine);
        var (first, second, fraction) =
            AnglePosition(angleDegrees);
        var firstCorrection = InterpolateRow(
            _correctionsBed[first],
            _rowCoordinates,
            along);
        var screenCorrection = firstCorrection;
        if (first != second)
        {
            var secondCorrection = InterpolateRow(
                _correctionsBed[second],
                _rowCoordinates,
                along);
            screenCorrection = new Point2(
                (firstCorrection.X * (1.0 - fraction)) +
                (secondCorrection.X * fraction),
                (firstCorrection.Y * (1.0 - fraction)) +
                (secondCorrection.Y * fraction));
        }
        var bedCorrection = new Point2(
            (screenCorrection.X * screenCosine) -
            (screenCorrection.Y * screenSine),
            (screenCorrection.X * screenSine) +
            (screenCorrection.Y * screenCosine));
        var angleRadians = angleDegrees * Math.PI / 180.0;
        var angleCosine = Math.Cos(angleRadians);
        var angleSine = Math.Sin(angleRadians);
        return new Point2(
            (bedCorrection.X * angleCosine) -
            (bedCorrection.Y * angleSine),
            (bedCorrection.X * angleSine) +
            (bedCorrection.Y * angleCosine));
    }

    public MachinePosition Map(
        Point2 bedPoint,
        double angleDegrees,
        bool rotateBedGeometry,
        double driveRatio)
    {
        var radians = angleDegrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var machine = rotateBedGeometry
            ? new Point2(
                (bedPoint.X * cosine) - (bedPoint.Y * sine),
                (bedPoint.X * sine) + (bedPoint.Y * cosine))
            : bedPoint;
        var profilePoint = rotateBedGeometry
            ? bedPoint
            : new Point2(
                (bedPoint.X * cosine) + (bedPoint.Y * sine),
                (-bedPoint.X * sine) + (bedPoint.Y * cosine));
        var correction = Correction(
            angleDegrees,
            profilePoint.X,
            profilePoint.Y);
        return new MachinePosition(
            machine.X + correction.X,
            machine.Y + correction.Y,
            angleDegrees * driveRatio);
    }

    public int SubdivisionSteps(
        Point2 startBed,
        Point2 endBed,
        double startTheta,
        double endTheta,
        bool rotateBedGeometry,
        double driveRatio,
        double toleranceMm)
    {
        return BedCompensationMath.SubdivisionSteps(
            this,
            startBed,
            endBed,
            startTheta,
            endTheta,
            rotateBedGeometry,
            driveRatio,
            toleranceMm);
    }

    public BedCompensationInfo ToInfo()
    {
        return new BedCompensationInfo(
            Fingerprint,
            CoverageRadiusMm,
            MaxCorrectionMm,
            ReachReserveMm,
            Profile.SourcePath,
            RowLocked: true,
            FullProfileFingerprint: Profile.Fingerprint,
            ScreenAngleDegrees: ScreenAngleDegrees,
            FullMaxCorrectionMm: Profile.MaxCorrectionMm,
            CommonTranslationXmm: CommonTranslationMm.X,
            CommonTranslationYmm: CommonTranslationMm.Y,
            TranslationDomainRadiusMm: CoverageRadiusMm,
            TranslationSamplesPerAxis: TranslationSamplesPerAxis);
    }

    private string ComputeFingerprint()
    {
        var payload = CreateFingerprintPayload();
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexStringLower(hash)[..12];
    }

    private string CreateFingerprintPayload()
    {
        var rawMeans = string.Join(
            ",",
            _rawTranslationMeans.Select(
                mean => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{mean.X:F9},{mean.Y:F9}")));
        var angles = string.Join(
            ",",
            _angles.Select(
                value => value.ToString(
                    "0.000000000",
                    CultureInfo.InvariantCulture)));
        var payload =
            string.Create(
                CultureInfo.InvariantCulture,
                $"{Profile.Fingerprint}|row-lock|{ScreenAngleDegrees:F9}|" +
                $"{angles}|{_rowCoordinates.Length}|{AcrossSampleCount}|" +
                $"zero-shared|{TranslationSamplesPerAxis}|{rawMeans}");
        return payload;
    }

    private (int First, int Second, double Fraction) AnglePosition(
        double angleDegrees)
    {
        if (_angles.Length == 1)
        {
            return (0, 0, 0.0);
        }
        var angle = NormalizeFullTurn(angleDegrees);
        if (angle < _angles[0])
        {
            var span = _angles[0] + 360.0 - _angles[^1];
            return (
                _angles.Length - 1,
                0,
                ((angle + 360.0) - _angles[^1]) / span);
        }
        for (var index = 0; index < _angles.Length - 1; index++)
        {
            if (angle <= _angles[index + 1])
            {
                return (
                    index,
                    index + 1,
                    (angle - _angles[index]) /
                    (_angles[index + 1] - _angles[index]));
            }
        }
        var wrappedSpan =
            _angles[0] + 360.0 - _angles[^1];
        return (
            _angles.Length - 1,
            0,
            (angle - _angles[^1]) / wrappedSpan);
    }

    private void ValidatePoint(double xMm, double yMm)
    {
        if (!double.IsFinite(xMm) || !double.IsFinite(yMm))
        {
            throw new InvalidDataException(
                "Bed compensation coordinates must be finite.");
        }
        if (Math.Sqrt((xMm * xMm) + (yMm * yMm)) >
            CoverageRadiusMm + 1e-6)
        {
            throw new InvalidDataException(
                $"Bed point {xMm:F3},{yMm:F3} lies outside the {CoverageRadiusMm:F3} mm compensation radius.");
        }
    }

    private static Point2 InterpolateRow(
        IReadOnlyList<Point2> rows,
        IReadOnlyList<double> coordinates,
        double alongMm)
    {
        if (alongMm <= coordinates[0])
        {
            return rows[0];
        }
        if (alongMm >= coordinates[^1])
        {
            return rows[^1];
        }
        var position =
            (alongMm - coordinates[0]) /
            (coordinates[^1] - coordinates[0]) *
            (coordinates.Count - 1);
        var lower = (int)Math.Floor(position);
        var fraction = position - lower;
        return new Point2(
            (rows[lower].X * (1.0 - fraction)) +
            (rows[lower + 1].X * fraction),
            (rows[lower].Y * (1.0 - fraction)) +
            (rows[lower + 1].Y * fraction));
    }

    private static IReadOnlyList<Point2> TranslationPoints(
        double radiusMm,
        int samplesPerAxis)
    {
        var samples = Math.Max(3, samplesPerAxis);
        var points = new List<Point2>();
        for (var rowIndex = 0; rowIndex < samples; rowIndex++)
        {
            var y =
                -radiusMm +
                (2.0 * radiusMm * rowIndex / (samples - 1));
            for (var columnIndex = 0;
                 columnIndex < samples;
                 columnIndex++)
            {
                var x =
                    -radiusMm +
                    (2.0 * radiusMm * columnIndex / (samples - 1));
                if (Math.Sqrt((x * x) + (y * y)) <= radiusMm + 1e-9)
                {
                    points.Add(new Point2(x, y));
                }
            }
        }
        return points;
    }

    private static double Radius(Point2 point)
    {
        return Math.Sqrt((point.X * point.X) + (point.Y * point.Y));
    }

    private static double NormalizeHalfTurn(double value)
    {
        var angle = NormalizeFullTurn(value);
        return angle >= 180.0 ? angle - 180.0 : angle;
    }

    private static double NormalizeFullTurn(double value)
    {
        var angle = value % 360.0;
        return angle < 0.0 ? angle + 360.0 : angle;
    }
}
