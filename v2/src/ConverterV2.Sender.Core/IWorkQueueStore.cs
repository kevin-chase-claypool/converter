namespace ConverterV2.Sender.Core;

public sealed record PrintPackageProgramReference(
    string Channel,
    string JobId,
    string Name,
    string Sha256);

public sealed record QueuedPrintPackage(
    string Id,
    string Name,
    string ProfileId,
    string ManifestName,
    string? IdempotencyKeyHash,
    IReadOnlyList<PrintPackageProgramReference> Programs,
    DateTimeOffset EnqueuedAt,
    string? ReprintOfPackageId = null,
    SenderPackagePenChangeMode PenChangeMode =
        SenderPackagePenChangeMode.Automatic);

public sealed record CompletedPrintPackage(
    QueuedPrintPackage Package,
    DateTimeOffset CompletedAt);

public sealed record WorkQueueStoreSnapshot(
    IReadOnlyList<QueuedPrintPackage> Queued,
    IReadOnlyList<CompletedPrintPackage> PastPrints);

public interface IWorkQueueStore
{
    int MaximumPastPrints { get; }

    Task InitializeAsync(CancellationToken cancellationToken);

    Task<WorkQueueStoreSnapshot> LoadAsync(CancellationToken cancellationToken);

    Task<QueuedPrintPackage> EnqueueAsync(
        QueuedPrintPackage package,
        CancellationToken cancellationToken);

    Task<CompletedPrintPackage?> CompleteAsync(
        string packageId,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken);

    WorkQueueStoreSnapshot GetSnapshot();
}
