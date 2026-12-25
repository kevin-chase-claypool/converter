using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Diagnostics;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;
using ConverterV2.TestSupport;

namespace ConverterV2.Tests;

public sealed class ControllerCommissioningTests
{
    private const string IdleStatus =
        "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:100,100,100>";
    private const string ClearProbeStatus =
        "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:100,100,100|Pn:P>";
    private const string KnownBaselineStatus =
        "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:100,100,100|Pn:ZAP>";
    private const string HomeComplete =
        "[MSG:P113 HOME + REGISTER wrapper complete]";
    private const string ParkComplete =
        "[MSG:P116 pen-up, home, and park complete]";

    [Fact]
    public async Task Status_parser_preserves_active_input_pin_flags()
    {
        await using var controller = CreateController(
            "<Idle|MPos:0,0,0,0|Pn:ZAP>");
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: false);

        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var observation = transport.GetObservation();
        Assert.True(observation.Connected);
        Assert.True(observation.Fresh);
        Assert.Equal("ZAP", observation.InputPinFlags);
    }

    [Fact]
    public async Task Disabled_commissioning_actions_send_no_controller_command()
    {
        await using var controller = CreateController(IdleStatus);
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: false);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderConflictException>(() =>
            transport.HomeAndRegisterAsync(
                TestContext.Current.CancellationToken));

        Assert.DoesNotContain(
            controller.Requests,
            request => request.Payload == "G65 P113");
    }

    [Fact]
    public void Commissioning_flag_requires_explicit_hardware_authority()
    {
        var options = new GrblHalControllerTransportOptions
        {
            Enabled = true,
            EnableHardwareAuthority = false,
            EnableCommissioningActions = true
        };

        var exception = Assert.Throws<InvalidOperationException>(
            options.Validate);

        Assert.Contains(
            "EnableHardwareAuthority=true",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ZP")]
    [InlineData("za")]
    [InlineData("Z1")]
    [InlineData("ZZ")]
    public void Expected_input_baseline_rejects_invalid_or_dynamic_letters(
        string baseline)
    {
        var options = new GrblHalControllerTransportOptions
        {
            ExpectedAssertedInputPinFlags = baseline
        };

        var exception = Assert.Throws<InvalidOperationException>(
            options.Validate);

        Assert.Contains(
            "ExpectedAssertedInputPinFlags",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Active_input_flags_block_commissioning_before_sending()
    {
        await using var controller = CreateController(
            "<Idle|MPos:0,0,0,0|Pn:ZAP>");
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<SenderSafetyBlockedException>(
            () => transport.HomeAndRegisterAsync(
                TestContext.Current.CancellationToken));

        Assert.Contains(
            exception.Reasons,
            reason => reason.Contains("Pn:ZA", StringComparison.Ordinal));
        Assert.DoesNotContain(
            exception.Reasons,
            reason => reason.Contains("Pn:ZAP", StringComparison.Ordinal));
        Assert.DoesNotContain(
            controller.Requests,
            request => request.Payload == "G65 P113");
    }

    [Fact]
    public async Task Configured_exact_baseline_accepts_historical_ZA_with_probe()
    {
        await using var controller = CreateController(
            KnownBaselineStatus,
            command => command switch
            {
                "G65 P113" => FakeGrblHalResponse.FromLines(
                    HomeComplete,
                    "ok"),
                "G65 P116" => FakeGrblHalResponse.FromLines(
                    ParkComplete,
                    "ok"),
                _ => null
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true,
            expectedAssertedInputPinFlags: "ZA");
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var home = await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        var park = await transport.PenUpAndParkAsync(
            TestContext.Current.CancellationToken);

        var observation = transport.GetObservation();
        Assert.Equal("ZAP", observation.InputPinFlags);
        Assert.Equal(
            "ZA",
            ControllerInputFlags.GetNonProbeFlags(
                observation.InputPinFlags));
        Assert.Equal(ControllerCommissioningAction.HomeAndRegister, home.Action);
        Assert.Equal(ControllerCommissioningAction.PenUpAndPark, park.Action);
        Assert.True(transport.GetSafetyEvidence().Homed);
        Assert.True(transport.GetSafetyEvidence().Registered);
        Assert.True(transport.GetSafetyEvidence().PenClear);
        Assert.True(transport.GetSafetyEvidence().Parked);
    }

    [Theory]
    [InlineData("<Idle|MPos:0,0,0,0|Pn:ZBP>", "Pn:ZB")]
    [InlineData("<Idle|MPos:0,0,0,0|Pn:AP>", "Pn:A")]
    [InlineData("<Idle|MPos:0,0,0,0|Pn:ZABP>", "Pn:ZAB")]
    public async Task Configured_baseline_blocks_changed_or_missing_inputs(
        string status,
        string expectedObserved)
    {
        await using var controller = CreateController(status);
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true,
            expectedAssertedInputPinFlags: "ZA");
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<SenderSafetyBlockedException>(
            () => transport.HomeAndRegisterAsync(
                TestContext.Current.CancellationToken));

        Assert.Contains(
            exception.Reasons,
            reason => reason.Contains(
                expectedObserved,
                StringComparison.Ordinal));
        Assert.Contains(
            exception.Reasons,
            reason => reason.Contains(
                "expected exact baseline 'ZA'",
                StringComparison.Ordinal));
        Assert.DoesNotContain(
            controller.Requests,
            request => request.Payload == "G65 P113");
    }

    [Fact]
    public async Task Missing_acknowledgement_does_not_mark_home_or_registration()
    {
        await using var controller = CreateController(
            IdleStatus,
            command => command == "G65 P113"
                ? FakeGrblHalResponse.Line("ok")
                : null);
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            transport.HomeAndRegisterAsync(
                TestContext.Current.CancellationToken));

        var evidence = transport.GetSafetyEvidence();
        Assert.False(evidence.Homed);
        Assert.False(evidence.Registered);
        Assert.False(evidence.PenClear);
        Assert.False(evidence.Parked);
        Assert.Contains(
            controller.Requests,
            request => request.Payload == "G65 P113");
    }

    [Fact]
    public async Task Exact_home_and_park_acknowledgements_build_bound_evidence()
    {
        await using var controller = CreateController(
            ClearProbeStatus,
            command => command switch
            {
                "G65 P113" => FakeGrblHalResponse.FromLines(
                    HomeComplete,
                    "ok"),
                "G65 P116" => FakeGrblHalResponse.FromLines(
                    ParkComplete,
                    "ok"),
                _ => null
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var home = await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        var afterHome = transport.GetSafetyEvidence();
        Assert.True(afterHome.Homed);
        Assert.True(afterHome.Registered);
        Assert.True(afterHome.PenClear);
        Assert.False(afterHome.Parked);
        Assert.Contains(HomeComplete, home.Responses);

        var park = await transport.PenUpAndParkAsync(
            TestContext.Current.CancellationToken);
        var afterPark = transport.GetSafetyEvidence();
        Assert.True(afterPark.Homed);
        Assert.True(afterPark.Registered);
        Assert.True(afterPark.PenClear);
        Assert.True(afterPark.Parked);
        Assert.Contains(ParkComplete, park.Responses);
        Assert.True(transport.Capabilities.CanRunCommissioningActions);
    }

    [Fact]
    public async Task Commissioning_exposes_active_operation_while_command_is_running()
    {
        await using var controller = CreateController(
            ClearProbeStatus,
            command => command == "G65 P113"
                ? new FakeGrblHalResponse(
                    [HomeComplete, "ok"],
                    Delay: TimeSpan.FromMilliseconds(300))
                : null);
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var action = transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        await WaitForAsync(() => controller.Requests.Any(request =>
            request.Payload == "G65 P113"));

        var running = transport.GetProbeSnapshot();
        Assert.Equal(
            "Home & Register (G65 P113)",
            running.ActiveOperation);
        Assert.NotNull(running.OperationStartedAt);

        await action;

        Assert.Null(transport.GetProbeSnapshot().ActiveOperation);
    }

    [Fact]
    public async Task Commissioning_publishes_live_position_while_macro_is_running()
    {
        Stopwatch? macroClock = null;
        var macroDuration = TimeSpan.FromMilliseconds(1_500);
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind ==
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        if (request.Payload == "G65 P113")
                        {
                            macroClock = Stopwatch.StartNew();
                            return ValueTask.FromResult(
                                new FakeGrblHalResponse(
                                    [HomeComplete, "ok"],
                                    Delay: macroDuration));
                        }
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line("ok"));
                    }
                    if (request.Kind !=
                        FakeGrblHalRequestKind.StatusQuery)
                    {
                        return ValueTask.FromResult(
                            new FakeGrblHalResponse([]));
                    }

                    var elapsed = macroClock?.ElapsedMilliseconds ?? -1;
                    if (elapsed >= 0 &&
                        elapsed < macroDuration.TotalMilliseconds)
                    {
                        var x = -100 + (elapsed * 0.1);
                        var y = -80 + (elapsed * 0.05);
                        var a = 1000 + (elapsed * 2);
                        if (request.StatusQueryNumber % 3 == 0)
                        {
                            return ValueTask.FromResult(
                                FakeGrblHalResponse.Line(
                                    "<Run|WCO:-200.000,-120.000,0.000,0.000|FS:0,0>"));
                        }
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line(
                                $"<Run|MPos:{x:F3},{y:F3},0.000,{a:F3}|FS:0,0>"));
                    }

                    return ValueTask.FromResult(
                        FakeGrblHalResponse.Line(KnownBaselineStatus));
                }
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true,
            expectedAssertedInputPinFlags: "ZA");
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var operation = transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        await WaitForAsync(() => controller.Requests.Any(request =>
            request.Payload == "G65 P113"));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.False(operation.IsCompleted);

        var live = transport.GetProbeSnapshot();

        Assert.Equal(
            "Home & Register (G65 P113)",
            live.ActiveOperation);
        Assert.Equal(GrblHalControllerState.Run, live.ControllerState);
        Assert.True(live.IsFresh);
        Assert.NotNull(live.MachinePosition);
        Assert.True(live.MachinePosition.A > 1000);
        Assert.Equal(-200, live.WorkCoordinateOffset?.X);
        Assert.Equal(-120, live.WorkCoordinateOffset?.Y);
        Assert.NotNull(live.WorkPosition);
        Assert.Equal(
            live.MachinePosition.X!.Value - (-200),
            live.WorkPosition.X!.Value,
            precision: 3);

        await operation;
        Assert.True(transport.GetSafetyEvidence().PenClear);
        Assert.False(transport.GetSafetyEvidence().Parked);
    }

    [Fact]
    public async Task Commissioning_tolerates_status_gaps_longer_than_normal_poll_timeout()
    {
        Stopwatch? macroClock = null;
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (request.Kind ==
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        if (request.Payload == "G65 P113")
                        {
                            macroClock = Stopwatch.StartNew();
                            return ValueTask.FromResult(
                                new FakeGrblHalResponse(
                                    [HomeComplete, "ok"],
                                    Delay: TimeSpan.FromMilliseconds(700)));
                        }
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line("ok"));
                    }
                    if (request.Kind ==
                        FakeGrblHalRequestKind.StatusQuery)
                    {
                        return ValueTask.FromResult(
                            FakeGrblHalResponse.Line(
                                IdleStatus,
                                delay: macroClock is null
                                    ? default
                                    : TimeSpan.FromMilliseconds(800)));
                    }
                    return ValueTask.FromResult(
                        new FakeGrblHalResponse([]));
                }
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true,
            statusTimeoutMs: 500,
            commissioningTimeoutMs: 4_000);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);

        var result = await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);

        Assert.Contains(HomeComplete, result.Responses);
        Assert.Equal(ControllerCommissioningAction.HomeAndRegister, result.Action);
        var evidence = transport.GetSafetyEvidence();
        Assert.True(evidence.Homed);
        Assert.True(evidence.Registered);
        Assert.True(evidence.PenClear);
        Assert.Null(transport.GetProbeSnapshot().ActiveOperation);
        Assert.Equal(SenderControllerState.Idle, transport.State);
    }

    [Fact]
    public async Task Controller_alarm_invalidates_all_recorded_evidence()
    {
        var status = IdleStatus;
        await using var controller = new FakeGrblHalController(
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
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        return ValueTask.FromResult(
                            request.Payload switch
                            {
                                "G65 P113" =>
                                    FakeGrblHalResponse.FromLines(
                                        HomeComplete,
                                        "ok"),
                                "G65 P116" =>
                                    FakeGrblHalResponse.FromLines(
                                        ParkComplete,
                                        "ok"),
                                _ => FakeGrblHalResponse.Line("ok")
                            });
                    }

                    return ValueTask.FromResult(
                        new FakeGrblHalResponse([]));
                }
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        await transport.PenUpAndParkAsync(
            TestContext.Current.CancellationToken);
        Assert.True(transport.GetSafetyEvidence().Parked);

        status = "<Alarm|MPos:0,0,0,0>";
        await WaitForAsync(() =>
            transport.State == SenderControllerState.Alarm);

        var evidence = transport.GetSafetyEvidence();
        Assert.False(evidence.Homed);
        Assert.False(evidence.Registered);
        Assert.False(evidence.PenClear);
        Assert.False(evidence.Parked);
    }

    [Fact]
    public async Task Home_and_register_evidence_alone_passes_safety_gate()
    {
        var bytes = Encoding.UTF8.GetBytes("G21\nM2\n");
        var hash = Convert.ToHexString(SHA256.HashData(bytes))
            .ToLowerInvariant();
        var job = CreateJob(hash, bytes.LongLength);
        var store = await CreateStoreAsync(
            job,
            bytes,
            TestContext.Current.CancellationToken);
        await using var controller = CreateController(
            KnownBaselineStatus,
            command => command switch
            {
                "G65 P113" => FakeGrblHalResponse.FromLines(HomeComplete, "ok"),
                "G65 P116" => FakeGrblHalResponse.FromLines(ParkComplete, "ok"),
                _ => null
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true,
            expectedAssertedInputPinFlags: "ZA");
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        var safety = new ControllerMachineSafetyStateSource(
            transport,
            store,
            new ControllerSafetyOptions
            {
                ActiveProfileId = job.ProfileId
            });

        var snapshot = await safety.ReadSnapshotAsync(
            job,
            TestContext.Current.CancellationToken);

        Assert.Empty(MachineSafetyGate.Evaluate(job, snapshot));
        Assert.Equal(job.ProfileId, snapshot.ActiveProfileId);
        Assert.Equal(job.Sha256, snapshot.LoadedPlanSha256);
        Assert.Equal(job.Revision, snapshot.LoadedPlanRevision);
    }

    [Fact]
    public async Task Park_then_home_and_register_still_passes_preflight()
    {
        var bytes = Encoding.UTF8.GetBytes("G21\nM2\n");
        var hash = Convert.ToHexString(SHA256.HashData(bytes))
            .ToLowerInvariant();
        var job = CreateJob(hash, bytes.LongLength);
        var store = await CreateStoreAsync(
            job,
            bytes,
            TestContext.Current.CancellationToken);
        await using var controller = CreateController(
            KnownBaselineStatus,
            command => command switch
            {
                "G65 P113" => FakeGrblHalResponse.FromLines(HomeComplete, "ok"),
                "G65 P116" => FakeGrblHalResponse.FromLines(ParkComplete, "ok"),
                _ => null
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true,
            expectedAssertedInputPinFlags: "ZA");
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        await transport.PenUpAndParkAsync(
            TestContext.Current.CancellationToken);
        await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        var evidence = transport.GetSafetyEvidence();
        var safety = new ControllerMachineSafetyStateSource(
            transport,
            store,
            new ControllerSafetyOptions
            {
                ActiveProfileId = job.ProfileId
            });

        var snapshot = await safety.ReadSnapshotAsync(
            job,
            TestContext.Current.CancellationToken);

        Assert.True(evidence.Homed);
        Assert.True(evidence.Registered);
        Assert.True(evidence.PenClear);
        Assert.False(evidence.Parked);
        Assert.Empty(MachineSafetyGate.Evaluate(job, snapshot));
    }

    [Fact]
    public async Task Missing_profile_and_tampered_plan_block_without_erasing_evidence()
    {
        var bytes = Encoding.UTF8.GetBytes("G21\nM2\n");
        var mismatchedHash = new string('0', 64);
        var job = CreateJob(mismatchedHash, bytes.LongLength);
        var store = await CreateStoreAsync(
            job,
            bytes,
            TestContext.Current.CancellationToken);
        await using var controller = CreateController(
            IdleStatus,
            command => command switch
            {
                "G65 P113" => FakeGrblHalResponse.FromLines(HomeComplete, "ok"),
                "G65 P116" => FakeGrblHalResponse.FromLines(ParkComplete, "ok"),
                _ => null
            });
        await using var transport = CreateTransport(
            controller,
            enableCommissioning: true);
        await transport.ConnectAsync(
            TestContext.Current.CancellationToken);
        await transport.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        await transport.PenUpAndParkAsync(
            TestContext.Current.CancellationToken);
        var safety = new ControllerMachineSafetyStateSource(
            transport,
            store,
            new ControllerSafetyOptions
            {
                ActiveProfileId = null
            });

        var snapshot = await safety.ReadSnapshotAsync(
            job,
            TestContext.Current.CancellationToken);
        var reasons = MachineSafetyGate.Evaluate(job, snapshot);

        Assert.True(snapshot.Homed);
        Assert.True(snapshot.Registered);
        Assert.True(snapshot.PenClear);
        Assert.True(snapshot.Parked);
        Assert.Null(snapshot.LoadedPlanSha256);
        Assert.Contains(
            snapshot.BlockingReasons,
            reason => reason.Contains("No active machine profile"));
        Assert.Contains(
            snapshot.BlockingReasons,
            reason => reason.Contains("Stored plan verification failed"));
        Assert.Contains(reasons, reason => reason.Contains("profile"));
        Assert.Contains(reasons, reason => reason.Contains("hash"));
    }

    private static FakeGrblHalController CreateController(
        string idleStatus,
        Func<string, FakeGrblHalResponse?>? responseForCommand = null)
    {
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
                            FakeGrblHalResponse.Line(idleStatus));
                    }

                    if (request.Kind ==
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        var response =
                            responseForCommand?.Invoke(request.Payload);
                        return ValueTask.FromResult(
                            response ??
                            FakeGrblHalResponse.Line("ok"));
                    }

                    return ValueTask.FromResult(
                        new FakeGrblHalResponse([]));
                }
            });
    }

    private static GrblHalControllerTransport CreateTransport(
        FakeGrblHalController controller,
        bool enableCommissioning,
        string expectedAssertedInputPinFlags = "",
        int statusTimeoutMs = 500,
        int commissioningTimeoutMs = 2_000)
    {
        return new GrblHalControllerTransport(
            new GrblHalProbeOptions
            {
                Enabled = false,
                Host = IPAddress.Loopback.ToString(),
                Port = controller.Port,
                PollIntervalMs = 50,
                ConnectTimeoutMs = 1_000,
                BannerTimeoutMs = 1_000,
                StatusTimeoutMs = statusTimeoutMs,
                StaleAfterMs = 500,
                ReconnectDelayMs = 100
            },
            new GrblHalControllerTransportOptions
            {
                Enabled = true,
                EnableHardwareAuthority = enableCommissioning,
                EnableCommissioningActions = enableCommissioning,
                ExpectedAssertedInputPinFlags =
                    expectedAssertedInputPinFlags,
                CommandTimeoutMs = 2_000,
                CommissioningTimeoutMs = commissioningTimeoutMs
            });
    }

    private static SenderJobSummary CreateJob(string hash, long sizeBytes)
    {
        var now = DateTimeOffset.UtcNow;
        return new SenderJobSummary(
            "job-safety",
            "safety.gcode",
            "profile-safety",
            hash,
            2,
            sizeBytes,
            SenderJobState.Validated,
            now,
            now,
            Revision: 7);
    }

    private static async Task<InMemoryJobStore> CreateStoreAsync(
        SenderJobSummary job,
        byte[] bytes,
        CancellationToken cancellationToken)
    {
        var store = new InMemoryJobStore();
        await store.InitializeAsync(cancellationToken);
        await store.CreateAsync(
            job,
            bytes,
            idempotencyKeyHash: null,
            cancellationToken);
        return store;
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
            "The fake controller did not reach the expected state.");
    }
}
