namespace ConverterV2.Sender.Core;

public enum SenderControllerState
{
    Disconnected,
    Idle,
    Run,
    Hold,
    Alarm
}

public enum SenderJobState
{
    Uploaded,
    Validated,
    Ready,
    Starting,
    Running,
    Held,
    Interrupted,
    Completed,
    Stopped,
    Faulted
}

public sealed record SenderJobSummary(
    string Id,
    string Name,
    string ProfileId,
    string Sha256,
    int LineCount,
    long SizeBytes,
    SenderJobState State,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Revision = 1);

public sealed record SenderJob(
    string GCode,
    SenderJobSummary Summary);

public sealed record SenderStatusSnapshot(
    string ServiceMode,
    bool HasHardwareAuthority,
    SenderControllerState ControllerState,
    string? ActiveJobId,
    DateTimeOffset UpdatedAt);

public sealed record JobUploadRequest(
    string Name,
    string ProfileId,
    string GCode,
    string? IdempotencyKey = null);

public sealed record SenderInitializationResult(
    int LoadedJobs,
    int InterruptedJobs,
    IReadOnlyList<string> QuarantinedJobIds);

public sealed class SenderConflictException(string message) : Exception(message);

public sealed class SenderNotFoundException(string message) : Exception(message);

public sealed class SenderStorageException(string message) : Exception(message);

public sealed class SenderLeaseException(string message) : Exception(message);

public sealed class SenderSafetyBlockedException : Exception
{
    public SenderSafetyBlockedException(IReadOnlyList<string> reasons)
        : base($"Safety preflight failed: {string.Join("; ", reasons)}")
    {
        Reasons = reasons;
    }

    public IReadOnlyList<string> Reasons { get; }
}
