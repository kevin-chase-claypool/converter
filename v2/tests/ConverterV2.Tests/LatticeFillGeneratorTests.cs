using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class LatticeFillGeneratorTests
{
    [Theory]
    [InlineData(PlannerFillPattern.Dots)]
    [InlineData(PlannerFillPattern.Circles)]
    [InlineData(PlannerFillPattern.Diamonds)]
    [InlineData(PlannerFillPattern.Hexagonal)]
    [InlineData(PlannerFillPattern.Triangular)]
    public void Lattice_patterns_are_clipped_to_the_region(
        PlannerFillPattern pattern)
    {
        var square = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var fill = new PlannerFillSettings
        {
            SpacingMm = 2.0,
            Pattern = pattern,
            AngleDegrees = 15.0,
            Source = PlannerFillSource.Shapes,
            ShadeLevels = 1,
            DotSpacingMm = 2.0,
            CircleSizeMm = 4.0,
            DiamondSizeMm = 4.0,
            HexSizeMm = 4.0,
            TriangleSizeMm = 4.0
        };
        var settings = profile.Settings with { Fill = fill };

        var result = LatticeFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.Equal(
            pattern.ToString().ToLowerInvariant(),
            result.Stats.Pattern);
        Assert.True(result.Stats.ScanlinePasses > 0);
        Assert.True(result.Stats.HatchLengthMm > 0.0);
        foreach (var point in result.HatchContours.SelectMany(
                     contour => contour))
        {
            Assert.InRange(point.X, -10.0 - 1e-6, 10.0 + 1e-6);
            Assert.InRange(point.Y, -10.0 - 1e-6, 10.0 + 1e-6);
        }
    }

    [Fact]
    public void Dedicated_lattice_size_enables_fill_with_zero_fallback_spacing()
    {
        var square = ClosedRectangle(-5.0, -5.0, 5.0, 5.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 0.0,
                Pattern = PlannerFillPattern.Hexagonal,
                HexSizeMm = 2.0,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = HatchFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.Equal("hexagonal", result.Stats.Pattern);
    }

    [Fact]
    public void Lattice_fill_does_not_fill_a_nested_hole()
    {
        var outer = ClosedRectangle(-10.0, -10.0, 10.0, 10.0);
        var hole = ClosedRectangle(-3.0, -3.0, 3.0, 3.0);
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 2.0,
                Pattern = PlannerFillPattern.Diamonds,
                DiamondSizeMm = 4.0,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = LatticeFillGenerator.Generate(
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
