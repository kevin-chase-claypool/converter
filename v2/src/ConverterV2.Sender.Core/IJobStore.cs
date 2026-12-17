namespace ConverterV2.Sender.Core;

public sealed record PersistedSenderJob(
    SenderJobSummary Summary,
    string? IdempotencyKeyHash);

public sealed record JobStoreLoadResult(
    IReadOnlyList<PersistedSenderJob> Jobs,
    IReadOnlyList<string> QuarantinedJobIds);

public interface IJobStore
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<JobStoreLoadResult> LoadAsync(CancellationToken cancellationToken);

    Task<PersistedSenderJob> CreateAsync(
        SenderJobSummary summary,
        byte[] program,
        string? idempotencyKeyHash,
        CancellationToken cancellationToken);

    Task UpdateAsync(
        PersistedSenderJob job,
        CancellationToken cancellationToken);

    Task DeleteAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<string> ReadProgramAsync(
        string jobId,
        string expectedSha256,
        CancellationToken cancellationToken);

    Task<SenderStorageDiagnostics> GetDiagnosticsAsync(
        CancellationToken cancellationToken);

    Task<SenderStorageInspection> InspectAsync(
        CancellationToken cancellationToken);
}
