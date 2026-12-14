using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class TerrainFillGeneratorTests
{
    [Fact]
    public void Terrain_contours_are_clipped_and_deterministic()
    {
        var square = ClosedRectangle(-20.0, -20.0, 20.0, 20.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 4.0,
                Pattern = PlannerFillPattern.Terrain,
                TerrainSizeMm = 32.0,
                Source = PlannerFillSource.Shapes,
                ShadeLevels = 1
            }
        };

        var first = TerrainFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);
        var second = TerrainFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(first.HatchContours);
        Assert.Equal("terrain", first.Stats.Pattern);
        Assert.Equal(
            first.Stats.HatchSegments,
            second.Stats.HatchSegments);
        Assert.Equal(
            first.Stats.HatchLengthMm,
            second.Stats.HatchLengthMm,
            9);
        Assert.All(
            first.HatchContours.SelectMany(contour => contour),
            point =>
            {
                Assert.InRange(point.X, -20.0 - 1e-6, 20.0 + 1e-6);
                Assert.InRange(point.Y, -20.0 - 1e-6, 20.0 + 1e-6);
            });
    }

    [Fact]
    public void Terrain_size_controls_hill_width_not_fill_enablement()
    {
        var square = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var disabled = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 0.0,
                Pattern = PlannerFillPattern.Terrain,
                TerrainSizeMm = 40.0,
                Source = PlannerFillSource.Shapes
            }
        };
        var result = HatchFillGenerator.Generate(
            [square],
            disabled,
            TestContext.Current.CancellationToken);
        Assert.Empty(result.HatchContours);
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
