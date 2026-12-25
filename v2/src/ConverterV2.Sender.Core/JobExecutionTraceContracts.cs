using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConverterV2.Sender.Core;

public static class JobExecutionTraceSchema
{
    public const string Name = "converter-v2-job-execution-trace-v1";
}

public sealed record JobExecutionTraceAuthority(
    bool ControllerReportedOnly = true,
    bool PhysicalAngleTruth = false,
    bool IndependentMeasurement = false,
    bool AuthorizesMeshUpdate = false,
    bool ChangesGCode = false);

public sealed record JobExecutionTraceSample(
    long Sequence,
    DateTimeOffset CapturedAt,
    DateTimeOffset? ControllerStatusAt,
    bool ControllerFresh,
    ControllerProbeConnectionState ConnectionState,
    GrblHalControllerState ControllerState,
    string? RawControllerState,
    GrblHalMachinePosition? MachinePosition,
    GrblHalMachinePosition? WorkCoordinateOffset,
    GrblHalMachinePosition? WorkPosition,
    SenderJobState ObservedJobState,
    int? ProgressPercent,
    long? AcknowledgedCommandCount,
    long? TotalCommands,
    long? AcknowledgedCommandIndex,
    ControllerJobCommandKind? CommandKind,
    ControllerJobStreamPhase? StreamPhase,
    ControllerToolState? ToolState,
    bool PauseAfterStrokePending,
    bool PausedAfterStroke,
    string? ActiveOperation);

public sealed record JobExecutionTraceArtifact(
    string Schema,
    string JobId,
    string ProgramSha256,
    string ProfileId,
    long JobRevisionAtStart,
    long? JobRevisionAtFinish,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    SenderJobState? FinalJobState,
    string SourceMode,
    int RecorderPollIntervalMs,
    int ControllerProbePollIntervalMs,
    int MaximumSamples,
    bool Truncated,
    long DroppedSamples,
    bool Finalized,
    JobExecutionTraceAuthority Authority,
    IReadOnlyList<JobExecutionTraceSample> Samples);

public sealed record StoredJobExecutionTrace(
    JobExecutionTraceArtifact Artifact,
    string Sha256);

public static class JobExecutionTraceCodec
{
    private static readonly JsonSerializerOptions JsonOptions =
        CreateJsonOptions();

    public static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    public static string ComputeSha256(JobExecutionTraceArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(artifact, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    public static StoredJobExecutionTrace Seal(
        JobExecutionTraceArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        Validate(artifact);
        return new StoredJobExecutionTrace(
            artifact,
            ComputeSha256(artifact));
    }

    public static void Validate(JobExecutionTraceArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        if (!string.Equals(
                artifact.Schema,
                JobExecutionTraceSchema.Name,
                StringComparison.Ordinal))
        {
            throw new SenderStorageException(
                "Execution trace schema is unsupported.");
        }

        if (string.IsNullOrWhiteSpace(artifact.JobId) ||
            string.IsNullOrWhiteSpace(artifact.ProgramSha256) ||
            string.IsNullOrWhiteSpace(artifact.ProfileId) ||
            string.IsNullOrWhiteSpace(artifact.SourceMode))
        {
            throw new SenderStorageException(
                "Execution trace identity fields are incomplete.");
        }

        if (artifact.JobRevisionAtStart < 1 ||
            artifact.RecorderPollIntervalMs < 1 ||
            artifact.ControllerProbePollIntervalMs < 1 ||
            artifact.MaximumSamples < 1 ||
            artifact.DroppedSamples < 0)
        {
            throw new SenderStorageException(
                "Execution trace bounds are invalid.");
        }

        if (artifact.Samples.Count > artifact.MaximumSamples)
        {
            throw new SenderStorageException(
                "Execution trace exceeds its recorded sample bound.");
        }

        if (artifact.Finalized && artifact.FinalJobState is null)
        {
            throw new SenderStorageException(
                "Finalized execution trace has no final job state.");
        }

        long previousSequence = 0;
        DateTimeOffset? previousCapture = null;
        foreach (var sample in artifact.Samples)
        {
            if (sample.Sequence <= previousSequence)
            {
                throw new SenderStorageException(
                    "Execution trace sample sequence is not strictly increasing.");
            }

            if (previousCapture is not null &&
                sample.CapturedAt < previousCapture)
            {
                throw new SenderStorageException(
                    "Execution trace capture time moved backwards.");
            }

            if (sample.AcknowledgedCommandCount is < 0 ||
                sample.TotalCommands is < 0 ||
                sample.AcknowledgedCommandIndex is < 0 ||
                sample.ProgressPercent is < 0 or > 100)
            {
                throw new SenderStorageException(
                    "Execution trace progress values are outside their bounds.");
            }

            previousSequence = sample.Sequence;
            previousCapture = sample.CapturedAt;
        }

        var authority = artifact.Authority;
        if (!authority.ControllerReportedOnly ||
            authority.PhysicalAngleTruth ||
            authority.IndependentMeasurement ||
            authority.AuthorizesMeshUpdate ||
            authority.ChangesGCode)
        {
            throw new SenderStorageException(
                "Execution trace authority flags are invalid.");
        }
    }
}
