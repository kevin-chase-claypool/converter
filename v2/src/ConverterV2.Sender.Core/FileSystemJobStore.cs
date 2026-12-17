using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConverterV2.Sender.Core;

public sealed class FileSystemJobStore : IJobStore
{
    private const int SchemaVersion = 3;
    private const string ManifestFileName = "job.json";
    private const string ProgramFileName = "program.gcode";
    private readonly string _root;
    private readonly string _jobsRoot;
    private readonly string _quarantineRoot;
    private readonly int _maximumJobs;
    private readonly long _maximumStorageBytes;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public FileSystemJobStore(
        string root,
        int maximumJobs = 64,
        long maximumStorageBytes = 256L * 1024 * 1024)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumJobs, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumStorageBytes, 1024);
        _root = Path.GetFullPath(root);
        _jobsRoot = Path.Combine(_root, "jobs");
        _quarantineRoot = Path.Combine(_root, "quarantine");
        _maximumJobs = maximumJobs;
        _maximumStorageBytes = maximumStorageBytes;
    }

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_jobsRoot);
        Directory.CreateDirectory(_quarantineRoot);
        foreach (var staging in Directory.EnumerateDirectories(
                     _jobsRoot,
                     ".staging-*",
                     SearchOption.TopDirectoryOnly))
        {
            Directory.Delete(staging, recursive: true);
        }

        foreach (var jobDirectory in Directory.EnumerateDirectories(
                     _jobsRoot,
                     "*",
                     SearchOption.TopDirectoryOnly))
        {
            foreach (var temporary in Directory.EnumerateFiles(
                         jobDirectory,
                         "*.tmp-*",
                         SearchOption.TopDirectoryOnly))
            {
                File.Delete(temporary);
            }
        }

        return Task.CompletedTask;
    }

    public async Task<JobStoreLoadResult> LoadAsync(
        CancellationToken cancellationToken)
    {
        var jobs = new List<PersistedSenderJob>();
        var quarantined = new List<string>();
        foreach (var directory in Directory.EnumerateDirectories(
                     _jobsRoot,
                     "*",
                     SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directoryName = Path.GetFileName(directory);
            if (directoryName.StartsWith(".staging-", StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                var job = await LoadJobAsync(
                    directory,
                    directoryName,
                    cancellationToken);
                jobs.Add(job);
            }
            catch (Exception exception) when (
                exception is IOException or
                UnauthorizedAccessException or
                JsonException or
                SenderStorageException)
            {
                Quarantine(directory, directoryName);
                quarantined.Add(directoryName);
            }
        }

        return new JobStoreLoadResult(
            jobs.OrderByDescending(job => job.Summary.CreatedAt).ToArray(),
            quarantined);
    }

    public async Task<PersistedSenderJob> CreateAsync(
        SenderJobSummary summary,
        byte[] program,
        string? idempotencyKeyHash,
        CancellationToken cancellationToken)
    {
        if (!IsSafeJobId(summary.Id))
        {
            throw new SenderStorageException("Job id is not safe for a storage directory.");
        }

        var jobDirectories = Directory.GetDirectories(_jobsRoot);
        if (jobDirectories.Length >= _maximumJobs)
        {
            throw new SenderStorageException(
                $"Persistent job limit {_maximumJobs} has been reached.");
        }

        var storedBytes = jobDirectories.Sum(GetDirectorySize);
        if (storedBytes + program.LongLength > _maximumStorageBytes)
        {
            throw new SenderStorageException(
                $"Persistent job storage limit {_maximumStorageBytes} bytes has been reached.");
        }

        var target = Path.Combine(_jobsRoot, summary.Id);
        if (Directory.Exists(target))
        {
            throw new SenderStorageException($"Job {summary.Id} already exists.");
        }

        var staging = Path.Combine(
            _jobsRoot,
            $".staging-{summary.Id}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            var persisted = new PersistedSenderJob(summary, idempotencyKeyHash);
            await WriteDurableAsync(
                Path.Combine(staging, ProgramFileName),
                program,
                cancellationToken);
            await WriteManifestAsync(
                Path.Combine(staging, ManifestFileName),
                persisted,
                cancellationToken);
            Directory.Move(staging, target);
            return persisted;
        }
        catch
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }

            throw;
        }
    }

    public async Task UpdateAsync(
        PersistedSenderJob job,
        CancellationToken cancellationToken)
    {
        if (!IsSafeJobId(job.Summary.Id))
        {
            throw new SenderStorageException("Job id is not safe for a storage directory.");
        }

        var directory = Path.Combine(_jobsRoot, job.Summary.Id);
        if (!Directory.Exists(directory))
        {
            throw new SenderStorageException(
                $"Job directory {job.Summary.Id} was not found.");
        }

        await WriteManifestAsync(
            Path.Combine(directory, ManifestFileName),
            job,
            cancellationToken);
    }

    public Task DeleteAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsSafeJobId(jobId))
        {
            throw new SenderStorageException(
                "Job id is not safe for a storage directory.");
        }

        var directory = Path.Combine(_jobsRoot, jobId);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        return Task.CompletedTask;
    }

    public async Task<string> ReadProgramAsync(
        string jobId,
        string expectedSha256,
        CancellationToken cancellationToken)
    {
        if (!IsSafeJobId(jobId))
        {
            throw new SenderStorageException("Job id is not safe for a storage directory.");
        }

        var path = Path.Combine(_jobsRoot, jobId, ProgramFileName);
        var program = await File.ReadAllBytesAsync(path, cancellationToken);
        var actualHash = Convert.ToHexString(
            SHA256.HashData(program)).ToLowerInvariant();
        if (!string.Equals(actualHash, expectedSha256, StringComparison.Ordinal))
        {
            throw new SenderStorageException(
                $"Program hash mismatch for job {jobId}.");
        }

        return Encoding.UTF8.GetString(program);
    }

    public Task<SenderStorageDiagnostics> GetDiagnosticsAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var jobDirectories = Directory.EnumerateDirectories(
                _jobsRoot,
                "*",
                SearchOption.TopDirectoryOnly)
            .Where(directory =>
                !Path.GetFileName(directory).StartsWith(
                    ".staging-",
                    StringComparison.Ordinal))
            .ToArray();
        var quarantineEntries = Directory.Exists(_quarantineRoot)
            ? Directory.GetDirectories(_quarantineRoot)
            : Array.Empty<string>();
        var result = new SenderStorageDiagnostics(
            _root,
            jobDirectories.Length,
            jobDirectories.Sum(TryGetDirectorySize),
            _maximumJobs,
            _maximumStorageBytes,
            quarantineEntries.Length,
            quarantineEntries.Sum(TryGetDirectorySize),
            TryGetAvailableBytes(),
            DateTimeOffset.UtcNow);
        return Task.FromResult(result);
    }

    public async Task<SenderStorageInspection> InspectAsync(
        CancellationToken cancellationToken)
    {
        var entries = new List<SenderJobIntegrityEntry>();
        foreach (var directory in Directory.EnumerateDirectories(
                     _jobsRoot,
                     "*",
                     SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var jobId = Path.GetFileName(directory);
            if (jobId.StartsWith(".staging-", StringComparison.Ordinal))
            {
                continue;
            }

            entries.Add(await InspectJobAsync(
                directory,
                jobId,
                cancellationToken));
        }

        var ordered = entries
            .OrderBy(entry => entry.JobId, StringComparer.Ordinal)
            .ToArray();
        return new SenderStorageInspection(
            _root,
            ordered,
            ordered.All(entry => entry.Status == SenderJobIntegrityStatus.Valid),
            DateTimeOffset.UtcNow);
    }

    private async Task<PersistedSenderJob> LoadJobAsync(
        string directory,
        string directoryName,
        CancellationToken cancellationToken)
    {
        var manifestPath = Path.Combine(directory, ManifestFileName);
        var programPath = Path.Combine(directory, ProgramFileName);
        var manifest = JsonSerializer.Deserialize<JobManifest>(
                           await File.ReadAllTextAsync(manifestPath, cancellationToken),
                           _jsonOptions) ??
                       throw new SenderStorageException("Job manifest is empty.");
        if (manifest.SchemaVersion is not (1 or 2 or SchemaVersion))
        {
            throw new SenderStorageException(
                $"Unsupported job schema version {manifest.SchemaVersion}.");
        }

        if (!string.Equals(manifest.Id, directoryName, StringComparison.Ordinal) ||
            !IsSafeJobId(manifest.Id))
        {
            throw new SenderStorageException("Job manifest id does not match its directory.");
        }

        var program = await File.ReadAllBytesAsync(programPath, cancellationToken);
        var actualHash = Convert.ToHexString(
            SHA256.HashData(program)).ToLowerInvariant();
        if (program.LongLength != manifest.SizeBytes ||
            !string.Equals(actualHash, manifest.Sha256, StringComparison.Ordinal))
        {
            throw new SenderStorageException("Stored program does not match its manifest.");
        }

        var summary = new SenderJobSummary(
            manifest.Id,
            manifest.Name,
            manifest.ProfileId,
            manifest.Sha256,
            manifest.LineCount,
            manifest.SizeBytes,
            manifest.State,
            manifest.CreatedAt,
            manifest.UpdatedAt,
            manifest.Revision <= 0 ? 1 : manifest.Revision,
            manifest.MotionMode == SenderMotionMode.Unknown
                ? GCodeJobMetadataParser.ParseMotionMode(
                    Encoding.UTF8.GetString(program))
                : manifest.MotionMode,
            manifest.StartedAt,
            manifest.FinishedAt,
            manifest.EstimatedDurationSeconds,
            manifest.ProgressPercent is >= 0 and <= 100
                ? manifest.ProgressPercent
                : null);
        return new PersistedSenderJob(summary, manifest.IdempotencyKeyHash);
    }

    private async Task<SenderJobIntegrityEntry> InspectJobAsync(
        string directory,
        string jobId,
        CancellationToken cancellationToken)
    {
        var manifestPath = Path.Combine(directory, ManifestFileName);
        var programPath = Path.Combine(directory, ProgramFileName);
        var manifestPresent = File.Exists(manifestPath);
        var programPresent = File.Exists(programPath);
        if (!manifestPresent)
        {
            return IntegrityEntry(
                jobId,
                null,
                null,
                manifestPresent: false,
                programPresent,
                manifestValid: false,
                SenderJobIntegrityStatus.ManifestMissing,
                "job.json is missing");
        }
        if (!programPresent)
        {
            return IntegrityEntry(
                jobId,
                null,
                null,
                manifestPresent: true,
                programPresent: false,
                manifestValid: false,
                SenderJobIntegrityStatus.ProgramMissing,
                "program.gcode is missing");
        }

        JobManifest? manifest = null;
        try
        {
            manifest = JsonSerializer.Deserialize<JobManifest>(
                await File.ReadAllTextAsync(manifestPath, cancellationToken),
                _jsonOptions);
            if (manifest is null)
            {
                return IntegrityEntry(
                    jobId,
                    null,
                    null,
                    true,
                    true,
                    false,
                    SenderJobIntegrityStatus.ManifestInvalid,
                    "job.json is empty");
            }

            var manifestValid =
                manifest.SchemaVersion is 1 or 2 or SchemaVersion &&
                string.Equals(manifest.Id, jobId, StringComparison.Ordinal) &&
                IsSafeJobId(manifest.Id);
            if (!manifestValid)
            {
                return IntegrityEntry(
                    jobId,
                    manifest.Name,
                    manifest.State,
                    true,
                    true,
                    false,
                    SenderJobIntegrityStatus.IdentityMismatch,
                    "job.json schema or identity does not match its directory");
            }

            await using var stream = new FileStream(
                programPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            var actualSize = stream.Length;
            using var sha256 = SHA256.Create();
            var actualHash = Convert.ToHexString(
                    await sha256.ComputeHashAsync(stream, cancellationToken))
                .ToLowerInvariant();
            var status = actualSize != manifest.SizeBytes
                ? SenderJobIntegrityStatus.SizeMismatch
                : !string.Equals(
                    actualHash,
                    manifest.Sha256,
                    StringComparison.Ordinal)
                    ? SenderJobIntegrityStatus.HashMismatch
                    : SenderJobIntegrityStatus.Valid;
            return new SenderJobIntegrityEntry(
                jobId,
                manifest.Name,
                manifest.State,
                true,
                true,
                true,
                manifest.Sha256,
                actualHash,
                manifest.SizeBytes,
                actualSize,
                status,
                status switch
                {
                    SenderJobIntegrityStatus.SizeMismatch =>
                        "program.gcode size does not match job.json",
                    SenderJobIntegrityStatus.HashMismatch =>
                        "program.gcode SHA-256 does not match job.json",
                    _ => null
                });
        }
        catch (JsonException exception)
        {
            return IntegrityEntry(
                jobId,
                null,
                null,
                true,
                true,
                false,
                SenderJobIntegrityStatus.ManifestInvalid,
                $"job.json is invalid: {exception.Message}");
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            return IntegrityEntry(
                jobId,
                manifest?.Name,
                manifest?.State,
                manifestPresent,
                programPresent,
                manifest is not null,
                SenderJobIntegrityStatus.ReadError,
                exception.Message);
        }
    }

    private static SenderJobIntegrityEntry IntegrityEntry(
        string jobId,
        string? name,
        SenderJobState? state,
        bool manifestPresent,
        bool programPresent,
        bool manifestValid,
        SenderJobIntegrityStatus status,
        string issue)
    {
        return new SenderJobIntegrityEntry(
            jobId,
            name,
            state,
            manifestPresent,
            programPresent,
            manifestValid,
            null,
            null,
            null,
            null,
            status,
            issue);
    }

    private async Task WriteManifestAsync(
        string path,
        PersistedSenderJob job,
        CancellationToken cancellationToken)
    {
        var manifest = new JobManifest(
            SchemaVersion,
            job.Summary.Id,
            job.Summary.Name,
            job.Summary.ProfileId,
            job.Summary.Sha256,
            job.Summary.LineCount,
            job.Summary.SizeBytes,
            job.Summary.State,
            job.Summary.CreatedAt,
            job.Summary.UpdatedAt,
            job.Summary.Revision,
            job.IdempotencyKeyHash,
            job.Summary.MotionMode,
            job.Summary.StartedAt,
            job.Summary.FinishedAt,
            job.Summary.EstimatedDurationSeconds,
            job.Summary.ProgressPercent);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, _jsonOptions);
        await WriteDurableAtomicAsync(path, bytes, cancellationToken);
    }

    private static async Task WriteDurableAtomicAsync(
        string path,
        byte[] bytes,
        CancellationToken cancellationToken)
    {
        var temporary = $"{path}.tmp-{Guid.NewGuid():N}";
        try
        {
            await WriteDurableAsync(temporary, bytes, cancellationToken);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static async Task WriteDurableAsync(
        string path,
        byte[] bytes,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 64 * 1024,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(bytes, cancellationToken);
        await stream.FlushAsync(cancellationToken);
        stream.Flush(flushToDisk: true);
    }

    private void Quarantine(string directory, string jobId)
    {
        var target = Path.Combine(
            _quarantineRoot,
            $"{jobId}-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}");
        Directory.Move(directory, target);
    }

    private static long GetDirectorySize(string directory)
    {
        return Directory.EnumerateFiles(
                directory,
                "*",
                SearchOption.TopDirectoryOnly)
            .Sum(path => new FileInfo(path).Length);
    }

    private static long TryGetDirectorySize(string directory)
    {
        try
        {
            return GetDirectorySize(directory);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private long? TryGetAvailableBytes()
    {
        try
        {
            var root = Path.GetPathRoot(_root);
            return string.IsNullOrWhiteSpace(root)
                ? null
                : new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static bool IsSafeJobId(string value)
    {
        return value.Length is >= 1 and <= 128 &&
               value.All(character =>
                   char.IsAsciiLetterOrDigit(character) ||
                   character is '-' or '_' or '.');
    }

    private sealed record JobManifest(
        int SchemaVersion,
        string Id,
        string Name,
        string ProfileId,
        string Sha256,
        int LineCount,
        long SizeBytes,
        SenderJobState State,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,
        long Revision,
        string? IdempotencyKeyHash,
        SenderMotionMode MotionMode = SenderMotionMode.Unknown,
        DateTimeOffset? StartedAt = null,
        DateTimeOffset? FinishedAt = null,
        int? EstimatedDurationSeconds = null,
        int? ProgressPercent = null);
}
