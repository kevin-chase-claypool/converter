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

    public Task DeleteAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _jobs.TryRemove(jobId, out _);
        _programs.TryRemove(jobId, out _);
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

    public Task<SenderStorageDiagnostics> GetDiagnosticsAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new SenderStorageDiagnostics(
            "memory",
            _jobs.Count,
            _programs.Values.Sum(program => program.LongLength),
            null,
            null,
            0,
            0,
            null,
            DateTimeOffset.UtcNow));
    }

    public Task<SenderStorageInspection> InspectAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = new List<SenderJobIntegrityEntry>();
        foreach (var job in _jobs.Values.OrderBy(
                     job => job.Summary.Id,
                     StringComparer.Ordinal))
        {
            if (!_programs.TryGetValue(job.Summary.Id, out var program))
            {
                entries.Add(new SenderJobIntegrityEntry(
                    job.Summary.Id,
                    job.Summary.Name,
                    job.Summary.State,
                    true,
                    false,
                    true,
                    job.Summary.Sha256,
                    null,
                    job.Summary.SizeBytes,
                    null,
                    SenderJobIntegrityStatus.ProgramMissing,
                    "Program is missing from the in-memory store."));
                continue;
            }

            var actualHash = Convert.ToHexString(
                    SHA256.HashData(program))
                .ToLowerInvariant();
            var status = program.LongLength != job.Summary.SizeBytes
                ? SenderJobIntegrityStatus.SizeMismatch
                : !string.Equals(
                    actualHash,
                    job.Summary.Sha256,
                    StringComparison.Ordinal)
                    ? SenderJobIntegrityStatus.HashMismatch
                    : SenderJobIntegrityStatus.Valid;
            entries.Add(new SenderJobIntegrityEntry(
                job.Summary.Id,
                job.Summary.Name,
                job.Summary.State,
                true,
                true,
                true,
                job.Summary.Sha256,
                actualHash,
                job.Summary.SizeBytes,
                program.LongLength,
                status,
                status == SenderJobIntegrityStatus.Valid
                    ? null
                    : "In-memory program identity does not match its summary."));
        }

        return Task.FromResult(new SenderStorageInspection(
            "memory",
            entries,
            entries.All(entry => entry.Status == SenderJobIntegrityStatus.Valid),
            DateTimeOffset.UtcNow));
    }
}
