namespace ConverterV2.Planning;

public sealed record PlanningProgress(
    string Stage,
    int Completed,
    int Total);
