using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class SenderMonitorTests
{
    [Fact]
    public async Task Upload_publishes_latest_job_without_activating_the_run_view()
    {
        var supervisor = await CreateSupervisorAsync();

        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "xy-art.gcode",
                "profile-xy",
                "(frame center 0,0 mm, bed motion XY only)\n" +
                "G21\nG90\nG0 X0 Y0\nM3\nG1 X10 Y5 F350\nM5\nM2\n",
                "monitor-upload",
                EstimatedDurationSeconds: 125),
            TestContext.Current.CancellationToken);

        var monitor = supervisor.GetMonitorSnapshot();

        Assert.Equal(job.Id, monitor.LatestJob?.Id);
        Assert.Null(monitor.ActiveJob);
        Assert.Equal(SenderMotionMode.XYOnly, monitor.LatestJob?.MotionMode);
        Assert.Equal(125, monitor.LatestJob?.EstimatedDurationSeconds);
        Assert.Equal(SenderJobState.Uploaded, monitor.LatestJob?.State);
        Assert.True(monitor.Sequence > 0);
        Assert.False(string.IsNullOrWhiteSpace(monitor.StreamId));
        Assert.Equal("job-uploaded", monitor.EventKind);
    }

    [Fact]
    public async Task Running_hold_and_stop_are_complete_monitor_snapshots()
    {
        var supervisor = await CreateSupervisorAsync();
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "theta-art.gcode",
                "profile-theta",
                "(frame center 0,0 mm, bed motion x_theta/y_theta)\n" +
                "G21\nG90\nG1 X1 Y2 A4332 F350\nM2\n"),
            TestContext.Current.CancellationToken);
        await supervisor.ValidateAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        await supervisor.PreflightAsync(
            job.Id,
            TestContext.Current.CancellationToken);

        await supervisor.StartAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        var running = supervisor.GetMonitorSnapshot();
        Assert.Equal(SenderMotionMode.XThetaYTheta, running.ActiveJob?.MotionMode);
        Assert.Equal(SenderJobState.Running, running.ActiveJob?.State);
        Assert.NotNull(running.ActiveJob?.StartedAt);
        Assert.Equal("job-running", running.EventKind);

        await supervisor.PauseAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        var held = supervisor.GetMonitorSnapshot();
        Assert.Equal(job.Id, held.Status.ActiveJobId);
        Assert.Equal(SenderJobState.Held, held.ActiveJob?.State);
        Assert.True(held.Sequence > running.Sequence);

        await supervisor.StopAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        var stopped = supervisor.GetMonitorSnapshot();
        Assert.Null(stopped.ActiveJob);
        Assert.Equal(job.Id, stopped.LatestJob?.Id);
        Assert.Equal(SenderJobState.Stopped, stopped.LatestJob?.State);
        Assert.NotNull(stopped.LatestJob?.StartedAt);
        Assert.NotNull(stopped.LatestJob?.FinishedAt);
        Assert.Equal("job-stopped", stopped.EventKind);
    }

    [Fact]
    public void Motion_mode_comes_from_the_generated_program_header()
    {
        Assert.Equal(
            SenderMotionMode.XYOnly,
            GCodeJobMetadataParser.ParseMotionMode(
                "(frame center 1,2 mm, bed motion XY only)\nG21\n"));
        Assert.Equal(
            SenderMotionMode.XThetaYTheta,
            GCodeJobMetadataParser.ParseMotionMode(
                "(frame center 1,2 mm, bed motion x_theta/y_theta)\nG21\n"));
        Assert.Equal(
            SenderMotionMode.Unknown,
            GCodeJobMetadataParser.ParseMotionMode("G21\nG90\nM2\n"));
    }

    [Fact]
    public void Preview_renders_rapids_draw_paths_and_escaped_job_names()
    {
        var svg = GCodePreviewRenderer.Render(
            "art & study.svg",
            "G21\nG90\nG0 X0 Y0\nM3\nG1 X10 Y5 F350\nG1 X20 Y0\nM5\nM2\n");

        Assert.Contains("art &amp; study.svg", svg);
        Assert.DoesNotContain("<title>art & study.svg</title>", svg);
        Assert.Contains("stroke=\"#343940\"", svg);
        Assert.Contains("stroke=\"#171b20\"", svg);
        Assert.Contains("class=\"plasma-head\"", svg);
        Assert.Contains("class=\"completed-band\"", svg);
        Assert.Contains("data-command-start=", svg);
        Assert.Contains("data-command-end=", svg);
        Assert.Contains("class=\"draw-path\"", svg);
        Assert.Contains("class=\"rapid-path\"", svg);
        Assert.Contains("class=\"live-pen-marker\"", svg);
        Assert.Contains("data-machine-min-x=", svg);
        Assert.Contains("data-machine-max-y=", svg);
        Assert.Contains("data-machine-scale=", svg);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        var parsed = System.Xml.Linq.XDocument.Parse(svg);
        Assert.Equal("svg", parsed.Root?.Name.LocalName);
        Assert.Contains(
            parsed.Descendants(),
            element => element.Attribute("class")?.Value == "completed-band");
        Assert.Contains(
            parsed.Descendants(),
            element => element.Attribute("class")?.Value == "plasma-head");
    }

    [Fact]
    public void Preview_uses_a_axis_to_render_bed_local_geometry()
    {
        var stationary = GCodePreviewRenderer.Render(
            "stationary.svg",
            "G21\nG90\nG54\nM3\nG1 X10 Y0 A0 F350\nM5\nM2\n");
        var rotated = GCodePreviewRenderer.Render(
            "rotated.svg",
            "G21\nG90\nG54\nM3\nG1 X10 Y0 A1203.324 F350\nM5\nM2\n");

        Assert.NotEqual(stationary, rotated);
        Assert.Contains("data-bed-center-x=", rotated);
        Assert.Contains("data-bed-center-y=", rotated);
    }

    [Fact]
    public void Preview_without_xy_motion_is_an_explicit_placeholder()
    {
        var svg = GCodePreviewRenderer.Render(
            "rotary-only.gcode",
            "G21\nG90\nG1 A4332 F350\nM2\n");

        Assert.Contains("No drawing motion in this program", svg);
    }

    private static async Task<SenderSupervisor> CreateSupervisorAsync()
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            new InMemoryJobStore(),
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);
        return supervisor;
    }
}
