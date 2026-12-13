using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class HatchFillGeneratorTests
{
    [Fact]
    public void Linear_fill_clips_scanlines_inside_a_closed_polygon()
    {
        var square = ClosedRectangle(-5.0, -5.0, 5.0, 5.0);
        var settings = CreateSettings(
            spacing: 2.0,
            pattern: PlannerFillPattern.Linear,
            angle: 0.0);

        var result = HatchFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.Equal(5, result.Stats.ScanlinePasses);
        Assert.Equal(5, result.Stats.HatchSegments);
        Assert.Equal(50.0, result.Stats.HatchLengthMm, 6);
        Assert.All(
            result.HatchContours,
            segment =>
            {
                Assert.Equal(2, segment.Length);
                Assert.Equal(segment[0].Y, segment[1].Y, 6);
                Assert.InRange(segment[0].X, -5.0, 5.0);
                Assert.InRange(segment[1].X, -5.0, 5.0);
            });
    }

    [Fact]
    public void Crosshatch_adds_a_perpendicular_scanline_pass()
    {
        var square = ClosedRectangle(-5.0, -5.0, 5.0, 5.0);
        var settings = CreateSettings(
            spacing: 2.0,
            pattern: PlannerFillPattern.Crosshatch,
            angle: 0.0);

        var result = HatchFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.Equal(10, result.Stats.ScanlinePasses);
        Assert.Equal(10, result.Stats.HatchSegments);
        Assert.Equal(100.0, result.Stats.HatchLengthMm, 6);
    }

    [Fact]
    public void Multi_angle_line_families_use_the_expected_pass_counts()
    {
        var square = ClosedRectangle(-5.0, -5.0, 5.0, 5.0);
        var diagonal = HatchFillGenerator.Generate(
            [square],
            CreateSettings(
                spacing: 2.0,
                pattern: PlannerFillPattern.Diagonal,
                angle: 0.0),
            TestContext.Current.CancellationToken);
        var diagonalCrosshatch = HatchFillGenerator.Generate(
            [square],
            CreateSettings(
                spacing: 2.0,
                pattern: PlannerFillPattern.DiagonalCrosshatch,
                angle: 0.0),
            TestContext.Current.CancellationToken);
        var cubic = HatchFillGenerator.Generate(
            [square],
            CreateSettings(
                spacing: 2.0,
                pattern: PlannerFillPattern.Cubic,
                angle: 0.0),
            TestContext.Current.CancellationToken);

        Assert.True(diagonal.Stats.ScanlinePasses > 0);
        Assert.Equal(
            HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 2.0,
                    pattern: PlannerFillPattern.Linear,
                    angle: 45.0),
                TestContext.Current.CancellationToken).Stats.ScanlinePasses +
            HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 2.0,
                    pattern: PlannerFillPattern.Linear,
                    angle: 135.0),
                TestContext.Current.CancellationToken).Stats.ScanlinePasses,
            diagonalCrosshatch.Stats.ScanlinePasses);
        Assert.Equal(
            HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 2.0,
                    pattern: PlannerFillPattern.Linear,
                    angle: 30.0),
                TestContext.Current.CancellationToken).Stats.ScanlinePasses +
            HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 2.0,
                    pattern: PlannerFillPattern.Linear,
                    angle: 90.0),
                TestContext.Current.CancellationToken).Stats.ScanlinePasses +
            HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 2.0,
                    pattern: PlannerFillPattern.Linear,
                    angle: 150.0),
                TestContext.Current.CancellationToken).Stats.ScanlinePasses,
            cubic.Stats.ScanlinePasses);
        Assert.Equal("diagonal", diagonal.Stats.Pattern);
        Assert.Equal(
            "diagonalcrosshatch",
            diagonalCrosshatch.Stats.Pattern);
        Assert.Equal("cubic", cubic.Stats.Pattern);
    }

    [Fact]
    public void Even_odd_containment_leaves_nested_holes_unfilled()
    {
        var outer = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var hole = ClosedRectangle(-2.0, -2.0, 2.0, 2.0);
        var settings = CreateSettings(
            spacing: 2.0,
            pattern: PlannerFillPattern.Linear,
            angle: 0.0);

        var result = HatchFillGenerator.Generate(
            [outer, hole],
            settings,
            TestContext.Current.CancellationToken);
        var centerSegments = result.HatchContours
            .Where(segment => Math.Abs(segment[0].Y) <= 1e-9)
            .ToArray();

        Assert.Equal(2, centerSegments.Length);
        Assert.All(
            centerSegments,
            segment =>
            {
                var minimum = Math.Min(segment[0].X, segment[1].X);
                var maximum = Math.Max(segment[0].X, segment[1].X);
                Assert.False(minimum < 0.0 && maximum > 0.0);
            });
    }

    [Fact]
    public void Density_and_pattern_limits_reject_unsupported_native_fill()
    {
        var square = ClosedRectangle(-5.0, -5.0, 5.0, 5.0);

        Assert.Throws<NativePlanningNotSupportedException>(
            () => HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 0.01,
                    pattern: PlannerFillPattern.Linear,
                    angle: 0.0),
                TestContext.Current.CancellationToken));
        Assert.Throws<NativePlanningNotSupportedException>(
            () => HatchFillGenerator.Generate(
                [square],
                CreateSettings(
                    spacing: 1.0,
                    pattern: PlannerFillPattern.Halftone,
                    angle: 0.0),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Fill_requires_a_closed_region()
    {
        Assert.Throws<NativePlanningNotSupportedException>(
            () => HatchFillGenerator.Generate(
                [[new(0.0, 0.0), new(10.0, 0.0)]],
                CreateSettings(
                    spacing: 1.0,
                    pattern: PlannerFillPattern.Linear,
                    angle: 0.0),
                TestContext.Current.CancellationToken));
    }

    private static PlannerSettings CreateSettings(
        double spacing,
        PlannerFillPattern pattern,
        double angle)
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile.Settings with
        {
            Fill = new PlannerFillSettings
            {
                SpacingMm = spacing,
                Pattern = pattern,
                AngleDegrees = angle,
                Source = PlannerFillSource.Shapes,
                ShadeLevels = 1
            }
        };
    }

    private static Point2[] ClosedRectangle(
        double minX,
        double minY,
        double maxX,
        double maxY)
    {
        return
        [
            new(minX, minY),
            new(maxX, minY),
            new(maxX, maxY),
            new(minX, maxY),
            new(minX, minY)
        ];
    }
}
