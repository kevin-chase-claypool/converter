using System.Security.Cryptography;
using System.Text;

namespace ConverterV2.Sender.Core;

public sealed class SenderSupervisor
{
    private readonly object _gate = new();
    private readonly Dictionary<string, SenderJob> _jobs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _idempotencyKeys = new(StringComparer.Ordinal);
    private readonly IControllerTransport _transport;
    private readonly int _maximumJobBytes;
    private string? _activeJobId;
    private DateTimeOffset _updatedAt = DateTimeOffset.UtcNow;

    public SenderSupervisor(IControllerTransport transport, int maximumJobBytes = 8 * 1024 * 1024)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maximumJobBytes, 0);
        _maximumJobBytes = maximumJobBytes;
    }

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        await _transport.ConnectAsync(cancellationToken).ConfigureAwait(false);
        Touch();
    }

    public SenderStatusSnapshot GetStatus()
    {
        lock (_gate)
        {
            return new SenderStatusSnapshot(
                _transport.Mode,
                _transport.HasHardwareAuthority,
                _transport.State,
                _activeJobId,
                _updatedAt);
        }
    }

    public IReadOnlyList<SenderJobSummary> ListJobs()
    {
        lock (_gate)
        {
            return _jobs.Values
                .Select(job => job.Summary)
                .OrderByDescending(job => job.CreatedAt)
                .ToArray();
        }
    }

    public SenderJobSummary GetJob(string jobId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        lock (_gate)
        {
            return GetRequiredJob(jobId).Summary;
        }
    }

    public SenderJobSummary Upload(JobUploadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.GCode);

        var bytes = Encoding.UTF8.GetBytes(request.GCode);
        if (bytes.Length > _maximumJobBytes)
        {
            throw new ArgumentException(
                $"The job is {bytes.Length} bytes; the limit is {_maximumJobBytes} bytes.",
                nameof(request));
        }

        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();
        lock (_gate)
        {
            if (idempotencyKey is not null &&
                _idempotencyKeys.TryGetValue(idempotencyKey, out var existingId) &&
                _jobs.TryGetValue(existingId, out var existing))
            {
                return existing.Summary;
            }

            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var profileHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(request.ProfileId.Trim()))).ToLowerInvariant();
            var id = $"{hash[..12]}-{profileHash[..8]}";
            if (_jobs.TryGetValue(id, out existing))
            {
                return existing.Summary;
            }

            var now = DateTimeOffset.UtcNow;
            var job = new SenderJobSummary(
                id,
                request.Name.Trim(),
                request.ProfileId.Trim(),
                hash,
                CountLines(request.GCode),
                bytes.Length,
                SenderJobState.Uploaded,
                now,
                now);
            _jobs.Add(id, new SenderJob(request.GCode, job));
            if (idempotencyKey is not null)
            {
                _idempotencyKeys.Add(idempotencyKey, id);
            }

            _updatedAt = now;
            return job;
        }
    }

    public async Task<SenderJobSummary> StartAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        SenderJob job;
        lock (_gate)
        {
            job = GetRequiredJob(jobId);
            if (job.Summary.State is not (SenderJobState.Uploaded or SenderJobState.Stopped))
            {
                throw new SenderConflictException(
                    $"Job {job.Summary.Id} cannot start from state {job.Summary.State}.");
            }
        }

        await _transport.StartAsync(job, cancellationToken).ConfigureAwait(false);
        return UpdateJob(jobId, SenderJobState.Running, setActive: true);
    }

    public async Task<SenderJobSummary> PauseAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            RequireActive(jobId, SenderJobState.Running);
        }

        await _transport.PauseAsync(cancellationToken).ConfigureAwait(false);
        return UpdateJob(jobId, SenderJobState.Held);
    }

    public async Task<SenderJobSummary> ResumeAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            RequireActive(jobId, SenderJobState.Held);
        }

        await _transport.ResumeAsync(cancellationToken).ConfigureAwait(false);
        return UpdateJob(jobId, SenderJobState.Running);
    }

    public async Task<SenderJobSummary> StopAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var job = GetRequiredJob(jobId).Summary;
            if (job.State is not (SenderJobState.Running or SenderJobState.Held))
            {
                throw new SenderConflictException(
                    $"Job {job.Id} cannot stop from state {job.State}.");
            }
        }

        await _transport.StopAsync(cancellationToken).ConfigureAwait(false);
        return UpdateJob(jobId, SenderJobState.Stopped, clearActive: true);
    }

    private SenderJobSummary UpdateJob(
        string jobId,
        SenderJobState state,
        bool setActive = false,
        bool clearActive = false)
    {
        lock (_gate)
        {
            var current = GetRequiredJob(jobId);
            var updated = current.Summary with
            {
                State = state,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            _jobs[jobId] = current with { Summary = updated };
            if (setActive)
            {
                _activeJobId = jobId;
            }

            if (clearActive && _activeJobId == jobId)
            {
                _activeJobId = null;
            }

            _updatedAt = updated.UpdatedAt;
            return updated;
        }
    }

    private void RequireActive(string jobId, SenderJobState expectedState)
    {
        var job = GetRequiredJob(jobId).Summary;
        if (_activeJobId != jobId || job.State != expectedState)
        {
            throw new SenderConflictException(
                $"Job {jobId} is not the active {expectedState} job.");
        }
    }

    private SenderJob GetRequiredJob(string jobId)
    {
        return _jobs.TryGetValue(jobId, out var job)
            ? job
            : throw new SenderNotFoundException($"Job {jobId} was not found.");
    }

    private void Touch()
    {
        lock (_gate)
        {
            _updatedAt = DateTimeOffset.UtcNow;
        }
    }

    private static int CountLines(string value)
    {
        var count = 0;
        using var reader = new StringReader(value);
        while (reader.ReadLine() is not null)
        {
            count++;
        }

        return count;
    }
}
