using System.Net;
using System.Security.Cryptography;
using System.Text;
using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Client;

public sealed record SenderControllerProbeStatus(
    string Mode,
    bool Enabled,
    string ConnectionState,
    string Endpoint,
    string ControllerState,
    bool IsFresh,
    string? LastError);

public sealed record SenderServiceStatus(
    string ServiceMode,
    bool HasHardwareAuthority,
    SenderControllerState ControllerState,
    string? ActiveJobId,
    DateTimeOffset UpdatedAt,
    SenderControllerProbeStatus? ControllerProbe,
    OwnerLeaseSnapshot? OwnerLease,
    SenderControllerCapabilities? Capabilities = null,
    SenderRuntimeControlSnapshot? RuntimeControls = null);

public sealed record SenderJobUploadPlan(
    string Name,
    string ProfileId,
    string GCode,
    string Sha256,
    string IdempotencyKey,
    int? EstimatedDurationSeconds = null)
{
    private const int MaximumPlanBytes = 8 * 1024 * 1024;

    public static async Task<SenderJobUploadPlan> FromFileAsync(
        string path,
        string profileId,
        string? idempotencyKey = null,
        int? estimatedDurationSeconds = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        var fullPath = Path.GetFullPath(path);
        var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken);
        if (bytes.Length == 0)
        {
            throw new InvalidDataException("The planned G-code file is empty.");
        }

        if (bytes.Length > MaximumPlanBytes)
        {
            throw new InvalidDataException(
                $"The planned G-code file exceeds the {MaximumPlanBytes} byte sender limit.");
        }

        var gcode = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true).GetString(bytes);
        return Create(
            Path.GetFileName(fullPath),
            gcode,
            bytes,
            profileId,
            idempotencyKey,
            estimatedDurationSeconds);
    }

    public static SenderJobUploadPlan FromGCode(
        string name,
        string gcode,
        string profileId,
        string? idempotencyKey = null,
        int? estimatedDurationSeconds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(gcode);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        var resolvedName = Path.GetFileName(name);
        if (string.IsNullOrWhiteSpace(resolvedName))
        {
            throw new ArgumentException(
                "The G-code upload name is invalid.",
                nameof(name));
        }

        var bytes = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true).GetBytes(gcode);
        if (bytes.Length == 0)
        {
            throw new InvalidDataException(
                "The planned G-code is empty.");
        }

        if (bytes.Length > MaximumPlanBytes)
        {
            throw new InvalidDataException(
                $"The planned G-code exceeds the {MaximumPlanBytes} byte sender limit.");
        }

        return Create(
            resolvedName,
            gcode,
            bytes,
            profileId,
            idempotencyKey,
            estimatedDurationSeconds);
    }

    private static SenderJobUploadPlan Create(
        string name,
        string gcode,
        byte[] bytes,
        string profileId,
        string? idempotencyKey,
        int? estimatedDurationSeconds)
    {
        var sha256 = Convert.ToHexString(SHA256.HashData(bytes))
            .ToLowerInvariant();
        var profile = profileId.Trim();
        var stableKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"{profile}:{sha256}"
            : idempotencyKey.Trim();
        if (stableKey.Length > 512)
        {
            throw new ArgumentException(
                "The sender idempotency key must not exceed 512 characters.",
                nameof(idempotencyKey));
        }

        return new SenderJobUploadPlan(
            name,
            profile,
            gcode,
            sha256,
            stableKey,
            estimatedDurationSeconds);
    }
}

public sealed record SenderPackageProgramPlan(
    string Channel,
    string Name,
    string GCode,
    string Sha256,
    int? EstimatedDurationSeconds = null);

