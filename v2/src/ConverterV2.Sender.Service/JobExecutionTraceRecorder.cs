using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Service;

public sealed class JobExecutionTraceRecorderOptions
{
    public const string SectionName = "Sender:ExecutionTrace";

    public bool Enabled { get; set; } = true;

    public int PollIntervalMs { get; set; } = 50;

    public int MaximumSamples { get; set; } = 100_000;

    public int CheckpointIntervalSamples { get; set; } = 500;

    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(PollIntervalMs, 10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(PollIntervalMs, 1_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumSamples, 100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MaximumSamples, 500_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            CheckpointIntervalSamples,
            10);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            CheckpointIntervalSamples,
            MaximumSamples);
    }
}

public sealed class JobExecutionTraceRecorder : BackgroundService
{
    private readonly SenderSupervisor _supervisor;
    private readonly ControllerProbeMonitor _controllerProbe;
    private readonly GrblHalProbeOptions _controllerProbeOptions;
    private readonly IJobExecutionTraceStore _store;
    private readonly JobExecutionTraceRecorderOptions _options;
    private readonly ILogger<JobExecutionTraceRecorder> _logger;
    private JobExecutionTraceAccumulator? _active;
    private string? _activeJobId;
    private int _lastCheckpointSampleCount;
    private string? _lastSavedSha256;

    public JobExecutionTraceRecorder(
        SenderSupervisor supervisor,
        ControllerProbeMonitor controllerProbe,
        GrblHalProbeOptions controllerProbeOptions,
        IJobExecutionTraceStore store,
        JobExecutionTraceRecorderOptions options,
        ILogger<JobExecutionTraceRecorder> logger)
    {
        _supervisor = supervisor ?? throw new ArgumentNullException(nameof(supervisor));
        _controllerProbe =
            controllerProbe ?? throw new ArgumentNullException(nameof(controllerProbe));
        _controllerProbeOptions =
            controllerProbeOptions ??
            throw new ArgumentNullException(nameof(controllerProbeOptions));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options.Validate();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation(
                "Sender execution-trace recording is disabled by configuration.");
            return;
        }

