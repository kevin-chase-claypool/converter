using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;
using ConverterV2.TestSupport;
using ConverterV2.Workflow;

namespace ConverterV2.Tests;

public sealed class SenderApiClientProcessTests
{
    private const string Token =
        "process-client-token-0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task Client_matches_the_real_loopback_sender_service()
    {
        var configuration =
            Directory.GetParent(AppContext.BaseDirectory.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar))?.Name ??
            "Debug";
        var serviceDll = Path.Combine(
            RepositoryPaths.Root,
            "v2",
            "src",
            "ConverterV2.Sender.Service",
            "bin",
            configuration,
            "net10.0",
            "ConverterV2.Sender.Service.dll");
        Assert.True(File.Exists(serviceDll), serviceDll);

        var port = FindFreePort();
        var baseUrl = $"http://127.0.0.1:{port}";
        var stateDirectory = Path.Combine(
            Path.GetTempPath(),
            "converter-v2-sender-client-process",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stateDirectory);
        using var process = StartSender(
            serviceDll,
            baseUrl,
            stateDirectory);
        try
        {
            await WaitForHealthAsync(baseUrl, process);
            using var client = new HttpSenderApiClient(
                new SenderApiClientOptions(baseUrl, Token));

            var status = await client.GetStatusAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal("mock", status.ServiceMode);
            Assert.False(status.HasHardwareAuthority);
            Assert.Equal(
                ConverterV2.Sender.Core.SenderControllerState.Idle,
                status.ControllerState);
            Assert.NotNull(status.Capabilities);
            Assert.True(status.Capabilities.CanReadSettings);
            Assert.False(status.Capabilities.CanWriteSettings);
            Assert.True(status.Capabilities.CanUseRuntimeControls);
            Assert.False(status.Capabilities.CanStartMotion);
            Assert.NotNull(status.RuntimeControls);
            Assert.Equal(100, status.RuntimeControls.FeedOverridePercent);

            var controllerSettings = await client.GetControllerSettingsAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal("mock", controllerSettings.Mode);
            Assert.NotEmpty(controllerSettings.Settings);
            Assert.All(
                controllerSettings.Settings,
                setting => Assert.True(setting.IsReadOnly));
            var runtime = await client.GetRuntimeControlsAsync(
                TestContext.Current.CancellationToken);
            Assert.False(runtime.CanAdjustFeedOverride);
            Assert.False(runtime.IsPersistent);

            var idleOverride = await Assert.ThrowsAsync<SenderApiException>(() =>
                client.SetFeedOverrideAsync(
                    80,
                    TestContext.Current.CancellationToken));
            Assert.Equal(HttpStatusCode.Conflict, idleOverride.StatusCode);

            using (var raw = new HttpClient())
            {
                using var hold = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"{baseUrl}/api/v1/controller/runtime/hold");
                hold.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", Token);
                using var holdResponse = await raw.SendAsync(
                    hold,
                    TestContext.Current.CancellationToken);
                Assert.Equal(
                    HttpStatusCode.Conflict,
                    holdResponse.StatusCode);
            }

            using (var raw = new HttpClient())
            using (var writeSettings = new HttpRequestMessage(
                       HttpMethod.Post,
                       $"{baseUrl}/api/v1/controller/settings"))
            {
                writeSettings.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", Token);
                using var writeResponse = await raw.SendAsync(
                    writeSettings,
                    TestContext.Current.CancellationToken);
                Assert.Equal(
                    HttpStatusCode.MethodNotAllowed,
                    writeResponse.StatusCode);
            }

            var actions = new SenderWorkflowActions(client);
            var gate = WorkflowGateEvaluator.Evaluate(
                hasPlannedJob: true,
                hasAuthenticatedSender: true,
                hasFreshSafeState: false,
                hasMatchingJobProfile: true,
                hasHardwareAuthority: false);
            var plan = new SenderJobUploadPlan(
                "process.gcode",
                "process-profile",
                "G21\nG90\nM2\n",
                new string('f', 64),
                "process-profile:process-test");

            var validated = await actions.UploadAndValidateAsync(
                gate,
                plan,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                ConverterV2.Sender.Core.SenderJobState.Validated,
                validated.State);

            var preflight = await Assert.ThrowsAsync<SenderApiException>(() =>
                actions.PreflightAsync(
                    gate,
                    validated.Id,
                    TestContext.Current.CancellationToken));
            Assert.Equal(HttpStatusCode.Conflict, preflight.StatusCode);
            Assert.NotEmpty(preflight.Reasons);

            var diagnostics = await client.GetDiagnosticsAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal("mock", diagnostics.ServiceMode);
            Assert.False(diagnostics.HasHardwareAuthority);
            Assert.Equal(1, diagnostics.Storage.JobCount);
            Assert.Single(diagnostics.Jobs);

