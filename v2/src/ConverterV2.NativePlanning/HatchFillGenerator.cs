using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record NativeFillStats(
    string Pattern,
    int ClosedRegions,
    int ScanlinePasses,
    int HatchSegments,
    double HatchLengthMm);

public sealed record HatchFillResult(
    IReadOnlyList<Point2[]> HatchContours,
    NativeFillStats Stats,
    PlanMotionDiagnostic? Diagnostic);

public static class HatchFillGenerator
{
    public const double MinimumSpacingMm = 0.02;
    public const int MaximumScanlines = 100_000;
    public const int MaximumHatchSegments = 250_000;

    public static HatchFillResult Generate(
        IReadOnlyList<Point2[]> contours,
        PlannerSettings settings,
        CancellationToken cancellationToken = default,
        NativeToneFillSource? toneSource = null)
    {
        ArgumentNullException.ThrowIfNull(contours);
        ArgumentNullException.ThrowIfNull(settings);
        var sineGradientToneEnabled =
            settings.Fill.Pattern == PlannerFillPattern.SineGradient &&
            settings.Fill.Source == PlannerFillSource.Tone;
        var wavePitchEnabled =
            settings.Fill.Pattern == PlannerFillPattern.Waves &&
            settings.Fill.WaveSizeMm > 1e-9;
        var sineGradientPitchEnabled =
            sineGradientToneEnabled &&
            settings.Fill.WaveSizeMm > 1e-9;
        var latticeSizeEnabled = HasConfiguredLatticeSize(
            settings.Fill);
        var pathFillSizeEnabled =
            settings.Fill.Pattern == PlannerFillPattern.Concentric &&
            settings.Fill.ConcentricSpacingMm > 1e-9 ||
            settings.Fill.Pattern == PlannerFillPattern.Gyroid &&
            settings.Fill.GyroidSizeMm > 1e-9;
        if (settings.Fill.SpacingMm <= 1e-9 &&
            !wavePitchEnabled &&
            !sineGradientPitchEnabled &&
            !latticeSizeEnabled &&
            !pathFillSizeEnabled)
        {
            return Empty("none", 0);
        }
        var pitchOverrideEnabled =
            wavePitchEnabled ||
            sineGradientPitchEnabled ||
            latticeSizeEnabled ||
            pathFillSizeEnabled;
        if (!pitchOverrideEnabled &&
            settings.Fill.SpacingMm > 1e-9 &&
            settings.Fill.SpacingMm < MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Fill spacing {settings.Fill.SpacingMm:F3} mm is below the native " +
                $"{MinimumSpacingMm:F2} mm density limit.");
        }
        if (settings.Fill.Pattern is not (
                PlannerFillPattern.Linear or
                PlannerFillPattern.Crosshatch or
                PlannerFillPattern.Diagonal or
                PlannerFillPattern.DiagonalCrosshatch or
                PlannerFillPattern.Cubic or
                PlannerFillPattern.SineGradient or
                PlannerFillPattern.Dots or
                PlannerFillPattern.Circles or
                PlannerFillPattern.Diamonds or
                PlannerFillPattern.Hexagonal or
                PlannerFillPattern.Triangular or
                PlannerFillPattern.Concentric or
                PlannerFillPattern.Gyroid or
                PlannerFillPattern.Terrain or
                PlannerFillPattern.Waves))
        {
            throw new NativePlanningNotSupportedException(
                $"Native fill does not yet support pattern {settings.Fill.Pattern}.");
        }
        if (settings.Geometry.KeepDownBridges)
        {
            throw new NativePlanningNotSupportedException(
                "Native fill does not yet connect adjacent hatch rows with keep-down bridges.");
        }
        if (settings.Fill.Source == PlannerFillSource.Tone)
        {
            if (!sineGradientToneEnabled)
            {
                throw new NativePlanningNotSupportedException(
                    "Native image-tone fill currently supports only sine_gradient.");
            }
            if (toneSource is null)
            {
                throw new NativePlanningNotSupportedException(
                    "Native sine-gradient tone fill requires a rendered tone surface.");
            }
            return ToneSineGradientGenerator.Generate(
                toneSource,
                settings,
                cancellationToken);
        }
        if (settings.Fill.Pattern == PlannerFillPattern.SineGradient)
        {
            throw new NativePlanningNotSupportedException(
                "Native shape-source sine_gradient is not yet supported; select Image tone.");
        }
        if (settings.Fill.ShadeLevels != 1)
        {
            throw new NativePlanningNotSupportedException(
                "Native fill currently supports one shade level.");
        }

        var polygons = contours
            .Where(IsClosed)
            .ToArray();
        if (polygons.Length == 0)
        {
            throw new NativePlanningNotSupportedException(
                "Native fill requires at least one closed artwork region.");
        }
        if (settings.Fill.Pattern == PlannerFillPattern.Waves)
        {
            return WaveFillGenerator.Generate(
                polygons,
                settings,
                cancellationToken);
        }
        if (IsLatticePattern(settings.Fill.Pattern))
        {
            return LatticeFillGenerator.Generate(
                polygons,
                settings,
                cancellationToken);
        }
        if (settings.Fill.Pattern == PlannerFillPattern.Concentric)
        {
            return ConcentricFillGenerator.Generate(
                polygons,
                settings,
                cancellationToken);
        }
        if (settings.Fill.Pattern == PlannerFillPattern.Gyroid)
        {
            return GyroidFillGenerator.Generate(
                polygons,
                settings,
                cancellationToken);
        }
        if (settings.Fill.Pattern == PlannerFillPattern.Terrain)
        {
            return TerrainFillGenerator.Generate(
                polygons,
                settings,
                cancellationToken);
        }

