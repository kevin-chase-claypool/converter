using ConverterV2.Domain.Primitives;
using OpenTK.Mathematics;

namespace ConverterV2.Preview.Rendering;

public sealed record GpuPath(
    string Name,
    Vector2[] Vertices,
    Vector3 Color);

public sealed class GpuScene
{
    private readonly GpuPath[] _paths;

    public GpuScene(
        string sourceName,
        GeometryBounds bounds,
        IEnumerable<GpuPath> paths)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(paths);

        SourceName = sourceName;
        Bounds = bounds;
        _paths = paths.ToArray();
    }

    public string SourceName { get; }

    public GeometryBounds Bounds { get; }

    public IReadOnlyList<GpuPath> Paths => _paths;

    public int VertexCount => _paths.Sum(path => path.Vertices.Length);
}
