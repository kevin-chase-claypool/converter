using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;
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

    private static Process StartSender(
        string serviceDll,
        string baseUrl,
        string stateDirectory)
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
