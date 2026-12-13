using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace ConverterV2.Sender.Core;

public sealed class InMemoryJobStore : IJobStore
{
    private readonly ConcurrentDictionary<string, PersistedSenderJob> _jobs =
        new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte[]> _programs =
        new(StringComparer.Ordinal);

    public Task InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task<JobStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var jobs = _jobs.Values
            .OrderByDescending(job => job.Summary.CreatedAt)
            .ToArray();
        return Task.FromResult(new JobStoreLoadResult(jobs, Array.Empty<string>()));
    }

    public Task<PersistedSenderJob> CreateAsync(
        SenderJobSummary summary,
        byte[] program,
        string? idempotencyKeyHash,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var persisted = new PersistedSenderJob(summary, idempotencyKeyHash);
        if (!_jobs.TryAdd(summary.Id, persisted) ||
            !_programs.TryAdd(summary.Id, program.ToArray()))
        {
            throw new SenderStorageException(
                $"Job {summary.Id} already exists in the in-memory store.");
        }

        return Task.FromResult(persisted);
    }

    public Task UpdateAsync(
        PersistedSenderJob job,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_jobs.ContainsKey(job.Summary.Id))
        {
            throw new SenderStorageException(
                $"Job {job.Summary.Id} was not found in the in-memory store.");
        }

        _jobs[job.Summary.Id] = job;
        return Task.CompletedTask;
    }

    public Task<string> ReadProgramAsync(
        string jobId,
        string expectedSha256,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_programs.TryGetValue(jobId, out var program))
        {
            throw new SenderStorageException(
                $"Program for job {jobId} was not found.");
        }

        var actualHash = Convert.ToHexString(
            SHA256.HashData(program)).ToLowerInvariant();
        if (!string.Equals(actualHash, expectedSha256, StringComparison.Ordinal))
        {
            throw new SenderStorageException(
                $"Program hash mismatch for job {jobId}.");
        }

        return Task.FromResult(Encoding.UTF8.GetString(program));
    }
}
