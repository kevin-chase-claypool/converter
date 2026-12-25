namespace ConverterV2.Sender.Core;

public interface IJobExecutionTraceStore
{
    Task SaveAsync(
        StoredJobExecutionTrace trace,
        CancellationToken cancellationToken);

    Task<StoredJobExecutionTrace?> ReadAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<StoredJobExecutionTrace>> LoadUnfinalizedAsync(
        CancellationToken cancellationToken);
}

public sealed class InMemoryJobExecutionTraceStore : IJobExecutionTraceStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, StoredJobExecutionTrace> _traces =
        new(StringComparer.Ordinal);

    public Task SaveAsync(
        StoredJobExecutionTrace trace,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(trace);
        if (!string.Equals(
                trace.Sha256,
                JobExecutionTraceCodec.ComputeSha256(trace.Artifact),
                StringComparison.Ordinal))
        {
            throw new SenderStorageException(
                "Execution trace content hash does not match.");
        }

        lock (_gate)
        {
            _traces[trace.Artifact.JobId] = trace;
        }

        return Task.CompletedTask;
    }

    public Task<StoredJobExecutionTrace?> ReadAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        lock (_gate)
        {
            _traces.TryGetValue(jobId, out var trace);
            return Task.FromResult(trace);
        }
    }

    public Task<IReadOnlyList<StoredJobExecutionTrace>>
        LoadUnfinalizedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            IReadOnlyList<StoredJobExecutionTrace> traces = _traces.Values
                .Where(trace => !trace.Artifact.Finalized)
                .OrderBy(trace => trace.Artifact.StartedAt)
                .ToArray();
            return Task.FromResult(traces);
        }
    }
}
