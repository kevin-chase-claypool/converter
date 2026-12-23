using System.Net;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;
using ConverterV2.TestSupport;

namespace ConverterV2.Tests;

public sealed class GrblHalControllerTransportTests
{
    [Fact]
    public async Task Connects_reads_settings_and_reports_fresh_idle_state()
    {
        const string status =
            "<Idle|MPos:1.000,2.000,0.000,4.000|FS:0,0|Ov:100,100,100>";
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind == FakeGrblHalRequestKind.StatusQuery)
                    {
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line(status));
                    }
                    if (request.Kind == FakeGrblHalRequestKind.CommandLine &&
                        request.Payload == "$$")
                    {
                        return ValueTask.FromResult(
                            new FakeGrblHalResponse(
                            [
                                "$100=80.000",
                                "$101=80.000",
                                "ok"
                            ]));
                    }
                    return ValueTask.FromResult(
                        FakeGrblHalResponse.Line("ok"));
                }
            });
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: false);

        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal("grblhal-telnet", transport.Mode);
        Assert.Equal(SenderControllerState.Idle, transport.State);
        Assert.False(transport.HasHardwareAuthority);
        Assert.False(transport.Capabilities.CanStartMotion);
        var configuration = transport.GetControllerConfiguration();
        Assert.True(configuration.IsFresh);
        Assert.Null(configuration.Error);
        Assert.Equal(2, configuration.Settings.Count);
        Assert.NotEmpty(configuration.Fingerprint);
        var probe = transport.GetProbeSnapshot();
        Assert.True(probe.IsFresh);
        Assert.Equal(GrblHalControllerState.Idle, probe.ControllerState);
        Assert.Equal(1, probe.MachinePosition?.X);
        Assert.Equal(2, probe.MachinePosition?.Y);
        Assert.Equal(4, probe.MachinePosition?.A);
        Assert.Equal(100, transport.GetRuntimeControls().FeedOverridePercent);
    }

    [Fact]
    public async Task Streams_gcode_in_lockstep_when_authority_is_explicitly_enabled()
    {
        await using var controller = new FakeGrblHalController();
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-1",
            "job.gcode",
            "profile",
            "hash",
            4,
            20,
            SenderJobState.Running,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        await transport.StartAsync(
            new SenderJob(
                "G21\r\nG90\r\nG1 X1 Y2 F600\r\nM2\r\n",
                summary),
            TestContext.Current.CancellationToken);
        await WaitForAsync(
            () => controller.Requests.Count(request =>
                request.Kind == FakeGrblHalRequestKind.CommandLine &&
                request.Payload != "$$") == 4);

        Assert.True(transport.HasHardwareAuthority);
        Assert.True(transport.Capabilities.CanStartMotion);
        Assert.Equal(
            ["G21", "G90", "G1 X1 Y2 F600", "M2"],
            controller.Requests
                .Where(request =>
                    request.Kind == FakeGrblHalRequestKind.CommandLine &&
                    request.Payload != "$$")
                .Select(request => request.Payload));
    }

    [Fact]
    public async Task Real_transport_does_not_send_motion_when_authority_is_disabled()
    {
        await using var controller = new FakeGrblHalController();
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: false);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-1",
            "job.gcode",
            "profile",
            "hash",
            1,
            4,
            SenderJobState.Ready,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<SenderConflictException>(() =>
            transport.StartAsync(
                new SenderJob("M2\n", summary),
                TestContext.Current.CancellationToken));

        Assert.DoesNotContain(
            controller.Requests,
            request => request.Payload == "M2");
    }

    [Fact]
    public async Task Monitor_retries_when_real_controller_link_is_down()
    {
        var listener = new System.Net.Sockets.TcpListener(
            IPAddress.Loopback,
            0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var probeOptions = CreateConnectionOptions(port);
        var transport = new GrblHalControllerTransport(
            probeOptions,
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = true
            });
        var monitor = new ControllerProbeMonitor(
            probeOptions,
            Microsoft.Extensions.Logging.Abstractions
                .NullLogger<ControllerProbeMonitor>.Instance,
            transport);

        await monitor.StartAsync(
            TestContext.Current.CancellationToken);
        try
        {
            await Task.Delay(
                250,
                TestContext.Current.CancellationToken);
            var snapshot = monitor.GetSnapshot();
            Assert.Equal(
                ControllerProbeConnectionState.Disconnected,
                snapshot.ConnectionState);
            Assert.False(snapshot.IsFresh);
        }
        finally
        {
            await monitor.StopAsync(CancellationToken.None);
            await transport.DisposeAsync();
        }
    }

    [Fact]
    public async Task Monitor_reconnects_after_established_controller_link_drops()
    {
        var statusQueryCount = 0;
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind != FakeGrblHalRequestKind.StatusQuery)
                    {
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line("ok"));
                    }

                    var query = Interlocked.Increment(ref statusQueryCount);
                    return ValueTask.FromResult(
                        FakeGrblHalResponse.Line(
                            FakeGrblHalControllerOptions.DefaultIdleStatus,
                            closeAfterResponse: query == 2));
                }
            });
        var probeOptions = CreateConnectionOptions(controller.Port);
        await using var transport = new GrblHalControllerTransport(
            probeOptions,
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = false,
                EnableRuntimeControls = false
            });
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var monitor = new ControllerProbeMonitor(
            probeOptions,
            Microsoft.Extensions.Logging.Abstractions
                .NullLogger<ControllerProbeMonitor>.Instance,
            transport);

        await monitor.StartAsync(
            TestContext.Current.CancellationToken);
        try
        {
            await controller.WaitForConnectionCountAsync(
                2,
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(2, controller.ConnectionCount);
            await WaitForAsync(
                () => transport.State == SenderControllerState.Idle);
        }
        finally
        {
            await monitor.StopAsync(CancellationToken.None);
            await transport.DisposeAsync();
        }
    }

    [Fact]
    public async Task Runtime_controls_use_realtime_bytes_and_fresh_controller_state()
    {
        var gate = new object();
        var state = GrblHalControllerState.Idle;
        var feed = 100;
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = async (request, cancellationToken) =>
                {
                    if (request.Kind == FakeGrblHalRequestKind.StatusQuery)
                    {
                        string status;
                        lock (gate)
                        {
                            status =
                                $"<{state}|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:{feed},100,100>";
                        }
                        return FakeGrblHalResponse.Line(status);
                    }

                    if (request.Kind == FakeGrblHalRequestKind.CommandLine)
                    {
                        if (request.Payload == "G21")
                        {
                            lock (gate)
                            {
                                state = GrblHalControllerState.Run;
                            }
                            return FakeGrblHalResponse.Line("ok");
                        }
                        return FakeGrblHalResponse.Line("ok");
                    }

                    lock (gate)
                    {
                        switch (request.Payload)
                        {
                            case "0x21":
                                state = GrblHalControllerState.Hold;
                                break;
                            case "0x7E":
                                state = GrblHalControllerState.Run;
                                break;
                            case "0x18":
                                state = GrblHalControllerState.Idle;
                                feed = 100;
                                break;
                            case "0x90":
                                feed = 100;
                                break;
                            case "0x91":
                                feed = Math.Min(200, feed + 10);
                                break;
                            case "0x92":
                                feed = Math.Max(10, feed - 10);
                                break;
                        }
                    }
                    return new FakeGrblHalResponse([]);
                }
            });
        await using var transport = new GrblHalControllerTransport(
            CreateConnectionOptions(controller.Port),
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = true,
                EnableRuntimeControls = true,
                CommandTimeoutMs = 2_000
            });
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-runtime",
            "runtime.gcode",
            "profile",
            "hash",
            2,
            12,
            SenderJobState.Running,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        await transport.StartAsync(
            new SenderJob("G21\nG4 P1\n", summary),
            TestContext.Current.CancellationToken);

        await transport.PauseAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderControllerState.Hold, transport.State);
        var overridden = await transport.SetFeedOverrideAsync(
            120,
            TestContext.Current.CancellationToken);
        Assert.Equal(120, overridden.FeedOverridePercent);
        Assert.True(overridden.CanResume);
        await transport.ResumeAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderControllerState.Run, transport.State);
        await transport.StopAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(SenderControllerState.Idle, transport.State);
        var realtime = controller.Requests
            .Where(request =>
                request.Kind == FakeGrblHalRequestKind.RealtimeCommand)
            .Select(request => request.Payload)
            .ToArray();
        Assert.Contains("0x21", realtime);
        Assert.Contains("0x91", realtime);
        Assert.Contains("0x7E", realtime);
        Assert.Contains("0x18", realtime);
    }

    [Fact]
    public async Task Job_completion_requires_exact_clear_park_and_program_end()
    {
        await using var controller = CreateCompletionController();
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-complete",
            "complete.gcode",
            "profile",
            "hash",
            8,
            120,
            SenderJobState.Running,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        await transport.StartAsync(
            new SenderJob(CompletionProgram, summary),
            TestContext.Current.CancellationToken);

        var evidence = await transport.WaitForJobCompletionAsync(
            summary.Id,
            TestContext.Current.CancellationToken).WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.Empty(evidence.MissingReasons);
        Assert.True(evidence.ProgramEndedNormally);
        Assert.True(evidence.SenderDrained);
        Assert.True(evidence.ControllerIdle);
        Assert.True(evidence.PenClear);
        Assert.True(evidence.Parked);
        var finished = transport.GetProbeSnapshot();
        Assert.Equal(100, finished.ActiveJobProgressPercent);
        Assert.Equal(8, finished.ActiveJobCompletedCommands);
        Assert.Equal(8, finished.ActiveJobTotalCommands);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("G10 L20 P1 X1 Y2\n", false)]
    public async Task Long_verified_channel_preserves_registration_without_rehoming(
        string registrationChange,
        bool shouldAdvance)
    {
        await using var controller =
            CreateRegistrationContinuityController(
                TimeSpan.FromMilliseconds(1_250));
        var jobStore = new InMemoryJobStore();
        await using var transport = new GrblHalControllerTransport(
            CreateConnectionOptions(controller.Port),
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = true,
                EnableCommissioningActions = true,
                CommandTimeoutMs = 2_000,
                JobCommandTimeoutMs = 5_000,
                JobCompletionTimeoutMs = 5_000
            });
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        var safetySource = new ControllerMachineSafetyStateSource(
            transport,
            jobStore,
            new ControllerSafetyOptions
            {
                ActiveProfileId = "registration-profile"
            });
        var supervisor = new SenderSupervisor(
            transport,
            jobStore,
            safetySource,
            workQueueStore: new InMemoryWorkQueueStore());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(
            TestContext.Current.CancellationToken);
        var program = RegistrationPreservingProgram(registrationChange);
        var package = await supervisor.UploadPackageAsync(
            new SenderPackageUploadRequest(
                "long-package",
                "registration-profile",
                "long-package-set.json",
                SenderPrintPackageContract.OrderedChannels
                    .Select(channel => new SenderPackageProgramUpload(
                        channel,
                        $"long-package-{channel}.gcode",
                        $"(channel {channel})\n" + program))
                    .ToArray()),
            TestContext.Current.CancellationToken);

        await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);
        var started = Assert.Single(
            supervisor.GetWorkQueueSnapshot().Queue);
        Assert.Equal(WorkQueuePackageState.InProgress, started.State);
        Assert.Equal("Y", started.CurrentChannel);
        Assert.Equal(SenderJobState.Running, started.Programs[0].State);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        var snapshot = supervisor.GetWorkQueueSnapshot();
        var observations = new List<string>();
        void Observe(SenderWorkQueueSnapshot value)
        {
            var signature = value.Queue.Count == 0
                ? "past:" + value.PastPrints.Count
                : string.Join(
                    ",",
                    value.Queue[0].Programs.Select(program =>
                        program.State));
            if (observations.Count == 0 ||
                observations[^1] != signature)
            {
                observations.Add(signature);
            }
        }
        Observe(snapshot);

        if (shouldAdvance)
        {
            while (DateTimeOffset.UtcNow < deadline &&
                   !(snapshot.Queue.Count == 1 &&
                     snapshot.Queue[0].CurrentChannel == "C" &&
                     snapshot.Queue[0].Programs[1].State ==
                         SenderJobState.Running))
            {
                await Task.Delay(
                    20,
                    TestContext.Current.CancellationToken);
                snapshot = supervisor.GetWorkQueueSnapshot();
                Observe(snapshot);
            }
            Assert.True(
                snapshot.Queue.Count == 1,
                $"Package left the queue, seen={string.Join(" | ", observations)}");
            var active = Assert.Single(snapshot.Queue);
            Assert.True(
                active.CurrentChannel == "C" &&
                active.Programs[1].State == SenderJobState.Running,
                $"Package did not advance to C: state={active.State}, " +
                $"channel={active.CurrentChannel}, " +
                $"yc={active.Programs[1].State}, " +
                $"reason={active.AutoPrintBlockedReason}, " +
                $"seen={string.Join(" | ", observations)}");
            Assert.Equal("C", active.CurrentChannel);
            Assert.True(active.AutoPrintArmed);
            Assert.Null(active.AutoPrintBlockedReason);
            Assert.NotNull(supervisor.GetStatus().ActiveJobId);
        }
        else
        {
            while (DateTimeOffset.UtcNow < deadline &&
                   !(snapshot.Queue.Count == 1 &&
                     snapshot.Queue[0].State ==
                         WorkQueuePackageState.Blocked))
            {
                await Task.Delay(
                    20,
                    TestContext.Current.CancellationToken);
                snapshot = supervisor.GetWorkQueueSnapshot();
                Observe(snapshot);
            }
            Assert.True(
                snapshot.Queue.Count == 1,
                $"Package left the queue, seen={string.Join(" | ", observations)}");
            var blocked = Assert.Single(snapshot.Queue);
            Assert.True(
                blocked.State == WorkQueuePackageState.Blocked,
                $"Package did not block: state={blocked.State}, " +
                $"channel={blocked.CurrentChannel}, " +
                $"yc={blocked.Programs[1].State}, " +
                $"reason={blocked.AutoPrintBlockedReason}, " +
                $"seen={string.Join(" | ", observations)}");
            Assert.Equal("C", blocked.CurrentChannel);
            Assert.Equal(
                SenderJobState.Validated,
                blocked.Programs[1].State);
            Assert.False(blocked.AutoPrintArmed);
            Assert.Contains(
                "registration",
                blocked.AutoPrintBlockedReason,
                StringComparison.OrdinalIgnoreCase);
            Assert.Null(supervisor.GetStatus().ActiveJobId);
        }
    }

    [Fact]
    public async Task Pause_after_stroke_waits_for_clear_boundary_and_resume_completes()
    {
        const string program =
            "M5\n" +
            "G65 P115 Q0 A1 W2\n" +
            "M3\n" +
            "G65 P115 Q1 B12 A1 W2\n" +
            "G1 X1 Y0 A0 F1000\n" +
            "M5\n" +
            "G65 P115 Q1 A1 W2\n" +
            "G1 X2 Y0 A0 F1000\n" +
            "M3\n" +
            "G65 P115 Q1 B12 A1 W2\n" +
            "G1 X3 Y0 A0 F1000\n" +
            "M5\n" +
            "G65 P115 Q1 A1 W2\n" +
            "G53 G1 X-10 Y-436 F3000\n" +
            "M2\n";
        const string idleStatus =
            "<Idle|MPos:-10.000,-436.000,0.000,0.000|FS:0,0|Ov:100,100,100>";
        const string runStatus =
            "<Run|MPos:-10.000,-436.000,0.000,0.000|FS:1000,100|Ov:100,100,100>";
        var stateGate = new object();
        var controllerState = GrblHalControllerState.Idle;
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = async (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind ==
                        FakeGrblHalRequestKind.StatusQuery)
                    {
                        GrblHalControllerState current;
                        lock (stateGate)
                        {
                            current = controllerState;
                        }
                        return FakeGrblHalResponse.Line(
                            current == GrblHalControllerState.Idle
                                ? idleStatus
                                : runStatus);
                    }
                    if (request.Kind ==
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        lock (stateGate)
                        {
                            controllerState = request.Payload == "M2"
                                ? GrblHalControllerState.Idle
                                : GrblHalControllerState.Run;
                        }
                        if (request.Payload.StartsWith(
                                "G65 P115 ",
                                StringComparison.Ordinal))
                        {
                            return FakeGrblHalResponse.FromLines(
                                "[MSG:P115 toolhead completion acknowledged]",
                                "ok");
                        }
                        if (request.Payload == "G1 X1 Y0 A0 F1000")
                        {
                            await Task.Delay(
                                TimeSpan.FromMilliseconds(300),
                                cancellationToken);
                        }
                    }
                    return FakeGrblHalResponse.Line("ok");
                }
            });
        await using var transport = new GrblHalControllerTransport(
            CreateConnectionOptions(controller.Port),
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = true,
                EnableRuntimeControls = true,
                CommandTimeoutMs = 2_000
            });
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-stroke-pause",
            "stroke-pause.gcode",
            "profile",
            "hash",
            15,
            220,
            SenderJobState.Running,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        await transport.StartAsync(
            new SenderJob(program, summary),
            TestContext.Current.CancellationToken);
        await WaitForAsync(() =>
            transport.GetProbeSnapshot().ActiveJobToolState ==
                ControllerToolState.Engaged);

        Assert.True(await transport.PauseAfterStrokeAsync(
            TestContext.Current.CancellationToken));
        var reached = await transport.WaitForPauseAfterStrokeAsync(
            summary.Id,
            TestContext.Current.CancellationToken).WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

        Assert.True(reached);
        var paused = transport.GetProbeSnapshot();
        Assert.True(paused.ActiveJobPausedAfterStroke);
        Assert.False(paused.ActiveJobPauseAfterStrokePending);
        Assert.Equal(7, paused.ActiveJobCommandIndex);
        Assert.DoesNotContain(
            controller.Requests,
            request => request.Payload == "G1 X2 Y0 A0 F1000");
        var runtime = transport.GetRuntimeControls();
        Assert.True(runtime.CanResume);
        Assert.True(runtime.PausedAfterStroke);
        Assert.False(runtime.CanPauseAfterStroke);

        await transport.ResumeAsync(
            TestContext.Current.CancellationToken);
        var evidence = await transport.WaitForJobCompletionAsync(
            summary.Id,
            TestContext.Current.CancellationToken).WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

        Assert.Empty(evidence.MissingReasons);
        Assert.Contains(
            controller.Requests,
            request => request.Payload == "G1 X2 Y0 A0 F1000");
        Assert.Contains(
            controller.Requests,
            request => request.Payload == "G1 X3 Y0 A0 F1000");
    }

    [Fact]
    public async Task Probe_publishes_acknowledged_pen_tool_state_changes()
    {
        const string program =
            "M5\n" +
            "G65 P115 Q0 A1 W2\n" +
            "M3\n" +
            "G65 P115 Q1 A1 W2\n" +
            "G1 X1 Y0 A0 F1000\n" +
            "M5\n" +
            "G65 P115 Q1 A1 W2\n" +
            "M2\n";
        const string status =
            "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:100,100,100>";
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = async (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind ==
                        FakeGrblHalRequestKind.StatusQuery)
                    {
                        return FakeGrblHalResponse.Line(status);
                    }
                    if (request.Kind ==
                            FakeGrblHalRequestKind.CommandLine &&
                        (request.Payload.StartsWith(
                                "G65 P115 Q1 ",
                                StringComparison.Ordinal) ||
                            request.Payload.StartsWith(
                                "G1 X1 ",
                                StringComparison.Ordinal) ||
                            string.Equals(
                                request.Payload,
                                "M2",
                                StringComparison.Ordinal)))
                    {
                        await Task.Delay(
                            TimeSpan.FromMilliseconds(250),
                            cancellationToken);
                    }
                    if (request.Kind ==
                            FakeGrblHalRequestKind.CommandLine &&
                        request.Payload.StartsWith(
                            "G65 P115 ",
                            StringComparison.Ordinal))
                    {
                        return new FakeGrblHalResponse(
                            [
                                "[MSG:P115 toolhead completion acknowledged]",
                                "ok"
                            ]);
                    }
                    return FakeGrblHalResponse.Line("ok");
                }
            });
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-tool-state",
            "tool-state.gcode",
            "profile",
            "hash",
            8,
            120,
            SenderJobState.Running,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        await transport.StartAsync(
            new SenderJob(program, summary),
            TestContext.Current.CancellationToken);

        await WaitForAsync(() =>
            transport.GetProbeSnapshot().ActiveJobToolState ==
            ControllerToolState.Engaging);
        await WaitForAsync(() =>
            transport.GetProbeSnapshot().ActiveJobToolState ==
            ControllerToolState.Engaged);
        var engaged = transport.GetProbeSnapshot();
        Assert.Equal(
            ControllerJobStreamPhase.Streaming,
            engaged.ActiveJobStreamPhase);
        Assert.Equal(
            ControllerJobCommandKind.Tool,
            engaged.ActiveJobCommandKind);
        Assert.Equal(4, engaged.ActiveJobCommandIndex);
        Assert.NotNull(engaged.ActiveJobPhaseStartedAt);
        Assert.True(engaged.ActiveJobCommandsPerSecond > 0);
        Assert.True(engaged.ActiveJobAcknowledgementLatencyMs > 0);
        Assert.NotNull(engaged.ActiveJobCommandPhases);
        var engagedPhases = engaged.ActiveJobCommandPhases!
            .ToDictionary(phase => phase.Kind);
        Assert.Equal(6, engagedPhases[ControllerJobCommandKind.Tool].TotalCommands);
        Assert.Equal(4, engagedPhases[ControllerJobCommandKind.Tool].CompletedCommands);
        Assert.True(
            engagedPhases[ControllerJobCommandKind.Tool].AverageAcknowledgementMs > 0);
        Assert.Equal(1, engagedPhases[ControllerJobCommandKind.Draw].TotalCommands);
        Assert.Equal(0, engagedPhases[ControllerJobCommandKind.Draw].CompletedCommands);
        Assert.Null(
            engagedPhases[ControllerJobCommandKind.Draw].AverageAcknowledgementMs);
        await WaitForAsync(() =>
            transport.GetProbeSnapshot().ActiveJobToolState ==
            ControllerToolState.Clearing);
        await WaitForAsync(() =>
            transport.GetProbeSnapshot().ActiveJobToolState ==
            ControllerToolState.Clear);

        await transport.WaitForJobCompletionAsync(
            summary.Id,
            TestContext.Current.CancellationToken).WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        var finished = transport.GetProbeSnapshot();
        Assert.Null(finished.ActiveJobToolState);
        Assert.Equal(
            ControllerJobStreamPhase.Completed,
            finished.ActiveJobStreamPhase);
        Assert.Equal(8, finished.ActiveJobCommandIndex);
        Assert.Equal(
            ControllerJobCommandKind.Other,
            finished.ActiveJobCommandKind);
        Assert.NotNull(finished.ActiveJobCommandPhases);
        var finishedPhases = finished.ActiveJobCommandPhases!
            .ToDictionary(phase => phase.Kind);
        Assert.Equal(6, finishedPhases[ControllerJobCommandKind.Tool].CompletedCommands);
        Assert.Equal(1, finishedPhases[ControllerJobCommandKind.Draw].CompletedCommands);
        Assert.Equal(1, finishedPhases[ControllerJobCommandKind.Other].CompletedCommands);
    }

    [Fact]
    public async Task Supervisor_automatically_completes_real_transport_job()
    {
        await using var controller = CreateCompletionController();
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: true);
        var supervisor = new SenderSupervisor(
            transport,
            new InMemoryJobStore(),
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(
            TestContext.Current.CancellationToken);
        var upload = await supervisor.UploadAsync(
            new JobUploadRequest(
                "complete.gcode",
                "profile",
                CompletionProgram),
            TestContext.Current.CancellationToken);
        await supervisor.ValidateAsync(
            upload.Id,
            TestContext.Current.CancellationToken);
        await supervisor.PreflightAsync(
            upload.Id,
            TestContext.Current.CancellationToken);
        await supervisor.StartAsync(
            upload.Id,
            TestContext.Current.CancellationToken);

        await WaitForAsync(() =>
            supervisor.GetJob(upload.Id).State ==
            SenderJobState.Completed);

        Assert.Equal(
            SenderJobState.Completed,
            supervisor.GetJob(upload.Id).State);
        Assert.Null(supervisor.GetStatus().ActiveJobId);
    }

    [Fact]
    public async Task Streaming_job_uses_extended_command_and_completion_timeouts()
    {
        await using var controller = CreateCompletionController(
            TimeSpan.FromMilliseconds(250));
        await using var transport = new GrblHalControllerTransport(
            CreateConnectionOptions(controller.Port),
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = true,
                CommandTimeoutMs = 100,
                JobCommandTimeoutMs = 1_000,
                JobCompletionTimeoutMs = 2_000
            });
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        var summary = new SenderJobSummary(
            "job-slow-p115",
            "slow-p115.gcode",
            "profile",
            "hash",
            8,
            120,
            SenderJobState.Running,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
        await transport.StartAsync(
            new SenderJob(CompletionProgram, summary),
            TestContext.Current.CancellationToken);

        await WaitForAsync(() =>
        {
            var progress = transport.GetProbeSnapshot();
            return progress.ActiveJobProgressPercent is > 0 and < 100 &&
                   progress.ActiveJobCompletedCommands is > 0 &&
                   progress.ActiveJobTotalCommands == 8;
        });
        var running = transport.GetProbeSnapshot();
        Assert.Equal(8, running.ActiveJobTotalCommands);
        Assert.InRange(running.ActiveJobCompletedCommands!.Value, 1, 7);

        var evidence = await transport.WaitForJobCompletionAsync(
            summary.Id,
            TestContext.Current.CancellationToken).WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.Empty(evidence.MissingReasons);
        Assert.True(evidence.PenClear);
        var finished = transport.GetProbeSnapshot();
        Assert.Equal(100, finished.ActiveJobProgressPercent);
        Assert.Equal(8, finished.ActiveJobCompletedCommands);
        Assert.Equal(8, finished.ActiveJobTotalCommands);
    }

    [Fact]
    public async Task Unsafe_safety_provider_still_blocks_preflight_with_real_transport()
    {
        await using var controller = new FakeGrblHalController();
        await using var transport = CreateTransport(
            controller,
            enableHardwareAuthority: true);
        var supervisor = new SenderSupervisor(
            transport,
            new InMemoryJobStore(),
            new UnsafeMachineSafetyStateSource());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(
            TestContext.Current.CancellationToken);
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

        Assert.True(supervisor.GetStatus().HasHardwareAuthority);
        Assert.Contains(
            exception.Reasons,
            reason => reason.Contains(
                "Real controller ownership",
                StringComparison.Ordinal));
        Assert.Equal(
            SenderJobState.Validated,
            supervisor.GetJob(job.Id).State);
        Assert.DoesNotContain(
            controller.Requests,
            request => request.Payload == "M2");
    }

    private const string CompletionProgram =
        "M5\n" +
        "G65 P115 Q0 A1 W2\n" +
        "M3\n" +
        "G65 P115 Q1 A1 W2\n" +
        "M5\n" +
        "G65 P115 Q1 A1 W2\n" +
        "G53 G1 X-10 Y-436 F3000\n" +
        "M2\n";

    private static FakeGrblHalController CreateCompletionController(
        TimeSpan? p115Delay = null)
    {
        const string status =
            "<Idle|MPos:-10.000,-436.000,0.000,0.000|FS:0,0|Ov:100,100,100>";
        return new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind ==
                        FakeGrblHalRequestKind.StatusQuery)
                    {
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line(status));
                    }

                    if (request.Kind ==
                            FakeGrblHalRequestKind.CommandLine &&
                        request.Payload.StartsWith(
                            "G65 P115 ",
                            StringComparison.Ordinal))
                    {
                        return ValueTask.FromResult(
                            new FakeGrblHalResponse(
                            [
                                "[MSG:P115 toolhead completion acknowledged]",
                                "ok"
                            ],
                            Delay: p115Delay ?? default));
                    }

                    return ValueTask.FromResult(
                        FakeGrblHalResponse.Line("ok"));
                }
            });
    }

    private static FakeGrblHalController
        CreateRegistrationContinuityController(TimeSpan jobDelay)
    {
        const string status =
            "<Idle|MPos:-10.000,-436.000,0.000,0.000|FS:0,0|Ov:100,100,100>";
        const string p113Complete =
            "[MSG:P113 HOME + REGISTER wrapper complete]";
        const string p115Complete =
            "[MSG:P115 toolhead completion acknowledged]";
        return new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = async (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind ==
                        FakeGrblHalRequestKind.StatusQuery)
                    {
                        return FakeGrblHalResponse.Line(status);
                    }

                    if (request.Kind ==
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        if (request.Payload == "G65 P113")
                        {
                            return FakeGrblHalResponse.FromLines(
                                p113Complete,
                                "ok");
                        }
                        if (request.Payload.StartsWith(
                                "G65 P115 ",
                                StringComparison.Ordinal))
                        {
                            return FakeGrblHalResponse.FromLines(
                                p115Complete,
                                "ok");
                        }
                        if (request.Payload == "M64 P0")
                        {
                            await Task.Delay(
                                jobDelay,
                                cancellationToken);
                            return FakeGrblHalResponse.Line("ok");
                        }
                    }

                    return FakeGrblHalResponse.Line("ok");
                }
            });
    }

    private static string RegistrationPreservingProgram(
        string registrationChange)
    {
        return
            "G21\n" +
            "G90\n" +
            "G94\n" +
            "G17\n" +
            "G54\n" +
            "G0 F3000\n" +
            "M5\n" +
            "G65 P115 Q0 A1 W2\n" +
            registrationChange +
            "M65 P0\n" +
            "G4 P3.0\n" +
            "G65 P115 Q0 A3 W1\n" +
            "M64 P0\n" +
            "G53 G1 X-10 Y-436 F3000\n" +
            "M2\n";
    }

    private static GrblHalControllerTransport CreateTransport(
        FakeGrblHalController controller,
        bool enableHardwareAuthority)
    {
        return new GrblHalControllerTransport(
            CreateConnectionOptions(controller.Port),
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = enableHardwareAuthority,
                EnableRuntimeControls = false,
                CommandTimeoutMs = 2_000
            });
    }

    private static GrblHalProbeOptions CreateConnectionOptions(int port)
    {
        return new GrblHalProbeOptions
        {
            Enabled = false,
            Host = IPAddress.Loopback.ToString(),
            Port = port,
            PollIntervalMs = 50,
            ConnectTimeoutMs = 1_000,
            BannerTimeoutMs = 1_000,
            StatusTimeoutMs = 500,
            StaleAfterMs = 500,
            ReconnectDelayMs = 100
        };
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }
            await Task.Delay(
                20,
                TestContext.Current.CancellationToken);
        }
        throw new TimeoutException(
            "The fake grblHAL controller did not receive the expected commands.");
    }
}
