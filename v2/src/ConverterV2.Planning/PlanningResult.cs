namespace ConverterV2.Planning;

public sealed record PlanningResult(
    string Backend,
    string InputPath,
    string OutputPath,
    bool Succeeded,
    int ExitCode,
    int LineCount,
    long FileSizeBytes,
    TimeSpan Elapsed,
    string StandardOutput,
    string StandardError,
    string? SettingsProfileId = null,
    string? SettingsFingerprint = null);
