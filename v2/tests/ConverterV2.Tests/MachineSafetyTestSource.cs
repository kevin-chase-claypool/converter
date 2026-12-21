using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

internal sealed class MachineSafetyTestSource : IMachineSafetyStateSource
{
    public bool IsSafe { get; set; } = true;

    public SenderControllerState ControllerState { get; set; } =
        SenderControllerState.Idle;

    public bool ControllerConnected { get; set; } = true;

    public bool ControllerStateFresh { get; set; } = true;

    public bool Homed { get; set; } = true;

    public bool Registered { get; set; } = true;

    public bool PenClear { get; set; } = true;

    public bool Parked { get; set; } = true;

    public string? BlockingReason { get; set; }

    public ValueTask<MachineSafetySnapshot> ReadSnapshotAsync(
        SenderJobSummary job,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var safe = IsSafe;
        return ValueTask.FromResult(
            new MachineSafetySnapshot(
                ControllerConnected: safe && ControllerConnected,
                ControllerStateFresh: safe && ControllerStateFresh,
                ControllerState: ControllerState,
                Homed: safe && Homed,
                Registered: safe && Registered,
                PenClear: safe && PenClear,
                Parked: safe && Parked,
                ActiveProfileId: job.ProfileId,
                LoadedPlanSha256: job.Sha256,
                LoadedPlanRevision: job.Revision,
                ObservedAt: DateTimeOffset.UtcNow,
                BlockingReasons: string.IsNullOrWhiteSpace(BlockingReason)
                    ? Array.Empty<string>()
                    : new[] { BlockingReason }));
    }
}
