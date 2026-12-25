namespace ConverterV2.Sender.Core;

public sealed class JobExecutionTraceAccumulator
{
    private readonly object _gate = new();
    private readonly List<JobExecutionTraceSample> _samples = [];
    private readonly SenderJobSummary _job;
    private readonly DateTimeOffset _startedAt;
    private readonly int _recorderPollIntervalMs;
    private readonly int _controllerProbePollIntervalMs;
    private readonly int _maximumSamples;
    private long _nextSequence = 1;
    private long _droppedSamples;
    private string? _lastFingerprint;

    public JobExecutionTraceAccumulator(
        SenderJobSummary job,
        int maximumSamples,
        DateTimeOffset? startedAt = null,
        int recorderPollIntervalMs = 50,
        int controllerProbePollIntervalMs = 500)
    {
        _job = job ?? throw new ArgumentNullException(nameof(job));
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumSamples, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(recorderPollIntervalMs, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            controllerProbePollIntervalMs,
            1);
        _maximumSamples = maximumSamples;
        _recorderPollIntervalMs = recorderPollIntervalMs;
        _controllerProbePollIntervalMs = controllerProbePollIntervalMs;
        _startedAt = startedAt ?? job.StartedAt ?? DateTimeOffset.UtcNow;
    }

    public bool Append(
        ControllerProbeSnapshot probe,
        SenderJobSummary observedJob,
        DateTimeOffset? capturedAt = null)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(observedJob);
        if (!string.Equals(observedJob.Id, _job.Id, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Observed job does not match the trace job.",
                nameof(observedJob));
        }

        var fingerprint = CreateFingerprint(probe, observedJob.State);
        lock (_gate)
        {
            if (string.Equals(
                    fingerprint,
                    _lastFingerprint,
                    StringComparison.Ordinal))
            {
                return false;
            }

            if (_samples.Count >= _maximumSamples)
            {
                _droppedSamples++;
                _lastFingerprint = fingerprint;
                return false;
            }

            var timestamp = capturedAt ?? DateTimeOffset.UtcNow;
            if (_samples.Count > 0 &&
                timestamp < _samples[^1].CapturedAt)
            {
                timestamp = _samples[^1].CapturedAt;
            }

            _samples.Add(CreateSample(probe, observedJob.State, timestamp));
            _lastFingerprint = fingerprint;
            return true;
        }
    }

    public JobExecutionTraceArtifact Snapshot(
        SenderJobSummary? currentJob = null,
        bool finalized = false,
        DateTimeOffset? now = null)
    {
        lock (_gate)
        {
            var finishedAt = finalized
                ? currentJob?.FinishedAt ?? now ?? DateTimeOffset.UtcNow
                : currentJob?.FinishedAt;
            return new JobExecutionTraceArtifact(
                JobExecutionTraceSchema.Name,
                _job.Id,
                _job.Sha256,
                _job.ProfileId,
                _job.Revision,
                currentJob?.Revision,
                _startedAt,
                finishedAt,
                finalized ? currentJob?.State : null,
                "sender-controller-probe",
                _recorderPollIntervalMs,
                _controllerProbePollIntervalMs,
                _maximumSamples,
                _droppedSamples > 0,
                _droppedSamples,
                finalized,
                new JobExecutionTraceAuthority(),
                _samples.ToArray());
        }
    }

    private JobExecutionTraceSample CreateSample(
        ControllerProbeSnapshot probe,
        SenderJobState state,
        DateTimeOffset capturedAt)
    {
        return new JobExecutionTraceSample(
            _nextSequence++,
            capturedAt,
            probe.LastStatusAt,
            probe.IsFresh,
            probe.ConnectionState,
            probe.ControllerState,
            probe.RawControllerState,
            Clone(probe.MachinePosition),
            Clone(probe.WorkCoordinateOffset),
            Clone(probe.WorkPosition),
            state,
            probe.ActiveJobProgressPercent,
            probe.ActiveJobCompletedCommands,
            probe.ActiveJobTotalCommands,
            probe.ActiveJobCommandIndex,
            probe.ActiveJobCommandKind,
            probe.ActiveJobStreamPhase,
            probe.ActiveJobToolState,
            probe.ActiveJobPauseAfterStrokePending,
            probe.ActiveJobPausedAfterStroke,
            probe.ActiveOperation);
    }

    private static GrblHalMachinePosition? Clone(GrblHalMachinePosition? position)
    {
        return position is null
            ? null
            : new GrblHalMachinePosition(
                position.X,
                position.Y,
                position.Z,
                position.A,
                position.B);
    }

    private static string CreateFingerprint(
        ControllerProbeSnapshot probe,
        SenderJobState state)
    {
        return string.Join(
            '|',
            probe.ConnectionState,
            probe.IsFresh,
            probe.ControllerState,
            probe.RawControllerState ?? "",
            Position(probe.MachinePosition),
            Position(probe.WorkPosition),
            Position(probe.WorkCoordinateOffset),
            probe.LastStatusAt?.UtcTicks,
            probe.ActiveJobProgressPercent,
            probe.ActiveJobCompletedCommands,
            probe.ActiveJobTotalCommands,
            probe.ActiveJobCommandIndex,
            probe.ActiveJobCommandKind,
            probe.ActiveJobStreamPhase,
            probe.ActiveJobToolState,
            probe.ActiveJobPauseAfterStrokePending,
            probe.ActiveJobPausedAfterStroke,
            state);
    }

    private static string Position(GrblHalMachinePosition? position)
    {
        return position is null
            ? ""
            : FormattableString.Invariant(
                $"{position.X:R},{position.Y:R},{position.Z:R},{position.A:R},{position.B:R}");
    }
}
