namespace ConverterV2.Domain.Primitives;

public readonly record struct Point2(double X, double Y)
{
    public static Point2 Origin { get; } = new(0.0, 0.0);

    public static Point2 operator +(Point2 left, Point2 right)
    {
        return new Point2(left.X + right.X, left.Y + right.Y);
    }

    public static Point2 operator -(Point2 left, Point2 right)
    {
        return new Point2(left.X - right.X, left.Y - right.Y);
    }

    public static Point2 operator *(Point2 point, double scale)
    {
        return new Point2(point.X * scale, point.Y * scale);
    }

    public double DistanceTo(Point2 other)
    {
        var deltaX = X - other.X;
        var deltaY = Y - other.Y;
        return Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
    }
}
