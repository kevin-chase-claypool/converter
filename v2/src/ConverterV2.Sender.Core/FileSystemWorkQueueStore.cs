using System.Text.Json;

namespace ConverterV2.Sender.Core;

public sealed class FileSystemWorkQueueStore : IWorkQueueStore
{
    private const int SchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly object _cacheGate = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly string _root;
    private readonly string _path;
    private readonly string _quarantineRoot;
    private readonly int _maximumPastPrints;
    private WorkQueueStoreSnapshot _snapshot = new([], []);

    public FileSystemWorkQueueStore(
        string root,
        int maximumPastPrints = SenderPrintPackageContract.MaximumPastPrints)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumPastPrints, 1);
        _root = Path.GetFullPath(root);
        _path = Path.Combine(_root, "work-queue.json");
        _quarantineRoot = Path.Combine(_root, "quarantine");
        _maximumPastPrints = maximumPastPrints;
    }

    public int MaximumPastPrints => _maximumPastPrints;

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(_root);
        foreach (var temporary in Directory.EnumerateFiles(
                     _root,
                     "work-queue.json.tmp-*",
                     SearchOption.TopDirectoryOnly))
        {
            File.Delete(temporary);
        }

        return Task.CompletedTask;
    }

    public async Task<WorkQueueStoreSnapshot> LoadAsync(
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_root);
            if (!File.Exists(_path))
            {
                SetSnapshot(new WorkQueueStoreSnapshot([], []));
                return GetSnapshot();
            }

            try
            {
                var document = JsonSerializer.Deserialize<WorkQueueDocument>(
                    await File.ReadAllTextAsync(_path, cancellationToken),
                    JsonOptions);
                if (document is null ||
                    document.SchemaVersion != SchemaVersion ||
                    document.Queued is null ||
                    document.PastPrints is null)
                {
                    throw new SenderStorageException(
                        "Work-queue document has an unsupported schema.");
                }

                foreach (var package in document.Queued)
                {
                    ValidatePackage(package);
                }

                foreach (var completed in document.PastPrints)
                {
                    if (completed is null)
                    {
                        throw new SenderStorageException(
                            "Completed print-package history entry is null.");
                    }

                    ValidatePackage(completed.Package);
                }

                var snapshot = new WorkQueueStoreSnapshot(
                    document.Queued
                        .OrderBy(item => item.EnqueuedAt)
                        .ThenBy(item => item.Id, StringComparer.Ordinal)
                        .ToArray(),
                    document.PastPrints
                        .OrderByDescending(item => item.CompletedAt)
                        .ThenByDescending(
                            item => item.Package.Id,
                            StringComparer.Ordinal)
                        .Take(_maximumPastPrints)
                        .ToArray());
                SetSnapshot(snapshot);
                return GetSnapshot();
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or
                JsonException or SenderStorageException)
            {
                QuarantineDocument();
                SetSnapshot(new WorkQueueStoreSnapshot([], []));
                return GetSnapshot();
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<QueuedPrintPackage> EnqueueAsync(
        QueuedPrintPackage package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        ValidatePackage(package);
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            var current = GetSnapshot();
            var existing = FindPackage(current, package);
            if (existing is not null)
            {
                return existing;
            }

            var next = new WorkQueueStoreSnapshot(
                current.Queued
                    .Append(package)
                    .OrderBy(item => item.EnqueuedAt)
                    .ThenBy(item => item.Id, StringComparer.Ordinal)
                    .ToArray(),
                current.PastPrints.ToArray());
            await PersistAsync(next, cancellationToken);
            SetSnapshot(next);
            return package;
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<CompletedPrintPackage?> CompleteAsync(
        string packageId,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            var current = GetSnapshot();
            var package = current.Queued.FirstOrDefault(item =>
                string.Equals(item.Id, packageId, StringComparison.Ordinal));
            if (package is null)
            {
                return null;
            }

            var completed = new CompletedPrintPackage(package, completedAt);
            var next = new WorkQueueStoreSnapshot(
                current.Queued
                    .Where(item => !string.Equals(
                        item.Id,
                        packageId,
                        StringComparison.Ordinal))
                    .ToArray(),
                current.PastPrints
                    .Prepend(completed)
                    .OrderByDescending(item => item.CompletedAt)
                    .ThenByDescending(
                        item => item.Package.Id,
                        StringComparer.Ordinal)
                    .Take(_maximumPastPrints)
                    .ToArray());
            await PersistAsync(next, cancellationToken);
            SetSnapshot(next);
            return completed;
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public WorkQueueStoreSnapshot GetSnapshot()
    {
        lock (_cacheGate)
        {
            return new WorkQueueStoreSnapshot(
                _snapshot.Queued.ToArray(),
                _snapshot.PastPrints.ToArray());
        }
    }

    private void SetSnapshot(WorkQueueStoreSnapshot snapshot)
    {
        lock (_cacheGate)
        {
            _snapshot = snapshot;
        }
    }

    private static QueuedPrintPackage? FindPackage(
        WorkQueueStoreSnapshot snapshot,
        QueuedPrintPackage candidate)
    {
        return snapshot.Queued
            .Concat(snapshot.PastPrints.Select(item => item.Package))
            .FirstOrDefault(item =>
                string.Equals(item.Id, candidate.Id, StringComparison.Ordinal) ||
                (!string.IsNullOrWhiteSpace(candidate.IdempotencyKeyHash) &&
                 string.Equals(
                     item.IdempotencyKeyHash,
                     candidate.IdempotencyKeyHash,
                     StringComparison.Ordinal)));
    }

    private async Task PersistAsync(
        WorkQueueStoreSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var document = new WorkQueueDocument(
            SchemaVersion,
            snapshot.Queued.ToArray(),
            snapshot.PastPrints.ToArray());
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
        var temporary = $"{_path}.tmp-{Guid.NewGuid():N}";
        try
        {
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

            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private void QuarantineDocument()
    {
        Directory.CreateDirectory(_quarantineRoot);
        var target = Path.Combine(
            _quarantineRoot,
            $"work-queue-{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json");
        File.Move(_path, target, overwrite: true);
    }

    private static void ValidatePackage(QueuedPrintPackage package)
    {
        if (package is null ||
            !IsSafeId(package.Id) ||
            (package.ReprintOfPackageId is not null &&
             !IsSafeId(package.ReprintOfPackageId)) ||
            string.IsNullOrWhiteSpace(package.Name) ||
            string.IsNullOrWhiteSpace(package.ProfileId) ||
            package.Programs is null ||
            package.Programs.Count != SenderPrintPackageContract.ProgramCount ||
            !package.Programs
                .Select(program => program.Channel)
                .SequenceEqual(
                    SenderPrintPackageContract.OrderedChannels,
                    StringComparer.Ordinal))
        {
            throw new SenderStorageException(
                "Queued print package is invalid or not ordered Y, C, M, K.");
        }

        foreach (var program in package.Programs)
        {
            if (program is null ||
                !IsSafeId(program.JobId) ||
                string.IsNullOrWhiteSpace(program.Name) ||
                string.IsNullOrWhiteSpace(program.Sha256))
            {
                throw new SenderStorageException(
                    "Queued print-package program reference is invalid.");
            }
        }
    }

    private static bool IsSafeId(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               value.Length is >= 1 and <= 128 &&
               value.All(character =>
                   char.IsAsciiLetterOrDigit(character) ||
                   character is '-' or '_' or '.');
    }

    private sealed record WorkQueueDocument(
        int SchemaVersion,
        QueuedPrintPackage[] Queued,
        CompletedPrintPackage[] PastPrints);
}
