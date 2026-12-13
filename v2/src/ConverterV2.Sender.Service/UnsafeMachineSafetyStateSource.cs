using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Service;

public sealed class UnsafeMachineSafetyStateSource : IMachineSafetyStateSource
{
    public ValueTask<MachineSafetySnapshot> ReadSnapshotAsync(
        SenderJobSummary job,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(
            new MachineSafetySnapshot(
                ControllerConnected: false,
                ControllerStateFresh: false,
                ControllerState: SenderControllerState.Disconnected,
                Homed: false,
                Registered: false,
                PenClear: false,
                ActiveProfileId: null,
                LoadedPlanSha256: null,
                LoadedPlanRevision: null,
                ObservedAt: DateTimeOffset.UtcNow,
                BlockingReasons:
                new[]
                {
                    "Real controller ownership and safe-state acknowledgements are not implemented."
                }));
    }
}
