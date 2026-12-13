using System.IO;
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
            0.07071067811865502,
            projected.RawTranslationMeansMm[0].X,
            9);
        Assert.Equal(
            0.21213203435596442,
            projected.RawTranslationMeansMm[0].Y,
            9);
        var correction = projected.Correction(0.0, 10.0, 20.0);
        Assert.Equal(-0.0353553390593276, correction.X, 9);
        Assert.Equal(-1.4160710377563194e-16, correction.Y, 9);
        Assert.Equal("db56be777720", projected.Fingerprint);
    }
}
