namespace ConverterV2.Sender.Core;

public enum GrblHalControllerState
{
    Unknown,
    Idle,
    Run,
    Hold,
    Jog,
    Alarm,
    Door,
    Check,
    Home,
    Sleep,
    Tool
}

public enum ControllerToolState
{
    Unknown,
    Clear,
    Engaging,
    Engaged,
    Clearing
}

public enum ControllerJobStreamPhase
{
    Unknown,
    Queued,
    Streaming,
    Holding,
    Draining,
    Completed,
    Stopped,
    Faulted
}

public enum ControllerJobCommandKind
{
    Unknown,
    Other,
    Tool,
    Dwell,
    Travel,
    Draw
}

public sealed record ControllerCommandPhaseTelemetry(
    ControllerJobCommandKind Kind,
    long TotalCommands,
    long CompletedCommands,
    long SampleCount,
    double? AverageAcknowledgementMs);

public enum ControllerProbeConnectionState
{
    Disabled,
    Connecting,
    Connected,
    Stale,
    Disconnected
}

public sealed record GrblHalMachinePosition(
    double? X = null,
    double? Y = null,
    double? Z = null,
    double? A = null,
    double? B = null);

public sealed record GrblHalStatusReport(
    GrblHalControllerState State,
    string RawState,
    GrblHalMachinePosition? MachinePosition,
    string Raw,
    int? FeedOverridePercent = null,
    string? InputPinFlags = null,
    GrblHalMachinePosition? WorkCoordinateOffset = null,
    GrblHalMachinePosition? WorkPosition = null);

public sealed record ControllerProbeSnapshot(
    string Mode,
    bool Enabled,
    ControllerProbeConnectionState ConnectionState,
    string Endpoint,
    string? Banner,
    GrblHalControllerState ControllerState,
    string? RawControllerState,
    GrblHalMachinePosition? MachinePosition,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? LastStatusAt,
    bool IsFresh,
    string? LastError,
    string? ActiveOperation = null,
    DateTimeOffset? OperationStartedAt = null,
    GrblHalMachinePosition? WorkCoordinateOffset = null,
    GrblHalMachinePosition? WorkPosition = null,
    int? ActiveJobProgressPercent = null,
    long? ActiveJobCompletedCommands = null,
    long? ActiveJobTotalCommands = null,
    ControllerToolState? ActiveJobToolState = null,
    ControllerJobStreamPhase? ActiveJobStreamPhase = null,
    long? ActiveJobCommandIndex = null,
    ControllerJobCommandKind? ActiveJobCommandKind = null,
    DateTimeOffset? ActiveJobPhaseStartedAt = null,
    double? ActiveJobCommandsPerSecond = null,
    double? ActiveJobAcknowledgementLatencyMs = null,
    ControllerSafetyEvidenceSnapshot? CommissioningEvidence = null,
    IReadOnlyList<ControllerCommandPhaseTelemetry>? ActiveJobCommandPhases = null,
    bool ActiveJobPauseAfterStrokePending = false,
    bool ActiveJobPausedAfterStroke = false);

public sealed class GrblHalProtocolException(string message) : Exception(message);
