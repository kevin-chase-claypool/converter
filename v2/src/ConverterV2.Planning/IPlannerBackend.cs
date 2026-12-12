namespace ConverterV2.Planning;

public interface IPlannerBackend
{
    string Name { get; }

    Task<PlanningResult> PlanAsync(
        PlanningRequest request,
        CancellationToken cancellationToken);
}
