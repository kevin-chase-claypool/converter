using System.Security.Cryptography;
using System.Text;

namespace ConverterV2.Sender.Core;

public sealed partial class SenderSupervisor
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly Dictionary<string, PersistedSenderJob> _jobs =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _idempotencyKeyHashes =
        new(StringComparer.Ordinal);
    private readonly IControllerTransport _transport;
    private readonly IJobStore _store;
    private readonly IMachineSafetyStateSource _safetySource;
    private readonly int _maximumJobBytes;
    private readonly string _eventStreamId =
        Guid.NewGuid().ToString("N", System.Globalization.CultureInfo.InvariantCulture);
    private string? _activeJobId;
    private DateTimeOffset _updatedAt = DateTimeOffset.UtcNow;
    private DateTimeOffset _lastEventAt = DateTimeOffset.UtcNow;
    private long _eventSequence;
    private string _lastEventKind = "starting";
    private bool _initialized;

    public SenderSupervisor(
        IControllerTransport transport,
        IJobStore store,
        IMachineSafetyStateSource safetySource,
        int maximumJobBytes = 8 * 1024 * 1024)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _safetySource = safetySource ??
                        throw new ArgumentNullException(nameof(safetySource));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maximumJobBytes, 0);
        _maximumJobBytes = maximumJobBytes;
    }

    public async Task<SenderInitializationResult> InitializeAsync(
        CancellationToken cancellationToken)
    {
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            await _store.InitializeAsync(cancellationToken);
            var loaded = await _store.LoadAsync(cancellationToken);
            lock (_gate)
            {
                _jobs.Clear();
                _idempotencyKeyHashes.Clear();
                _activeJobId = null;
                foreach (var job in loaded.Jobs)
                {
                    _jobs[job.Summary.Id] = job;
                    if (!string.IsNullOrWhiteSpace(job.IdempotencyKeyHash))
                    {
                        _idempotencyKeyHashes.TryAdd(
                            job.IdempotencyKeyHash,
                            job.Summary.Id);
                    }
                }

                _updatedAt = loaded.Jobs.Count == 0
                    ? DateTimeOffset.UtcNow
                    : loaded.Jobs.Max(job => job.Summary.UpdatedAt);
                _lastEventAt = DateTimeOffset.UtcNow;
                _eventSequence = 0;
                _lastEventKind = "jobs-loaded";
                _initialized = true;
            }

            var interrupted = 0;
            foreach (var loadedJob in loaded.Jobs.Where(job =>
                         job.Summary.State is
                             SenderJobState.Starting or
                             SenderJobState.Running or
                             SenderJobState.Held))
            {
                await UpdateJobStateAsync(
                    loadedJob.Summary.Id,
                    SenderJobState.Interrupted,
                    setActive: false,
                    clearActive: false,
                    cancellationToken);
                interrupted++;
            }

            PublishEvent("sender-initialized");
            return new SenderInitializationResult(
                loaded.Jobs.Count,
                interrupted,
                loaded.QuarantinedJobIds);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _transport.ConnectAsync(cancellationToken).ConfigureAwait(false);
        PublishEvent("controller-connected");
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

    public SenderMonitorSnapshot GetMonitorSnapshot()
    {
        lock (_gate)
        {
            var activeJob = _activeJobId is not null &&
                            _jobs.TryGetValue(_activeJobId, out var active)
                ? active.Summary
                : null;
            var latestJob = _jobs.Values
                .Select(job => job.Summary)
                .OrderByDescending(job => job.UpdatedAt)
                .ThenByDescending(job => job.CreatedAt)
                .FirstOrDefault();
            var status = new SenderStatusSnapshot(
                _transport.Mode,
                _transport.HasHardwareAuthority,
                _transport.State,
                _activeJobId,
                _updatedAt);
            return new SenderMonitorSnapshot(
                _eventStreamId,
                _eventSequence,
                _lastEventKind,
                _lastEventAt,
                status,
                activeJob,
                latestJob);
        }
    }

    public async Task<SenderJobSummary> UploadAsync(
        JobUploadRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.GCode);
        EnsureInitialized();
        if (request.EstimatedDurationSeconds is <= 0 or > 7 * 24 * 60 * 60)
        {
            throw new ArgumentException(
                "EstimatedDurationSeconds must be between 1 second and 7 days.",
                nameof(request));
        }

        var bytes = Encoding.UTF8.GetBytes(request.GCode);
        if (bytes.Length > _maximumJobBytes)
        {
            throw new ArgumentException(
                $"The job is {bytes.Length} bytes; the limit is {_maximumJobBytes} bytes.",
                nameof(request));
        }

        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var profileHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.ProfileId.Trim()))).ToLowerInvariant();
        var id = $"{hash[..12]}-{profileHash[..8]}";
        var idempotencyKeyHash = HashIdempotencyKey(request.IdempotencyKey);
        var motionMode = GCodeJobMetadataParser.ParseMotionMode(request.GCode);

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                if (idempotencyKeyHash is not null &&
                    _idempotencyKeyHashes.TryGetValue(idempotencyKeyHash, out var existingId) &&
                    _jobs.TryGetValue(existingId, out var existing))
                {
                    return existing.Summary;
                }

                if (_jobs.TryGetValue(id, out existing))
                {
                    return existing.Summary;
                }
            }

            var now = DateTimeOffset.UtcNow;
            var summary = new SenderJobSummary(
                id,
                request.Name.Trim(),
                request.ProfileId.Trim(),
                hash,
                CountLines(request.GCode),
                bytes.Length,
                SenderJobState.Uploaded,
                now,
                now,
                1,
                motionMode,
                EstimatedDurationSeconds: request.EstimatedDurationSeconds);
            var persisted = await _store.CreateAsync(
                summary,
                bytes,
                idempotencyKeyHash,
                cancellationToken);

            lock (_gate)
            {
                _jobs.Add(persisted.Summary.Id, persisted);
                if (idempotencyKeyHash is not null)
                {
                    _idempotencyKeyHashes.Add(
                        idempotencyKeyHash,
                        persisted.Summary.Id);
                }

                _updatedAt = now;
                PublishEventLocked("job-uploaded");
            }

            return persisted.Summary;
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderJobSummary> StartAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                var current = GetRequiredJob(jobId).Summary;
                if (current.State != SenderJobState.Ready)
                {
                    throw new SenderConflictException(
                        $"Job {current.Id} cannot start from state {current.State}; Validate and Preflight must pass first.");
                }
            }

            await RequireSafeStartAsync(jobId, cancellationToken);
            await UpdateJobStateAsync(
                jobId,
                SenderJobState.Starting,
                setActive: false,
                clearActive: false,
                cancellationToken);

            string gcode;
            try
            {
                var summary = GetJob(jobId);
                gcode = await _store.ReadProgramAsync(
                    jobId,
                    summary.Sha256,
                    cancellationToken);
            }
            catch
            {
                await FaultJobAsync(jobId, cancellationToken);
                throw;
            }

            try
            {
                await _transport.StartAsync(
                    new SenderJob(gcode, GetJob(jobId)),
                    cancellationToken);
            }
            catch
            {
                await FaultJobAsync(jobId, cancellationToken);
                throw;
            }

            try
            {
                return await UpdateJobStateAsync(
                    jobId,
                    SenderJobState.Running,
                    setActive: true,
                    clearActive: false,
                    cancellationToken);
            }
            catch
            {
                try
                {
                    await _transport.StopAsync(cancellationToken);
                }
                catch
                {
                }

                await FaultJobAsync(jobId, cancellationToken);
                throw;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderJobSummary> PauseAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                RequireActive(jobId, SenderJobState.Running);
            }

            await _transport.PauseAsync(cancellationToken);
            try
            {
                return await UpdateJobStateAsync(
                    jobId,
                    SenderJobState.Held,
                    setActive: false,
                    clearActive: false,
                    cancellationToken);
            }
            catch
            {
                await FaultJobAsync(jobId, cancellationToken);
                throw;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderJobSummary> ResumeAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                RequireActive(jobId, SenderJobState.Held);
            }

            await _transport.ResumeAsync(cancellationToken);
            try
            {
                return await UpdateJobStateAsync(
                    jobId,
                    SenderJobState.Running,
                    setActive: false,
                    clearActive: false,
                    cancellationToken);
            }
            catch
            {
                try
                {
                    await _transport.PauseAsync(cancellationToken);
                }
                catch
                {
                }

                await FaultJobAsync(jobId, cancellationToken);
                throw;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderJobSummary> StopAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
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

            await _transport.StopAsync(cancellationToken);
            try
            {
                return await UpdateJobStateAsync(
                    jobId,
                    SenderJobState.Stopped,
                    setActive: false,
                    clearActive: true,
                    cancellationToken);
            }
            catch
            {
                await FaultJobAsync(jobId, cancellationToken);
                throw;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<SenderJobSummary> UpdateJobStateAsync(
        string jobId,
        SenderJobState state,
        bool setActive,
        bool clearActive,
        CancellationToken cancellationToken)
    {
        PersistedSenderJob updated;
        lock (_gate)
        {
            var current = GetRequiredJob(jobId);
            var now = DateTimeOffset.UtcNow;
            var startedAt = current.Summary.StartedAt;
            var finishedAt = current.Summary.FinishedAt;
            if (state == SenderJobState.Running &&
                (startedAt is null || finishedAt is not null))
            {
                startedAt = now;
                finishedAt = null;
            }

            if (state is SenderJobState.Stopped or SenderJobState.Faulted or
                SenderJobState.Interrupted or SenderJobState.Completed)
            {
                finishedAt ??= now;
            }

            updated = current with
            {
                Summary = current.Summary with
                {
                    State = state,
                    UpdatedAt = now,
                    Revision = current.Summary.Revision + 1,
                    StartedAt = startedAt,
                    FinishedAt = finishedAt
                }
            };
        }

        await _store.UpdateAsync(updated, cancellationToken);
        lock (_gate)
        {
            _jobs[jobId] = updated;
            if (setActive)
            {
                _activeJobId = jobId;
            }

            if (clearActive && _activeJobId == jobId)
            {
                _activeJobId = null;
            }

            _updatedAt = updated.Summary.UpdatedAt;
            PublishEventLocked($"job-{state.ToString().ToLowerInvariant()}");
            return updated.Summary;
        }
    }

    private async Task FaultJobAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        try
        {
            await UpdateJobStateAsync(
                jobId,
                SenderJobState.Faulted,
                setActive: false,
                clearActive: true,
                cancellationToken);
        }
        catch
        {
            lock (_gate)
            {
                if (_jobs.TryGetValue(jobId, out var current))
                {
                    var now = DateTimeOffset.UtcNow;
                    _jobs[jobId] = current with
                    {
                        Summary = current.Summary with
                        {
                            State = SenderJobState.Faulted,
                            UpdatedAt = now
                        }
                    };
                    if (_activeJobId == jobId)
                    {
                        _activeJobId = null;
                    }

                    _updatedAt = now;
                    PublishEventLocked("job-faulted");
                }
            }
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

    private PersistedSenderJob GetRequiredJob(string jobId)
    {
        return _jobs.TryGetValue(jobId, out var job)
            ? job
            : throw new SenderNotFoundException($"Job {jobId} was not found.");
    }

    private void EnsureInitialized()
    {
        lock (_gate)
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "SenderSupervisor.InitializeAsync must complete before use.");
            }
        }
    }

    private void PublishEvent(string eventKind)
    {
        lock (_gate)
        {
            _updatedAt = DateTimeOffset.UtcNow;
            PublishEventLocked(eventKind);
        }
    }

    private void PublishEventLocked(string eventKind)
    {
        _eventSequence++;
        _lastEventAt = DateTimeOffset.UtcNow;
        _lastEventKind = eventKind;
    }

    private static string? HashIdempotencyKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(value.Trim()))).ToLowerInvariant();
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
