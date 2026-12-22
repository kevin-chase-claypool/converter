using ConverterV2.Domain.Primitives;
using OpenTK.Mathematics;

namespace ConverterV2.Preview.Rendering;

public enum GpuPrimitive
{
    LineStrip,
    LineList,
    Triangles
}

public enum GpuBlendMode
{
    Alpha,
    Multiply
}

public sealed record GpuPath(
    string Name,
    Vector2[] Vertices,
    Vector3 Color,
    GpuPrimitive Primitive = GpuPrimitive.LineStrip,
    GpuBlendMode BlendMode = GpuBlendMode.Alpha,
    float Opacity = 1.0f);

public sealed class GpuScene
{
    public static readonly Vector3 DefaultBackgroundColor =
        new(0.012f, 0.023f, 0.038f);

    private readonly GpuPath[] _paths;
    private readonly GpuPath[] _overlays;

    public GpuScene(
        string sourceName,
        GeometryBounds bounds,
        IEnumerable<GpuPath> paths,
        Vector2? guideCenter = null,
        Vector3? backgroundColor = null,
        IEnumerable<GpuPath>? overlays = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(paths);

        SourceName = sourceName;
        Bounds = bounds;
        GuideCenter =
            guideCenter ??
            new Vector2(
                (float)bounds.Center.X,
                (float)bounds.Center.Y);
        ViewBounds =
            PreviewMachineGeometry.IncludeReferenceBounds(
                bounds,
                GuideCenter);
        BackgroundColor =
            backgroundColor ??
            DefaultBackgroundColor;
        _paths = paths.ToArray();
        _overlays = overlays?.ToArray() ?? [];
    }

    public string SourceName { get; }

    public GeometryBounds Bounds { get; }

    public GeometryBounds ViewBounds { get; }

    public Vector2 GuideCenter { get; }

    public Vector3 BackgroundColor { get; }

    public IReadOnlyList<GpuPath> Paths => _paths;

    public IReadOnlyList<GpuPath> Overlays => _overlays;

    public int VertexCount => _paths.Sum(path => path.Vertices.Length);
}