            var storage = await client.GetStorageAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal(1, storage.JobCount);
            var inspection = await client.InspectStorageAsync(
                TestContext.Current.CancellationToken);
            Assert.True(inspection.AllValid);
            Assert.Single(inspection.Entries);

            var bundle = await client.DownloadSupportBundleAsync(
                TestContext.Current.CancellationToken);
            Assert.True(bundle.Length > 0);
            using var zip = new ZipArchive(
                new MemoryStream(bundle),
                ZipArchiveMode.Read);
            Assert.Contains(
                zip.Entries,
                entry => entry.FullName == "diagnostics.json");
            Assert.Contains(
                zip.Entries,
                entry => entry.FullName == "SHA256SUMS");

            var packagePlan = new SenderPackageUploadPlan(
                "process-art",
                "process-profile",
                "process-art-set.json",
                [
                    new("Y", "process-yellow.gcode", "; Y\nM2\n", new string('a', 64)),
                    new("C", "process-cyan.gcode", "; C\nM2\n", new string('b', 64)),
                    new("M", "process-magenta.gcode", "; M\nM2\n", new string('c', 64)),
                    new("K", "process-black.gcode", "; K\nM2\n", new string('d', 64))
                ],
                "process-profile:package:test");
            var package = await client.UploadPackageAsync(
                packagePlan,
                TestContext.Current.CancellationToken);
            Assert.Equal(WorkQueuePackageState.Queued, package.State);
            Assert.Equal(
                ["Y", "C", "M", "K"],
                package.Programs.Select(program => program.Channel));

            var workQueue = await client.GetWorkQueueAsync(
                TestContext.Current.CancellationToken);
            var queuedPackage = Assert.Single(workQueue.Queue);
            Assert.Equal(package.Id, queuedPackage.Id);
            Assert.Equal(10, workQueue.MaximumPastPrints);
            Assert.Empty(workQueue.PastPrints);

            var monitor = await client.GetMonitorAsync(
                TestContext.Current.CancellationToken);
            Assert.NotNull(monitor.WorkQueue);
            Assert.Equal(package.Id, Assert.Single(monitor.WorkQueue.Queue).Id);
            Assert.True(File.Exists(Path.Combine(
                stateDirectory,
                "work-queue.json")));

