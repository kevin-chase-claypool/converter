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
        double offsetYmm,
        double clipRadiusMm =
            PlotterMachineGeometry.DrawAreaRadiusMm)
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
        if (!double.IsFinite(clipRadiusMm) ||
            clipRadiusMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(clipRadiusMm),
                "CMYK artwork clip radius must be finite and positive.");
        }
        var factor = EffectiveScale(
            fitMode,
            artworkScale);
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
                var dx = mapped[0].X - centreX;
                var dy = mapped[0].Y - centreY;
                var radius =
                    clipRadiusMm + Epsilon;
                if ((dx * dx) + (dy * dy) <=
                    radius * radius)
                {
                    result.Add([mapped[0]]);
                }
                continue;
            }
            ClipPolylineToDrawableArea(
                mapped,
                centreX,
                centreY,
                clipRadiusMm,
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

    public static IReadOnlyList<Point2[]> ClipPolylinesToCircle(
        IReadOnlyList<Point2[]> polylines,
        double centreX,
        double centreY,
        double radiusMm)
    {
        ArgumentNullException.ThrowIfNull(polylines);
        if (!double.IsFinite(centreX) ||
            !double.IsFinite(centreY) ||
            !double.IsFinite(radiusMm) ||
            radiusMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(radiusMm),
                "Polyline clip center and radius must be finite and the radius positive.");
        }
        var result = new List<Point2[]>();
        foreach (var polyline in polylines)
        {
            if (polyline.Length == 0)
            {
                continue;
            }
            if (polyline.Length == 1)
            {
                var dx = polyline[0].X - centreX;
                var dy = polyline[0].Y - centreY;
                if ((dx * dx) + (dy * dy) <=
                    (radiusMm + Epsilon) *
                    (radiusMm + Epsilon))
                {
                    result.Add([polyline[0]]);
                }
                continue;
            }
            ClipPolylineToDrawableArea(
                polyline,
                centreX,
                centreY,
                radiusMm,
                result);
        }
        return result.ToArray();
    }

    private static void ClipPolylineToDrawableArea(
        IReadOnlyList<Point2> mapped,
        double centreX,
        double centreY,
        double radiusMm,
        List<Point2[]> result)
    {
        List<Point2>? current = null;
        for (var index = 1;
             index < mapped.Count;
             index++)
        {
            var start = mapped[index - 1];
            var end = mapped[index];
            if (!ClipSegmentToCircle(
                    start,
                    end,
                    centreX,
                    centreY,
                    radiusMm,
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

    private static bool ClipSegmentToCircle(
        Point2 start,
        Point2 end,
        double centreX,
        double centreY,
        double radius,
        out Point2 clippedStart,
        out Point2 clippedEnd)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var offsetX = start.X - centreX;
        var offsetY = start.Y - centreY;
        var a = (dx * dx) + (dy * dy);
        var c =
            (offsetX * offsetX) +
            (offsetY * offsetY) -
            (radius * radius);
        if (a <= Epsilon)
        {
            if (c <= Epsilon)
            {
                clippedStart = start;
                clippedEnd = end;
                return true;
            }
            clippedStart = default;
            clippedEnd = default;
            return false;
        }
        var b =
            2.0 *
            ((offsetX * dx) +
             (offsetY * dy));
        var discriminant =
            (b * b) -
            (4.0 * a * c);
        if (discriminant < 0.0)
        {
            clippedStart = default;
            clippedEnd = default;
            return false;
        }
        var root =
            Math.Sqrt(
                Math.Max(0.0, discriminant));
        var t0 = Math.Max(
            0.0,
            (-b - root) / (2.0 * a));
        var t1 = Math.Min(
            1.0,
            (-b + root) / (2.0 * a));
        if (t1 - t0 <= Epsilon)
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
