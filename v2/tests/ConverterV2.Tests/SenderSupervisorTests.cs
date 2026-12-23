using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class SenderSupervisorTests
{
    [Fact]
    public async Task Mock_supervisor_never_claims_hardware_authority()
    {
        var supervisor = await CreateSupervisorAsync();

        var status = supervisor.GetStatus();

        Assert.Equal("mock", status.ServiceMode);
        Assert.False(status.HasHardwareAuthority);
        Assert.Equal(SenderControllerState.Idle, status.ControllerState);
    }

    [Fact]
    public async Task Upload_is_hashed_and_idempotency_key_returns_same_job()
    {
        var supervisor = await CreateSupervisorAsync();
        var request = new JobUploadRequest(
            "sample.gcode",
            "plotter-profile",
            "G21\nG90\nM5\n",
            "same-upload");

        var first = await supervisor.UploadAsync(
            request,
            TestContext.Current.CancellationToken);
        var second = await supervisor.UploadAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(64, first.Sha256.Length);
        Assert.Equal(3, first.LineCount);
        Assert.Equal(SenderJobState.Uploaded, first.State);
    }

    [Fact]
    public async Task Mock_job_follows_start_pause_resume_stop_lifecycle()
    {
        var supervisor = await CreateSupervisorAsync();
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "lifecycle.gcode",
                "profile",
                "G21\nG90\nG1 X0 Y0\nM2\n"),
            TestContext.Current.CancellationToken);

        await MakeReadyAsync(supervisor, job);
        var running = await supervisor.StartAsync(job.Id, TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Running, running.State);
        Assert.Equal(SenderControllerState.Run, supervisor.GetStatus().ControllerState);

        var held = await supervisor.PauseAsync(job.Id, TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Held, held.State);
        Assert.Equal(SenderControllerState.Hold, supervisor.GetStatus().ControllerState);

        var resumed = await supervisor.ResumeAsync(job.Id, TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Running, resumed.State);

        var stopped = await supervisor.StopAsync(job.Id, TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Stopped, stopped.State);
        Assert.Equal(SenderControllerState.Idle, supervisor.GetStatus().ControllerState);
        Assert.Null(supervisor.GetStatus().ActiveJobId);
    }

    [Fact]
    public async Task Pause_after_stroke_becomes_held_when_transport_reaches_boundary()
    {
        var transport = new RecordingTransport();
        var supervisor = new SenderSupervisor(
            transport,
            new InMemoryJobStore(),
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(
            TestContext.Current.CancellationToken);
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "stroke-pause.gcode",
                "profile",
                "M5\nG65 P115 Q0 A1 W2\nM3\nG1 X1\nM5\nG65 P115 Q1 A1 W2\nM2\n"),
            TestContext.Current.CancellationToken);
        await MakeReadyAsync(supervisor, job);
        await supervisor.StartAsync(
            job.Id,
            TestContext.Current.CancellationToken);

        var requested = await supervisor.PauseAfterStrokeAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Running, requested.State);

        var deadline = DateTimeOffset.UtcNow.AddSeconds(2);
        while (supervisor.GetJob(job.Id).State != SenderJobState.Held &&
               DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(
                20,
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(
            SenderJobState.Held,
            supervisor.GetJob(job.Id).State);
        Assert.Equal(job.Id, supervisor.GetStatus().ActiveJobId);
    }

    [Fact]
    public async Task Upload_over_budget_is_rejected()
    {
        var supervisor = await CreateSupervisorAsync(maximumJobBytes: 8);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            supervisor.UploadAsync(
                new JobUploadRequest(
                "large.gcode",
                "profile",
                "G21 G90 G94 G17 G54"),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Start_rejects_an_already_running_job()
    {
        var supervisor = await CreateSupervisorAsync();
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "conflict.gcode",
                "profile",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);
        await MakeReadyAsync(supervisor, job);
        await supervisor.StartAsync(job.Id, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.StartAsync(job.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Start_requires_validate_and_preflight_states()
    {
        var supervisor = await CreateSupervisorAsync();
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "gated.gcode",
                "profile",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.StartAsync(
                job.Id,
                TestContext.Current.CancellationToken));
        var validated = await supervisor.ValidateAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Validated, validated.State);
        await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.StartAsync(
                job.Id,
                TestContext.Current.CancellationToken));
        var ready = await supervisor.PreflightAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Ready, ready.State);
        var running = await supervisor.StartAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Running, running.State);
    }

    [Fact]
    public async Task Unsafe_preflight_keeps_job_validated()
    {
        var safety = new MachineSafetyTestSource { IsSafe = false };
        var supervisor = await CreateSupervisorAsync(safetySource: safety);
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "unsafe.gcode",
                "profile",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);
        await supervisor.ValidateAsync(
            job.Id,
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<SenderSafetyBlockedException>(() =>
            supervisor.PreflightAsync(
                job.Id,
                TestContext.Current.CancellationToken));

        Assert.NotEmpty(exception.Reasons);
        Assert.Equal(
            SenderJobState.Validated,
            supervisor.GetJob(job.Id).State);
    }

    [Fact]
    public async Task Start_rechecks_safety_and_downgrades_stale_ready_job()
    {
        var safety = new MachineSafetyTestSource();
        var supervisor = await CreateSupervisorAsync(safetySource: safety);
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "stale.gcode",
                "profile",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);
        await MakeReadyAsync(supervisor, job);
        safety.IsSafe = false;

        await Assert.ThrowsAsync<SenderSafetyBlockedException>(() =>
            supervisor.StartAsync(
                job.Id,
                TestContext.Current.CancellationToken));

        Assert.Equal(
            SenderJobState.Validated,
            supervisor.GetJob(job.Id).State);
    }

    [Fact]
    public async Task Transport_receives_the_immutable_uploaded_gcode()
    {
        var transport = new RecordingTransport();
        var supervisor = new SenderSupervisor(
            transport,
            new InMemoryJobStore(),
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);
        const string gcode = "G21\nG90\nG1 X1 Y2\nM2\n";
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "payload.gcode",
                "profile",
                gcode),
            TestContext.Current.CancellationToken);

        await MakeReadyAsync(supervisor, job);
        await supervisor.StartAsync(job.Id, TestContext.Current.CancellationToken);

        Assert.NotNull(transport.StartedJob);
        Assert.Equal(gcode, transport.StartedJob.GCode);
        Assert.Equal(job.Id, transport.StartedJob.Summary.Id);
    }

    private static async Task<SenderSupervisor> CreateSupervisorAsync(
        int maximumJobBytes = 1024,
        MachineSafetyTestSource? safetySource = null)
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            new InMemoryJobStore(),
            safetySource ?? new MachineSafetyTestSource(),
            maximumJobBytes);
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);
        return supervisor;
    }

    private static async Task MakeReadyAsync(
        SenderSupervisor supervisor,
        SenderJobSummary job)
    {
        await supervisor.ValidateAsync(
            job.Id,
            TestContext.Current.CancellationToken);
        await supervisor.PreflightAsync(
            job.Id,
            TestContext.Current.CancellationToken);
    }

    private sealed class RecordingTransport : IControllerTransport
    {
        public string Mode => "recording";

        public bool HasHardwareAuthority => false;

        public SenderControllerState State { get; private set; } = SenderControllerState.Disconnected;

        public SenderJob? StartedJob { get; private set; }

        public SenderControllerCapabilities Capabilities { get; } =
            new(
                CanObserveController: true,
                CanReadSettings: true,
                CanWriteSettings: false,
                CanUseRuntimeControls: true,
                CanStartMotion: false);

        public Task ConnectAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State = SenderControllerState.Idle;
            return Task.CompletedTask;
        }

        public ControllerConfigurationSnapshot GetControllerConfiguration()
        {
            return GrblSettingsParser.CreateSnapshot(
                Mode,
                "Recording transport",
                null,
                ["$100=80.000"],
                DateTimeOffset.UtcNow);
        }

        public Task<ControllerConfigurationSnapshot>
            RefreshControllerConfigurationAsync(
                CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GetControllerConfiguration());
        }

        public SenderRuntimeControlSnapshot GetRuntimeControls()
        {
            return new SenderRuntimeControlSnapshot(
                100,
                CanAdjustFeedOverride: State is SenderControllerState.Run or SenderControllerState.Hold,
                CanPause: State == SenderControllerState.Run,
                CanResume: State == SenderControllerState.Hold,
                CanStop: State is SenderControllerState.Run or SenderControllerState.Hold,
                IsPersistent: false,
                DateTimeOffset.UtcNow);
        }

        public Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
            int percent,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(
                GetRuntimeControls() with
                {
                    FeedOverridePercent = percent,
                    UpdatedAt = DateTimeOffset.UtcNow
                });
        }

        public Task StartAsync(SenderJob job, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StartedJob = job;
            State = SenderControllerState.Run;
            return Task.CompletedTask;
        }

        public Task PauseAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State = SenderControllerState.Hold;
            return Task.CompletedTask;
        }

        public async Task<bool> PauseAfterStrokeAsync(
            CancellationToken cancellationToken)
        {
            await PauseAsync(cancellationToken);
            return true;
        }

        public Task<bool> WaitForPauseAfterStrokeAsync(
            string jobId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(State == SenderControllerState.Hold);
        }

        public Task ResumeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State = SenderControllerState.Run;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State = SenderControllerState.Idle;
            return Task.CompletedTask;
        }
    }
}
