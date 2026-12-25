using System.Text.Json;

namespace ConverterV2.Sender.Core;

public sealed class FileSystemJobExecutionTraceStore : IJobExecutionTraceStore
{
    private const string FileExtension = ".json";
    private readonly string _root;
    private readonly int _maximumTraceFiles;
    private readonly long _maximumStorageBytes;
    private readonly JsonSerializerOptions _jsonOptions =
        JobExecutionTraceCodec.CreateJsonOptions();

    public FileSystemJobExecutionTraceStore(
        string stateRoot,
        int maximumTraceFiles = 128,
        long maximumStorageBytes = 256L * 1024 * 1024)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumTraceFiles, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            maximumStorageBytes,
            1024);
        var fullRoot = Path.GetFullPath(stateRoot);
        _maximumTraceFiles = maximumTraceFiles;
        _maximumStorageBytes = maximumStorageBytes;
        _root = Path.Combine(fullRoot, "execution-traces");
        Directory.CreateDirectory(_root);
        foreach (var temporary in Directory.EnumerateFiles(
                     _root,
                     "*.tmp-*",
                     SearchOption.TopDirectoryOnly))
        {
            File.Delete(temporary);
        }
    }

    public async Task SaveAsync(
        StoredJobExecutionTrace trace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trace);
        if (!IsSafeJobId(trace.Artifact.JobId))
        {
            throw new SenderStorageException(
                "Execution trace job ID is not safe for storage.");
        }

        JobExecutionTraceCodec.Validate(trace.Artifact);
        var actualHash = JobExecutionTraceCodec.ComputeSha256(trace.Artifact);
        if (!string.Equals(
                actualHash,
                trace.Sha256,
                StringComparison.Ordinal))
        {
            throw new SenderStorageException(
                "Execution trace content hash does not match.");
        }

        Directory.CreateDirectory(_root);
        var target = Path.Combine(
            _root,
            trace.Artifact.JobId + FileExtension);
        var temporary = $"{target}.tmp-{Guid.NewGuid():N}";
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(
                trace,
                _jsonOptions);
            await using (var stream = new FileStream(
                             temporary,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 64 * 1024,
                             FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(bytes, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, target, overwrite: true);
            Prune(target);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public async Task<StoredJobExecutionTrace?> ReadAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        if (!IsSafeJobId(jobId))
        {
            throw new SenderStorageException(
                "Execution trace job ID is not safe for storage.");
        }

        var path = Path.Combine(_root, jobId + FileExtension);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var trace = JsonSerializer.Deserialize<StoredJobExecutionTrace>(
                            await File.ReadAllBytesAsync(
                                path,
                                cancellationToken),
                            _jsonOptions) ??
                        throw new SenderStorageException(
                            "Execution trace file is empty.");
            ValidateAndVerify(trace);
            if (!string.Equals(
                    trace.Artifact.JobId,
                    jobId,
                    StringComparison.Ordinal))
            {
                throw new SenderStorageException(
                    "Execution trace file identity does not match its job.");
            }

            return trace;
        }
        catch (JsonException exception)
        {
            throw new SenderStorageException(
                "Execution trace JSON is invalid: " + exception.Message);
        }
    }

    public async Task<IReadOnlyList<StoredJobExecutionTrace>>
        LoadUnfinalizedAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(_root))
        {
            return Array.Empty<StoredJobExecutionTrace>();
        }

        var pending = new List<StoredJobExecutionTrace>();
        foreach (var path in Directory.EnumerateFiles(
                     _root,
                     "*" + FileExtension,
                     SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var trace =
                    JsonSerializer.Deserialize<StoredJobExecutionTrace>(
                        await File.ReadAllBytesAsync(path, cancellationToken),
                        _jsonOptions);
                if (trace is null || trace.Artifact.Finalized)
                {
                    continue;
                }

                ValidateAndVerify(trace);
                pending.Add(trace);
            }
            catch (Exception exception) when (
                exception is IOException or
                UnauthorizedAccessException or
                JsonException or
                SenderStorageException)
            {
                // A corrupt checkpoint is ignored for recovery. A direct
                // ReadAsync still fails loudly so its integrity is visible.
            }
        }

        return pending
            .OrderBy(trace => trace.Artifact.StartedAt)
            .ToArray();
    }

    private static void ValidateAndVerify(StoredJobExecutionTrace trace)
    {
        JobExecutionTraceCodec.Validate(trace.Artifact);
        var actual = JobExecutionTraceCodec.ComputeSha256(trace.Artifact);
        if (!string.Equals(actual, trace.Sha256, StringComparison.Ordinal))
        {
            throw new SenderStorageException(
                "Execution trace content hash does not match.");
        }
    }

    private static bool IsSafeJobId(string value)
    {
        return value.Length is >= 1 and <= 128 &&
               value.All(character =>
                   char.IsAsciiLetterOrDigit(character) ||
                   character is '-' or '_' or '.');
    }

    private void Prune(string protectedPath)
    {
        var protectedFullPath = Path.GetFullPath(protectedPath);
        var files = Directory.EnumerateFiles(
                _root,
                "*" + FileExtension,
                SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderBy(file => file.LastWriteTimeUtc)
            .ToList();
        var totalBytes = files.Sum(file => file.Length);
        var remainingCount = files.Count;
        foreach (var file in files)
        {
            if (remainingCount <= _maximumTraceFiles &&
                totalBytes <= _maximumStorageBytes)
            {
                break;
            }

            if (string.Equals(
                    file.FullName,
                    protectedFullPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            totalBytes -= file.Length;
            remainingCount--;
            file.Delete();
        }
    }
}
