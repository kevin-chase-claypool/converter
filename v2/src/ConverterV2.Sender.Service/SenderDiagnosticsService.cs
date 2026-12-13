using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Service;

public sealed record SenderServiceDiagnosticsOptions(
    string ServiceUrl,
    int MaximumJobBytes,
    int MaximumPersistedJobs,
    long MaximumPersistedStorageBytes,
    int OwnerLeaseTtlSeconds,
    GrblHalProbeOptions ControllerProbe);

public sealed record SenderSupportBundleDocument(
    DateTimeOffset GeneratedAt,
    SenderDiagnosticsSnapshot Diagnostics,
    SenderStorageInspection StorageIntegrity);

public sealed class SenderDiagnosticsService(
    SenderSupervisor supervisor,
    IJobStore store,
    ControllerProbeMonitor controllerProbe,
    OwnershipLeaseManager ownershipLease,
    SenderServiceDiagnosticsOptions options)
{
    private static readonly JsonSerializerOptions JsonOptions =
        CreateJsonOptions();
    private readonly SenderSupervisor _supervisor =
        supervisor ?? throw new ArgumentNullException(nameof(supervisor));
    private readonly IJobStore _store =
        store ?? throw new ArgumentNullException(nameof(store));
    private readonly ControllerProbeMonitor _controllerProbe =
        controllerProbe ?? throw new ArgumentNullException(nameof(controllerProbe));
    private readonly OwnershipLeaseManager _ownershipLease =
        ownershipLease ?? throw new ArgumentNullException(nameof(ownershipLease));
    private readonly SenderServiceDiagnosticsOptions _options =
        options ?? throw new ArgumentNullException(nameof(options));

    public async Task<SenderDiagnosticsSnapshot> GetDiagnosticsAsync(
        CancellationToken cancellationToken)
    {
        var status = _supervisor.GetStatus();
        var storage = await _store.GetDiagnosticsAsync(cancellationToken);
        return new SenderDiagnosticsSnapshot(
            DateTimeOffset.UtcNow,
            status.ServiceMode,
            status.HasHardwareAuthority,
            status.ControllerState,
            status.ActiveJobId,
            _supervisor.GetMonitorSnapshot(),
            _controllerProbe.GetSnapshot(),
            _ownershipLease.GetStatus(),
            storage,
            CreateRuntimeDiagnostics(),
            new SenderConfigurationDiagnostics(
                _options.ServiceUrl,
                storage.StateDirectory,
                _options.MaximumJobBytes,
                _options.MaximumPersistedJobs,
                _options.MaximumPersistedStorageBytes,
                _options.OwnerLeaseTtlSeconds,
                _options.ControllerProbe.Enabled,
                _options.ControllerProbe.Endpoint),
            _supervisor.ListJobs());
    }

    public Task<SenderStorageDiagnostics> GetStorageAsync(
        CancellationToken cancellationToken)
    {
        return _store.GetDiagnosticsAsync(cancellationToken);
    }

    public Task<SenderStorageInspection> InspectStorageAsync(
        CancellationToken cancellationToken)
    {
        return _store.InspectAsync(cancellationToken);
    }

    public async Task<byte[]> CreateSupportBundleAsync(
        CancellationToken cancellationToken)
    {
        var generatedAt = DateTimeOffset.UtcNow;
        var document = new SenderSupportBundleDocument(
            generatedAt,
            await GetDiagnosticsAsync(cancellationToken),
            await InspectStorageAsync(cancellationToken));
        var diagnosticsBytes = JsonSerializer.SerializeToUtf8Bytes(
            document,
            JsonOptions);
        var readmeBytes = Encoding.UTF8.GetBytes(
            """
            Converter V2 sender support bundle

            This archive contains operational diagnostics, job summaries,
            storage capacity, and read-only integrity results.

            Excluded by design:
            - sender bearer token and owner lease token;
            - uploaded G-code contents;
            - controller credentials or private keys;
            - arbitrary files outside the sender diagnostic contract;
            - motion, macro, or shell command channels.

            The sender remains the single job/motion authority. This bundle
            does not grant control.
            """);
        var checksums = CreateChecksumManifest(
            ("README.txt", readmeBytes),
            ("diagnostics.json", diagnosticsBytes));
        var checksumBytes = Encoding.UTF8.GetBytes(checksums);

        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(
                   buffer,
                   ZipArchiveMode.Create,
                   leaveOpen: true))
        {
            WriteEntry(archive, "README.txt", readmeBytes, generatedAt);
            WriteEntry(
                archive,
                "diagnostics.json",
                diagnosticsBytes,
                generatedAt);
            WriteEntry(
                archive,
                "SHA256SUMS",
                checksumBytes,
                generatedAt);
        }

        return buffer.ToArray();
    }

    private SenderRuntimeDiagnostics CreateRuntimeDiagnostics()
    {
        using var process = Process.GetCurrentProcess();
        var startedAt = new DateTimeOffset(process.StartTime.ToUniversalTime());
        return new SenderRuntimeDiagnostics(
            ReadBuildId(),
            process.Id,
            startedAt,
            Math.Max(0, (DateTimeOffset.UtcNow - startedAt).TotalSeconds),
            RuntimeInformation.OSDescription,
            RuntimeInformation.FrameworkDescription,
            RuntimeInformation.ProcessArchitecture.ToString());
    }

    private static string ReadBuildId()
    {
        var buildIdPath = Path.Combine(AppContext.BaseDirectory, "BUILD_ID");
        if (File.Exists(buildIdPath))
        {
            var buildId = File.ReadAllText(buildIdPath).Trim();
            if (buildId.Length > 0)
            {
                return buildId;
            }
        }

        return Assembly.GetExecutingAssembly().GetName().Version?.ToString() ??
               "unknown";
    }

    private static string CreateChecksumManifest(
        params (string Name, byte[] Bytes)[] entries)
    {
        return string.Join(
                   '\n',
                   entries.Select(entry =>
                       $"{Convert.ToHexString(SHA256.HashData(entry.Bytes)).ToLowerInvariant()}  {entry.Name}")) +
               "\n";
    }

    private static void WriteEntry(
        ZipArchive archive,
        string name,
        byte[] bytes,
        DateTimeOffset timestamp)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = timestamp;
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
