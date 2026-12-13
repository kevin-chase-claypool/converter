using System.IO;
using System.IO.Compression;
using System.Text;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConverterV2.Tests;

public sealed class SenderDiagnosticsTests
{
    [Fact]
    public async Task Storage_diagnostics_report_capacity_jobs_and_quarantine()
    {
        using var temporary = new TemporaryStore();
        var store = new FileSystemJobStore(
            temporary.Path,
            maximumJobs: 7,
            maximumStorageBytes: 4 * 1024 * 1024);
        var supervisor = await CreateSupervisorAsync(store);
        await supervisor.UploadAsync(
            new JobUploadRequest(
                "diagnostic.gcode",
                "profile",
                "(secret-gcode-marker)\nG21\nM2\n"),
            TestContext.Current.CancellationToken);
        var quarantineEntry = Path.Combine(
            temporary.Path,
            "quarantine",
            "invalid-job");
        Directory.CreateDirectory(quarantineEntry);
        await File.WriteAllTextAsync(
            Path.Combine(quarantineEntry, "partial"),
            "partial",
            TestContext.Current.CancellationToken);

        var diagnostics = await store.GetDiagnosticsAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(1, diagnostics.JobCount);
        Assert.True(diagnostics.StoredBytes > 0);
        Assert.Equal(7, diagnostics.MaximumJobs);
        Assert.Equal(4 * 1024 * 1024, diagnostics.MaximumStorageBytes);
        Assert.Equal(1, diagnostics.QuarantineEntryCount);
        Assert.True(diagnostics.QuarantineBytes > 0);
        Assert.NotNull(diagnostics.FilesystemAvailableBytes);
    }

    [Fact]
    public async Task Integrity_inspection_is_read_only_and_reports_corruption()
    {
        using var temporary = new TemporaryStore();
        var store = new FileSystemJobStore(temporary.Path);
        var supervisor = await CreateSupervisorAsync(store);
        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                "integrity.gcode",
                "profile",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);

        var initial = await store.InspectAsync(
            TestContext.Current.CancellationToken);
        Assert.True(initial.AllValid);
        Assert.Equal(
            SenderJobIntegrityStatus.Valid,
            Assert.Single(initial.Entries).Status);

        var programPath = Path.Combine(
            temporary.Path,
            "jobs",
            job.Id,
            "program.gcode");
        await File.WriteAllTextAsync(
            programPath,
            "tampered\n",
            TestContext.Current.CancellationToken);

        var corrupted = await store.InspectAsync(
            TestContext.Current.CancellationToken);
        var entry = Assert.Single(corrupted.Entries);
        Assert.False(corrupted.AllValid);
        Assert.Equal(SenderJobIntegrityStatus.SizeMismatch, entry.Status);
        Assert.True(File.Exists(programPath));
        Assert.True(Directory.Exists(Path.Combine(
            temporary.Path,
            "jobs",
            job.Id)));
        Assert.Empty(Directory.GetDirectories(Path.Combine(
            temporary.Path,
            "quarantine")));
    }

    [Fact]
    public async Task Support_bundle_contains_diagnostics_and_no_gcode_or_token()
    {
        using var temporary = new TemporaryStore();
        var store = new FileSystemJobStore(temporary.Path);
        var supervisor = await CreateSupervisorAsync(store);
        const string gcodeSentinel = "DO-NOT-EXPORT-THIS-GCODE";
        await supervisor.UploadAsync(
            new JobUploadRequest(
                "support.gcode",
                "profile",
                $"({gcodeSentinel})\nG21\nM2\n"),
            TestContext.Current.CancellationToken);
        var probeOptions = new GrblHalProbeOptions { Enabled = false };
        var probe = new ControllerProbeMonitor(
            probeOptions,
            NullLogger<ControllerProbeMonitor>.Instance);
        var lease = new OwnershipLeaseManager(
            TimeProvider.System,
            TimeSpan.FromSeconds(60));
        var diagnostics = new SenderDiagnosticsService(
            supervisor,
            store,
            probe,
            lease,
            new SenderServiceDiagnosticsOptions(
                "http://127.0.0.1:8767",
                8 * 1024 * 1024,
                7,
                4 * 1024 * 1024,
                60,
                probeOptions));

        var bundle = await diagnostics.CreateSupportBundleAsync(
            TestContext.Current.CancellationToken);
        using var zip = new ZipArchive(
            new MemoryStream(bundle),
            ZipArchiveMode.Read);
        Assert.Equal(
            new[] { "README.txt", "diagnostics.json", "SHA256SUMS" },
            zip.Entries.Select(entry => entry.FullName));

        var combined = ReadEntries(zip);
        Assert.Contains("Converter V2 sender support bundle", combined);
        Assert.Contains("\"jobCount\": 1", combined);
        Assert.Contains("\"allValid\": true", combined);
        Assert.DoesNotContain(gcodeSentinel, combined);
        Assert.DoesNotContain(
            "CONVERTER_V2_SENDER_TOKEN=",
            combined,
            StringComparison.Ordinal);
        Assert.DoesNotContain("leaseToken", combined);
    }

    private static async Task<SenderSupervisor> CreateSupervisorAsync(
        IJobStore store)
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            store,
            new MachineSafetyTestSource { IsSafe = false },
            maximumJobBytes: 8 * 1024 * 1024);
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);
        return supervisor;
    }

    private static string ReadEntries(ZipArchive archive)
    {
        using var writer = new StringWriter();
        foreach (var entry in archive.Entries)
        {
            writer.WriteLine($"===== {entry.FullName} =====");
            using var reader = new StreamReader(
                entry.Open(),
                Encoding.UTF8);
            writer.Write(reader.ReadToEnd());
        }

        return writer.ToString();
    }

    private sealed class TemporaryStore : IDisposable
    {
        public TemporaryStore()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "ConverterV2.DiagnosticTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
