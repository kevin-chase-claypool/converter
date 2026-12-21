using ConverterV2.Domain.Geometry;
using ConverterV2.Domain.Primitives;
using ConverterV2.Domain.Scene;
using OpenTK.Mathematics;

namespace ConverterV2.Preview.Rendering;

public static class GpuSceneBuilder
{
    public static GpuScene Build(SvgScene scene, double curveTolerance = 0.10)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(curveTolerance, 0.0);

        var gpuPaths = new List<GpuPath>(scene.Paths.Count);
        var bounds = new List<GeometryBounds?>(scene.Paths.Count);

        foreach (var path in scene.Paths)
        {
            var flattened = PathFlattener.Flatten(path, curveTolerance);
            if (flattened.Count < 2)
            {
                continue;
            }

            bounds.Add(GeometryBounds.FromPoints(flattened));
            gpuPaths.Add(new GpuPath(
                path.Name,
                flattened
                    .Select(point => new Vector2(
                        (float)point.X,
                        (float)(scene.PageHeight - point.Y)))
                    .ToArray(),
                Vector3.Zero));
        }

        if (gpuPaths.Count == 0)
        {
            throw new InvalidOperationException("The SVG scene does not contain any renderable paths.");
        }

        var mergedBounds = GeometryBounds.Union(bounds)
            ?? throw new InvalidOperationException("The SVG scene has no geometry bounds.");
        return new GpuScene(
            scene.SourceName,
            mergedBounds,
            gpuPaths,
            backgroundColor: Vector3.One);
    }
}
