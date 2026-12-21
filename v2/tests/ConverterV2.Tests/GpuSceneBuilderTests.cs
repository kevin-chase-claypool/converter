using ConverterV2.Preview.Rendering;
using ConverterV2.Svg;

namespace ConverterV2.Tests;

public sealed class GpuSceneBuilderTests
{
    [Fact]
    public void Source_scene_maps_svg_top_to_the_top_of_the_upright_paper()
    {
        var domainScene = SvgSceneReader.ReadText(
            """
            <svg xmlns="http://www.w3.org/2000/svg"
                 width="10mm" height="10mm" viewBox="0 0 10 10">
              <line x1="2" y1="2" x2="8" y2="2" stroke="black" />
            </svg>
            """,
            "top-line.svg");

        var path = Assert.Single(
            GpuSceneBuilder.Build(domainScene).Paths);

        Assert.All(
            path.Vertices,
            point => Assert.Equal(8.0f, point.Y, 5));
    }

    [Fact]
    public void Sample_scene_is_populated_with_gpu_ready_vertices()
    {
        var domainScene = SvgSceneReader.ReadFile(FixturePaths.Svg("sample.svg"));
        var gpuScene = GpuSceneBuilder.Build(domainScene, curveTolerance: 0.10);

        Assert.Equal(3, gpuScene.Paths.Count);
        Assert.True(gpuScene.VertexCount >= 50);
        Assert.All(gpuScene.Paths, path => Assert.True(path.Vertices.Length >= 2));
        Assert.All(
            gpuScene.Paths,
            path =>
            {
                Assert.Equal(0.0f, path.Color.X);
                Assert.Equal(0.0f, path.Color.Y);
                Assert.Equal(0.0f, path.Color.Z);
                Assert.Equal(1.0f, path.Opacity);
            });
        Assert.Equal(1.0f, gpuScene.BackgroundColor.X);
        Assert.Equal(1.0f, gpuScene.BackgroundColor.Y);
        Assert.Equal(1.0f, gpuScene.BackgroundColor.Z);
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