            var printBlocked = await Assert.ThrowsAsync<SenderApiException>(() =>
                client.PrintPackageAsync(
                    package.Id,
                    TestContext.Current.CancellationToken));
            Assert.Equal(HttpStatusCode.Conflict, printBlocked.StatusCode);
            var blockedQueue = await client.GetWorkQueueAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal(
                WorkQueuePackageState.Blocked,
                Assert.Single(blockedQueue.Queue).State);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync(
                TestContext.Current.CancellationToken);
            if (Directory.Exists(stateDirectory))
            {
                Directory.Delete(stateDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Commissioning_endpoints_require_lease_and_exact_confirmation()
    {
        const string idleStatus =
            "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0|Ov:100,100,100|Pn:ZAP>";
        const string homeComplete =
            "[MSG:P113 HOME + REGISTER wrapper complete]";
        const string parkComplete =
            "[MSG:P116 pen-up, home, and park complete]";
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
                            FakeGrblHalResponse.Line(idleStatus));
                    }
                    if (request.Kind ==
                        FakeGrblHalRequestKind.CommandLine)
                    {
                        return ValueTask.FromResult(
                            request.Payload switch
                            {
                                "G65 P113" =>
                                    FakeGrblHalResponse.FromLines(
                                        homeComplete,
                                        "ok"),
                                "G65 P116" =>
                                    FakeGrblHalResponse.FromLines(
                                        parkComplete,
                                        "ok"),
                                _ => FakeGrblHalResponse.Line("ok")
                            });
                    }

                    return ValueTask.FromResult(
                        new FakeGrblHalResponse([]));
                }
            });
        var configuration =
            Directory.GetParent(AppContext.BaseDirectory.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar))?.Name ??
            "Debug";
        var serviceDll = Path.Combine(
            RepositoryPaths.Root,
            "v2",
            "src",
            "ConverterV2.Sender.Service",
            "bin",
            configuration,
            "net10.0",
            "ConverterV2.Sender.Service.dll");
        Assert.True(File.Exists(serviceDll), serviceDll);

        var port = FindFreePort();
        var baseUrl = $"http://127.0.0.1:{port}";
        var stateDirectory = Path.Combine(
            Path.GetTempPath(),
            "converter-v2-sender-commissioning",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stateDirectory);
        using var process = StartSender(
            serviceDll,
            baseUrl,
            stateDirectory,
            new Dictionary<string, string>
            {
                ["Sender__ControllerTransport__Enabled"] = "true",
                ["Sender__ControllerTransport__EnableHardwareAuthority"] = "true",
                ["Sender__ControllerTransport__EnableCommissioningActions"] = "true",
                ["Sender__ControllerTransport__ExpectedAssertedInputPinFlags"] = "ZA",
                ["Sender__ControllerTransport__CommandTimeoutMs"] = "2000",
                ["Sender__ControllerTransport__CommissioningTimeoutMs"] = "2000",
                ["Sender__ControllerProbe__Host"] = "127.0.0.1",
                ["Sender__ControllerProbe__Port"] = controller.Port.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
                ["Sender__ControllerProbe__PollIntervalMs"] = "50",
                ["Sender__ControllerProbe__StaleAfterMs"] = "2000",
                ["Sender__Safety__ActiveProfileId"] = "commissioning-profile",
                ["Sender__Safety__EvidenceMaxAgeMs"] = "300000"
            });
        try
        {
            await WaitForHealthAsync(baseUrl, process);
            using var client = new HttpSenderApiClient(
                new SenderApiClientOptions(baseUrl, Token));
            var status = await client.GetStatusAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal("grblhal-telnet", status.ServiceMode);
            Assert.True(status.HasHardwareAuthority);
            Assert.True(status.Capabilities?.CanRunCommissioningActions);

            using var raw = new HttpClient();
            raw.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", Token);
            using var claim = await raw.PostAsJsonAsync(
                $"{baseUrl}/api/v1/owner/claim",
                new { ownerId = "commissioning-process" },
                TestContext.Current.CancellationToken);
            claim.EnsureSuccessStatusCode();
            using var claimJson = JsonDocument.Parse(
                await claim.Content.ReadAsStringAsync(
                    TestContext.Current.CancellationToken));
            var leaseToken = claimJson.RootElement
                .GetProperty("leaseToken")
                .GetString();
            Assert.False(string.IsNullOrWhiteSpace(leaseToken));

            using (var wrong = new HttpRequestMessage(
                       HttpMethod.Post,
                       $"{baseUrl}/api/v1/controller/home-register"))
            {
                wrong.Headers.Add("X-Owner-Lease", leaseToken);
                wrong.Headers.Add(
                    "X-Commissioning-Confirm",
                    "WRONG");
                using var response = await raw.SendAsync(
                    wrong,
                    TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            using (var home = new HttpRequestMessage(
                       HttpMethod.Post,
                       $"{baseUrl}/api/v1/controller/home-register"))
            {
                home.Headers.Add("X-Owner-Lease", leaseToken);
                home.Headers.Add(
                    "X-Commissioning-Confirm",
                    "RUN_HOME_AND_REGISTER");
                using var response = await raw.SendAsync(
                    home,
                    TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            using (var park = new HttpRequestMessage(
                       HttpMethod.Post,
                       $"{baseUrl}/api/v1/controller/pen-up-park"))
            {
                park.Headers.Add("X-Owner-Lease", leaseToken);
                park.Headers.Add(
                    "X-Commissioning-Confirm",
                    "RUN_PEN_UP_AND_PARK");
                using var response = await raw.SendAsync(
                    park,
                    TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            Assert.Single(
                controller.Requests,
                request => request.Payload == "G65 P113");
            Assert.Single(
                controller.Requests,
                request => request.Payload == "G65 P116");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            await process.WaitForExitAsync(
                TestContext.Current.CancellationToken);
            if (Directory.Exists(stateDirectory))
            {
                Directory.Delete(stateDirectory, recursive: true);
            }
        }
    }

    private static Process StartSender(
        string serviceDll,
        string baseUrl,
        string stateDirectory,
        IReadOnlyDictionary<string, string>? additionalEnvironment = null)
    {
        var startInfo = new ProcessStartInfo(RepositoryPaths.DotnetExecutable)
        {
            WorkingDirectory = RepositoryPaths.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(serviceDll);
        startInfo.Environment["CONVERTER_V2_SENDER_TOKEN"] = Token;
        startInfo.Environment["Sender__Urls"] = baseUrl;
        startInfo.Environment["Sender__StateDirectory"] = stateDirectory;
        if (additionalEnvironment is not null)
        {
            foreach (var item in additionalEnvironment)
            {
                startInfo.Environment[item.Key] = item.Value;
            }
        }

        var process = new Process { StartInfo = startInfo };
        Assert.True(process.Start(), "Sender process did not start.");
        _ = process.StandardOutput.ReadToEndAsync();
        _ = process.StandardError.ReadToEndAsync();
        return process;
    }

    private static async Task WaitForHealthAsync(
        string baseUrl,
        Process process)
    {
        using var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(2)
        };
        for (var attempt = 0; attempt < 40; attempt++)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException(
                    $"Sender process exited with code {process.ExitCode} before readiness.");
            }

            try
            {
                using var response = await client.GetAsync(
                    $"{baseUrl}/healthz",
                    TestContext.Current.CancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }

            await Task.Delay(
                TimeSpan.FromMilliseconds(100),
                TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("Sender process did not become healthy.");
    }

    private static int FindFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }
}
