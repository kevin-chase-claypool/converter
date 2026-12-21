using ConverterV2.Host.Services;
using ConverterV2.Planning;
using ConverterV2.Preview.Rendering;
using ConverterV2.Svg;

namespace ConverterV2.Tests;

public sealed class PrepareArtworkSceneBuilderTests
{
    [Fact]
    public void Prepare_places_auto_fitted_black_artwork_on_bed_guides()
    {
        var raw = RawSampleScene();
        var settings = PlannerSettingsProfiles.CreateDefault().Settings;
        var radius =
            PrepareArtworkSceneBuilder.PlanningRadiusMm(settings);

        var placed =
            PrepareArtworkSceneBuilder.Build(raw, settings);

        Assert.Equal(0.0f, placed.GuideCenter.X);
        Assert.Equal(0.0f, placed.GuideCenter.Y);
        Assert.Equal(1.0f, placed.BackgroundColor.X);
        Assert.All(
            placed.Paths,
            path =>
            {
                Assert.Equal(0.0f, path.Color.X);
                Assert.Equal(0.0f, path.Color.Y);
                Assert.Equal(0.0f, path.Color.Z);
            });
        Assert.Equal(0.0, placed.Bounds.Center.X, 6);
        Assert.Equal(0.0, placed.Bounds.Center.Y, 6);
        Assert.Equal(
            2.0 * radius * PrepareArtworkSceneBuilder.AutoFitMargin,
            Math.Max(placed.Bounds.Width, placed.Bounds.Height),
            5);
    }

    [Fact]
    public void Prepare_moves_artwork_without_clipping_it_and_honors_manual_scale()
    {
        var raw = RawSampleScene();
        var profile = PlannerSettingsProfiles.CreateDefault();
        var moved = profile.Settings with
        {
            Artwork = profile.Settings.Artwork with
            {
                OffsetXmm = 25.0,
                OffsetYmm = -12.0
            }
        };

        var movedScene =
            PrepareArtworkSceneBuilder.Build(raw, moved);

        Assert.Equal(25.0, movedScene.Bounds.Center.X, 5);
        Assert.Equal(-12.0, movedScene.Bounds.Center.Y, 5);
        Assert.Equal(0.0f, movedScene.GuideCenter.X);
        Assert.Equal(0.0f, movedScene.GuideCenter.Y);

        var manual = moved with
        {
            Artwork = moved.Artwork with
            {
                FitMode = PlannerFitMode.Manual,
                Scale = 2.0,
                OffsetXmm = 0.0,
                OffsetYmm = 0.0
            }
        };
        var manualScene =
            PrepareArtworkSceneBuilder.Build(raw, manual);
        Assert.Equal(140.0, manualScene.Bounds.Width, 5);
        Assert.Equal(80.0, manualScene.Bounds.Height, 5);
    }

    [Fact]
    public void Fast_preview_profile_fixes_auto_fit_and_removes_compensation()
    {
        var raw = RawSampleScene();
        var profile = PlannerSettingsProfiles.CreateDefault() with
        {
            Settings = PlannerSettingsProfiles.CreateDefault().Settings with
            {
                Compensation =
                    PlannerSettingsProfiles.CreateDefault()
                        .Settings.Compensation with
                    {
                        ProfilePath = "not-loaded-for-nominal-preview.json"
                    }
            }
        };

        var fast =
            PrepareArtworkSceneBuilder.CreateFastPreviewProfile(
                raw,
                profile);
        var prepared =
            PrepareArtworkSceneBuilder.Build(
                raw,
                profile.Settings);
        var fastPrepared =
            PrepareArtworkSceneBuilder.Build(
                raw,
                fast!.Settings);

        Assert.NotNull(fast);
        Assert.Equal(
            PlannerFitMode.Manual,
            fast.Settings.Artwork.FitMode);
        Assert.Equal(string.Empty, fast.Settings.Compensation.ProfilePath);
        Assert.False(fast.Settings.Compensation.RowLocked);
        Assert.False(fast.Settings.Geometry.CompensatePenWidth);
        Assert.Equal(
            Math.Max(prepared.Bounds.Width, prepared.Bounds.Height),
            Math.Max(fastPrepared.Bounds.Width, fastPrepared.Bounds.Height),
            5);
    }

    private static GpuScene RawSampleScene()
    {
        return GpuSceneBuilder.Build(
            SvgSceneReader.ReadFile(
                FixturePaths.Svg("sample.svg")),
            curveTolerance: 0.10);
    }
}
