using OpenTK.Mathematics;

namespace ConverterV2.Preview.Camera;

public sealed class Viewport2D
{
    public const double MinimumScale = 0.20;
    public const double MaximumScale = 40.0;

    public double Scale { get; private set; } = 1.0;

    public Vector2d Pan { get; private set; }

    public Vector2d WorldFromScreen(Vector2d screenPoint, Vector2d viewportSize)
    {
        var centered = screenPoint - (viewportSize / 2.0);
        return Pan + (centered / Scale);
    }

    public void PanByPixels(Vector2d screenDelta)
    {
        Pan -= screenDelta / Scale;
    }

    public void ZoomAt(
        Vector2d screenPoint,
        Vector2d viewportSize,
        double scaleMultiplier)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(scaleMultiplier, 0.0);

        var worldBeforeZoom = WorldFromScreen(screenPoint, viewportSize);
        Scale = Math.Clamp(Scale * scaleMultiplier, MinimumScale, MaximumScale);

        var centered = screenPoint - (viewportSize / 2.0);
        Pan = worldBeforeZoom - (centered / Scale);
    }

    public void Reset(ViewportExtent extent)
    {
        ArgumentNullException.ThrowIfNull(extent);

        Scale = Math.Clamp(
            Math.Min(extent.ViewportWidth, extent.ViewportHeight) /
            (Math.Max(extent.WorldRadius, 1.0) * 2.2),
            MinimumScale,
            MaximumScale);
        Pan = new Vector2d(extent.CenterX, extent.CenterY);
    }

    public Matrix4 CreateProjection(int logicalWidth, int logicalHeight)
    {
        var safeWidth = Math.Max(logicalWidth, 1);
        var safeHeight = Math.Max(logicalHeight, 1);
        var halfWidth = safeWidth / (2.0 * Scale);
        var halfHeight = safeHeight / (2.0 * Scale);

        return Matrix4.CreateOrthographicOffCenter(
            (float)(Pan.X - halfWidth),
            (float)(Pan.X + halfWidth),
            (float)(Pan.Y - halfHeight),
            (float)(Pan.Y + halfHeight),
            -1.0f,
            1.0f);
    }
}

public sealed record ViewportExtent(
    double CenterX,
    double CenterY,
    double WorldRadius,
    double ViewportWidth,
    double ViewportHeight);
