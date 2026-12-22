using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Preview;
using ConverterV2.Preview.Rendering;

namespace ConverterV2.Tests;

public sealed class GCodeMotionReaderTests
{
    [Fact]
    public void Playback_draws_the_upright_bed_frame_not_rotating_machine_xy()
    {
        var origin = new MachinePosition(0.0, 0.0, 0.0);
        var program = new MotionProgram(
            "upright.gcode",
            [
                new MotionEvent(
                    MotionEventKind.PenDown,
                    origin,
                    origin,
                    Point2.Origin,
                    0.0,
                    0,
                    700.0,
                    0.0,
                    "M3"),
                new MotionEvent(
                    MotionEventKind.Draw,
                    origin,
                    new MachinePosition(0.0, 10.0, 90.0),
                    new Point2(3.0, 7.0),
                    90.0,
                    0,
                    700.0,
                    1000.0,
                    "fixed")
            ],
            [],
            ContourCount: 1,
            PointCount: 1,
            DrawLengthMm: 10.0,
            TravelLengthMm: 0.0,
            TimeSpan.FromSeconds(1.0),
            new PlannerRegistrationPlan(
                PlannerRegistrationPlanKind.CenterAndOuterIndex,
                true,
                "G65 P113",
                "test"));

        var playback = new MotionPlayback(
            program,
            speedMillimetersPerSecond: 10.0);
        var path = Assert.Single(playback.BuildScene().Paths);

        Assert.Equal(0.0f, path.Vertices[0].X);
        Assert.Equal(0.0f, path.Vertices[0].Y);
        Assert.Equal(3.0f, path.Vertices[1].X);
        Assert.Equal(7.0f, path.Vertices[1].Y);

        var pathOnly = playback.BuildScene(
            showDrawing: false,
            showDrawingPath: true);
        var overlay = Assert.Single(pathOnly.Paths);
        Assert.StartsWith("draw-path-", overlay.Name, StringComparison.Ordinal);
        Assert.Equal(1.0f, overlay.Color.X);
        Assert.Equal(0.0f, overlay.Color.Y);
        Assert.Equal(0.0f, overlay.Color.Z);
        Assert.Equal(0.5f, overlay.Opacity, 6);
        Assert.Equal(0.0f, overlay.Vertices[0].X);
        Assert.Equal(0.0f, overlay.Vertices[0].Y);
        Assert.Equal(0.0f, overlay.Vertices[1].X);
        Assert.Equal(10.0f, overlay.Vertices[1].Y);

        var both = playback.BuildScene(
            showDrawing: true,
            showDrawingPath: true);
        Assert.Equal(2, both.Paths.Count);
        Assert.Contains(
            both.Paths,
            candidate =>
                candidate.Name.StartsWith("draw-", StringComparison.Ordinal) &&
                candidate.Opacity == 1.0f);
        Assert.Contains(
            both.Paths,
            candidate =>
                candidate.Name.StartsWith("draw-path-", StringComparison.Ordinal) &&
                candidate.Opacity == 0.5f);

        Assert.Empty(
            playback.BuildScene(
                showDrawing: false,
                showDrawingPath: false).Paths);
    }

    [Fact]
    public void Readback_reconstructs_pen_travel_and_draw_events()
    {
        const string gcode = """
            G21
            G90
            G54
            G0 F3000
            M5
            (contour 1)
            G1 X5 Y5 A0 F3000 (travel)
            M3
            G1 F700
            G1 X15 Y5 A0 F700 (fixed)
            M5
            (contour 2)
            G1 X20 Y10 A0 F3000 (travel)
            M3
            G1 X20 Y20 A0 F700 (fixed)
            M5
            G53 G1 X-10 Y-436 F3000 (park home)
            M2
            """;
        var profile = CreateNativeSliceProfile();

        var program = GCodeMotionReader.ReadText(
            gcode,
            "sample.gcode",
            profile);

        Assert.Equal(2, program.ContourCount);
        Assert.Equal(4, program.Events.Count(
            motion =>
                motion.Kind is MotionEventKind.Travel or MotionEventKind.Draw));
        Assert.Contains(
            program.Events,
            motion =>
                motion.Kind == MotionEventKind.Draw &&
                motion.Comment == "fixed");
        Assert.Equal(2, program.Events.Count(
            motion => motion.Kind == MotionEventKind.PenDown));
        Assert.Equal(2, program.Events.Count(
            motion => motion.Kind == MotionEventKind.PenUp));
        Assert.DoesNotContain(
            program.Events,
            motion => Math.Abs(motion.End.X + 10.0) < 1e-9);
        Assert.True(program.DrawLengthMm > 0.0);
        Assert.Equal(
            PlannerRegistrationPlanKind.CenterOnly,
            program.RegistrationPlan.Kind);
    }

