using ConverterV2.Domain.Geometry;
using ConverterV2.Domain.Primitives;

namespace ConverterV2.Tests;

public sealed class GeometryTests
{
    [Fact]
    public void Cubic_flattening_keeps_endpoints_and_bounds()
    {
        var path = new GeometryPath(
            "cubic",
            [
                new CubicBezierSegment(
                    new Point2(0.0, 0.0),
                    new Point2(0.0, 100.0),
                    new Point2(100.0, 100.0),
                    new Point2(100.0, 0.0))
            ],
            Affine2D.Identity,
            isClosed: false);

        var points = PathFlattener.Flatten(path, 0.05);
        var bounds = path.CalculateBounds(0.05);

        Assert.Equal(new Point2(0.0, 0.0), points[0]);
        Assert.Equal(new Point2(100.0, 0.0), points[^1]);
        Assert.InRange(bounds.MaxY, 74.0, 76.0);
        Assert.Equal(100.0, bounds.Width, 6);
    }

    [Fact]
    public void Arc_flattening_produces_a_half_circle()
    {
        var path = new GeometryPath(
            "arc",
            [
                new ArcSegment(
                    new Point2(10.0, 0.0),
                    new Point2(-10.0, 0.0),
                    10.0,
                    10.0,
                    0.0,
                    false,
                    true)
            ],
            Affine2D.Identity,
            isClosed: false);

        var bounds = path.CalculateBounds(0.01);

        Assert.Equal(-10.0, bounds.MinX, 3);
        Assert.Equal(10.0, bounds.MaxX, 3);
        Assert.Equal(10.0, bounds.MaxY, 3);
        Assert.Equal(0.0, bounds.MinY, 3);
    }

    [Fact]
    public void Affine_transform_is_applied_after_local_geometry()
    {
        var transform = new Affine2D(2.0, 0.0, 0.0, 3.0, 5.0, 7.0);
        var path = new GeometryPath(
            "line",
            [new LineSegment(new Point2(1.0, 2.0), new Point2(4.0, 6.0))],
            transform,
            isClosed: false);

        var points = PathFlattener.Flatten(path, 0.01);

        Assert.Equal(new Point2(7.0, 13.0), points[0]);
        Assert.Equal(new Point2(13.0, 25.0), points[1]);
    }
}
