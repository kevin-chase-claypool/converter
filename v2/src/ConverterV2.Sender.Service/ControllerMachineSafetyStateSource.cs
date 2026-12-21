using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Service;

public sealed class ControllerMachineSafetyStateSource :
    IMachineSafetyStateSource
{
    private readonly IControllerTransport _transport;
    private readonly IJobStore _store;
    private readonly ControllerSafetyOptions _options;
    private readonly TimeProvider _timeProvider;

    public ControllerMachineSafetyStateSource(
        IControllerTransport transport,
        IJobStore store,
        ControllerSafetyOptions options,
        TimeProvider? timeProvider = null)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _options.Validate();
    }

    public async ValueTask<MachineSafetySnapshot> ReadSnapshotAsync(
        SenderJobSummary job,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();

        if (_transport is not IControllerObservationSource observationSource ||
            _transport is not IControllerSafetyEvidenceSource evidenceSource)
        {
            return CreateUnavailableSnapshot(
                "The selected controller transport cannot provide authoritative safety evidence.");
        }

        var observation = observationSource.GetObservation();
        var evidence = evidenceSource.GetSafetyEvidence();
        var now = _timeProvider.GetUtcNow();
        var reasons = new List<string>();
        var maximumAge = TimeSpan.FromMilliseconds(
            _options.EvidenceMaxAgeMs);

        var homed = HasFreshEvidence(
            evidence.Homed,
            evidence.HomedObservedAt,
            now,
            maximumAge,
            "Machine home evidence is stale.",
            reasons);
        var registered = HasFreshEvidence(
            evidence.Registered,
            evidence.RegisteredObservedAt,
            now,
            maximumAge,
            "P100 registration evidence is stale.",
            reasons);
        var penClear = HasFreshEvidence(
            evidence.PenClear,
            evidence.PenClearObservedAt,
            now,
            maximumAge,
            "Pen-clear evidence is stale.",
            reasons);
        var parked = HasFreshEvidence(
            evidence.Parked,
            evidence.ParkedObservedAt,
            now,
            maximumAge,
            "Park evidence is stale.",
            reasons);

        var activeProfile = string.IsNullOrWhiteSpace(
            _options.ActiveProfileId)
                ? null
                : _options.ActiveProfileId.Trim();
        if (activeProfile is null)
        {
            reasons.Add("No active machine profile is configured.");
        }

        var inputBaseline = ControllerInputFlags.Evaluate(
            observation.InputPinFlags,
            observation.ExpectedAssertedInputPinFlags);
        if (!inputBaseline.MatchesExactly)
        {
            reasons.Add(
                $"Controller asserted-input baseline mismatch: observed Pn:{inputBaseline.ObservedNonProbeFlags} (probe P excluded), expected exact baseline '{inputBaseline.ExpectedNonProbeFlags}'. Explain the input state and update the verified baseline before motion.");
        }

        string? verifiedPlanSha256 = null;
        long? verifiedPlanRevision = null;
        try
        {
            await _store.ReadProgramAsync(
                job.Id,
                job.Sha256,
                cancellationToken).ConfigureAwait(false);
            verifiedPlanSha256 = job.Sha256;
            verifiedPlanRevision = job.Revision;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            reasons.Add(
                $"Stored plan verification failed: {exception.Message}");
        }

        return new MachineSafetySnapshot(
            ControllerConnected: observation.Connected,
            ControllerStateFresh: observation.Fresh,
            ControllerState: observation.State,
            Homed: homed,
            Registered: registered,
            PenClear: penClear,
            Parked: parked,
            ActiveProfileId: activeProfile,
            LoadedPlanSha256: verifiedPlanSha256,
            LoadedPlanRevision: verifiedPlanRevision,
            ObservedAt: now,
            BlockingReasons: reasons);
    }

    private static bool HasFreshEvidence(
        bool confirmed,
        DateTimeOffset? observedAt,
        DateTimeOffset now,
        TimeSpan maximumAge,
        string staleReason,
        ICollection<string> reasons)
    {
        if (!confirmed || observedAt is null)
        {
            return false;
        }

        var age = now - observedAt.Value;
        if (age < TimeSpan.Zero || age > maximumAge)
        {
            reasons.Add(staleReason);
            return false;
        }

        return true;
    }

    private static MachineSafetySnapshot CreateUnavailableSnapshot(
        string reason)
    {
        return new MachineSafetySnapshot(
            ControllerConnected: false,
            ControllerStateFresh: false,
            ControllerState: SenderControllerState.Disconnected,
            Homed: false,
            Registered: false,
            PenClear: false,
            Parked: false,
            ActiveProfileId: null,
            LoadedPlanSha256: null,
            LoadedPlanRevision: null,
            ObservedAt: DateTimeOffset.UtcNow,
            BlockingReasons: [reason]);
    }
}
