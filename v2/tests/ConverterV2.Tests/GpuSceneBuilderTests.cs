using ConverterV2.Preview.Rendering;
using ConverterV2.Svg;

namespace ConverterV2.Tests;

public sealed class GpuSceneBuilderTests
{
    [Fact]
    public void Sample_scene_is_populated_with_gpu_ready_vertices()
    {
        var domainScene = SvgSceneReader.ReadFile(FixturePaths.Svg("sample.svg"));
        var gpuScene = GpuSceneBuilder.Build(domainScene, curveTolerance: 0.10);

        Assert.Equal(3, gpuScene.Paths.Count);
        Assert.True(gpuScene.VertexCount >= 50);
        Assert.All(gpuScene.Paths, path => Assert.True(path.Vertices.Length >= 2));
        Assert.Equal(5.0, gpuScene.Bounds.MinX, 2);
        Assert.Equal(75.0, gpuScene.Bounds.MaxX, 2);
        Assert.Equal(
            gpuScene.Bounds.Center.X,
            gpuScene.GuideCenter.X,
            3);
        Assert.Equal(
            gpuScene.Bounds.Center.Y,
            gpuScene.GuideCenter.Y,
            3);
        Assert.True(
            gpuScene.ViewBounds.Width >
                gpuScene.Bounds.Width);
    }
}
