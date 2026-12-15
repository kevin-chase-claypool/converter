using System.IO;
using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class ControllerSettingsCoreTests
{
    [Fact]
    public void Parser_keeps_unknown_settings_and_produces_a_stable_fingerprint()
    {
        var captured = new DateTimeOffset(
            2026,
            12,
            15,
            8,
            0,
            0,
            TimeSpan.Zero);
        var first = GrblSettingsParser.CreateSnapshot(
            "mock",
            "RP23CNC mock",
            "grblHAL simulation",
            [
                "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:100,100,100>",
                "$20=3",
                "$100=80.000",
                "$999=1.25",
                "$N0=G54",
                "ok"
            ],
            captured,
            revision: 7);
        var reordered = GrblSettingsParser.CreateSnapshot(
            "mock",
            "RP23CNC mock",
            "grblHAL simulation",
            [
                "$999=1.25",
                "$100=80.000",
                "<Idle>",
                "$20=3",
                "ok"
            ],
            captured.AddMinutes(1),
            revision: 8);

        Assert.Equal(3, first.Settings.Count);
        Assert.Equal(12, first.Fingerprint.Length);
        Assert.Equal(first.Fingerprint, reordered.Fingerprint);
        Assert.Equal(7, first.Revision);
        Assert.True(first.IsFresh);
        Assert.Null(first.Error);
        Assert.All(first.Settings, setting => Assert.True(setting.IsReadOnly));

        var homing = first.Settings.Single(setting => setting.Id == 20);
        Assert.Contains("Homing", homing.Label, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Homing", homing.Group);
        Assert.Equal("3", homing.RawValue);

        var steps = first.Settings.Single(setting => setting.Id == 100);
        Assert.Contains("X", steps.Label, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("steps/mm", steps.Unit);

        var unknown = first.Settings.Single(setting => setting.Id == 999);
        Assert.Equal("$999", unknown.Label);
        Assert.Equal("Other / unknown", unknown.Group);
        Assert.Equal("1.25", unknown.RawValue);
    }

    [Fact]
    public void Parser_rejects_malformed_and_duplicate_numeric_settings()
    {
        Assert.Throws<InvalidDataException>(
            () => GrblSettingsParser.Parse(["$100=not-a-number"]));
        Assert.Throws<InvalidDataException>(
            () => GrblSettingsParser.Parse(["$100="]));
        Assert.Throws<InvalidDataException>(
            () => GrblSettingsParser.Parse(["$bad=1"]));
        Assert.Throws<InvalidDataException>(
            () => GrblSettingsParser.Parse(["$100=80", "$100=81"]));
    }

    [Fact]
    public async Task Mock_transport_exposes_read_only_settings_and_state_scoped_runtime_controls()
    {
        var transport = new MockControllerTransport();
        var capabilities = transport.Capabilities;
        Assert.True(capabilities.CanObserveController);
        Assert.True(capabilities.CanReadSettings);
        Assert.False(capabilities.CanWriteSettings);
        Assert.True(capabilities.CanUseRuntimeControls);
        Assert.False(capabilities.CanStartMotion);

        await transport.ConnectAsync(TestContext.Current.CancellationToken);
        var idle = transport.GetRuntimeControls();
        Assert.Equal(100, idle.FeedOverridePercent);
        Assert.False(idle.CanAdjustFeedOverride);
        Assert.False(idle.CanPause);
        Assert.False(idle.CanResume);
        Assert.False(idle.CanStop);
        Assert.False(idle.IsPersistent);

        var configuration = await transport.RefreshControllerConfigurationAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal("mock", configuration.Mode);
        Assert.NotEmpty(configuration.Settings);
        Assert.All(configuration.Settings, setting => Assert.True(setting.IsReadOnly));
        Assert.Equal(
            configuration.Fingerprint,
            transport.GetControllerConfiguration().Fingerprint);

        await transport.StartAsync(
            new SenderJob(
                "G21\nG90\nG1 X1 Y1 F1000\nM2\n",
                new SenderJobSummary(
                    "job",
                    "job.gcode",
                    "profile",
                    "hash",
                    4,
                    28,
                    SenderJobState.Running,
                    DateTimeOffset.UtcNow,
                    DateTimeOffset.UtcNow)),
            TestContext.Current.CancellationToken);
        var running = await transport.SetFeedOverrideAsync(
            80,
            TestContext.Current.CancellationToken);
        Assert.Equal(80, running.FeedOverridePercent);
        Assert.True(running.CanAdjustFeedOverride);
        Assert.True(running.CanPause);
        Assert.False(running.CanResume);
        Assert.True(running.CanStop);

        await transport.PauseAsync(TestContext.Current.CancellationToken);
        var held = await transport.SetFeedOverrideAsync(
            65,
            TestContext.Current.CancellationToken);
        Assert.Equal(65, held.FeedOverridePercent);
        Assert.True(held.CanAdjustFeedOverride);
        Assert.False(held.CanPause);
        Assert.True(held.CanResume);
        Assert.True(held.CanStop);

        await transport.ResumeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            65,
            transport.GetRuntimeControls().FeedOverridePercent);
        await transport.StopAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            100,
            transport.GetRuntimeControls().FeedOverridePercent);
        Assert.False(
            transport.GetRuntimeControls().CanAdjustFeedOverride);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => transport.SetFeedOverrideAsync(
                201,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<SenderConflictException>(
            () => transport.SetFeedOverrideAsync(
                90,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Supervisor_exposes_controller_capabilities_and_job_scoped_feed_override()
    {
        var safety = new MachineSafetyTestSource();
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            new InMemoryJobStore(),
            safety);
        await supervisor.InitializeAsync(TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);

        var connected = supervisor.GetStatus();
        Assert.NotNull(connected.Capabilities);
        Assert.False(connected.Capabilities!.CanWriteSettings);
        Assert.True(connected.Capabilities.CanUseRuntimeControls);
        Assert.False(connected.Capabilities.CanStartMotion);
        Assert.NotNull(connected.RuntimeControls);
        Assert.False(connected.RuntimeControls!.CanAdjustFeedOverride);

        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "runtime.gcode",
                "profile",
                "G21\nG90\nG1 X1 Y1 F1000\nM2\n"),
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

        var running = await supervisor.SetFeedOverrideAsync(
            85,
            TestContext.Current.CancellationToken);
        Assert.Equal(85, running.FeedOverridePercent);
        Assert.True(running.CanAdjustFeedOverride);
        Assert.Equal(
            85,
            supervisor.GetRuntimeControls().FeedOverridePercent);

        await supervisor.PauseAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        var held = await supervisor.SetFeedOverrideAsync(
            60,
            TestContext.Current.CancellationToken);
        Assert.Equal(60, held.FeedOverridePercent);
        Assert.True(held.CanResume);
        Assert.True(held.CanAdjustFeedOverride);

        await supervisor.StopAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<SenderConflictException>(
            () => supervisor.SetFeedOverrideAsync(
                75,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => supervisor.SetFeedOverrideAsync(
                9,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Active_runtime_controls_follow_the_job_without_an_owner_lease()
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            new InMemoryJobStore(),
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderConflictException>(
            () => supervisor.PauseActiveJobAsync(
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<SenderConflictException>(
            () => supervisor.ResumeActiveJobAsync(
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<SenderConflictException>(
            () => supervisor.StopActiveJobAsync(
                TestContext.Current.CancellationToken));

        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "runtime-job.gcode",
                "profile",
                "G21\nG90\nG1 X1 Y1 F1000\nM2\n"),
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
        await supervisor.SetFeedOverrideAsync(
            75,
            TestContext.Current.CancellationToken);

        var held = await supervisor.PauseActiveJobAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(
            SenderControllerState.Hold,
            supervisor.GetStatus().ControllerState);
        Assert.Equal(75, held.FeedOverridePercent);
        Assert.True(held.CanResume);
        Assert.False(held.CanPause);
        Assert.Equal(
            SenderJobState.Held,
            supervisor.GetJob(job.Id).State);
        Assert.Equal(job.Id, supervisor.GetStatus().ActiveJobId);

        var resumed = await supervisor.ResumeActiveJobAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(75, resumed.FeedOverridePercent);
        Assert.True(resumed.CanPause);
        Assert.False(resumed.CanResume);
        Assert.Equal(
            SenderJobState.Running,
            supervisor.GetJob(job.Id).State);

        var stopped = await supervisor.StopActiveJobAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(100, stopped.FeedOverridePercent);
        Assert.False(stopped.CanStop);
        Assert.Equal(
            SenderJobState.Stopped,
            supervisor.GetJob(job.Id).State);
        Assert.Null(supervisor.GetStatus().ActiveJobId);
        await Assert.ThrowsAsync<SenderConflictException>(
            () => supervisor.StopActiveJobAsync(
                TestContext.Current.CancellationToken));
    }
}
