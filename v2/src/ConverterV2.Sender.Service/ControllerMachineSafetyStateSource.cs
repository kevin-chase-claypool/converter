using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Service;

public sealed class ControllerMachineSafetyStateSource :
    IMachineSafetyStateSource
{
    private readonly IControllerTransport _transport;
    private readonly IJobStore _store;
    private readonly ControllerSafetyOptions _options;

    public ControllerMachineSafetyStateSource(
        IControllerTransport transport,
        IJobStore store,
        ControllerSafetyOptions options)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? throw new ArgumentNullException(nameof(options));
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
        var reasons = new List<string>();
        var homed = HasEvidence(
            evidence.Homed,
            "Machine home is not confirmed.",
            reasons);
        var registered = HasEvidence(
            evidence.Registered,
            "P100 registration is not confirmed.",
            reasons);
        var penClear = HasEvidence(
            evidence.PenClear,
            "Pen-clear state is not confirmed.",
            reasons);
        var parked = evidence.Parked;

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
            ObservedAt: DateTimeOffset.UtcNow,
            BlockingReasons: reasons);
    }

    private static bool HasEvidence(
        bool confirmed,
        string missingReason,
        ICollection<string>? reasons)
    {
        if (!confirmed)
        {
            reasons?.Add(missingReason);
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
