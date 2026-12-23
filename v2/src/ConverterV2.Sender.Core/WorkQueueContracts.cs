namespace ConverterV2.Sender.Core;

public static class SenderPrintPackageContract
{
    public const int ProgramCount = 4;
    public const int MaximumPastPrints = 10;

    public static IReadOnlyList<string> OrderedChannels { get; } =
        ["Y", "C", "M", "K"];

    public static IReadOnlyDictionary<string, string> ChannelLabels { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Y"] = "Yellow",
            ["C"] = "Cyan",
            ["M"] = "Magenta",
            ["K"] = "Black"
        };

    public static bool IsKnownChannel(string? channel)
    {
        return channel is not null && ChannelLabels.ContainsKey(channel);
    }

    public static string Label(string channel)
    {
        return ChannelLabels.TryGetValue(channel, out var label)
            ? label
            : throw new ArgumentOutOfRangeException(
                nameof(channel),
                channel,
                "Unknown CMYK print-package channel.");
    }
}

public sealed record SenderPackageProgramUpload(
    string Channel,
    string Name,
    string GCode,
    int? EstimatedDurationSeconds = null);

public sealed record SenderPackageUploadRequest(
    string Name,
    string ProfileId,
    string ManifestName,
    IReadOnlyList<SenderPackageProgramUpload> Programs,
    string? IdempotencyKey = null,
    SenderPackagePenChangeMode PenChangeMode =
        SenderPackagePenChangeMode.Automatic);

public enum SenderPackagePenChangeMode
{
    Automatic,
    Manual
}

public enum WorkQueuePackageState
{
    Queued,
    InProgress,
    Blocked,
    Completed,
    AwaitingPenChange
}

public sealed record SenderQueueProgramSummary(
    string Channel,
    string Label,
    string JobId,
    string Name,
    string Sha256,
    SenderJobState State,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int? EstimatedDurationSeconds = null,
    int LineCount = 0);

public sealed record SenderPackageSummary(
    string Id,
    string Name,
    string ProfileId,
    string ManifestName,
    WorkQueuePackageState State,
    IReadOnlyList<string> Order,
    IReadOnlyList<SenderQueueProgramSummary> Programs,
    string? CurrentChannel,
    string? CurrentJobId,
    int CompletedPrograms,
    int TotalPrograms,
    DateTimeOffset EnqueuedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    bool AutoPrintArmed = false,
    string? AutoPrintBlockedReason = null,
    string? ReprintOfPackageId = null,
    SenderPackagePenChangeMode PenChangeMode =
        SenderPackagePenChangeMode.Automatic);

public sealed record SenderWorkQueueSnapshot(
    IReadOnlyList<SenderPackageSummary> Queue,
    IReadOnlyList<SenderPackageSummary> PastPrints,
    int MaximumPastPrints,
    DateTimeOffset UpdatedAt);

public sealed record SenderJobCompletionEvidence(
    bool ProgramEndedNormally,
    bool SenderDrained,
    bool ControllerIdle,
    bool PenClear,
    bool Parked,
    DateTimeOffset ObservedAt)
{
    public IReadOnlyList<string> MissingReasons
    {
        get
        {
            var reasons = new List<string>();
            if (!ProgramEndedNormally)
            {
                reasons.Add("Normal program end was not acknowledged.");
            }

            if (!SenderDrained)
            {
                reasons.Add("The sender buffer was not drained.");
            }

            if (!ControllerIdle)
            {
                reasons.Add("The controller is not Idle.");
            }

            if (!PenClear)
            {
                reasons.Add("Full pen clearance was not acknowledged.");
            }

            if (!Parked)
            {
                reasons.Add("Machine-coordinate park was not acknowledged.");
            }

            if (ObservedAt == default)
            {
                reasons.Add("Completion observation timestamp is missing.");
            }

            return reasons;
        }
    }
}
