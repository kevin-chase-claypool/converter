using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class BedCompensationProfileTests
{
    [Fact]
    public void Production_profile_matches_the_python_fingerprint_and_interpolation()
    {
        var profile = BedCompensationProfile.LoadOptional(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));

        Assert.NotNull(profile);
        Assert.Equal("f85ec410dbac", profile.Fingerprint);
        Assert.Equal(180.0, profile.CoverageRadiusMm, 9);
        Assert.Equal(1.1416248849726154, profile.MaxCorrectionMm, 9);

        var correction = profile.Correction(22.5, 10.0, 20.0);
        Assert.Equal(0.18372026025957236, correction.X, 9);
        Assert.Equal(0.44243859334557367, correction.Y, 9);
    }

    [Fact]
    public void Mapper_applies_machine_correction_after_bed_rotation()
    {
        var profile = BedCompensationProfile.LoadOptional(
            Path.Combine(
                RepositoryPaths.Root,
                PlannerSettingsProfiles.DefaultCompensationProfile));
        Assert.NotNull(profile);

        var machine = profile.Map(
            new Point2(10.0, 20.0),
            90.0,
            rotateBedGeometry: true,
            driveRatio: 12.0);

        Assert.Equal(-20.0 + profile.Correction(90.0, 10.0, 20.0).X, machine.X, 9);
        Assert.Equal(10.0 + profile.Correction(90.0, 10.0, 20.0).Y, machine.Y, 9);
        Assert.Equal(1080.0, machine.ADegrees, 9);
    }

    [Fact]
    public void Small_fixture_matches_python_angular_and_spatial_interpolation()
    {
        var profile = BedCompensationProfile.LoadOptional(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));

        Assert.NotNull(profile);
        Assert.Equal("4356859929ab", profile.Fingerprint);
        Assert.Equal(0.447213595499958, profile.MaxCorrectionMm, 9);
        var correction = profile.Correction(45.0, 10.0, 20.0);
        Assert.Equal(-0.02731723496664425, correction.X, 9);
        Assert.Equal(0.06267257402597162, correction.Y, 9);
    }

    [Fact]
    public void Row_locked_projection_matches_python_projection()
    {
        var profile = BedCompensationProfile.LoadOptional(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));
        Assert.NotNull(profile);

        var projected = RowLockedBedCompensation.FromProfile(
            profile,
            45.0,
            bedAngleDegrees: 0.0);

        Assert.Equal(0.5, projected.MaxCorrectionMm, 9);
        Assert.Equal(3209, projected.TranslationSampleCount);
        Assert.Equal(
            0.21213203435596442,
            projected.RawTranslationMeansMm[0].X,
            9);
        Assert.Equal(
            -0.07071067811865148,
            projected.RawTranslationMeansMm[0].Y,
            9);
        var correction = projected.Correction(0.0, 10.0, 20.0);
        Assert.Equal(0.07500000000000238, correction.X, 9);
        Assert.Equal(0.07499999999999755, correction.Y, 9);
        Assert.Equal("1e890401e81b", projected.Fingerprint);
    }

    [Fact]
    public void Row_locked_projection_round_trips_the_declared_screen_basis()
    {
        var samples = (
            from y in new[]
            {
                -10.0,
                0.0,
                10.0
            }
            from x in new[]
            {
                -10.0,
                0.0,
                10.0
            }
            select new Point2(x, y)).ToArray();
        var corrections = samples
            .Select(
                point => new Point2(
                    0.3 + (0.02 * point.X) + (0.01 * point.Y),
                    -0.2 + (0.015 * point.X) - (0.008 * point.Y)))
            .ToArray();
        var angle30Corrections = corrections
            .Select(point => Rotate(point, 30.0))
            .ToArray();
        var profile = BedCompensationProfile.FromJson(
            $$"""
            {
              "schema": "theta-bed-compensation-v2",
              "units": "mm",
              "source": "row-lock basis unit test",
              "coverage_radius_mm": 20,
              "angle_values_deg": [0, 30],
              "samples_mm": [
                {{JsonSerializer.Serialize(samples.Select(point => new[] { point.X, point.Y }))}},
                {{JsonSerializer.Serialize(samples.Select(point => new[] { point.X, point.Y }))}}
              ],
              "corrections_mm": [
                {{JsonSerializer.Serialize(corrections.Select(point => new[] { point.X, point.Y }))}},
                {{JsonSerializer.Serialize(angle30Corrections.Select(point => new[] { point.X, point.Y }))}}
              ]
            }
            """);
        var probePoints = new[]
        {
            new Point2(0.0, 0.0),
            new Point2(5.0, 4.0),
            new Point2(-6.0, 3.0),
            new Point2(7.0, -4.0)
        };
        foreach (var screenAngle in new[]
                 {
                     22.5,
                     45.0,
                     67.5,
                     90.0
                 })
        {
            const double bedAngle = 30.0;
            var projected = RowLockedBedCompensation.FromProfile(
                profile,
                screenAngle,
                alongSamples: 41,
                acrossSamples: 21,
                bedAngleDegrees: bedAngle);
            var radians = screenAngle * Math.PI / 180.0;
            var rowX = Math.Cos(radians);
            var rowY = Math.Sin(radians);
            foreach (var point in probePoints)
            {
                var along =
                    (point.X * rowX) +
                    (point.Y * rowY);
                var expectedBed = new Point2(
                    (0.02 * along * rowX) +
                    (0.01 * along * rowY),
                    (0.015 * along * rowX) -
                    (0.008 * along * rowY));
                var expectedMachine = Rotate(
                    expectedBed,
                    bedAngle);
                var machine = projected.Correction(
                    bedAngle,
                    point.X,
                    point.Y);
                Assert.Equal(expectedMachine.X, machine.X, 9);
                Assert.Equal(expectedMachine.Y, machine.Y, 9);
            }
        }
    }

    [Fact]
    public void Row_locked_projection_set_matches_python_shared_identity()
    {
        var profile = BedCompensationProfile.LoadOptional(
            Path.Combine(
                FixturePaths.Directory,
                "compensation-fixture.json"));
        Assert.NotNull(profile);

        var set = RowLockedBedCompensationSet.Create(
            profile,
            [67.5, 202.5, 45.0, 0.0, 45.0],
            bedAngleDegrees: 0.0);

        Assert.NotNull(set);
        Assert.Equal("671267b0e6b1", set.Fingerprint);
        Assert.Equal(
            [0.0, 22.5, 45.0, 67.5],
            set.ScreenAnglesDegrees);
        Assert.Equal(Point2.Origin, set.CommonTranslationMm);
        Assert.Equal(100.0, set.TranslationDomainRadiusMm, 9);
        Assert.Equal(65, set.TranslationSamplesPerAxis);
        Assert.Equal(3209, set.TranslationSampleCount);
        Assert.Equal(
            [
                "c28df024ae34",
                "7122d7139d74",
                "1e890401e81b",
                "2a60f522f7e0"
            ],
            set.Projections.Select(projection => projection.Fingerprint));
        Assert.Equal(
            "7122d7139d74",
            set.ForScreenAngle(202.5).Fingerprint);
        Assert.Throws<InvalidDataException>(
            () => set.ForScreenAngle(30.0));
    }

    private static Point2 Rotate(
        Point2 point,
        double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine));
    }
}
