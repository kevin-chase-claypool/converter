namespace ConverterV2.Domain.Primitives;

public readonly record struct GeometryBounds(
    double MinX,
    double MinY,
    double MaxX,
    double MaxY)
{
    public double Width => MaxX - MinX;

    public double Height => MaxY - MinY;

    public Point2 Center => new((MinX + MaxX) / 2.0, (MinY + MaxY) / 2.0);

    public static GeometryBounds FromPoints(IEnumerable<Point2> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var values = points as IReadOnlyCollection<Point2> ?? points.ToArray();
        if (values.Count == 0)
        {
            throw new ArgumentException("At least one point is required.", nameof(points));
        }

        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;

        foreach (var point in values)
        {
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        return new GeometryBounds(minX, minY, maxX, maxY);
    }

    public static GeometryBounds? Union(IEnumerable<GeometryBounds?> bounds)
    {
        ArgumentNullException.ThrowIfNull(bounds);

        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        var found = false;

        foreach (var value in bounds)
        {
            if (value is not { } current)
            {
                continue;
            }

            found = true;
            minX = Math.Min(minX, current.MinX);
            minY = Math.Min(minY, current.MinY);
            maxX = Math.Max(maxX, current.MaxX);
            maxY = Math.Max(maxY, current.MaxY);
        }

        return found ? new GeometryBounds(minX, minY, maxX, maxY) : null;
    }

    public static GeometryBounds Union(GeometryBounds left, GeometryBounds right)
    {
        return new GeometryBounds(
            Math.Min(left.MinX, right.MinX),
            Math.Min(left.MinY, right.MinY),
            Math.Max(left.MaxX, right.MaxX),
            Math.Max(left.MaxY, right.MaxY));
    }
}
