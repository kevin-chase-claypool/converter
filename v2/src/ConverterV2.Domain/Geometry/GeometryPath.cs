using ConverterV2.Domain.Primitives;

namespace ConverterV2.Domain.Geometry;

public sealed class GeometryPath
{
    private readonly GeometrySegment[] _segments;

    public GeometryPath(
        string name,
        IEnumerable<GeometrySegment> segments,
        Affine2D transform,
        bool isClosed,
        RgbColor? color = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(segments);

        _segments = segments.ToArray();
        if (_segments.Length == 0)
        {
            throw new ArgumentException("A geometry path requires at least one segment.", nameof(segments));
        }

        Name = name;
        Transform = transform;
        IsClosed = isClosed;
        Color = color ?? RgbColor.Black;
    }

    public string Name { get; }

    public IReadOnlyList<GeometrySegment> Segments => _segments;

    public Affine2D Transform { get; }

    public bool IsClosed { get; }

    public RgbColor Color { get; }

    public GeometryBounds CalculateBounds(double tolerance = 0.01)
    {
        return GeometryBounds.FromPoints(PathFlattener.Flatten(this, tolerance));
    }
}