    [Fact]
    public async Task Readback_matches_the_native_motion_program()
    {
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-readback-{Guid.NewGuid():N}.gcode");
        try
        {
            var profile = CreateNativeSliceProfile();
            var artifact = await new NativePlannerBackend().PlanNativeAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    SettingsProfile: profile),
                cancellationToken: TestContext.Current.CancellationToken);
            var readback = GCodeMotionReader.ReadFile(outputPath, profile);

            Assert.Equal(
                artifact.Program.ContourCount,
                readback.ContourCount);
            Assert.Equal(
                artifact.Program.Events.Count(
                    motion =>
                        motion.Kind is MotionEventKind.Travel or MotionEventKind.Draw),
                readback.Events.Count(
                    motion =>
                        motion.Kind is MotionEventKind.Travel or MotionEventKind.Draw));
            Assert.Equal(
                artifact.Program.DrawLengthMm,
                readback.DrawLengthMm,
                0.001);
            Assert.Equal(
                artifact.Program.TravelLengthMm,
                readback.TravelLengthMm,
                0.001);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }

    [Fact]
    public void Playback_advances_and_builds_completed_and_pending_geometry()
    {
        var profile = CreateNativeSliceProfile();
        var program = GCodeMotionReader.ReadText(
            """
            G21
            G54
            M5
            (contour 1)
            G1 X5 Y0 A0 F3000 (travel)
            M3
            G1 X15 Y0 A0 F700 (fixed)
            M5
            M2
            """,
            "playback.gcode",
            profile);
        var playback = new MotionPlayback(program, speedMillimetersPerSecond: 10.0);

        Assert.Equal(0.0, playback.Progress);
        var initialScene = playback.BuildScene();
        var draw = Assert.Single(initialScene.Paths);
        Assert.StartsWith("draw-", draw.Name, StringComparison.Ordinal);
        Assert.Equal(0.0f, draw.Color.X);
        Assert.Equal(0.0f, draw.Color.Y);
        Assert.Equal(0.0f, draw.Color.Z);
        Assert.Equal(1.0f, initialScene.BackgroundColor.X);
        Assert.Equal(1.0f, initialScene.BackgroundColor.Y);
        Assert.Equal(1.0f, initialScene.BackgroundColor.Z);
        Assert.Equal(0.0f, initialScene.GuideCenter.X);
        Assert.Equal(0.0f, initialScene.GuideCenter.Y);
        Assert.True(playback.Advance(TimeSpan.FromSeconds(0.5)));
        Assert.InRange(playback.Progress, 0.30, 0.36);
        var playingScene = playback.BuildScene();
        var playingDraw = Assert.Single(playingScene.Paths);
        Assert.Equal(draw.Name, playingDraw.Name);
        var gantryAxes = Assert.Single(playingScene.Overlays);
        Assert.Equal("gantry-xy-axes", gantryAxes.Name);
        Assert.Equal(GpuPrimitive.LineList, gantryAxes.Primitive);
        Assert.Equal(0.22f, gantryAxes.Opacity, 6);
        Assert.Equal(4, gantryAxes.Vertices.Length);
        Assert.Equal(
            (float)playback.CurrentBedPoint.X,
            (gantryAxes.Vertices[0].X + gantryAxes.Vertices[1].X) / 2.0f,
            5);
        Assert.Equal(
            (float)playback.CurrentBedPoint.Y,
            gantryAxes.Vertices[0].Y,
            5);
        Assert.Equal(
            (float)playback.CurrentBedPoint.X,
            gantryAxes.Vertices[2].X,
            5);
        Assert.Equal(
            (float)playback.CurrentBedPoint.Y,
            (gantryAxes.Vertices[2].Y + gantryAxes.Vertices[3].Y) / 2.0f,
            5);
        Assert.True(
            gantryAxes.Vertices[1].X - gantryAxes.Vertices[0].X > 100000.0f);
        Assert.True(
            gantryAxes.Vertices[3].Y - gantryAxes.Vertices[2].Y > 100000.0f);
        Assert.DoesNotContain(
            playingScene.Paths,
            path =>
                path.Name.StartsWith("travel-", StringComparison.Ordinal) ||
                path.Name.StartsWith("playback-head", StringComparison.Ordinal));

        var machinePaths = playback.BuildScene(
            showDrawing: false,
            showDrawingPath: true);
        var travelPath = Assert.Single(
            machinePaths.Paths,
            candidate =>
                candidate.Name.StartsWith(
                    "travel-path-",
                    StringComparison.Ordinal));
        Assert.Equal(0.15f, travelPath.Color.X);
        Assert.Equal(0.55f, travelPath.Color.Y);
        Assert.Equal(1.0f, travelPath.Color.Z);
        Assert.Equal(0.5f, travelPath.Opacity, 6);
        Assert.Equal(0.0f, travelPath.Vertices[0].X);
        Assert.Equal(5.0f, travelPath.Vertices[1].X);
        Assert.Contains(
            machinePaths.Paths,
            candidate =>
                candidate.Name.StartsWith(
                    "draw-path-",
                    StringComparison.Ordinal) &&
                candidate.Opacity == 0.5f);

        playback.Seek(1.0);
        Assert.True(playback.IsComplete);
        Assert.Equal(1.0, playback.Progress);
        Assert.Equal(15.0, playback.CurrentPosition.X, 6);
    }

    [Fact]
    public void Readback_rejects_gcode_without_drawing_motion()
    {
        Assert.Throws<InvalidDataException>(
            () => GCodeMotionReader.ReadText(
                "G21\nG54\nM5\nG1 X10 Y10 A0 F3000\nM5\nM2\n",
                "no-draw.gcode",
                CreateNativeSliceProfile()));
    }

    [Fact]
    public void Readback_preserves_rotating_move_feed_and_bed_angle()
    {
        const string gcode = """
            G21
            G90
            G54
            G0 F3000
            M5
            (contour 0)
            G1 X0 Y50 A0 F3000 (travel)
            M3
            G1 X35 Y35 A270.7479 F900 (x_theta)
            M5
            M2
            """;
        var profile = CreateNativeSliceProfile();
        profile = profile with
        {
            Settings = profile.Settings with
            {
                Theta = profile.Settings.Theta with
                {
                    Mode = PlannerBedMotionMode.Optimized,
                    Resolver = PlannerThetaResolver.Rtheta
                }
            }
        };

        var program = GCodeMotionReader.ReadText(
            gcode,
            "rotating.gcode",
            profile);
        var draw = Assert.Single(
            program.Events,
            motion => motion.Kind == MotionEventKind.Draw);

        Assert.Equal(900.0, draw.FeedRateMmPerMinute, 6);
        Assert.Equal(
            270.7479 / profile.Settings.Theta.DriveRatio,
            draw.BedAngleDegrees,
            6);
        Assert.Equal(
            PlannerRegistrationPlanKind.CenterAndOuterIndex,
            program.RegistrationPlan.Kind);
    }

    [Fact]
    public void Playback_view_model_commands_are_gated_by_readback_availability()
    {
        var program = GCodeMotionReader.ReadText(
            """
            G21
            G54
            M5
            (contour 1)
            G1 X5 Y0 A0 F3000 (travel)
            M3
            G1 X15 Y0 A0 F700 (fixed)
            M5
            M2
            """,
            "playback.gcode",
            CreateNativeSliceProfile());
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var toggleRaised = false;
        viewModel.TogglePlaybackRequested +=
            (_, _) => toggleRaised = true;

        Assert.False(viewModel.TogglePlaybackCommand.CanExecute(null));
        viewModel.SetPlaybackProgram(program, 100.0);
        Assert.True(viewModel.HasPlayback);
        Assert.Equal("Play preview", viewModel.PlaybackButtonLabel);
        Assert.True(viewModel.TogglePlaybackCommand.CanExecute(null));

        viewModel.TogglePlaybackCommand.Execute(null);
        Assert.True(toggleRaised);
        viewModel.UpdatePlayback(
            isPlaying: true,
            isComplete: false,
            progress: 0.5,
            position: new MachinePosition(10.0, 0.0, 0.0),
            command: "fixed");

        Assert.Equal("Pause preview", viewModel.PlaybackButtonLabel);
        Assert.Equal(0.5, viewModel.PlaybackProgress);
        Assert.Contains("X 10.00", viewModel.PlaybackPosition, StringComparison.Ordinal);
    }

    private static PlannerSettingsProfile CreateNativeSliceProfile()
    {
        var profile = PlannerSettingsProfiles.CreateDefault();
        return profile with
        {
            Settings = profile.Settings with
            {
                Artwork = profile.Settings.Artwork with
                {
                    FitMode = PlannerFitMode.Manual,
                    Scale = 1.0
                },
                Geometry = profile.Settings.Geometry with
                {
                    CompensatePenWidth = false
                },
                Fill = profile.Settings.Fill with
                {
                    SpacingMm = 0.0
                },
                Theta = profile.Settings.Theta with
                {
                    Mode = PlannerBedMotionMode.Fixed,
                    OffsetDegrees = 0.0
                }
            }
        };
    }
}
