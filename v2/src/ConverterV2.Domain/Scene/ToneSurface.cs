using ConverterV2.Domain.Primitives;

namespace ConverterV2.Domain.Scene;

public sealed class ToneSurface
{
    private readonly byte[] _darkness;

    public ToneSurface(
        GeometryBounds bounds,
        int width,
        int height,
        byte[] darkness)
    {
        ArgumentNullException.ThrowIfNull(darkness);
        if (!double.IsFinite(bounds.MinX) ||
            !double.IsFinite(bounds.MinY) ||
            !double.IsFinite(bounds.MaxX) ||
            !double.IsFinite(bounds.MaxY) ||
            bounds.Width <= 0.0 ||
            bounds.Height <= 0.0)
        {
            throw new ArgumentException(
                "Tone bounds must be finite and have a positive size.",
                nameof(bounds));
        }
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "Tone dimensions must be positive.");
        }
        var expectedLength = checked(width * height);
        if (darkness.Length != expectedLength)
        {
            throw new ArgumentException(
                $"Tone data must contain exactly {expectedLength} samples.",
                nameof(darkness));
        }

        Bounds = bounds;
        Width = width;
        Height = height;
        _darkness = darkness;
    }

    public GeometryBounds Bounds { get; }

    public int Width { get; }

    public int Height { get; }

    public double DarknessAt(Point2 point)
    {
        if (point.X < Bounds.MinX ||
            point.X > Bounds.MaxX ||
            point.Y < Bounds.MinY ||
            point.Y > Bounds.MaxY)
        {
            return 0.0;
        }

        var column = Math.Clamp(
            (int)((point.X - Bounds.MinX) /
                  Bounds.Width *
                  Width),
            0,
            Width - 1);
        var row = Math.Clamp(
            (int)((point.Y - Bounds.MinY) /
                  Bounds.Height *
                  Height),
            0,
            Height - 1);
        return _darkness[(row * Width) + column] / 255.0;
    }
}