        await RecoverUnfinalizedTracesAsync(stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CaptureOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (
                stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Sender execution-trace capture iteration failed; recording will continue.");
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromMilliseconds(_options.PollIntervalMs),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (
                stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    public async Task CaptureOnceAsync(
        CancellationToken cancellationToken,
        DateTimeOffset? now = null)
    {
        var timestamp = now ?? DateTimeOffset.UtcNow;
        var status = _supervisor.GetStatus();
        SenderJobSummary? activeJob = null;
        if (!string.IsNullOrWhiteSpace(status.ActiveJobId))
        {
            activeJob = _supervisor.GetJob(status.ActiveJobId);
            if (_active is null ||
                !string.Equals(
                    _activeJobId,
                    activeJob.Id,
                    StringComparison.Ordinal))
            {
                if (_active is not null && _activeJobId is not null)
                {
                    await FinalizeCurrentAsync(
                        _activeJobId,
                        cancellationToken,
                        timestamp);
                }

                _active = new JobExecutionTraceAccumulator(
                    activeJob,
                    _options.MaximumSamples,
                    activeJob.StartedAt ?? timestamp,
                    _options.PollIntervalMs,
                    _controllerProbeOptions.PollIntervalMs);
                _activeJobId = activeJob.Id;
                _lastCheckpointSampleCount = 0;
                _lastSavedSha256 = null;
            }
        }

        if (_active is not null && activeJob is not null)
        {
            var probe = _controllerProbe.GetSnapshot();
            if (_active.Append(probe, activeJob, timestamp))
            {
                var sampleCount = _active
                    .Snapshot(activeJob)
                    .Samples
                    .Count;
                if (_lastSavedSha256 is null ||
                    sampleCount - _lastCheckpointSampleCount >=
                    _options.CheckpointIntervalSamples)
                {
                    await SaveCheckpointAsync(activeJob, cancellationToken);
                }
            }

            if (activeJob.State is
                SenderJobState.Interrupted or
                SenderJobState.Completed or
                SenderJobState.Stopped or
                SenderJobState.Faulted)
            {
                await FinalizeCurrentAsync(
                    activeJob.Id,
                    cancellationToken,
                    timestamp);
            }

            return;
        }

        if (_active is not null && _activeJobId is not null)
        {
            await FinalizeCurrentAsync(
                _activeJobId,
                cancellationToken,
                timestamp);
        }
    }

    private async Task SaveCheckpointAsync(
        SenderJobSummary job,
        CancellationToken cancellationToken)
    {
        if (_active is null)
        {
            return;
        }

        var artifact = _active.Snapshot(job, finalized: false);
        var stored = JobExecutionTraceCodec.Seal(artifact);
        if (string.Equals(
                stored.Sha256,
                _lastSavedSha256,
                StringComparison.Ordinal))
        {
            return;
        }

        await _store.SaveAsync(stored, cancellationToken);
        _lastSavedSha256 = stored.Sha256;
        _lastCheckpointSampleCount = artifact.Samples.Count;
    }

    private async Task FinalizeCurrentAsync(
        string jobId,
        CancellationToken cancellationToken,
        DateTimeOffset timestamp)
    {
        if (_active is null ||
            !string.Equals(_activeJobId, jobId, StringComparison.Ordinal))
        {
            return;
        }

        SenderJobSummary finalJob;
        try
        {
            finalJob = _supervisor.GetJob(jobId);
        }
        catch (SenderNotFoundException)
        {
            finalJob = new SenderJobSummary(
                jobId,
                "unknown",
                "unknown",
                "",
                0,
                0,
                SenderJobState.Faulted,
                timestamp,
                timestamp,
                Revision: 1,
                StartedAt: timestamp,
                FinishedAt: timestamp);
        }

        var finalizedAt =
            finalJob.FinishedAt is not null && finalJob.FinishedAt > timestamp
                ? finalJob.FinishedAt.Value
                : timestamp;
        var normalizedFinalJob = finalJob with { FinishedAt = finalizedAt };
        // ActiveJobId can clear before the final status is published.  Append
        // an explicit terminal-state sample so the trace includes the final
        // controller pose rather than ending at the last Running report.
        _active.Append(
            _controllerProbe.GetSnapshot(),
            normalizedFinalJob,
            finalizedAt);
        var artifact = _active.Snapshot(
            normalizedFinalJob,
            finalized: true,
            finalizedAt);
        var stored = JobExecutionTraceCodec.Seal(artifact);
        await _store.SaveAsync(stored, cancellationToken);
        _logger.LogInformation(
            "Finalized execution trace for job {JobId}: {SampleCount} sample(s), {DroppedCount} dropped, final state {FinalState}.",
            artifact.JobId,
            artifact.Samples.Count,
            artifact.DroppedSamples,
            artifact.FinalJobState);
        _active = null;
        _activeJobId = null;
        _lastCheckpointSampleCount = 0;
        _lastSavedSha256 = null;
    }

    private async Task RecoverUnfinalizedTracesAsync(
        CancellationToken cancellationToken)
    {
        var pending = await _store.LoadUnfinalizedAsync(cancellationToken);
        foreach (var trace in pending)
        {
            SenderJobSummary? job;
            try
            {
                job = _supervisor.GetJob(trace.Artifact.JobId);
            }
            catch (SenderNotFoundException)
            {
                job = null;
            }

            var now = DateTimeOffset.UtcNow;
            var finalState = job?.State ??
                             trace.Artifact.FinalJobState ??
                             SenderJobState.Interrupted;
            var artifact = trace.Artifact with
            {
                Finalized = true,
                FinalJobState = finalState,
                FinishedAt = trace.Artifact.FinishedAt ??
                             job?.FinishedAt ??
                             now,
                JobRevisionAtFinish = job?.Revision ??
                                      trace.Artifact.JobRevisionAtFinish
            };
            await _store.SaveAsync(
                JobExecutionTraceCodec.Seal(artifact),
                cancellationToken);
        }
    }
}