public sealed record SenderPackageUploadPlan(
    string Name,
    string ProfileId,
    string ManifestName,
    IReadOnlyList<SenderPackageProgramPlan> Programs,
    string IdempotencyKey,
    SenderPackagePenChangeMode PenChangeMode =
        SenderPackagePenChangeMode.Automatic)
{
    private const int MaximumProgramBytes = 8 * 1024 * 1024;

    public static async Task<SenderPackageUploadPlan> FromFilesAsync(
        string name,
        string profileId,
        string manifestName,
        IReadOnlyDictionary<string, string> programPaths,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default,
        SenderPackagePenChangeMode penChangeMode =
            SenderPackagePenChangeMode.Automatic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestName);
        ArgumentNullException.ThrowIfNull(programPaths);
        if (programPaths.Count != SenderPrintPackageContract.ProgramCount)
        {
            throw new InvalidDataException(
                "A CMYK package plan requires exactly four program paths.");
        }

        var utf8 = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true);
        var programs = new List<SenderPackageProgramPlan>(
            SenderPrintPackageContract.ProgramCount);
        foreach (var channel in SenderPrintPackageContract.OrderedChannels)
        {
            if (!programPaths.TryGetValue(channel, out var path) ||
                string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidDataException(
                    $"The CMYK package is missing its {channel} program path.");
            }

            var fullPath = Path.GetFullPath(path);
            var bytes = await File.ReadAllBytesAsync(
                fullPath,
                cancellationToken);
            if (bytes.Length == 0)
            {
                throw new InvalidDataException(
                    $"CMYK program {channel} is empty: {fullPath}");
            }

            if (bytes.Length > MaximumProgramBytes)
            {
                throw new InvalidDataException(
                    $"CMYK program {channel} exceeds the {MaximumProgramBytes} byte sender limit.");
            }

            var gcode = utf8.GetString(bytes);
            programs.Add(
                new SenderPackageProgramPlan(
                    channel,
                    Path.GetFileName(fullPath),
                    gcode,
                    Convert.ToHexString(SHA256.HashData(bytes))
                        .ToLowerInvariant()));
        }

        var profile = profileId.Trim();
        var material = profile + $"\npen-change:{penChangeMode}\n" + string.Join(
            "\n",
            programs.Select(program =>
                $"{program.Channel}:{program.Sha256}"));
        var packageFingerprint = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(material)))
            .ToLowerInvariant();
        var stableKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"{profile}:package:{packageFingerprint}"
            : idempotencyKey.Trim();
        if (stableKey.Length > 512)
        {
            throw new ArgumentException(
                "The sender idempotency key must not exceed 512 characters.",
                nameof(idempotencyKey));
        }

        return new SenderPackageUploadPlan(
            name.Trim(),
            profile,
            manifestName.Trim(),
            programs,
            stableKey,
            penChangeMode);
    }
}

public sealed class SenderApiException : Exception
{
    public SenderApiException(
        HttpStatusCode statusCode,
        string message,
        IReadOnlyList<string>? reasons = null)
        : base(message)
    {
        StatusCode = statusCode;
        Reasons = reasons ?? Array.Empty<string>();
    }

    public HttpStatusCode StatusCode { get; }

    public IReadOnlyList<string> Reasons { get; }
}

public sealed class SenderActionBlockedException : Exception
{
    public SenderActionBlockedException(
        string action,
        IReadOnlyList<string> reasons)
        : base(
            $"{action} is blocked: " +
            string.Join("; ", reasons.DefaultIfEmpty("No authorization evidence.")))
    {
        Action = action;
        Reasons = reasons;
    }

    public string Action { get; }

    public IReadOnlyList<string> Reasons { get; }
}

public interface ISenderApiClient : IDisposable
{
    Task<SenderServiceStatus> GetStatusAsync(CancellationToken cancellationToken);

    Task<SenderMonitorSnapshot> GetMonitorAsync(CancellationToken cancellationToken);

    Task<ControllerConfigurationSnapshot> GetControllerSettingsAsync(
        CancellationToken cancellationToken);

    Task<SenderRuntimeControlSnapshot> GetRuntimeControlsAsync(
        CancellationToken cancellationToken);

    Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
        int percent,
        CancellationToken cancellationToken);

    Task<SenderRuntimeControlSnapshot> PauseActiveJobAsync(
        CancellationToken cancellationToken);

    Task<SenderRuntimeControlSnapshot> PauseActiveJobAfterStrokeAsync(
        CancellationToken cancellationToken);

    Task<SenderRuntimeControlSnapshot> ResumeActiveJobAsync(
        CancellationToken cancellationToken);

    Task<SenderRuntimeControlSnapshot> StopActiveJobAsync(
        CancellationToken cancellationToken);

    Task<ControllerCommissioningResult> HomeAndRegisterAsync(
        CancellationToken cancellationToken);

    Task<ControllerCommissioningResult> PenUpAndParkAsync(
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SenderJobSummary>> ListJobsAsync(CancellationToken cancellationToken);

    Task<SenderDiagnosticsSnapshot> GetDiagnosticsAsync(
        CancellationToken cancellationToken);

    Task<SenderStorageDiagnostics> GetStorageAsync(
        CancellationToken cancellationToken);

    Task<SenderStorageInspection> InspectStorageAsync(
        CancellationToken cancellationToken);

    Task<byte[]> DownloadSupportBundleAsync(
        CancellationToken cancellationToken);

    Task<OwnerLeaseSnapshot> EnsureOwnershipAsync(CancellationToken cancellationToken);

    Task ReleaseOwnershipAsync(CancellationToken cancellationToken);

    Task<SenderJobSummary> UploadAsync(
        SenderJobUploadPlan plan,
        CancellationToken cancellationToken);

    Task<SenderPackageSummary> UploadPackageAsync(
        SenderPackageUploadPlan plan,
        CancellationToken cancellationToken);

    Task<SenderWorkQueueSnapshot> GetWorkQueueAsync(
        CancellationToken cancellationToken);

    Task<SenderPackageSummary> PrintPackageAsync(
        string packageId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> GetJobAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> ValidateAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> PreflightAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> StartAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> PauseAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> ResumeAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task<SenderJobSummary> StopAsync(
        string jobId,
        CancellationToken cancellationToken);
}
