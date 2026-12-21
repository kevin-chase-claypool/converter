namespace ConverterV2.Sender.Core;

public sealed record MachineSafetySnapshot(
    bool ControllerConnected,
    bool ControllerStateFresh,
    SenderControllerState ControllerState,
    bool Homed,
    bool Registered,
    bool PenClear,
    bool Parked,
    string? ActiveProfileId,
    string? LoadedPlanSha256,
    long? LoadedPlanRevision,
    DateTimeOffset ObservedAt,
    IReadOnlyList<string> BlockingReasons);

public interface IMachineSafetyStateSource
{
    ValueTask<MachineSafetySnapshot> ReadSnapshotAsync(
        SenderJobSummary job,
        CancellationToken cancellationToken);
}

public static class MachineSafetyGate
{
    public static IReadOnlyList<string> Evaluate(
        SenderJobSummary job,
        MachineSafetySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(snapshot);
        var reasons = new List<string>();
        if (!snapshot.ControllerConnected)
        {
            reasons.Add("Controller is not connected.");
        }

        if (!snapshot.ControllerStateFresh)
        {
            reasons.Add("Controller state is stale.");
        }

        if (snapshot.ControllerState != SenderControllerState.Idle)
        {
            reasons.Add(
                $"Controller state is {snapshot.ControllerState}, not Idle.");
        }

        if (!snapshot.Homed)
        {
            reasons.Add("Machine home is not confirmed.");
        }

        if (!snapshot.Registered)
        {
            reasons.Add("P100 frame registration is not confirmed.");
        }

        if (!snapshot.PenClear)
        {
            reasons.Add("Pen-clear state is not confirmed.");
        }

        if (!snapshot.Parked)
        {
            reasons.Add("Post-clear park position is not confirmed.");
        }

        if (!string.Equals(
                snapshot.ActiveProfileId,
                job.ProfileId,
                StringComparison.Ordinal))
        {
            reasons.Add("Active profile does not match the job.");
        }

        if (!string.Equals(
                snapshot.LoadedPlanSha256,
                job.Sha256,
                StringComparison.Ordinal))
        {
            reasons.Add("Loaded plan hash does not match the job.");
        }

        if (snapshot.LoadedPlanRevision != job.Revision)
        {
            reasons.Add("Loaded plan revision does not match the job.");
        }

        foreach (var reason in snapshot.BlockingReasons)
        {
            if (!string.IsNullOrWhiteSpace(reason))
            {
                reasons.Add(reason);
            }
        }

        return reasons;
    }
}
