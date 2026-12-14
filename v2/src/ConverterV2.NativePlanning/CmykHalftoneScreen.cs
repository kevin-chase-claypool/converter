using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public sealed record CmykHalftoneOptions
{
    public double SpacingMm { get; init; } = 3.0;

    public double AngleDegrees { get; init; }

    public double DotScale { get; init; } = 1.0;

    public double InkFloor { get; init; } = 0.06;

    public bool SolidDots { get; init; } = true;

    public int Overdraw { get; init; } = 1;

    public int MaximumMarks { get; init; } = 5000;
}

public sealed record CmykHalftoneStats(
    double EffectiveSpacingMm,
    int BaseDots,
    int GridRows,
    int Samples,
    int Passes,
    int Marks,
    int Points,
    double DrawLengthMm);

public sealed record CmykHalftoneResult(
    CmykChannel Channel,
    IReadOnlyList<Point2[]> Marks,
    CmykHalftoneStats Stats);

public static class CmykHalftoneScreen
{
    public const int CircleSteps = 8;
    public const int SpiralSteps = 14;
    public const int MaximumSamples = 2_000_000;

    private const double Epsilon = 1e-9;

    public static CmykHalftoneResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykHalftoneOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        options ??= new CmykHalftoneOptions();
        if (!double.IsFinite(options.SpacingMm) ||
            options.SpacingMm <= 0.0 ||
            !double.IsFinite(options.AngleDegrees) ||
            !double.IsFinite(options.DotScale) ||
            !double.IsFinite(options.InkFloor) ||
            options.DotScale < 0.0 ||
            options.InkFloor < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Halftone screen controls must be finite and non-negative.");
        }
        if (options.Overdraw is < 1 or > 3)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Halftone overdraw must be between one and three passes.");
        }
        if (options.MaximumMarks < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Maximum halftone marks must be positive.");
        }

        var geometry = prepared.Geometry;
        var left = geometry.OffsetXmm;
        var top = geometry.OffsetYmm;
        var right = left + geometry.WidthMm;
        var bottom = top + geometry.HeightMm;
        var spacing = Math.Max(0.2, options.SpacingMm);
        var area = Math.Max(
            0.0,
            (right - left) * (bottom - top));
        var cap = Math.Max(16, options.MaximumMarks);
        var estimate =
            spacing > 0.0
                ? area / (spacing * spacing)
                : 0.0;
        if (estimate > cap)
        {
            spacing *= Math.Sqrt(estimate / cap);
        }

        var angle =
            options.AngleDegrees *
            Math.PI /
            180.0;
        var cosine = Math.Cos(angle);
        var sine = Math.Sin(angle);
        var corners = new[]
        {
            new Point2(left, top),
            new Point2(right, top),
            new Point2(right, bottom),
            new Point2(left, bottom)
        };
        var rotated = corners
            .Select(point => Rotate(point, -angle))
            .ToArray();
        var minimumX =
            rotated.Min(point => point.X) - spacing;
        var maximumX =
            rotated.Max(point => point.X) + spacing;
        var minimumY =
            rotated.Min(point => point.Y) - spacing;
        var maximumY =
            rotated.Max(point => point.Y) + spacing;
        var tone = prepared.Tones[channel];
        var maximumRadius = spacing * 0.5;
        var contours = new List<Point2[]>();
        var gridRows = 0;
        var samples = 0;
        var baseline =
            Math.Floor(minimumY / spacing) * spacing;
        while (baseline <= maximumY + Epsilon)
        {
            cancellationToken.ThrowIfCancellationRequested();
            gridRows++;
            var x =
                Math.Floor(minimumX / spacing) * spacing;
            while (x <= maximumX + Epsilon)
            {
                if ((samples & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                if (samples >= MaximumSamples)
                {
                    throw new NativePlanningNotSupportedException(
                        $"Halftone screen exceeded the {MaximumSamples} sample limit.");
                }
                samples++;
                var world = Rotate(
                    new Point2(x, baseline),
                    angle);
                var value = SampleTone(
                    tone,
                    geometry,
                    world.X,
                    world.Y);
                if (value >= options.InkFloor)
                {
                    var radius = Math.Min(
                        maximumRadius,
                        maximumRadius *
                        Math.Sqrt(value) *
                        options.DotScale);
                    if (radius > Epsilon)
                    {
                        contours.Add(
                            Circle(
                                world,
                                radius));
                    }
                }
                x += spacing;
            }
            baseline += spacing;
        }

        var baseDots = contours.Count;
        var marks = options.SolidDots
            ? contours
                .Select(SolidDot)
                .Where(mark => mark.Length >= 2)
                .ToList()
            : contours;
        marks = ApplyOverdraw(
            marks,
            options.Overdraw,
            spacing);
        var points = marks.Sum(mark => mark.Length);
        var drawLength = marks.Sum(
            mark =>
            {
                var length = 0.0;
                for (var index = 1;
                     index < mark.Length;
                     index++)
                {
                    length +=
                        mark[index - 1].DistanceTo(
                            mark[index]);
                }
                return length;
            });
        return new CmykHalftoneResult(
            channel,
            marks,
            new CmykHalftoneStats(
                spacing,
                baseDots,
                gridRows,
                samples,
                options.Overdraw,
                marks.Count,
                points,
                drawLength));
    }

    private static Point2[] Circle(
        Point2 center,
        double radius)
    {
        var points = new Point2[CircleSteps + 1];
        for (var index = 0;
             index <= CircleSteps;
             index++)
        {
            var angle =
                2.0 *
                Math.PI *
                index /
                CircleSteps;
            points[index] = new Point2(
                center.X + (Math.Cos(angle) * radius),
                center.Y + (Math.Sin(angle) * radius));
        }
        return points;
    }

    private static Point2[] SolidDot(Point2[] contour)
    {
        if (contour.Length < 3)
        {
            return [];
        }
        var center = new Point2(
            contour.Average(point => point.X),
            contour.Average(point => point.Y));
        var radius =
            0.5 *
            (contour.Max(point => point.X) -
             contour.Min(point => point.X));
        if (radius <= Epsilon)
        {
            return [];
        }
        var points = new Point2[SpiralSteps + 1];
        for (var index = 0;
             index <= SpiralSteps;
             index++)
        {
            var fraction =
                (double)index / SpiralSteps;
            var angle =
                2.0 *
                Math.PI *
                2.0 *
                fraction;
            points[index] = new Point2(
                center.X +
                (Math.Cos(angle) * radius * fraction),
                center.Y +
                (Math.Sin(angle) * radius * fraction));
        }
        return points;
    }

    private static List<Point2[]> ApplyOverdraw(
        IReadOnlyList<Point2[]> marks,
        int passes,
        double spacing)
    {
        var output = marks.ToList();
        if (passes <= 1 || marks.Count == 0)
        {
            return output;
        }
        var radius = Math.Min(
            0.25,
            Math.Max(0.04, spacing * 0.05));
        for (var pass = 1; pass < passes; pass++)
        {
            var angle =
                2.0 *
                Math.PI *
                pass /
                passes;
            var delta = new Point2(
                Math.Cos(angle) * radius * pass,
                Math.Sin(angle) * radius * pass);
            output.AddRange(
                marks.Select(
                    mark => mark
                        .Select(point => point + delta)
                        .ToArray()));
        }
        return output;
    }

    private static double SampleTone(
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var right =
            geometry.OffsetXmm + geometry.WidthMm;
        var bottom =
            geometry.OffsetYmm + geometry.HeightMm;
        if (x < geometry.OffsetXmm ||
            x > right ||
            y < geometry.OffsetYmm ||
            y > bottom)
        {
            return 0.0;
        }
        var column = Math.Clamp(
            (int)((x - geometry.OffsetXmm) /
                  geometry.WidthMm *
                  geometry.PixelWidth),
            0,
            geometry.PixelWidth - 1);
        var row = Math.Clamp(
            (int)((y - geometry.OffsetYmm) /
                  geometry.HeightMm *
                  geometry.PixelHeight),
            0,
            geometry.PixelHeight - 1);
        return tone[(row * geometry.PixelWidth) + column];
    }

    private static Point2 Rotate(
        Point2 point,
        double radians)
    {
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine));
    }
}
