using ConverterV2.Preview.Camera;
using OpenTK.Mathematics;

namespace ConverterV2.Tests;

public sealed class Viewport2DTests
{
    [Fact]
    public void Zoom_keeps_the_world_point_under_the_cursor()
    {
        var viewport = new Viewport2D();
        var size = new Vector2d(1000.0, 800.0);
        viewport.Reset(new ViewportExtent(20.0, 10.0, 100.0, size.X, size.Y));
        var cursor = new Vector2d(740.0, 210.0);
        var before = viewport.WorldFromScreen(cursor, size);

        viewport.ZoomAt(cursor, size, 1.75);
        var after = viewport.WorldFromScreen(cursor, size);

        Assert.Equal(before.X, after.X, 8);
        Assert.Equal(before.Y, after.Y, 8);
        Assert.True(viewport.Scale > 1.0);
    }

    [Fact]
    public void Pan_changes_only_the_camera_translation()
    {
        var viewport = new Viewport2D();
        viewport.Reset(new ViewportExtent(20.0, 10.0, 100.0, 1000.0, 800.0));
        var scaleBefore = viewport.Scale;
        var panBefore = viewport.Pan;

        viewport.PanByPixels(new Vector2d(50.0, -25.0));

        Assert.Equal(panBefore.X - (50.0 / scaleBefore), viewport.Pan.X, 8);
        Assert.Equal(panBefore.Y + (25.0 / scaleBefore), viewport.Pan.Y, 8);
        Assert.Equal(scaleBefore, viewport.Scale);
    }
}
