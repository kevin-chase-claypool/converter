namespace ConverterV2.Sender.Core;

public enum ControllerCommissioningAction
{
    HomeAndRegister,
    PenUpAndPark
}

public sealed record ControllerObservationSnapshot(
    bool Connected,
    bool Fresh,
    SenderControllerState State,
    GrblHalMachinePosition? MachinePosition,
    string? InputPinFlags,
    DateTimeOffset ObservedAt,
    string ExpectedAssertedInputPinFlags = "");

public sealed record ControllerSafetyEvidenceSnapshot(
    bool Homed,
    bool Registered,
    bool PenClear,
    bool Parked,
    DateTimeOffset? HomedObservedAt,
    DateTimeOffset? RegisteredObservedAt,
    DateTimeOffset? PenClearObservedAt,
    DateTimeOffset? ParkedObservedAt);

public sealed record ControllerCommissioningResult(
    ControllerCommissioningAction Action,
    string Command,
    SenderControllerState ControllerState,
    DateTimeOffset ObservedAt,
    IReadOnlyList<string> Responses);

public interface IControllerObservationSource
{
    ControllerObservationSnapshot GetObservation();
}

public interface IControllerSafetyEvidenceSource
{
    ControllerSafetyEvidenceSnapshot GetSafetyEvidence();
}

public interface IControllerCommissioningTransport
{
    Task<ControllerCommissioningResult> HomeAndRegisterAsync(
        CancellationToken cancellationToken);

    Task<ControllerCommissioningResult> PenUpAndParkAsync(
        CancellationToken cancellationToken);
}
