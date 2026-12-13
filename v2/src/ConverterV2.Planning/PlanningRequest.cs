namespace ConverterV2.Planning;

public sealed record PlanningRequest(
    string InputPath,
    string OutputPath,
    TimeSpan? Timeout = null,
    PlannerSettingsProfile? SettingsProfile = null);
