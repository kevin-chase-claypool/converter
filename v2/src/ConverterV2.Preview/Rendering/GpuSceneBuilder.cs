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
                flattened.Select(point => new Vector2((float)point.X, (float)point.Y)).ToArray(),
                ToUnitColor(path.Color)));
        }

        if (gpuPaths.Count == 0)
        {
            throw new InvalidOperationException("The SVG scene does not contain any renderable paths.");
        }

        var mergedBounds = GeometryBounds.Union(bounds)
            ?? throw new InvalidOperationException("The SVG scene has no geometry bounds.");
        return new GpuScene(scene.SourceName, mergedBounds, gpuPaths);
    }

    private static Vector3 ToUnitColor(RgbColor color)
    {
        var value = new Vector3(
            (float)(color.Red / 255.0),
            (float)(color.Green / 255.0),
            (float)(color.Blue / 255.0));

        // The SVG domain preserves its authored color. Near-black line art is
        // promoted only for this dark preview surface so it remains visible.
        return Math.Max(value.X, Math.Max(value.Y, value.Z)) <= 0.12f
            ? new Vector3(0.46f, 0.92f, 1.0f)
            : value;
    }
}
