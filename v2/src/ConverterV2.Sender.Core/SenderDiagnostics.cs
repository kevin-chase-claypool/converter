namespace ConverterV2.Sender.Core;

public enum SenderJobIntegrityStatus
{
    Valid,
    ManifestMissing,
    ProgramMissing,
    ManifestInvalid,
    IdentityMismatch,
    SizeMismatch,
    HashMismatch,
    ReadError
}

public sealed record SenderJobIntegrityEntry(
    string JobId,
    string? Name,
    SenderJobState? State,
    bool ManifestPresent,
    bool ProgramPresent,
    bool ManifestValid,
    string? ExpectedSha256,
    string? ActualSha256,
    long? ExpectedSizeBytes,
    long? ActualSizeBytes,
    SenderJobIntegrityStatus Status,
    string? Issue);

public sealed record SenderStorageDiagnostics(
    string StateDirectory,
    int JobCount,
    long StoredBytes,
    int? MaximumJobs,
    long? MaximumStorageBytes,
    int QuarantineEntryCount,
    long QuarantineBytes,
    long? FilesystemAvailableBytes,
    DateTimeOffset CheckedAt);

public sealed record SenderStorageInspection(
    string StateDirectory,
    IReadOnlyList<SenderJobIntegrityEntry> Entries,
    bool AllValid,
    DateTimeOffset CheckedAt);

public sealed record SenderRuntimeDiagnostics(
    string BuildId,
    int ProcessId,
    DateTimeOffset StartedAt,
    double UptimeSeconds,
    string OperatingSystem,
    string RuntimeVersion,
    string ProcessArchitecture);

public sealed record SenderConfigurationDiagnostics(
    string ServiceUrl,
    string StateDirectory,
    int MaximumJobBytes,
    int MaximumPersistedJobs,
    long MaximumPersistedStorageBytes,
    int OwnerLeaseTtlSeconds,
    bool ControllerProbeEnabled,
    string ControllerProbeEndpoint);

public sealed record SenderDiagnosticsSnapshot(
    DateTimeOffset GeneratedAt,
    string ServiceMode,
    bool HasHardwareAuthority,
    SenderControllerState ControllerState,
    string? ActiveJobId,
    SenderMonitorSnapshot Monitor,
    ControllerProbeSnapshot ControllerProbe,
    OwnerLeaseSnapshot? OwnerLease,
    SenderStorageDiagnostics Storage,
    SenderRuntimeDiagnostics Runtime,
    SenderConfigurationDiagnostics Configuration,
    IReadOnlyList<SenderJobSummary> Jobs);
