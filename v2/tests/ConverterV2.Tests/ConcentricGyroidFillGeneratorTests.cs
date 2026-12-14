using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class ConcentricGyroidFillGeneratorTests
{
    [Fact]
    public void Concentric_fill_insets_closed_region_without_growth()
    {
        var square = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 2.0,
                Pattern = PlannerFillPattern.Concentric,
                ConcentricSpacingMm = 2.0,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = ConcentricFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.Equal("concentric", result.Stats.Pattern);
        Assert.All(
            result.HatchContours,
            contour =>
            {
                Assert.True(contour.Length >= 4);
                Assert.True(
                    contour.Max(point => Math.Abs(point.X)) < 10.0);
                Assert.True(
                    contour.Max(point => Math.Abs(point.Y)) < 10.0);
            });
    }

    [Fact]
    public void Concentric_fill_stops_before_a_nested_hole()
    {
        var outer = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var hole = ClosedRectangle(-3.0, -3.0, 3.0, 3.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 2.0,
                Pattern = PlannerFillPattern.Concentric,
                ConcentricSpacingMm = 2.0,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = ConcentricFillGenerator.Generate(
            [outer, hole],
            settings,
            TestContext.Current.CancellationToken);

        Assert.DoesNotContain(
            result.HatchContours.SelectMany(contour => contour),
            point =>
                point.X > -2.9 &&
                point.X < 2.9 &&
                point.Y > -2.9 &&
                point.Y < 2.9);
    }

    [Fact]
    public void Gyroid_fill_generates_clipped_zero_crossings()
    {
        var square = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 4.0,
                Pattern = PlannerFillPattern.Gyroid,
                GyroidSizeMm = 4.0,
                AngleDegrees = 15.0,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = GyroidFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.Equal("gyroid", result.Stats.Pattern);
        Assert.All(
            result.HatchContours.SelectMany(contour => contour),
            point =>
            {
                Assert.InRange(point.X, -10.0 - 1e-6, 10.0 + 1e-6);
                Assert.InRange(point.Y, -10.0 - 1e-6, 10.0 + 1e-6);
            });
    }

    [Fact]
    public void Dedicated_sizes_enable_concentric_and_gyroid_with_zero_spacing()
    {
        var square = ClosedRectangle(-5.0, -5.0, 5.0, 5.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        foreach (var pattern in new[]
                 {
                     PlannerFillPattern.Concentric,
                     PlannerFillPattern.Gyroid
                 })
        {
            var fill = profile.Settings.Fill with
            {
                SpacingMm = 0.0,
                Pattern = pattern,
                ConcentricSpacingMm = 1.0,
                GyroidSizeMm = 2.0,
                Source = PlannerFillSource.Shapes
            };
            var result = HatchFillGenerator.Generate(
                [square],
                profile.Settings with { Fill = fill },
                TestContext.Current.CancellationToken);

            Assert.NotEmpty(result.HatchContours);
            Assert.Equal(
                pattern.ToString().ToLowerInvariant(),
                result.Stats.Pattern);
        }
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
