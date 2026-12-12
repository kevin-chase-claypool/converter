using ConverterV2.Domain.Primitives;

namespace ConverterV2.Domain.Geometry;

public static class PathFlattener
{
    private const int MaximumCurveDepth = 20;

    public static IReadOnlyList<Point2> Flatten(GeometryPath path, double tolerance)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(tolerance, 0.0);

        var points = new List<Point2>();
        var current = default(Point2?);

        foreach (var segment in path.Segments)
        {
            var segmentPoints = FlattenSegment(segment, tolerance);
            if (current is null || current.Value.DistanceTo(segmentPoints[0]) > 1e-9)
            {
                AddPoint(points, path.Transform.Transform(segmentPoints[0]));
            }

            foreach (var point in segmentPoints.Skip(1))
            {
                AddPoint(points, path.Transform.Transform(point));
            }

            current = segmentPoints[^1];
        }

        return points;
    }

    private static IReadOnlyList<Point2> FlattenSegment(GeometrySegment segment, double tolerance)
    {
        return segment switch
        {
            LineSegment line => [line.Start, line.End],
            CubicBezierSegment cubic => FlattenCubic(cubic, tolerance),
            QuadraticBezierSegment quadratic => FlattenCubic(
                new CubicBezierSegment(
                    quadratic.Start,
                    quadratic.Start + ((quadratic.Control - quadratic.Start) * (2.0 / 3.0)),
                    quadratic.End + ((quadratic.Control - quadratic.End) * (2.0 / 3.0)),
                    quadratic.End),
                tolerance),
            ArcSegment arc => FlattenArc(arc, tolerance),
            _ => throw new NotSupportedException($"Unsupported geometry segment {segment.GetType().Name}.")
        };
    }

    private static IReadOnlyList<Point2> FlattenCubic(CubicBezierSegment segment, double tolerance)
    {
        var points = new List<Point2> { segment.Start };
        SubdivideCubic(segment, tolerance, 0, points);
        return points;
    }

    private static void SubdivideCubic(
        CubicBezierSegment segment,
        double tolerance,
        int depth,
        ICollection<Point2> points)
    {
        if (depth >= MaximumCurveDepth ||
            (DistanceToLine(segment.FirstControl, segment.Start, segment.End) <= tolerance &&
             DistanceToLine(segment.SecondControl, segment.Start, segment.End) <= tolerance))
        {
            points.Add(segment.End);
            return;
        }

        var firstControlMid = Midpoint(segment.Start, segment.FirstControl);
        var controlsMid = Midpoint(segment.FirstControl, segment.SecondControl);
        var secondControlMid = Midpoint(segment.SecondControl, segment.End);
        var firstHalfMid = Midpoint(firstControlMid, controlsMid);
        var secondHalfMid = Midpoint(controlsMid, secondControlMid);
        var split = Midpoint(firstHalfMid, secondHalfMid);

        SubdivideCubic(
            new CubicBezierSegment(segment.Start, firstControlMid, firstHalfMid, split),
            tolerance,
            depth + 1,
            points);
        SubdivideCubic(
            new CubicBezierSegment(split, secondHalfMid, secondControlMid, segment.End),
            tolerance,
            depth + 1,
            points);
    }

    private static IReadOnlyList<Point2> FlattenArc(ArcSegment segment, double tolerance)
    {
        if (segment.Start.DistanceTo(segment.End) <= 1e-12)
        {
            return [segment.Start, segment.End];
        }

        var radiusX = Math.Abs(segment.RadiusX);
        var radiusY = Math.Abs(segment.RadiusY);
        if (radiusX <= 1e-12 || radiusY <= 1e-12)
        {
            return [segment.Start, segment.End];
        }

        var phi = segment.RotationDegrees * Math.PI / 180.0;
        var cosPhi = Math.Cos(phi);
        var sinPhi = Math.Sin(phi);
        var deltaX = (segment.Start.X - segment.End.X) / 2.0;
        var deltaY = (segment.Start.Y - segment.End.Y) / 2.0;
        var startX = (cosPhi * deltaX) + (sinPhi * deltaY);
        var startY = (-sinPhi * deltaX) + (cosPhi * deltaY);

        var radiusScale =
            (startX * startX / (radiusX * radiusX)) +
            (startY * startY / (radiusY * radiusY));
        if (radiusScale > 1.0)
        {
            var scale = Math.Sqrt(radiusScale);
            radiusX *= scale;
            radiusY *= scale;
        }

        var radiusXSquared = radiusX * radiusX;
        var radiusYSquared = radiusY * radiusY;
        var numerator =
            (radiusXSquared * radiusYSquared) -
            (radiusXSquared * startY * startY) -
            (radiusYSquared * startX * startX);
        var denominator =
            (radiusXSquared * startY * startY) +
            (radiusYSquared * startX * startX);
        var coefficient = denominator <= 1e-24
            ? 0.0
            : Math.Sqrt(Math.Max(0.0, numerator / denominator));
        if (segment.LargeArc == segment.Sweep)
        {
            coefficient = -coefficient;
        }

        var centerXPrime = coefficient * radiusX * startY / radiusY;
        var centerYPrime = -coefficient * radiusY * startX / radiusX;
        var middleX = (segment.Start.X + segment.End.X) / 2.0;
        var middleY = (segment.Start.Y + segment.End.Y) / 2.0;
        var centerX = (cosPhi * centerXPrime) - (sinPhi * centerYPrime) + middleX;
        var centerY = (sinPhi * centerXPrime) + (cosPhi * centerYPrime) + middleY;

        var startVectorX = (startX - centerXPrime) / radiusX;
        var startVectorY = (startY - centerYPrime) / radiusY;
        var endVectorX = (-startX - centerXPrime) / radiusX;
        var endVectorY = (-startY - centerYPrime) / radiusY;
        var startAngle = Math.Atan2(startVectorY, startVectorX);
        var deltaAngle = Math.Atan2(
            (startVectorX * endVectorY) - (startVectorY * endVectorX),
            (startVectorX * endVectorX) + (startVectorY * endVectorY));

        if (!segment.Sweep && deltaAngle > 0.0)
        {
            deltaAngle -= 2.0 * Math.PI;
        }
        else if (segment.Sweep && deltaAngle < 0.0)
        {
            deltaAngle += 2.0 * Math.PI;
        }

        var maximumRadius = Math.Max(radiusX, radiusY);
        var ratio = Math.Clamp(1.0 - (tolerance / maximumRadius), -1.0, 1.0);
        var maximumAngle = Math.Min(Math.PI / 18.0, 2.0 * Math.Acos(ratio));
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(deltaAngle) / maximumAngle));
        var points = new List<Point2>(steps + 1) { segment.Start };

        for (var index = 1; index <= steps; index++)
        {
            var angle = startAngle + (deltaAngle * index / steps);
            var ellipseX = radiusX * Math.Cos(angle);
            var ellipseY = radiusY * Math.Sin(angle);
            points.Add(new Point2(
                centerX + (cosPhi * ellipseX) - (sinPhi * ellipseY),
                centerY + (sinPhi * ellipseX) + (cosPhi * ellipseY)));
        }

        points[^1] = segment.End;
        return points;
    }

    private static double DistanceToLine(Point2 point, Point2 start, Point2 end)
    {
        var deltaX = end.X - start.X;
        var deltaY = end.Y - start.Y;
        var lengthSquared = (deltaX * deltaX) + (deltaY * deltaY);
        if (lengthSquared <= 1e-24)
        {
            return point.DistanceTo(start);
        }

        var projection =
            (((point.X - start.X) * deltaX) + ((point.Y - start.Y) * deltaY)) /
            lengthSquared;
        projection = Math.Clamp(projection, 0.0, 1.0);
        var nearest = new Point2(start.X + (projection * deltaX), start.Y + (projection * deltaY));
        return point.DistanceTo(nearest);
    }

    private static Point2 Midpoint(Point2 left, Point2 right)
    {
        return new Point2((left.X + right.X) / 2.0, (left.Y + right.Y) / 2.0);
    }

    private static void AddPoint(ICollection<Point2> points, Point2 point)
    {
        if (points.Count == 0 || points.Last().DistanceTo(point) > 1e-9)
        {
            points.Add(point);
        }
    }
}
