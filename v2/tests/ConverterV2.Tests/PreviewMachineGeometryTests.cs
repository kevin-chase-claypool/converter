using ConverterV2.Domain.Primitives;
using ConverterV2.Preview.Rendering;
using OpenTK.Mathematics;

namespace ConverterV2.Tests;

public sealed class PreviewMachineGeometryTests
{
    [Fact]
    public void Preview_uses_stratified_temporal_samples_for_subpixel_ink_coverage()
    {
        Assert.Equal(4, OpenGlSceneRenderer.TemporalSampleGridSize);
        Assert.Equal(16, OpenGlSceneRenderer.TemporalSampleCount);
    }

    [Fact]
    public void Machine_guide_dimensions_use_the_requested_inch_diameters()
    {
        Assert.Equal(
            18.1,
            PreviewMachineGeometry.BedBoundaryDiameterInches);
        Assert.Equal(
            14.5,
            PreviewMachineGeometry.DrawAreaDiameterInches);
        Assert.Equal(
            459.74,
            PreviewMachineGeometry.BedBoundaryDiameterMm,
            6);
        Assert.Equal(
            368.3,
            PreviewMachineGeometry.DrawAreaDiameterMm,
            6);
        Assert.Equal(
            229.87,
            PreviewMachineGeometry.BedBoundaryRadiusMm,
            6);
        Assert.Equal(
            184.15,
            PreviewMachineGeometry.DrawAreaRadiusMm,
            6);
    }

    [Fact]
    public void Guide_paths_are_closed_circles_around_the_bed_center()
    {
        var center = new Vector2(120.0f, 85.0f);
        var guides =
            PreviewMachineGeometry.CreateGuides(center);

        Assert.Equal(2, guides.Count);
        Assert.Equal("GUIDE-BED-BOUNDARY", guides[0].Name);
        Assert.Equal("GUIDE-DRAW-AREA", guides[1].Name);
        var expectedRadii = new[]
        {
            PreviewMachineGeometry.BedBoundaryRadiusMm,
            PreviewMachineGeometry.DrawAreaRadiusMm
        };
        for (var index = 0; index < guides.Count; index++)
        {
            var points = guides[index].Vertices;
            Assert.Equal(241, points.Length);
            Assert.Equal(
                center.X + expectedRadii[index],
                points[0].X,
                3);
            Assert.Equal(center.Y, points[0].Y, 3);
            Assert.Equal(points[0], points[^1]);
            Assert.All(
                points,
                point => Assert.InRange(
                    Vector2.Distance(center, point),
                    (float)expectedRadii[index] - 0.01f,
                    (float)expectedRadii[index] + 0.01f));
        }
    }

    [Fact]
    public void Scene_view_bounds_include_the_full_bed_without_changing_content_bounds()
    {
        var content = new GeometryBounds(
            -20.0,
            -10.0,
            60.0,
            45.0);
        var center = new Vector2(100.0f, 70.0f);
        var path = new GpuPath(
            "artwork",
            [new Vector2(0.0f, 0.0f), new Vector2(10.0f, 10.0f)],
            new Vector3(0.5f, 0.8f, 1.0f));
        var scene = new GpuScene(
            "test",
            content,
            [path],
            guideCenter: center);

        Assert.Equal(content, scene.Bounds);
        Assert.Equal(center, scene.GuideCenter);
        Assert.Equal(
            center.X -
                PreviewMachineGeometry.BedBoundaryRadiusMm,
            scene.ViewBounds.MinX,
            3);
        Assert.Equal(
            center.Y -
                PreviewMachineGeometry.BedBoundaryRadiusMm,
            scene.ViewBounds.MinY,
            3);
        Assert.Equal(
            center.X +
                PreviewMachineGeometry.BedBoundaryRadiusMm,
            scene.ViewBounds.MaxX,
            3);
        Assert.Equal(
            center.Y +
                PreviewMachineGeometry.BedBoundaryRadiusMm,
            scene.ViewBounds.MaxY,
            3);
        Assert.Single(scene.Paths);
    }
}
