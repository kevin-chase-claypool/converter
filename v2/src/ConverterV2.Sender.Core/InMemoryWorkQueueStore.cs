namespace ConverterV2.Sender.Core;

public sealed class InMemoryWorkQueueStore : IWorkQueueStore
{
    private readonly object _gate = new();
    private readonly int _maximumPastPrints;
    private List<QueuedPrintPackage> _queued = [];
    private List<CompletedPrintPackage> _pastPrints = [];

    public InMemoryWorkQueueStore(
        int maximumPastPrints = SenderPrintPackageContract.MaximumPastPrints)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumPastPrints, 1);
        _maximumPastPrints = maximumPastPrints;
    }

    public int MaximumPastPrints => _maximumPastPrints;

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task<WorkQueueStoreSnapshot> LoadAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(GetSnapshot());
    }

    public Task<QueuedPrintPackage> EnqueueAsync(
        QueuedPrintPackage package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var existing = FindPackageLocked(package);
            if (existing is not null)
            {
                return Task.FromResult(existing);
            }

            _queued.Add(package);
            _queued = _queued
                .OrderBy(item => item.EnqueuedAt)
                .ThenBy(item => item.Id, StringComparer.Ordinal)
                .ToList();
            return Task.FromResult(package);
        }
    }

    public Task<CompletedPrintPackage?> CompleteAsync(
        string packageId,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var index = _queued.FindIndex(item =>
                string.Equals(item.Id, packageId, StringComparison.Ordinal));
            if (index < 0)
            {
                return Task.FromResult<CompletedPrintPackage?>(null);
            }

            var package = _queued[index];
            _queued.RemoveAt(index);
            var completed = new CompletedPrintPackage(package, completedAt);
            _pastPrints.Insert(0, completed);
            _pastPrints = _pastPrints
                .OrderByDescending(item => item.CompletedAt)
                .ThenByDescending(item => item.Package.Id, StringComparer.Ordinal)
                .Take(_maximumPastPrints)
                .ToList();
            return Task.FromResult<CompletedPrintPackage?>(completed);
        }
    }

    public WorkQueueStoreSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return new WorkQueueStoreSnapshot(
                _queued.ToArray(),
                _pastPrints.ToArray());
        }
    }

    private QueuedPrintPackage? FindPackageLocked(QueuedPrintPackage candidate)
    {
        return _queued
                   .Concat(_pastPrints.Select(item => item.Package))
                   .FirstOrDefault(item =>
                       string.Equals(
                           item.Id,
                           candidate.Id,
                           StringComparison.Ordinal) ||
                       (!string.IsNullOrWhiteSpace(candidate.IdempotencyKeyHash) &&
                        string.Equals(
                            item.IdempotencyKeyHash,
                            candidate.IdempotencyKeyHash,
                            StringComparison.Ordinal)));
    }
}
