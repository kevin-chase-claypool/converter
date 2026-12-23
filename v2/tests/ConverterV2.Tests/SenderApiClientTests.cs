using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;
using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class SenderApiClientTests
{
    private const string Token =
        "client-test-token-0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task Status_uses_bearer_auth_and_deserializes_safety_state()
    {
        var handler = new RecordingHandler(
            JsonResponse(
                HttpStatusCode.OK,
                """
                {
                  "serviceMode": "mock",
                  "hasHardwareAuthority": false,
                  "controllerState": "Idle",
                  "activeJobId": null,
                  "updatedAt": "2026-12-12T12:00:00Z",
                  "controllerProbe": {
                    "mode": "grblhal-telnet-readonly",
                    "enabled": false,
                    "connectionState": "Disabled",
                    "endpoint": "10.10.10.2:23",
                    "controllerState": "Unknown",
                    "isFresh": false,
                    "lastError": null
                  },
                  "ownerLease": null,
                  "capabilities": {
                    "canObserveController": true,
                    "canReadSettings": true,
                    "canWriteSettings": false,
                    "canUseRuntimeControls": true,
                    "canStartMotion": false
                  },
                  "runtimeControls": {
                    "feedOverridePercent": 100,
                    "canAdjustFeedOverride": false,
                    "canPause": false,
                    "canResume": false,
                    "canStop": false,
                    "isPersistent": false,
                    "updatedAt": "2026-12-12T12:00:00Z"
                  }
                }
                """));
        using var client = CreateClient(handler);

        var status = await client.GetStatusAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal("mock", status.ServiceMode);
        Assert.False(status.HasHardwareAuthority);
        Assert.Equal(SenderControllerState.Idle, status.ControllerState);
        Assert.False(status.ControllerProbe?.Enabled);
        Assert.NotNull(status.Capabilities);
        Assert.True(status.Capabilities.CanReadSettings);
        Assert.False(status.Capabilities.CanWriteSettings);
        Assert.NotNull(status.RuntimeControls);
        Assert.Equal(100, status.RuntimeControls.FeedOverridePercent);
        Assert.False(status.RuntimeControls.IsPersistent);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/status", request.Path);
        Assert.Equal($"Bearer {Token}", request.Authorization);
    }

    [Fact]
    public async Task Upload_validate_and_preflight_share_a_lease_and_keep_order()
    {
        var handler = new RecordingHandler(
            ClaimResponse(),
            JobResponse(HttpStatusCode.Created, SenderJobState.Uploaded, revision: 1),
            JobResponse(HttpStatusCode.OK, SenderJobState.Validated, revision: 2),
            JobResponse(HttpStatusCode.OK, SenderJobState.Validated, revision: 2),
            JsonResponse(
                HttpStatusCode.Conflict,
                """
                {
                  "error": "Safety preflight failed: controller is not Idle.",
                  "reasons": ["controller is not Idle", "pen clearance missing"]
                }
                """));
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: false,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: false);
        var plan = new SenderJobUploadPlan(
            "art.gcode",
            "plotter-profile",
            "G21\nG90\nM2\n",
            new string('a', 64),
            "profile:hash");

        var validated = await actions.UploadAndValidateAsync(
            gate,
            plan,
            TestContext.Current.CancellationToken);
        var exception = await Assert.ThrowsAsync<SenderApiException>(() =>
            actions.PreflightAsync(
                gate,
                validated.Id,
                TestContext.Current.CancellationToken));

        Assert.Equal(SenderJobState.Validated, validated.State);
        Assert.Equal(HttpStatusCode.Conflict, exception.StatusCode);
        Assert.Equal(
            new[] { "controller is not Idle", "pen clearance missing" },
            exception.Reasons);
        Assert.Equal(
            new[]
            {
                "/api/v1/owner/claim",
                "/api/v1/jobs",
                "/api/v1/jobs/job-1/validate",
                "/api/v1/jobs/job-1",
                "/api/v1/jobs/job-1/preflight"
            },
            handler.Requests.Select(request => request.Path));
        var leaseToken = "lease-token-0123456789abcdef0123456789abcdef";
        Assert.All(
            handler.Requests.Where(request =>
                request.Path.EndsWith("/validate", StringComparison.Ordinal) ||
                request.Path.EndsWith("/preflight", StringComparison.Ordinal)),
            request => Assert.Equal(leaseToken, request.OwnerLease));
        Assert.Equal("art.gcode", handler.Requests[1].JobName);
        Assert.Equal("plotter-profile", handler.Requests[1].ProfileId);
        Assert.Equal("profile:hash", handler.Requests[1].IdempotencyKey);
        Assert.Equal("G21\nG90\nM2\n", handler.Requests[1].Body);
    }

    [Fact]
    public async Task Locked_start_never_reaches_the_http_transport()
    {
        var handler = new RecordingHandler();
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: false,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: false);

        var exception = await Assert.ThrowsAsync<SenderActionBlockedException>(() =>
            actions.StartAsync(
                gate,
                "job-1",
                TestContext.Current.CancellationToken));

        Assert.Equal("Start Print", exception.Action);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Upload_and_start_runs_the_complete_gated_sequence()
    {
        var handler = new RecordingHandler(
            HardwareStatusResponse(),
            ClaimResponse(),
            JobResponse(HttpStatusCode.Created, SenderJobState.Uploaded, revision: 1),
            JobResponse(HttpStatusCode.OK, SenderJobState.Validated, revision: 2),
            JobResponse(HttpStatusCode.OK, SenderJobState.Ready, revision: 3),
            JobResponse(HttpStatusCode.OK, SenderJobState.Running, revision: 4));
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: false,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: true);
        var plan = new SenderJobUploadPlan(
            "art.gcode",
            "plotter-profile",
            "G21\nM2\n",
            new string('b', 64),
            "profile:hash");

        var running = await actions.UploadAndStartAsync(
            gate,
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(SenderJobState.Running, running.State);
        Assert.Equal(
            new[]
            {
                "/api/v1/status",
                "/api/v1/owner/claim",
                "/api/v1/jobs",
                "/api/v1/jobs/job-1/validate",
                "/api/v1/jobs/job-1/preflight",
                "/api/v1/jobs/job-1/start"
            },
            handler.Requests.Select(request => request.Path));
    }

    [Fact]
    public async Task Upload_and_start_resumes_an_existing_validated_job_without_revalidating()
    {
        var handler = new RecordingHandler(
            HardwareStatusResponse(),
            ClaimResponse(),
            JobResponse(HttpStatusCode.OK, SenderJobState.Validated, revision: 2),
            JobResponse(HttpStatusCode.OK, SenderJobState.Ready, revision: 3),
            JobResponse(HttpStatusCode.OK, SenderJobState.Running, revision: 4));
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = CreateHardwareUploadGate();
        var plan = CreateUploadPlan();

        var running = await actions.UploadAndStartAsync(
            gate,
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(SenderJobState.Running, running.State);
        Assert.Equal(
            new[]
            {
                "/api/v1/status",
                "/api/v1/owner/claim",
                "/api/v1/jobs",
                "/api/v1/jobs/job-1/preflight",
                "/api/v1/jobs/job-1/start"
            },
            handler.Requests.Select(request => request.Path));
        Assert.DoesNotContain(
            handler.Requests,
            request => request.Path.EndsWith(
                "/validate",
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task Upload_and_start_starts_an_existing_ready_job_without_rewriting_its_state()
    {
        var handler = new RecordingHandler(
            HardwareStatusResponse(),
            ClaimResponse(),
            JobResponse(HttpStatusCode.OK, SenderJobState.Ready, revision: 3),
            JobResponse(HttpStatusCode.OK, SenderJobState.Running, revision: 4));
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = CreateHardwareUploadGate();
        var plan = CreateUploadPlan();

        var running = await actions.UploadAndStartAsync(
            gate,
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal(SenderJobState.Running, running.State);
        Assert.Equal(
            new[]
            {
                "/api/v1/status",
                "/api/v1/owner/claim",
                "/api/v1/jobs",
                "/api/v1/jobs/job-1/start"
            },
            handler.Requests.Select(request => request.Path));
    }

    [Fact]
    public async Task Upload_and_validate_accepts_an_existing_validated_job()
    {
        var handler = new RecordingHandler(
            ClaimResponse(),
            JobResponse(HttpStatusCode.OK, SenderJobState.Validated, revision: 2));
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: true);

        var validated = await actions.UploadAndValidateAsync(
            gate,
            CreateUploadPlan(),
            TestContext.Current.CancellationToken);

        Assert.Equal(SenderJobState.Validated, validated.State);
        Assert.Equal(
            [
                "/api/v1/owner/claim",
                "/api/v1/jobs"
            ],
            handler.Requests.Select(request => request.Path));
    }

    [Fact]
    public async Task Upload_and_start_rejects_mock_authority_before_claiming_a_lease()
    {
        var handler = new RecordingHandler(
            JsonResponse(
                HttpStatusCode.OK,
                """
                {
                  "serviceMode": "mock",
                  "hasHardwareAuthority": false,
                  "controllerState": "Idle",
                  "activeJobId": null,
                  "updatedAt": "2026-12-12T12:00:00Z",
                  "controllerProbe": null,
                  "ownerLease": null
                }
                """));
        using var client = CreateClient(handler);
        var actions = new SenderWorkflowActions(client);
        var gate = WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: true,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: false);
        var plan = new SenderJobUploadPlan(
            "art.gcode",
            "plotter-profile",
            "G21\nM2\n",
            new string('e', 64),
            "profile:hash");

        var exception = await Assert.ThrowsAsync<SenderActionBlockedException>(() =>
            actions.UploadAndStartAsync(
                gate,
                plan,
                TestContext.Current.CancellationToken));

        Assert.Equal("Upload and Start", exception.Action);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("/api/v1/status", request.Path);
    }

    [Fact]
    public async Task Controller_settings_and_feed_override_need_no_owner_lease()
    {
        var handler = new RecordingHandler(
            JsonResponse(
                HttpStatusCode.OK,
                """
                {
                  "mode": "mock",
                  "identity": "Mock grblHAL controller",
                  "firmware": "simulated-1.0",
                  "capturedAt": "2026-12-15T12:00:00Z",
                  "revision": 1,
                  "fingerprint": "0123456789ab",
                  "isFresh": true,
                  "error": null,
                  "settings": [
                    {
                      "id": 100,
                      "label": "X travel resolution",
                      "rawValue": "80.000",
                      "group": "Axes and geometry",
                      "unit": "steps/mm",
                      "decodedValue": null,
                      "isReadOnly": true
                    }
                  ]
                }
                """),
            JsonResponse(
                HttpStatusCode.OK,
                """
                {
                  "feedOverridePercent": 100,
                  "canAdjustFeedOverride": false,
                  "canPause": false,
                  "canResume": false,
                  "canStop": false,
                  "isPersistent": false,
                  "updatedAt": "2026-12-15T12:00:00Z"
                }
                """),
            JsonResponse(
                HttpStatusCode.OK,
                """
                {
                  "feedOverridePercent": 80,
                  "canAdjustFeedOverride": true,
                  "canPause": true,
                  "canResume": false,
                  "canStop": true,
                  "isPersistent": false,
                  "updatedAt": "2026-12-15T12:00:01Z"
                }
                """));
        using var client = CreateClient(handler);

        var settings = await client.GetControllerSettingsAsync(
            TestContext.Current.CancellationToken);
        var runtime = await client.GetRuntimeControlsAsync(
            TestContext.Current.CancellationToken);
        var changed = await client.SetFeedOverrideAsync(
            80,
            TestContext.Current.CancellationToken);

        Assert.Equal("mock", settings.Mode);
        Assert.Equal("0123456789ab", settings.Fingerprint);
        var setting = Assert.Single(settings.Settings);
        Assert.Equal(100, setting.Id);
        Assert.True(setting.IsReadOnly);
        Assert.False(runtime.CanAdjustFeedOverride);
        Assert.Equal(80, changed.FeedOverridePercent);
        Assert.False(changed.IsPersistent);
        Assert.Equal(
            [
                "/api/v1/controller/settings",
                "/api/v1/controller/runtime",
                "/api/v1/controller/runtime/feed-override"
            ],
            handler.Requests.Select(request => request.Path));
        Assert.All(
            handler.Requests,
            request =>
            {
                Assert.Equal($"Bearer {Token}", request.Authorization);
                Assert.Null(request.OwnerLease);
            });
        Assert.Equal(HttpMethod.Post, handler.Requests[2].Method);
        Assert.Contains(
            "\"percent\":80",
            handler.Requests[2].Body ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Feed_override_bounds_reject_before_http()
    {
        var handler = new RecordingHandler();
        using var client = CreateClient(handler);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.SetFeedOverrideAsync(
                9,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.SetFeedOverrideAsync(
                201,
                TestContext.Current.CancellationToken));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Active_runtime_actions_need_no_owner_lease()
    {
        var handler = new RecordingHandler(
            RuntimeResponse(
                percent: 75,
                canPause: false,
                canResume: true,
                canStop: true),
            RuntimeResponse(
                percent: 75,
                canPause: true,
                canResume: false,
                canStop: true,
                canPauseAfterStroke: false,
                pauseAfterStrokePending: true),
            RuntimeResponse(
                percent: 75,
                canPause: true,
                canResume: false,
                canStop: true),
            RuntimeResponse(
                percent: 100,
                canPause: false,
                canResume: false,
                canStop: false));
        using var client = CreateClient(handler);

        var held = await client.PauseActiveJobAsync(
            TestContext.Current.CancellationToken);
        var strokePause =
            await client.PauseActiveJobAfterStrokeAsync(
                TestContext.Current.CancellationToken);
        var resumed = await client.ResumeActiveJobAsync(
            TestContext.Current.CancellationToken);
        var stopped = await client.StopActiveJobAsync(
            TestContext.Current.CancellationToken);

        Assert.True(held.CanResume);
        Assert.True(strokePause.PauseAfterStrokePending);
        Assert.False(strokePause.PausedAfterStroke);
        Assert.True(resumed.CanPause);
        Assert.False(stopped.CanStop);
        Assert.Equal(
            [
                "/api/v1/controller/runtime/hold",
                "/api/v1/controller/runtime/pause-after-stroke",
                "/api/v1/controller/runtime/resume",
                "/api/v1/controller/runtime/stop"
            ],
            handler.Requests.Select(request => request.Path));
        Assert.All(
            handler.Requests,
            request =>
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Equal($"Bearer {Token}", request.Authorization);
                Assert.Null(request.OwnerLease);
                Assert.Null(request.Body);
            });
    }

    [Fact]
    public async Task Commissioning_actions_are_leased_and_send_exact_confirmation()
    {
        var handler = new RecordingHandler(
            ClaimResponse(),
            CommissioningResponse(
                "HomeAndRegister",
                "G65 P113"),
            CommissioningResponse(
                "PenUpAndPark",
                "G65 P116"));
        using var client = CreateClient(handler);

        var home = await client.HomeAndRegisterAsync(
            TestContext.Current.CancellationToken);
        var park = await client.PenUpAndParkAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal("G65 P113", home.Command);
        Assert.Equal("G65 P116", park.Command);
        Assert.Equal(
            [
                "/api/v1/owner/claim",
                "/api/v1/controller/home-register",
                "/api/v1/controller/pen-up-park"
            ],
            handler.Requests.Select(request => request.Path));
        Assert.Equal(
            "RUN_HOME_AND_REGISTER",
            handler.Requests[1].CommissioningConfirm);
        Assert.Equal(
            "RUN_PEN_UP_AND_PARK",
            handler.Requests[2].CommissioningConfirm);
        Assert.All(
            handler.Requests.Skip(1),
            request =>
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Equal(
                    "lease-token-0123456789abcdef0123456789abcdef",
                    request.OwnerLease);
                Assert.Null(request.Body);
            });
    }

    [Fact]
    public async Task Upload_plan_hashes_the_exact_utf8_file()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "converter-v2-sender-client",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "planned.gcode");
            await File.WriteAllTextAsync(
                path,
                "G21\nM2\n",
                new UTF8Encoding(false),
                TestContext.Current.CancellationToken);

            var plan = await SenderJobUploadPlan.FromFileAsync(
                path,
                "plotter-profile",
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("planned.gcode", plan.Name);
            Assert.Equal("G21\nM2\n", plan.GCode);
            Assert.Equal(
                "plotter-profile:" + plan.Sha256,
                plan.IdempotencyKey);
            Assert.Equal(7, plan.GCode.Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Upload_plan_accepts_in_memory_gcode_without_a_file()
    {
        var plan = SenderJobUploadPlan.FromGCode(
            @"C:\temporary\planned.gcode",
            "G21\nM2\n",
            " plotter-profile ",
            estimatedDurationSeconds: 42);

        Assert.Equal("planned.gcode", plan.Name);
        Assert.Equal("plotter-profile", plan.ProfileId);
        Assert.Equal("G21\nM2\n", plan.GCode);
        Assert.Matches("^[0-9a-f]{64}$", plan.Sha256);
        Assert.Equal(
            "plotter-profile:" + plan.Sha256,
            plan.IdempotencyKey);
        Assert.Equal(42, plan.EstimatedDurationSeconds);
    }

    [Fact]
    public async Task Package_upload_uses_one_leased_json_request_in_ycmk_order()
    {
        var handler = new RecordingHandler(
            ClaimResponse(),
            PackageResponse());
        using var client = CreateClient(handler);
        var plan = new SenderPackageUploadPlan(
            "art",
            "plotter-profile",
            "art-set.json",
            [
                new("Y", "art-yellow.gcode", "; Y\nM2\n", new string('a', 64)),
                new("C", "art-cyan.gcode", "; C\nM2\n", new string('b', 64)),
                new("M", "art-magenta.gcode", "; M\nM2\n", new string('c', 64)),
                new("K", "art-black.gcode", "; K\nM2\n", new string('d', 64))
            ],
            "plotter-profile:package:test",
            SenderPackagePenChangeMode.Manual);

        var package = await client.UploadPackageAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.Equal("package-1", package.Id);
        Assert.Equal(
            new[] { "Y", "C", "M", "K" },
            package.Programs.Select(program => program.Channel));
        Assert.Equal(
            [
                "/api/v1/owner/claim",
                "/api/v1/work-queue/packages"
            ],
            handler.Requests.Select(request => request.Path));
        var upload = handler.Requests[1];
        Assert.Equal(HttpMethod.Post, upload.Method);
        Assert.Equal($"Bearer {Token}", upload.Authorization);
        Assert.Equal(
            "lease-token-0123456789abcdef0123456789abcdef",
            upload.OwnerLease);
        using var body = JsonDocument.Parse(upload.Body!);
        Assert.Equal(
            "art-set.json",
            body.RootElement.GetProperty("manifestName").GetString());
        Assert.Equal(
            "plotter-profile:package:test",
            body.RootElement.GetProperty("idempotencyKey").GetString());
        Assert.Equal(
            "Manual",
            body.RootElement.GetProperty("penChangeMode").GetString());
        Assert.Equal(
            ["Y", "C", "M", "K"],
            body.RootElement
                .GetProperty("programs")
                .EnumerateArray()
                .Select(program => program.GetProperty("channel").GetString()));
    }

    [Fact]
    public async Task Package_print_uses_one_leased_post_to_the_print_route()
    {
        var handler = new RecordingHandler(
            ClaimResponse(),
            PackageResponse());
        using var client = CreateClient(handler);

        var package = await client.PrintPackageAsync(
            "package-1",
            TestContext.Current.CancellationToken);

        Assert.Equal("package-1", package.Id);
        Assert.Equal(
            [
                "/api/v1/owner/claim",
                "/api/v1/work-queue/packages/package-1/print"
            ],
            handler.Requests.Select(request => request.Path));
        var print = handler.Requests[1];
        Assert.Equal(HttpMethod.Post, print.Method);
        Assert.Equal($"Bearer {Token}", print.Authorization);
        Assert.Equal(
            "lease-token-0123456789abcdef0123456789abcdef",
            print.OwnerLease);
        Assert.Null(print.Body);
    }

    [Fact]
    public void Client_options_never_include_the_token_in_text_output()
    {
        var options = new SenderApiClientOptions(
            "https://rpi4-hmi.example.ts.net/sender",
            Token);

        Assert.DoesNotContain(Token, options.ToString(), StringComparison.Ordinal);
        Assert.Equal(
            "https://rpi4-hmi.example.ts.net/sender/",
            options.BaseUri.AbsoluteUri);
    }

    private static WorkflowGate CreateHardwareUploadGate()
    {
        return WorkflowGateEvaluator.Evaluate(
            hasPlannedJob: true,
            hasAuthenticatedSender: true,
            hasFreshSafeState: true,
            hasMatchingJobProfile: true,
            hasHardwareAuthority: true);
    }

    private static SenderJobUploadPlan CreateUploadPlan()
    {
        return new SenderJobUploadPlan(
            "art.gcode",
            "plotter-profile",
            "G21\nM2\n",
            new string('f', 64),
            "profile:hash");
    }

    private static HttpSenderApiClient CreateClient(
        RecordingHandler handler)
    {
        return new HttpSenderApiClient(
            new SenderApiClientOptions(
                "http://127.0.0.1:8767",
                Token),
            new HttpClient(handler));
    }

    private static HttpResponseMessage ClaimResponse()
    {
        return JsonResponse(
            HttpStatusCode.OK,
            """
            {
              "leaseToken": "lease-token-0123456789abcdef0123456789abcdef",
              "snapshot": {
                "ownerId": "converter-v2-windows",
                "claimedAt": "2026-12-12T12:00:00Z",
                "expiresAt": "2099-12-12T12:01:00Z"
              }
            }
            """);
    }

    private static HttpResponseMessage HardwareStatusResponse()
    {
        return JsonResponse(
            HttpStatusCode.OK,
            """
            {
              "serviceMode": "hardware",
              "hasHardwareAuthority": true,
              "controllerState": "Idle",
              "activeJobId": null,
              "updatedAt": "2026-12-12T12:00:00Z",
              "controllerProbe": null,
              "ownerLease": null
            }
            """);
    }

    private static HttpResponseMessage RuntimeResponse(
        int percent,
        bool canPause,
        bool canResume,
        bool canStop,
        bool canPauseAfterStroke = false,
        bool pauseAfterStrokePending = false,
        bool pausedAfterStroke = false)
    {
        return JsonResponse(
            HttpStatusCode.OK,
            $$"""
            {
              "feedOverridePercent": {{percent}},
              "canAdjustFeedOverride": {{(canPause || canResume).ToString().ToLowerInvariant()}},
              "canPause": {{canPause.ToString().ToLowerInvariant()}},
              "canPauseAfterStroke": {{canPauseAfterStroke.ToString().ToLowerInvariant()}},
              "pauseAfterStrokePending": {{pauseAfterStrokePending.ToString().ToLowerInvariant()}},
              "pausedAfterStroke": {{pausedAfterStroke.ToString().ToLowerInvariant()}},
              "canResume": {{canResume.ToString().ToLowerInvariant()}},
              "canStop": {{canStop.ToString().ToLowerInvariant()}},
              "isPersistent": false,
              "updatedAt": "2026-12-15T12:00:01Z"
            }
            """);
    }

    private static HttpResponseMessage JobResponse(
        HttpStatusCode statusCode,
        SenderJobState state,
        long revision)
    {
        return JsonResponse(
            statusCode,
            $$"""
            {
              "id": "job-1",
              "name": "art.gcode",
              "profileId": "plotter-profile",
              "sha256": "{{new string('c', 64)}}",
              "lineCount": 2,
              "sizeBytes": 7,
              "state": "{{state}}",
              "createdAt": "2026-12-12T12:00:00Z",
              "updatedAt": "2026-12-12T12:00:00Z",
              "revision": {{revision}},
              "motionMode": "XYOnly",
              "startedAt": null,
              "finishedAt": null,
              "estimatedDurationSeconds": 60,
              "progressPercent": null
            }
            """);
    }

    private static HttpResponseMessage CommissioningResponse(
        string action,
        string command)
    {
        return JsonResponse(
            HttpStatusCode.OK,
            $$"""
            {
              "action": "{{action}}",
              "command": "{{command}}",
              "controllerState": "Idle",
              "observedAt": "2026-12-21T22:31:45Z",
              "responses": ["ok"]
            }
            """);
    }

    private static HttpResponseMessage PackageResponse()
    {
        var now = new DateTimeOffset(
            2026,
            12,
            17,
            15,
            0,
            0,
            TimeSpan.Zero);
        var programs = SenderPrintPackageContract.OrderedChannels
            .Select(channel => new SenderQueueProgramSummary(
                channel,
                SenderPrintPackageContract.Label(channel),
                $"job-{channel}",
                $"art-{channel}.gcode",
                new string('a', 64),
                SenderJobState.Uploaded,
                null,
                null))
            .ToArray();
        var package = new SenderPackageSummary(
            "package-1",
            "art",
            "plotter-profile",
            "art-set.json",
            WorkQueuePackageState.Queued,
            SenderPrintPackageContract.OrderedChannels.ToArray(),
            programs,
            "Y",
            "job-Y",
            0,
            4,
            now,
            now,
            null,
            null);
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return JsonResponse(
            HttpStatusCode.Created,
            JsonSerializer.Serialize(package, options));
    }

    private static HttpResponseMessage JsonResponse(
        HttpStatusCode statusCode,
        string json)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json")
        };
    }

    private sealed class RecordingHandler(
        params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses =
            new(responses);

        public List<RecordedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.Method,
                request.RequestUri?.AbsolutePath ?? string.Empty,
                request.Headers.Authorization?.ToString(),
                ReadHeader(request, "X-Owner-Lease"),
                ReadHeader(request, "X-Job-Name"),
                ReadHeader(request, "X-Profile-Id"),
                ReadHeader(request, "Idempotency-Key"),
                ReadHeader(request, "X-Commissioning-Confirm"),
                body));
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException(
                    $"No queued response for {request.Method} {request.RequestUri}.");
            }

            return _responses.Dequeue();
        }

        private static string? ReadHeader(
            HttpRequestMessage request,
            string name)
        {
            return request.Headers.TryGetValues(name, out var values)
                ? values.Single()
                : null;
        }
    }

    private sealed record RecordedRequest(
        HttpMethod Method,
        string Path,
        string? Authorization,
        string? OwnerLease,
        string? JobName,
        string? ProfileId,
        string? IdempotencyKey,
        string? CommissioningConfirm,
        string? Body);
}
