using System.IO;
using System.Text;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class MotionPreviewPlannerTests
{
    private const string PreviewGCode = """
        G21
        G90
        G54
        G0 F3000
        M5
        (contour 1)
        G1 X5 Y0 A0 F3000 (travel)
        M3
        G1 X15 Y0 A0 F700 (fixed)
        M5
        M2
        """;

    [Fact]
    public async Task Preview_plan_reads_back_motion_then_removes_temporary_gcode()
    {
        var backend = new WritingPlannerBackend(PreviewGCode);
        var planner = new MotionPreviewPlanner(backend);

        var preview = await planner.PlanAsync(
            FixturePaths.Svg("sample.svg"),
            CreateNativeSliceProfile(),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, backend.CallCount);
        Assert.NotNull(backend.OutputPath);
        Assert.False(File.Exists(backend.OutputPath));
        Assert.False(
            Directory.Exists(Path.GetDirectoryName(backend.OutputPath)));
        Assert.Equal(1, preview.Program.ContourCount);
        Assert.Equal(string.Empty, preview.Result.OutputPath);
        Assert.DoesNotContain(
            preview.Result.StandardOutput,
            backend.OutputPath,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "temporary preview G-code (removed)",
            preview.Result.StandardOutput,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Slice_plan_returns_executable_gcode_without_leaving_a_file()
    {
        var backend = new WritingPlannerBackend(PreviewGCode);
        var planner = new TransientGcodePlanner(backend);

        var slice = await planner.PlanAsync(
            FixturePaths.Svg("sample.svg"),
            CreateNativeSliceProfile(),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, backend.CallCount);
        Assert.NotNull(backend.OutputPath);
        Assert.False(File.Exists(backend.OutputPath));
        Assert.False(
            Directory.Exists(Path.GetDirectoryName(backend.OutputPath)));
        Assert.Equal("sample.gcode", slice.Name);
        Assert.Equal(PreviewGCode, slice.GCode);
        Assert.Equal(1, slice.Program.ContourCount);
        Assert.Equal(string.Empty, slice.Result.OutputPath);
        Assert.DoesNotContain(
            slice.Result.StandardOutput,
            backend.OutputPath,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "transient in-memory G-code (removed)",
            slice.Result.StandardOutput,
            StringComparison.Ordinal);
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

    private sealed class WritingPlannerBackend(string gcode)
        : IPlannerBackend
    {
        public int CallCount { get; private set; }

        public string? OutputPath { get; private set; }

        public string Name => "temporary-motion-preview";

        public async Task<PlanningResult> PlanAsync(
            PlanningRequest request,
            CancellationToken cancellationToken,
            IProgress<PlanningProgress>? progress = null)
        {
            CallCount++;
            OutputPath = request.OutputPath;
            Directory.CreateDirectory(
                Path.GetDirectoryName(request.OutputPath)!);
            await File.WriteAllTextAsync(
                request.OutputPath,
                gcode,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                cancellationToken);
            var bytes = new FileInfo(request.OutputPath).Length;
            return new PlanningResult(
                Name,
                request.InputPath,
                request.OutputPath,
                Succeeded: true,
                ExitCode: 0,
                LineCount: gcode.Count(character => character == '\n'),
                FileSizeBytes: bytes,
                Elapsed: TimeSpan.FromMilliseconds(12),
                StandardOutput:
                    $"preview generated at {request.OutputPath}",
                StandardError: string.Empty);
        }
    }
}
