namespace ConverterV2.Domain.Primitives;

public readonly record struct Affine2D(
    double M11,
    double M12,
    double M21,
    double M22,
    double OffsetX,
    double OffsetY)
{
    public static Affine2D Identity { get; } = new(1.0, 0.0, 0.0, 1.0, 0.0, 0.0);

    public bool IsIdentity =>
        M11 == 1.0 &&
        M12 == 0.0 &&
        M21 == 0.0 &&
        M22 == 1.0 &&
        OffsetX == 0.0 &&
        OffsetY == 0.0;

    public Point2 Transform(Point2 point)
    {
        return new Point2(
            (point.X * M11) + (point.Y * M21) + OffsetX,
            (point.X * M12) + (point.Y * M22) + OffsetY);
    }

    public static Affine2D CreateTranslation(double offsetX, double offsetY)
    {
        return new Affine2D(1.0, 0.0, 0.0, 1.0, offsetX, offsetY);
    }

    public static Affine2D operator *(Affine2D parent, Affine2D child)
    {
        return new Affine2D(
            (parent.M11 * child.M11) + (parent.M21 * child.M12),
            (parent.M12 * child.M11) + (parent.M22 * child.M12),
            (parent.M11 * child.M21) + (parent.M21 * child.M22),
            (parent.M12 * child.M21) + (parent.M22 * child.M22),
            (parent.M11 * child.OffsetX) + (parent.M21 * child.OffsetY) + parent.OffsetX,
            (parent.M12 * child.OffsetX) + (parent.M22 * child.OffsetY) + parent.OffsetY);
    }
}
