using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class WaveFillGeneratorTests
{
    [Fact]
    public void Uniform_waves_are_clipped_to_the_closed_region()
    {
        Point2[] square =
        [
            new(8.0, 8.0),
            new(32.0, 8.0),
            new(32.0, 32.0),
            new(8.0, 32.0),
            new(8.0, 8.0)
        ];
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 4.0,
                Pattern = PlannerFillPattern.Waves,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = WaveFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.Equal("waves", result.Stats.Pattern);
        Assert.True(result.Stats.ScanlinePasses > 0);
        Assert.True(result.Stats.HatchLengthMm > 0.0);
        Assert.Contains(
            result.HatchContours,
            contour => contour.Length > 4);
        foreach (var point in result.HatchContours.SelectMany(
                     contour => contour))
        {
            Assert.InRange(point.X, 8.0 - 1e-7, 32.0 + 1e-7);
            Assert.InRange(point.Y, 8.0 - 1e-7, 32.0 + 1e-7);
        }
    }

    [Fact]
    public void Wave_size_override_enables_fill_with_zero_fallback_spacing()
    {
        Point2[] square =
        [
            new(-5.0, -5.0),
            new(5.0, -5.0),
            new(5.0, 5.0),
            new(-5.0, 5.0),
            new(-5.0, -5.0)
        ];
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 0.0,
                WaveSizeMm = 2.0,
                Pattern = PlannerFillPattern.Waves,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = HatchFillGenerator.Generate(
            [square],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.Equal("waves", result.Stats.Pattern);
    }

    [Fact]
    public void Wave_rows_do_not_fill_nested_holes()
    {
        Point2[] outer =
        [
            new(-10.0, -10.0),
            new(10.0, -10.0),
            new(10.0, 10.0),
            new(-10.0, 10.0),
            new(-10.0, -10.0)
        ];
        Point2[] hole =
        [
            new(-3.0, -3.0),
            new(3.0, -3.0),
            new(3.0, 3.0),
            new(-3.0, 3.0),
            new(-3.0, -3.0)
        ];
        var profile = PlannerSettingsProfiles.CreateDefault();
        var settings = profile.Settings with
        {
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 2.0,
                Pattern = PlannerFillPattern.Waves,
                Source = PlannerFillSource.Shapes
            }
        };

        var result = WaveFillGenerator.Generate(
            [outer, hole],
            settings,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.HatchContours);
        Assert.DoesNotContain(
            result.HatchContours.SelectMany(contour => contour),
            point =>
                point.X > -2.9 &&
                point.X < 2.9 &&
                point.Y > -2.9 &&
                point.Y < 2.9);
    }
}
