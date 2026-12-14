using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public sealed record CmykRectilinearOptions
{
    public double SpacingMm { get; init; } = 3.0;

    public double AngleDegrees { get; init; }

    public double InkFloor { get; init; } = 0.06;

    public double MinimumRunLengthMm { get; init; } = 0.8;

    public double LightToneStretch { get; init; } = 6.0;
}

public sealed record CmykRectilinearStats(
    int Rows,
    int Samples,
    int RowRuns,
    int ConnectedMarks,
    int Points,
    double DrawLengthMm);

public sealed record CmykRectilinearResult(
    CmykChannel Channel,
    IReadOnlyList<Point2[]> Marks,
    CmykRectilinearStats Stats);

public static class CmykRectilinearScreen
{
    public const int MaximumRows =
        CmykLineRunsGenerator.MaximumRows;
    public const int MaximumSamples =
        CmykLineRunsGenerator.MaximumSamples;
    public const int MaximumMarks =
        CmykLineRunsGenerator.MaximumMarks;

    public static CmykRectilinearResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykRectilinearOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new CmykRectilinearOptions();
        var result = CmykLineRunsGenerator.Generate(
            prepared,
            channel,
            new CmykLineRunOptions(
                options.SpacingMm,
                options.AngleDegrees,
                options.InkFloor,
                Adaptive: true,
                Connect: true,
                options.LightToneStretch,
                options.MinimumRunLengthMm,
                MaximumConnectorMm: null,
                MinimumConnectionSavings: 0.0),
            cancellationToken);
        return new CmykRectilinearResult(
            channel,
            result.Marks,
            new CmykRectilinearStats(
                result.Rows,
                result.Samples,
                result.RowRuns,
                result.Marks.Count,
                result.Points,
                result.DrawLengthMm));
    }
}
