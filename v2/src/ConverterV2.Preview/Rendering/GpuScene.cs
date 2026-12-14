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
    GpuBlendMode BlendMode = GpuBlendMode.Alpha);

public sealed class GpuScene
{
    private readonly GpuPath[] _paths;

    public GpuScene(
        string sourceName,
        GeometryBounds bounds,
        IEnumerable<GpuPath> paths,
        Vector2? guideCenter = null)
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
        _paths = paths.ToArray();
    }

    public string SourceName { get; }

    public GeometryBounds Bounds { get; }

    public GeometryBounds ViewBounds { get; }

    public Vector2 GuideCenter { get; }

    public IReadOnlyList<GpuPath> Paths => _paths;

    public int VertexCount => _paths.Sum(path => path.Vertices.Length);
}
