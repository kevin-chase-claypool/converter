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
    private readonly IWorkQueueStore _workQueueStore;
    private readonly IMachineSafetyStateSource _safetySource;
    private readonly int _maximumJobBytes;
    private readonly string _eventStreamId =
        Guid.NewGuid().ToString("N", System.Globalization.CultureInfo.InvariantCulture);
    private readonly HashSet<string> _printContinuationPackages =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _printBlockedReasons =
        new(StringComparer.Ordinal);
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
        int maximumJobBytes = 8 * 1024 * 1024,
        IWorkQueueStore? workQueueStore = null)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _workQueueStore = workQueueStore ?? new InMemoryWorkQueueStore();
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
            await _workQueueStore.InitializeAsync(cancellationToken);
            var queue = await _workQueueStore.LoadAsync(cancellationToken);
            lock (_gate)
            {
                _jobs.Clear();
                _idempotencyKeyHashes.Clear();
                _printContinuationPackages.Clear();
                _printBlockedReasons.Clear();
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

            foreach (var package in queue.Queued)
            {
                var completedJobs = package.Programs
                    .Select(program =>
                        _jobs.TryGetValue(program.JobId, out var job)
                            ? job.Summary
                            : null)
                    .ToArray();
                if (completedJobs.All(job =>
                        job?.State == SenderJobState.Completed))
                {
                    var completedAt = completedJobs
                        .Where(job => job?.FinishedAt is not null)
                        .Select(job => job!.FinishedAt!.Value)
                        .DefaultIfEmpty(DateTimeOffset.UtcNow)
                        .Max();
                    await _workQueueStore.CompleteAsync(
                        package.Id,
                        completedAt,
                        cancellationToken);
                }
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
            return CreateStatusLocked();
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
            return new SenderMonitorSnapshot(
                _eventStreamId,
                _eventSequence,
                _lastEventKind,
                _lastEventAt,
                CreateStatusLocked(),
                activeJob,
                latestJob,
                BuildWorkQueueSnapshotLocked());
        }
    }

    private SenderStatusSnapshot CreateStatusLocked()
    {
        return new SenderStatusSnapshot(
            _transport.Mode,
            _transport.HasHardwareAuthority,
            _transport.State,
            _activeJobId,
            _updatedAt,
            _transport.Capabilities,
            _transport.GetRuntimeControls());
    }

    public async Task<SenderJobSummary> UploadAsync(
        JobUploadRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateJobUploadRequest(request);
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            var uploaded = await UploadCoreAsync(
                request,
                cancellationToken,
                publishEvent: true);
            return uploaded.Summary;
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderPackageSummary> UploadPackageAsync(
        SenderPackageUploadRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var orderedPrograms = ValidatePackageUploadRequest(request);
        EnsureInitialized();
        var packageId = ComputePackageId(
            request.ProfileId,
            request.PenChangeMode,
            orderedPrograms);
        var idempotencyKeyHash = HashIdempotencyKey(request.IdempotencyKey);

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            var existing = FindExistingPackage(packageId, idempotencyKeyHash);
            if (existing is not null)
            {
                lock (_gate)
                {
                    return BuildPackageSummaryLocked(existing);
                }
            }

            var createdJobIds = new List<string>();
            var references = new List<PrintPackageProgramReference>();
            try
            {
                foreach (var program in orderedPrograms)
                {
                    var uploaded = await UploadCoreAsync(
                        new JobUploadRequest(
                            program.Name,
                            request.ProfileId,
                            program.GCode,
                            $"{packageId}:{program.Channel}",
                            program.EstimatedDurationSeconds),
                        cancellationToken,
                        publishEvent: false);
                    if (uploaded.Created)
                    {
                        createdJobIds.Add(uploaded.Summary.Id);
                    }

                    references.Add(
                        new PrintPackageProgramReference(
                            program.Channel,
                            uploaded.Summary.Id,
                            uploaded.Summary.Name,
                            uploaded.Summary.Sha256));
                }

                var package = new QueuedPrintPackage(
                    packageId,
                    request.Name.Trim(),
                    request.ProfileId.Trim(),
                    request.ManifestName.Trim(),
                    idempotencyKeyHash,
                    references,
                    DateTimeOffset.UtcNow,
                    PenChangeMode: request.PenChangeMode);
                var enqueued = await _workQueueStore.EnqueueAsync(
                    package,
                    cancellationToken);
                lock (_gate)
                {
                    _updatedAt = DateTimeOffset.UtcNow;
                    PublishEventLocked("package-uploaded");
                    return BuildPackageSummaryLocked(enqueued);
                }
            }
            catch
            {
                await RollbackUploadedJobsAsync(createdJobIds);
                throw;
            }
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public SenderWorkQueueSnapshot GetWorkQueueSnapshot()
    {
        EnsureInitialized();
        lock (_gate)
        {
            return BuildWorkQueueSnapshotLocked();
        }
    }

    public async Task<SenderPackageSummary> PrintPackageAsync(
        string packageId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            return await PrintPackageCoreAsync(packageId, cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderPackageSummary> ReprintPackageAsync(
        string packageId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            QueuedPrintPackage? existingReprint = null;
            QueuedPrintPackage? sourcePackage = null;
            (PrintPackageProgramReference Reference, SenderJobSummary Summary)[]
                sourcePrograms = [];

            lock (_gate)
            {
                var snapshot = _workQueueStore.GetSnapshot();
                existingReprint = snapshot.Queued.FirstOrDefault(item =>
                    string.Equals(
                        item.ReprintOfPackageId,
                        packageId,
                        StringComparison.Ordinal));
                if (existingReprint is null)
                {
                    if (snapshot.Queued.Count > 0)
                    {
                        throw new SenderConflictException(
                            "The work queue must be empty before a history package can be reprinted; finish queued work first.");
                    }

                    if (_activeJobId is not null)
                    {
                        throw new SenderConflictException(
                            "A job is active; finish or stop it before reprinting from history.");
                    }

                    sourcePackage = snapshot.PastPrints
                        .Select(item => item.Package)
                        .FirstOrDefault(item => string.Equals(
                            item.Id,
                            packageId,
                            StringComparison.Ordinal));
                    if (sourcePackage is null)
                    {
                        throw new SenderNotFoundException(
                            $"Past print package {packageId} was not found.");
                    }

                    sourcePrograms = sourcePackage.Programs.Select(reference =>
                    {
                        if (!_jobs.TryGetValue(
                                reference.JobId,
                                out var sourceJob))
                        {
                            throw new SenderConflictException(
                                $"Cannot reprint package {sourcePackage.Name}; source job {reference.JobId} is no longer stored.");
                        }

                        return (reference, sourceJob.Summary);
                    }).ToArray();
                }
            }

            if (existingReprint is not null)
            {
                return await PrintPackageCoreAsync(
                    existingReprint.Id,
                    cancellationToken);
            }

            if (sourcePackage is null)
            {
                throw new InvalidOperationException(
                    "Reprint source package was not resolved.");
            }

            var createdJobIds = new List<string>();
            var references = new List<PrintPackageProgramReference>();
            QueuedPrintPackage reprint;
            try
            {
                foreach (var source in sourcePrograms)
                {
                    var gcode = await _store.ReadProgramAsync(
                        source.Reference.JobId,
                        source.Reference.Sha256,
                        cancellationToken);
                    var uploaded = await UploadCoreAsync(
                        new JobUploadRequest(
                            source.Summary.Name,
                            sourcePackage.ProfileId,
                            gcode,
                            IdempotencyKey: null,
                            source.Summary.EstimatedDurationSeconds),
                        cancellationToken,
                        publishEvent: false,
                        freshIdentity: true);
                    createdJobIds.Add(uploaded.Summary.Id);
                    references.Add(
                        new PrintPackageProgramReference(
                            source.Reference.Channel,
                            uploaded.Summary.Id,
                            uploaded.Summary.Name,
                            uploaded.Summary.Sha256));
                }

                reprint = new QueuedPrintPackage(
                    $"reprint-{sourcePackage.Id}-{Guid.NewGuid():N}",
                    sourcePackage.Name,
                    sourcePackage.ProfileId,
                    sourcePackage.ManifestName,
                    IdempotencyKeyHash: null,
                    references,
                    DateTimeOffset.UtcNow,
                    ReprintOfPackageId: sourcePackage.Id,
                    PenChangeMode: sourcePackage.PenChangeMode);
                await _workQueueStore.EnqueueAsync(
                    reprint,
                    cancellationToken);
            }
            catch
            {
                await RollbackUploadedJobsAsync(createdJobIds);
                throw;
            }

            lock (_gate)
            {
                _updatedAt = DateTimeOffset.UtcNow;
                PublishEventLocked("package-reprinted");
            }

            return await PrintPackageCoreAsync(
                reprint.Id,
                cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<SenderPackageSummary> PrintPackageCoreAsync(
        string packageId,
        CancellationToken cancellationToken)
    {
        QueuedPrintPackage package;
        lock (_gate)
        {
            package = GetQueuedPackageHeadLocked(packageId);
            var next = GetNextIncompleteProgramLocked(package) ??
                throw new SenderConflictException(
                    $"Work-queue package {package.Name} has no remaining program to print.");
            if (_printContinuationPackages.Contains(packageId))
            {
                var current = package.Programs
                    .Select(program => GetJob(program.JobId))
                    .FirstOrDefault(job =>
                        job.State != SenderJobState.Completed);
                if (current is not null &&
                    current.State is
                        SenderJobState.Starting or
                        SenderJobState.Running or
                        SenderJobState.Held)
                {
                    return BuildPackageSummaryLocked(package);
                }
            }

            var nextState = _jobs.TryGetValue(next.JobId, out var nextJob)
                ? nextJob.Summary.State
                : SenderJobState.Faulted;
            if (nextState is
                SenderJobState.Starting or
                SenderJobState.Running or
                SenderJobState.Held)
            {
                throw new SenderConflictException(
                    $"Job {next.JobId} is already {nextState}; finish or stop it before requesting automatic queue printing.");
            }
        }

        try
        {
            await StartNextPackageProgramCoreAsync(
                package,
                cancellationToken);
        }
        catch (Exception exception)
        {
            lock (_gate)
            {
                _printContinuationPackages.Remove(packageId);
                _printBlockedReasons[packageId] = exception.Message;
                _updatedAt = DateTimeOffset.UtcNow;
                PublishEventLocked("package-print-blocked");
            }

            throw;
        }

        lock (_gate)
        {
            _printContinuationPackages.Add(packageId);
            _printBlockedReasons.Remove(packageId);
            _updatedAt = DateTimeOffset.UtcNow;
            PublishEventLocked("package-print-started");
            return BuildPackageSummaryLocked(package);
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
            return await StartCoreAsync(jobId, cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<SenderJobSummary> StartCoreAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var current = GetRequiredJob(jobId).Summary;
            if (current.State != SenderJobState.Ready)
            {
                throw new SenderConflictException(
                    $"Job {current.Id} cannot start from state {current.State}; Validate and Preflight must pass first.");
            }

            EnsureWorkQueueStartOrderLocked(current.Id);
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
            var running = await UpdateJobStateAsync(
                jobId,
                SenderJobState.Running,
                setActive: true,
                clearActive: false,
                cancellationToken);
            lock (_gate)
            {
                var packageId = FindQueuedPackageIdForJobLocked(jobId);
                if (packageId is not null)
                {
                    _printBlockedReasons.Remove(packageId);
                    _updatedAt = DateTimeOffset.UtcNow;
                    PublishEventLocked("package-print-resumed");
                }
            }

            StartTransportCompletionMonitor(jobId);
            return running;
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

    public async Task<SenderJobSummary> PauseAfterStrokeAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        var monitor = false;
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                RequireActive(jobId, SenderJobState.Running);
            }

            monitor = await _transport.PauseAfterStrokeAsync(
                cancellationToken);
            if (!monitor)
            {
                throw new SenderConflictException(
                    "The controller did not accept pause after stroke.");
            }
            lock (_gate)
            {
                _updatedAt = DateTimeOffset.UtcNow;
                PublishEventLocked("job-pause-after-stroke-requested");
            }
            return GetJob(jobId);
        }
        finally
        {
            _operationGate.Release();
            if (monitor)
            {
                _ = MonitorPauseAfterStrokeAsync(jobId);
            }
        }
    }

    private async Task MonitorPauseAfterStrokeAsync(string jobId)
    {
        try
        {
            var reached = await _transport.WaitForPauseAfterStrokeAsync(
                jobId,
                CancellationToken.None);
            if (!reached)
            {
                return;
            }

            await _operationGate.WaitAsync(CancellationToken.None);
            try
            {
                lock (_gate)
                {
                    if (!string.Equals(
                            _activeJobId,
                            jobId,
                            StringComparison.Ordinal) ||
                        !_jobs.TryGetValue(jobId, out var active) ||
                        active.Summary.State != SenderJobState.Running)
                    {
                        return;
                    }
                }

                await UpdateJobStateAsync(
                    jobId,
                    SenderJobState.Held,
                    setActive: false,
                    clearActive: false,
                    CancellationToken.None);
                lock (_gate)
                {
                    _updatedAt = DateTimeOffset.UtcNow;
                    PublishEventLocked("job-held-after-stroke");
                }
            }
            finally
            {
                _operationGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (SenderConflictException)
        {
        }
        catch
        {
            try
            {
                await _transport.StopAsync(CancellationToken.None);
            }
            catch
            {
            }

            try
            {
                await FaultJobAsync(jobId, CancellationToken.None);
            }
            catch
            {
            }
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
                var stopped = await UpdateJobStateAsync(
                    jobId,
                    SenderJobState.Stopped,
                    setActive: false,
                    clearActive: true,
                    cancellationToken);
                lock (_gate)
                {
                    ClearPrintContinuationForJobLocked(jobId);
                }

                return stopped;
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

    public async Task<SenderJobSummary> AcknowledgeJobCompletionAsync(
        string jobId,
        SenderJobCompletionEvidence evidence,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        ArgumentNullException.ThrowIfNull(evidence);
        EnsureInitialized();
        var missing = evidence.MissingReasons;
        if (missing.Count > 0)
        {
            throw new SenderConflictException(
                "Job completion was not acknowledged: " +
                string.Join(" ", missing));
        }

        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                RequireActive(jobId, SenderJobState.Running);
            }

            if (_transport is IControllerJobCompletionTransport completionTransport)
            {
                await completionTransport.NotifyJobCompletedAsync(
                    cancellationToken);
            }

            var completed = await UpdateJobStateAsync(
                jobId,
                SenderJobState.Completed,
                setActive: false,
                clearActive: true,
                cancellationToken);

            string? completedPackageId = null;
            string? continuationPackageId = null;
            string? awaitingPenChangePackageId = null;
            lock (_gate)
            {
                var package = _workQueueStore.GetSnapshot().Queued
                    .FirstOrDefault(item => item.Programs.Any(program =>
                        string.Equals(
                            program.JobId,
                            jobId,
                            StringComparison.Ordinal)));
                if (package is not null &&
                    package.Programs.All(program =>
                        _jobs.TryGetValue(program.JobId, out var job) &&
                        job.Summary.State == SenderJobState.Completed))
                {
                    completedPackageId = package.Id;
                }
                else if (package is not null &&
                         _printContinuationPackages.Contains(package.Id))
                {
                    if (package.PenChangeMode ==
                        SenderPackagePenChangeMode.Manual)
                    {
                        awaitingPenChangePackageId = package.Id;
                    }
                    else
                    {
                        continuationPackageId = package.Id;
                    }
                }
            }

            if (completedPackageId is not null)
            {
                await _workQueueStore.CompleteAsync(
                    completedPackageId,
                    evidence.ObservedAt,
                    cancellationToken);
                lock (_gate)
                {
                    _printContinuationPackages.Remove(completedPackageId);
                    _printBlockedReasons.Remove(completedPackageId);
                    _updatedAt = DateTimeOffset.UtcNow;
                    PublishEventLocked("package-completed");
                }
            }
            else if (continuationPackageId is not null)
            {
                await TryAdvancePackagePrintAsync(
                    continuationPackageId,
                    cancellationToken);
            }
            else if (awaitingPenChangePackageId is not null)
            {
                lock (_gate)
                {
                    _printContinuationPackages.Remove(
                        awaitingPenChangePackageId);
                    _printBlockedReasons.Remove(
                        awaitingPenChangePackageId);
                    _updatedAt = DateTimeOffset.UtcNow;
                    PublishEventLocked("package-awaiting-pen-change");
                }
            }

            return completed;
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
            lock (_gate)
            {
                ClearPrintContinuationForJobLocked(jobId);
            }
        }
        catch
        {
            lock (_gate)
            {
                ClearPrintContinuationForJobLocked(jobId);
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

    private static void ValidateJobUploadRequest(JobUploadRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.GCode);
        if (request.EstimatedDurationSeconds is <= 0 or > 7 * 24 * 60 * 60)
        {
            throw new ArgumentException(
                "EstimatedDurationSeconds must be between 1 second and 7 days.",
                nameof(request));
        }

        if (request.IdempotencyKey?.Trim().Length > 512)
        {
            throw new ArgumentException(
                "The sender idempotency key must not exceed 512 characters.",
                nameof(request));
        }
    }

    private async Task<(SenderJobSummary Summary, bool Created)> UploadCoreAsync(
        JobUploadRequest request,
        CancellationToken cancellationToken,
        bool publishEvent,
        bool freshIdentity = false)
    {
        var bytes = Encoding.UTF8.GetBytes(request.GCode);
        if (bytes.Length > _maximumJobBytes)
        {
            throw new ArgumentException(
                $"The job is {bytes.Length} bytes; the limit is {_maximumJobBytes} bytes.",
                nameof(request));
        }

        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var profileHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(request.ProfileId.Trim())))
            .ToLowerInvariant();
        var baseId = $"{hash[..12]}-{profileHash[..8]}";
        var id = freshIdentity
            ? $"{baseId}-{Guid.NewGuid():N}"
            : baseId;
        var idempotencyKeyHash = HashIdempotencyKey(request.IdempotencyKey);
        var motionMode = GCodeJobMetadataParser.ParseMotionMode(request.GCode);

        lock (_gate)
        {
            if (idempotencyKeyHash is not null &&
                _idempotencyKeyHashes.TryGetValue(
                    idempotencyKeyHash,
                    out var existingId) &&
                _jobs.TryGetValue(existingId, out var existing))
            {
                return (existing.Summary, false);
            }

            if (_jobs.TryGetValue(id, out existing))
            {
                return (existing.Summary, false);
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
            if (publishEvent)
            {
                PublishEventLocked("job-uploaded");
            }
        }

        return (persisted.Summary, true);
    }

    private static IReadOnlyList<SenderPackageProgramUpload>
        ValidatePackageUploadRequest(SenderPackageUploadRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProfileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ManifestName);
        if (!Enum.IsDefined(request.PenChangeMode))
        {
            throw new ArgumentException(
                "CMYK package pen-change mode must be Automatic or Manual.",
                nameof(request));
        }
        if (request.IdempotencyKey?.Trim().Length > 512)
        {
            throw new ArgumentException(
                "The sender idempotency key must not exceed 512 characters.",
                nameof(request));
        }

        if (request.Programs is null ||
            request.Programs.Count != SenderPrintPackageContract.ProgramCount)
        {
            throw new ArgumentException(
                "A CMYK print package must contain exactly four programs in Y, C, M, K order.");
        }

        var byChannel =
            new Dictionary<string, SenderPackageProgramUpload>(StringComparer.Ordinal);
        foreach (var program in request.Programs)
        {
            if (program is null ||
                !SenderPrintPackageContract.IsKnownChannel(program.Channel) ||
                !byChannel.TryAdd(program.Channel, program))
            {
                throw new ArgumentException(
                    "Each print-package program must have a unique Y, C, M, or K channel.");
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(program.Name);
            ArgumentException.ThrowIfNullOrWhiteSpace(program.GCode);
        }

        return SenderPrintPackageContract.OrderedChannels
            .Select(channel => byChannel[channel])
            .ToArray();
    }

    private static string ComputePackageId(
        string profileId,
        SenderPackagePenChangeMode penChangeMode,
        IReadOnlyList<SenderPackageProgramUpload> orderedPrograms)
    {
        var profile = profileId.Trim();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(profile));
        hash.AppendData(Encoding.UTF8.GetBytes(
            $"\npen-change:{penChangeMode}"));
        foreach (var program in orderedPrograms)
        {
            hash.AppendData(Encoding.UTF8.GetBytes($"\n{program.Channel}:"));
            hash.AppendData(
                SHA256.HashData(Encoding.UTF8.GetBytes(program.GCode)));
        }

        var packageHash = Convert.ToHexString(hash.GetHashAndReset())
            .ToLowerInvariant();
        var profileHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(profile)))
            .ToLowerInvariant();
        return $"{packageHash[..12]}-{profileHash[..8]}";
    }

    private QueuedPrintPackage? FindExistingPackage(
        string packageId,
        string? idempotencyKeyHash)
    {
        var snapshot = _workQueueStore.GetSnapshot();
        return snapshot.Queued
            .Concat(snapshot.PastPrints.Select(item => item.Package))
            .FirstOrDefault(item =>
                string.Equals(item.Id, packageId, StringComparison.Ordinal) ||
                (!string.IsNullOrWhiteSpace(idempotencyKeyHash) &&
                 string.Equals(
                     item.IdempotencyKeyHash,
                     idempotencyKeyHash,
                     StringComparison.Ordinal)));
    }

    private async Task RollbackUploadedJobsAsync(
        IReadOnlyList<string> jobIds)
    {
        foreach (var jobId in jobIds.Reverse())
        {
            try
            {
                await _store.DeleteAsync(jobId, CancellationToken.None);
            }
            catch
            {
            }

            lock (_gate)
            {
                _jobs.Remove(jobId);
                foreach (var key in _idempotencyKeyHashes
                             .Where(pair => string.Equals(
                                 pair.Value,
                                 jobId,
                                 StringComparison.Ordinal))
                             .Select(pair => pair.Key)
                             .ToArray())
                {
                    _idempotencyKeyHashes.Remove(key);
                }
            }
        }
    }

    private void EnsureWorkQueueStartOrderLocked(string jobId)
    {
        var queued = _workQueueStore.GetSnapshot().Queued
            .OrderBy(item => item.EnqueuedAt)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        if (queued.Length == 0)
        {
            return;
        }

        var head = queued[0];
        var required = head.Programs.FirstOrDefault(program =>
            !_jobs.TryGetValue(program.JobId, out var job) ||
            job.Summary.State != SenderJobState.Completed);
        if (required is null)
        {
            throw new SenderConflictException(
                $"Work-queue package {head.Name} has no remaining program to start.");
        }

        if (!string.Equals(required.JobId, jobId, StringComparison.Ordinal))
        {
            var requestedPackage = queued.FirstOrDefault(item =>
                item.Programs.Any(program => string.Equals(
                    program.JobId,
                    jobId,
                    StringComparison.Ordinal)));
            var message = requestedPackage is null
                ? $"Work queue requires package {head.Name} to run first."
                : $"CMYK work queue order is Y → C → M → K. Start {required.Channel} ({SenderPrintPackageContract.Label(required.Channel)}) of {head.Name} before the requested program.";
            throw new SenderConflictException(message);
        }
    }

    private QueuedPrintPackage GetQueuedPackageHeadLocked(string packageId)
    {
        var queued = _workQueueStore.GetSnapshot().Queued
            .OrderBy(item => item.EnqueuedAt)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        var package = queued.FirstOrDefault(item =>
            string.Equals(item.Id, packageId, StringComparison.Ordinal));
        if (package is null)
        {
            throw new SenderNotFoundException(
                $"Queued print package {packageId} was not found.");
        }

        if (queued.Length > 0 &&
            !string.Equals(
                queued[0].Id,
                packageId,
                StringComparison.Ordinal))
        {
            throw new SenderConflictException(
                $"Work-queue package {queued[0].Name} must finish before {package.Name} can print.");
        }

        return package;
    }

    private async Task StartNextPackageProgramCoreAsync(
        QueuedPrintPackage package,
        CancellationToken cancellationToken)
    {
        PrintPackageProgramReference required;
        lock (_gate)
        {
            required = GetNextIncompleteProgramLocked(package) ??
                throw new SenderConflictException(
                    $"Work-queue package {package.Name} has no remaining program to start.");
        }

        var current = GetJob(required.JobId);
        if (current.State is SenderJobState.Uploaded or SenderJobState.Stopped)
        {
            current = await ValidateCoreAsync(
                required.JobId,
                cancellationToken);
        }

        if (current.State == SenderJobState.Validated)
        {
            current = await PreflightCoreAsync(
                required.JobId,
                cancellationToken);
        }

        if (current.State != SenderJobState.Ready)
        {
            throw new SenderConflictException(
                $"Job {current.Id} is {current.State}; {required.Channel} ({SenderPrintPackageContract.Label(required.Channel)}) must be Ready to start.");
        }

        await StartCoreAsync(required.JobId, cancellationToken);
    }

    private async Task TryAdvancePackagePrintAsync(
        string packageId,
        CancellationToken cancellationToken)
    {
        try
        {
            QueuedPrintPackage package;
            lock (_gate)
            {
                package = GetQueuedPackageHeadLocked(packageId);
            }

            await StartNextPackageProgramCoreAsync(
                package,
                cancellationToken);
            lock (_gate)
            {
                _updatedAt = DateTimeOffset.UtcNow;
                PublishEventLocked("package-print-advanced");
            }
        }
        catch (Exception exception)
        {
            lock (_gate)
            {
                _printContinuationPackages.Remove(packageId);
                _printBlockedReasons[packageId] = exception.Message;
                _updatedAt = DateTimeOffset.UtcNow;
                PublishEventLocked("package-print-blocked");
            }
        }
    }

    private PrintPackageProgramReference? GetNextIncompleteProgramLocked(
        QueuedPrintPackage package)
    {
        foreach (var reference in package.Programs)
        {
            if (!_jobs.TryGetValue(reference.JobId, out var job) ||
                job.Summary.State != SenderJobState.Completed)
            {
                return reference;
            }
        }

        return null;
    }

    private string? FindQueuedPackageIdForJobLocked(string jobId)
    {
        return _workQueueStore.GetSnapshot().Queued
            .FirstOrDefault(package => package.Programs.Any(program =>
                string.Equals(
                    program.JobId,
                    jobId,
                    StringComparison.Ordinal)))?.Id;
    }

    private void ClearPrintContinuationForJobLocked(string jobId)
    {
        var packageId = FindQueuedPackageIdForJobLocked(jobId);
        if (packageId is null)
        {
            return;
        }

        _printContinuationPackages.Remove(packageId);
        _printBlockedReasons.Remove(packageId);
        _updatedAt = DateTimeOffset.UtcNow;
    }

    private SenderWorkQueueSnapshot BuildWorkQueueSnapshotLocked()
    {
        var snapshot = _workQueueStore.GetSnapshot();
        return new SenderWorkQueueSnapshot(
            snapshot.Queued
                .OrderBy(item => item.EnqueuedAt)
                .ThenBy(item => item.Id, StringComparer.Ordinal)
                .Select(item => BuildPackageSummaryLocked(item))
                .ToArray(),
            snapshot.PastPrints
                .OrderByDescending(item => item.CompletedAt)
                .ThenByDescending(
                    item => item.Package.Id,
                    StringComparer.Ordinal)
                .Take(_workQueueStore.MaximumPastPrints)
                .Select(item => BuildPackageSummaryLocked(
                    item.Package,
                    item.CompletedAt))
                .ToArray(),
            _workQueueStore.MaximumPastPrints,
            _updatedAt);
    }

    private SenderPackageSummary BuildPackageSummaryLocked(
        QueuedPrintPackage package,
        DateTimeOffset? archivedCompletedAt = null)
    {
        var programs = package.Programs.Select(reference =>
        {
            var job = _jobs.TryGetValue(reference.JobId, out var persisted)
                ? persisted.Summary
                : null;
            return new SenderQueueProgramSummary(
                reference.Channel,
                SenderPrintPackageContract.Label(reference.Channel),
                reference.JobId,
                job?.Name ?? reference.Name,
                job?.Sha256 ?? reference.Sha256,
                job?.State ?? SenderJobState.Faulted,
                job?.StartedAt,
                job?.FinishedAt,
                job?.EstimatedDurationSeconds,
                job?.LineCount ?? 0);
        }).ToArray();
        var completedPrograms = programs.Count(program =>
            program.State == SenderJobState.Completed);
        var printBlocked = _printBlockedReasons.ContainsKey(package.Id);
        var current = programs.FirstOrDefault(program =>
            program.State != SenderJobState.Completed);
        var awaitingPenChange =
            archivedCompletedAt is null &&
            package.PenChangeMode == SenderPackagePenChangeMode.Manual &&
            completedPrograms > 0 &&
            completedPrograms < SenderPrintPackageContract.ProgramCount &&
            current?.State == SenderJobState.Uploaded &&
            !printBlocked;
        var state = completedPrograms == SenderPrintPackageContract.ProgramCount
            ? WorkQueuePackageState.Completed
            : printBlocked || programs.Any(program => program.State is
                SenderJobState.Stopped or SenderJobState.Faulted or
                SenderJobState.Interrupted)
                ? WorkQueuePackageState.Blocked
                : awaitingPenChange
                    ? WorkQueuePackageState.AwaitingPenChange
                : completedPrograms > 0 || programs.Any(program =>
                    program.State != SenderJobState.Uploaded)
                    ? WorkQueuePackageState.InProgress
                    : WorkQueuePackageState.Queued;
        var startedAt = programs
            .Where(program => program.StartedAt is not null)
            .Select(program => program.StartedAt)
            .DefaultIfEmpty(null)
            .Min();
        var completedAt = state == WorkQueuePackageState.Completed
            ? archivedCompletedAt ??
              programs
                  .Where(program => program.FinishedAt is not null)
                  .Select(program => program.FinishedAt)
                  .DefaultIfEmpty(package.EnqueuedAt)
                  .Max()
            : null;
        var updatedAt = package.EnqueuedAt;
        foreach (var reference in package.Programs)
        {
            if (_jobs.TryGetValue(reference.JobId, out var persisted) &&
                persisted.Summary.UpdatedAt > updatedAt)
            {
                updatedAt = persisted.Summary.UpdatedAt;
            }
        }

        return new SenderPackageSummary(
            package.Id,
            package.Name,
            package.ProfileId,
            package.ManifestName,
            state,
            SenderPrintPackageContract.OrderedChannels.ToArray(),
            programs,
            current?.Channel,
            current?.JobId,
            completedPrograms,
            SenderPrintPackageContract.ProgramCount,
            package.EnqueuedAt,
            updatedAt,
            startedAt,
            completedAt,
            archivedCompletedAt is null &&
                _printContinuationPackages.Contains(package.Id),
            archivedCompletedAt is null
                ? _printBlockedReasons.GetValueOrDefault(package.Id)
                : null,
            package.ReprintOfPackageId,
            package.PenChangeMode);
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
