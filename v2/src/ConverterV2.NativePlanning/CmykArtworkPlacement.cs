using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class CmykArtworkPlacement
{
    public const double MinimumScale = 0.1;
    public const double MaximumScale = 10.0;
    public const double MaximumOffsetMm = 1000.0;

    private const double Epsilon = 1e-9;

    public static double EffectiveScale(
        PlannerFitMode fitMode,
        double artworkScale)
    {
        return fitMode == PlannerFitMode.Manual
            ? artworkScale
            : 1.0;
    }

    public static void Validate(
        PlannerFitMode fitMode,
        double artworkScale,
        double offsetXmm,
        double offsetYmm)
    {
        if (!Enum.IsDefined(fitMode))
        {
            throw new ArgumentOutOfRangeException(
                nameof(fitMode),
                "CMYK artwork fit mode is not supported.");
        }
        if (!double.IsFinite(artworkScale) ||
            artworkScale is < MinimumScale or > MaximumScale)
        {
            throw new ArgumentOutOfRangeException(
                nameof(artworkScale),
                $"CMYK artwork scale must be between {MinimumScale * 100.0:0} and {MaximumScale * 100.0:0} percent.");
        }
        if (!double.IsFinite(offsetXmm) ||
            Math.Abs(offsetXmm) > MaximumOffsetMm ||
            !double.IsFinite(offsetYmm) ||
            Math.Abs(offsetYmm) > MaximumOffsetMm)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offsetXmm),
                $"CMYK artwork placement offsets must be between -{MaximumOffsetMm:0} and +{MaximumOffsetMm:0} mm.");
        }
    }

    public static Point2[][] TransformMarks(
        IReadOnlyList<Point2[]> marks,
        double pageWidthMm,
        double pageHeightMm,
        PlannerFitMode fitMode,
        double artworkScale,
        double offsetXmm,
        double offsetYmm)
    {
        ArgumentNullException.ThrowIfNull(marks);
        Validate(
            fitMode,
            artworkScale,
            offsetXmm,
            offsetYmm);
        if (!double.IsFinite(pageWidthMm) ||
            pageWidthMm <= 0.0 ||
            !double.IsFinite(pageHeightMm) ||
            pageHeightMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageWidthMm),
                "CMYK page dimensions must be finite and positive.");
        }
        var factor = EffectiveScale(
            fitMode,
            artworkScale);
        if (Math.Abs(factor - 1.0) <= Epsilon &&
            Math.Abs(offsetXmm) <= Epsilon &&
            Math.Abs(offsetYmm) <= Epsilon)
        {
            return marks
                .Select(mark => mark.ToArray())
                .ToArray();
        }
        var centreX = pageWidthMm / 2.0;
        var centreY = pageHeightMm / 2.0;
        var result = new List<Point2[]>();
        foreach (var mark in marks)
        {
            if (mark.Length == 0)
            {
                continue;
            }
            var mapped = mark
                .Select(
                    point => new Point2(
                        centreX +
                        ((point.X - centreX) * factor) +
                        offsetXmm,
                        centreY +
                        ((point.Y - centreY) * factor) +
                        offsetYmm))
                .ToArray();
            if (mapped.Length == 1)
            {
                if (mapped[0].X >= -Epsilon &&
                    mapped[0].X <= pageWidthMm + Epsilon &&
                    mapped[0].Y >= -Epsilon &&
                    mapped[0].Y <= pageHeightMm + Epsilon)
                {
                    result.Add([mapped[0]]);
                }
                continue;
            }
            ClipPolylineToPage(
                mapped,
                pageWidthMm,
                pageHeightMm,
                result);
        }
        return result.ToArray();
    }

    public static CmykFixedAngleScreenStats DescribeTransformedStats(
        CmykFixedAngleScreenStats stats,
        IReadOnlyList<Point2[]> marks)
    {
        var points = 0;
        var drawLength = 0.0;
        foreach (var mark in marks)
        {
            points += mark.Length;
            for (var index = 1;
                 index < mark.Length;
                 index++)
            {
                var dx = mark[index].X - mark[index - 1].X;
                var dy = mark[index].Y - mark[index - 1].Y;
                drawLength += Math.Sqrt(
                    (dx * dx) + (dy * dy));
            }
        }
        return stats with
        {
            Marks = marks.Count,
            Points = points,
            DrawLengthMm = drawLength
        };
    }

    private static void ClipPolylineToPage(
        IReadOnlyList<Point2> mapped,
        double pageWidthMm,
        double pageHeightMm,
        List<Point2[]> result)
    {
        List<Point2>? current = null;
        for (var index = 1;
             index < mapped.Count;
             index++)
        {
            var start = mapped[index - 1];
            var end = mapped[index];
            if (!ClipSegment(
                    start,
                    end,
                    pageWidthMm,
                    pageHeightMm,
                    out var clippedStart,
                    out var clippedEnd))
            {
                Flush(current, result);
                current = null;
                continue;
            }
            if (current is null)
            {
                current = [clippedStart, clippedEnd];
            }
            else if (SamePoint(current[^1], clippedStart))
            {
                current.Add(clippedEnd);
            }
            else
            {
                Flush(current, result);
                current = [clippedStart, clippedEnd];
            }
            if (!SamePoint(clippedEnd, end))
            {
                Flush(current, result);
                current = null;
            }
        }
        Flush(current, result);
    }

    private static bool ClipSegment(
        Point2 start,
        Point2 end,
        double width,
        double height,
        out Point2 clippedStart,
        out Point2 clippedEnd)
    {
        var t0 = 0.0;
        var t1 = 1.0;
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        if (!ClipBoundary(-dx, start.X, ref t0, ref t1) ||
            !ClipBoundary(dx, width - start.X, ref t0, ref t1) ||
            !ClipBoundary(-dy, start.Y, ref t0, ref t1) ||
            !ClipBoundary(dy, height - start.Y, ref t0, ref t1) ||
            t1 - t0 <= Epsilon)
        {
            clippedStart = default;
            clippedEnd = default;
            return false;
        }
        clippedStart = new Point2(
            start.X + (dx * t0),
            start.Y + (dy * t0));
        clippedEnd = new Point2(
            start.X + (dx * t1),
            start.Y + (dy * t1));
        return true;
    }

    private static bool ClipBoundary(
        double direction,
        double distance,
        ref double t0,
        ref double t1)
    {
        if (Math.Abs(direction) <= Epsilon)
        {
            return distance >= -Epsilon;
        }
        var ratio = distance / direction;
        if (direction < 0.0)
        {
            if (ratio > t1)
            {
                return false;
            }
            if (ratio > t0)
            {
                t0 = ratio;
            }
        }
        else
        {
            if (ratio < t0)
            {
                return false;
            }
            if (ratio < t1)
            {
                t1 = ratio;
            }
        }
        return true;
    }

    private static void Flush(
        List<Point2>? current,
        List<Point2[]> result)
    {
        if (current is { Count: >= 2 })
        {
            result.Add(current.ToArray());
        }
    }

    private static bool SamePoint(
        Point2 first,
        Point2 second)
    {
        return Math.Abs(first.X - second.X) <= Epsilon &&
            Math.Abs(first.Y - second.Y) <= Epsilon;
    }
}