        var segments = new List<Point2[]>();
        var scanlines = 0;
        var length = 0.0;
        foreach (var angle in PatternAngles(
                     settings.Fill.Pattern,
                     settings.Fill.AngleDegrees))
        {
            GenerateAnglePass(
                polygons,
                angle,
                settings.Fill.SpacingMm,
                segments,
                ref scanlines,
                ref length,
                cancellationToken);
        }

        var stats = new NativeFillStats(
            settings.Fill.Pattern.ToString().ToLowerInvariant(),
            polygons.Length,
            scanlines,
            segments.Count,
            length);
        return new HatchFillResult(
            segments,
            stats,
            new PlanMotionDiagnostic(
                "SHAPE_FILL",
                $"Generated {segments.Count} {stats.Pattern} segments across " +
                $"{polygons.Length} closed regions."));
    }

    private static IReadOnlyList<double> PatternAngles(
        PlannerFillPattern pattern,
        double baseAngle)
    {
        return pattern switch
        {
            PlannerFillPattern.Linear => [baseAngle],
            PlannerFillPattern.Crosshatch =>
                [baseAngle, baseAngle + 90.0],
            PlannerFillPattern.Diagonal =>
                [baseAngle + 45.0],
            PlannerFillPattern.DiagonalCrosshatch =>
                [baseAngle + 45.0, baseAngle + 135.0],
            PlannerFillPattern.Cubic =>
                [
                    baseAngle + 30.0,
                    baseAngle + 90.0,
                    baseAngle + 150.0
                ],
            _ => throw new NativePlanningNotSupportedException(
                $"Native line-family fill does not support pattern {pattern}.")
        };
    }

    internal static bool IsLatticePattern(PlannerFillPattern pattern)
    {
        return pattern is
            PlannerFillPattern.Dots or
            PlannerFillPattern.Circles or
            PlannerFillPattern.Diamonds or
            PlannerFillPattern.Hexagonal or
            PlannerFillPattern.Triangular;
    }

    private static bool HasConfiguredLatticeSize(
        PlannerFillSettings fill)
    {
        return fill.Pattern switch
        {
            PlannerFillPattern.Dots => fill.DotSpacingMm > 1e-9,
            PlannerFillPattern.Circles => fill.CircleSizeMm > 1e-9,
            PlannerFillPattern.Diamonds => fill.DiamondSizeMm > 1e-9,
            PlannerFillPattern.Hexagonal => fill.HexSizeMm > 1e-9,
            PlannerFillPattern.Triangular => fill.TriangleSizeMm > 1e-9,
            _ => false
        };
    }

    private static void GenerateAnglePass(
        IReadOnlyList<Point2[]> polygons,
        double angleDegrees,
        double spacing,
        ICollection<Point2[]> segments,
        ref int scanlines,
        ref double length,
        CancellationToken cancellationToken)
    {
        var radians = angleDegrees * Math.PI / 180.0;
        var rotated = polygons
            .Select(
                polygon => polygon
                    .Select(point => Rotate(point, -radians))
                    .ToArray())
            .ToArray();
        var minimumY = rotated.Min(polygon => polygon.Min(point => point.Y));
        var maximumY = rotated.Max(polygon => polygon.Max(point => point.Y));
        var firstLine = Math.Ceiling((minimumY - 1e-9) / spacing);
        var lastLine = Math.Floor((maximumY + 1e-9) / spacing);
        var lineCount = lastLine - firstLine + 1.0;
        if (lineCount > MaximumScanlines - scanlines)
        {
            throw new NativePlanningNotSupportedException(
                $"Native fill would require {lineCount:F0} scanlines, above the " +
                $"remaining {MaximumScanlines - scanlines} line limit.");
        }

        for (var line = firstLine; line <= lastLine; line++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            scanlines++;
            var y = line * spacing;
            var intersections = new List<double>();
            foreach (var polygon in rotated)
            {
                for (var index = 1; index < polygon.Length; index++)
                {
                    var first = polygon[index - 1];
                    var second = polygon[index];
                    if (!CrossesScanline(first.Y, second.Y, y))
                    {
                        continue;
                    }
                    var fraction = (y - first.Y) / (second.Y - first.Y);
                    intersections.Add(first.X + ((second.X - first.X) * fraction));
                }
            }
            intersections.Sort();
            for (var index = 1; index < intersections.Count; index += 2)
            {
                var start = new Point2(intersections[index - 1], y);
                var end = new Point2(intersections[index], y);
                var segmentLength = start.DistanceTo(end);
                if (segmentLength <= 1e-9)
                {
                    continue;
                }
                if (segments.Count >= MaximumHatchSegments)
                {
                    throw new NativePlanningNotSupportedException(
                        $"Native fill exceeded the {MaximumHatchSegments} segment limit.");
                }
                var worldStart = Rotate(start, radians);
                var worldEnd = Rotate(end, radians);
                segments.Add([worldStart, worldEnd]);
                length += segmentLength;
            }
        }
    }

    private static bool CrossesScanline(double first, double second, double y)
    {
        return (first <= y && second > y) ||
               (second <= y && first > y);
    }

    private static Point2 Rotate(Point2 point, double radians)
    {
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        return new Point2(
            (point.X * cos) - (point.Y * sin),
            (point.X * sin) + (point.Y * cos));
    }

    private static bool IsClosed(IReadOnlyList<Point2> contour)
    {
        return contour.Count > 2 &&
               contour[0].DistanceTo(contour[^1]) <= 1e-7;
    }

    private static HatchFillResult Empty(string pattern, int regions)
    {
        return new HatchFillResult(
            [],
            new NativeFillStats(pattern, regions, 0, 0, 0.0),
            null);
    }
}
