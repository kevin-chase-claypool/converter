using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class ToneSineGradientGeneratorTests
{
    private static readonly GeometryBounds Bounds =
        new(0.0, 0.0, 100.0, 40.0);

    [Fact]
    public void Amplitude_follows_the_local_rendered_tone()
    {
        var tone = Tone(
            point => Math.Clamp(
                1.0 - (point.X / 100.0),
                0.0,
                1.0));

        var result = HatchFillGenerator.Generate(
            [],
            Settings(connectRows: false),
            TestContext.Current.CancellationToken,
            tone);

        var darkSpread = MedianWindowSpread(
            result.HatchContours,
            0.0,
            8.0);
        var lightSpread = MedianWindowSpread(
            result.HatchContours,
            82.0,
            90.0);

        Assert.True(darkSpread > lightSpread * 5.0);
        Assert.Equal("sine_gradient", result.Stats.Pattern);
        Assert.True(result.Stats.ScanlinePasses > 0);
        Assert.True(result.Stats.HatchSegments > 0);
    }

    [Fact]
    public void Connected_tone_rows_form_one_serpentine()
    {
        var result = HatchFillGenerator.Generate(
            [],
            Settings(connectRows: true),
            TestContext.Current.CancellationToken,
            Tone(_ => 1.0));

        Assert.Single(result.HatchContours);
        Assert.True(result.HatchContours[0].Length > 40);
        Assert.All(
            result.HatchContours[0],
            point => Assert.InRange(
                point.X,
                Bounds.MinX,
                Bounds.MaxX));
    }

    [Fact]
    public void Blank_tone_breaks_the_serpentine_instead_of_crossing_it()
    {
        var tone = Tone(
            point => point.Y is >= 18.0 and <= 22.0
                ? 0.0
                : 1.0);
        var result = HatchFillGenerator.Generate(
            [],
            Settings(connectRows: true),
            TestContext.Current.CancellationToken,
            tone);

        Assert.True(result.HatchContours.Count > 1);
        Assert.All(
            result.HatchContours,
            contour =>
            {
                var minimum = contour.Min(point => point.Y);
                var maximum = contour.Max(point => point.Y);
                Assert.True(maximum < 22.0 || minimum > 18.0);
            });
    }

    [Fact]
    public void White_paper_stops_the_wave_at_the_ink_floor()
    {
        var tone = Tone(
            point => point.X <= 60.0 ? 1.0 : 0.0);
        var result = HatchFillGenerator.Generate(
            [],
            Settings(connectRows: false),
            TestContext.Current.CancellationToken,
            tone);

        var points = result.HatchContours
            .SelectMany(contour => contour)
            .ToArray();
        Assert.NotEmpty(points);
        Assert.True(points.Max(point => point.X) <= 60.0 + 1e-6);
    }

    [Fact]
    public void Shape_source_sine_gradient_rejects_native_processing()
    {
        var settings = Settings(connectRows: true);
        settings = settings with
        {
            Fill = settings.Fill with
            {
                Source = PlannerFillSource.Shapes
            }
        };

        Assert.Throws<NativePlanningNotSupportedException>(
            () => HatchFillGenerator.Generate(
                [],
                settings,
                TestContext.Current.CancellationToken,
                Tone(_ => 1.0)));
    }

    [Fact]
    public void Wave_size_override_allows_a_disabled_fallback_spacing()
    {
        var settings = Settings(connectRows: true);
        settings = settings with
        {
            Fill = settings.Fill with
            {
                SpacingMm = 0.01
            }
        };

        var result = HatchFillGenerator.Generate(
            [],
            settings,
            TestContext.Current.CancellationToken,
            Tone(_ => 1.0));

        Assert.Equal("sine_gradient", result.Stats.Pattern);
        Assert.NotEmpty(result.HatchContours);
    }

    private static NativeToneFillSource Tone(
        Func<Point2, double> darkness)
    {
        return new NativeToneFillSource(
            Bounds,
            point =>
                point.X >= Bounds.MinX &&
                point.X <= Bounds.MaxX &&
                point.Y >= Bounds.MinY &&
                point.Y <= Bounds.MaxY
                ? darkness(point)
                : 0.0,
            "test tone");
    }

    private static PlannerSettings Settings(bool connectRows)
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile.Settings with
        {
            Geometry = profile.Settings.Geometry with
            {
                SineRowsConnected = connectRows
            },
            Fill = profile.Settings.Fill with
            {
                SpacingMm = 4.0,
                AngleDegrees = 0.0,
                Pattern = PlannerFillPattern.SineGradient,
                Source = PlannerFillSource.Tone,
                WaveSizeMm = 4.0,
                GradientWaveAmplitudePercent = 50.0,
                GradientWaveDensityPercent = 100.0,
                ShadeLevels = 1
            }
        };
    }

    private static double MedianWindowSpread(
        IReadOnlyList<Point2[]> contours,
        double minimumX,
        double maximumX)
    {
        var spreads = contours
            .Select(
                contour => contour
                    .Where(
                        point =>
                            point.X >= minimumX &&
                            point.X <= maximumX)
                    .Select(point => point.Y)
                    .ToArray())
            .Where(values => values.Length >= 2)
            .Select(values => values.Max() - values.Min())
            .OrderBy(value => value)
            .ToArray();
        Assert.NotEmpty(spreads);
        return spreads[spreads.Length / 2];
    }
}
