using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public enum CmykLineScreenStyle
{
    Lines,
    Crosshatch
}

public sealed record CmykLineScreenOptions
{
    public CmykLineScreenStyle Style { get; init; } =
        CmykLineScreenStyle.Lines;

    public double SpacingMm { get; init; } = 3.0;

    public double AngleDegrees { get; init; }

    public double InkFloor { get; init; } = 0.06;

    public double MinimumRunLengthMm { get; init; } = 0.8;

    public int CrosshatchLevels { get; init; } = 4;
}

public sealed record CmykLineScreenStats(
    string Style,
    int Passes,
    int Rows,
    int Samples,
    int RowRuns,
    int Marks,
    int Points,
    double DrawLengthMm);

public sealed record CmykLineScreenResult(
    CmykChannel Channel,
    IReadOnlyList<Point2[]> Marks,
    CmykLineScreenStats Stats);

public static class CmykLineScreen
{
    public static CmykLineScreenResult Generate(
        CmykPreparedImage prepared,
        CmykChannel channel,
        CmykLineScreenOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        options ??= new CmykLineScreenOptions();
        var passes = new List<CmykLineRunResult>();
        if (options.Style == CmykLineScreenStyle.Lines)
        {
            passes.Add(
                CmykLineRunsGenerator.Generate(
                    prepared,
                    channel,
                    new CmykLineRunOptions(
                        options.SpacingMm,
                        options.AngleDegrees,
                        options.InkFloor,
                        Adaptive: true,
                        Connect: false,
                        LightToneStretch: 2.0,
                        options.MinimumRunLengthMm,
                        MaximumConnectorMm: null,
                        MinimumConnectionSavings: 0.0),
                    cancellationToken));
        }
        else if (options.Style == CmykLineScreenStyle.Crosshatch)
        {
            var passCount =
                Math.Max(1, options.CrosshatchLevels - 1);
            var angleStep =
                180.0 /
                Math.Max(4, passCount);
            var spacing = Math.Max(0.2, options.SpacingMm);
            for (var index = 0;
                 index < passCount;
                 index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                passes.Add(
                    CmykLineRunsGenerator.Generate(
                        prepared,
                        channel,
                        new CmykLineRunOptions(
                            spacing,
                            options.AngleDegrees +
                            (index * angleStep),
                            (index + 1.0) /
                            (passCount + 1.0),
                            Adaptive: false,
                            Connect: true,
                            LightToneStretch: 0.0,
                            options.MinimumRunLengthMm,
                            MaximumConnectorMm:
                                spacing * 2.0,
                            MinimumConnectionSavings: 0.15),
                        cancellationToken));
            }
        }
        else
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"Unsupported CMYK line-screen style {options.Style}.");
        }

        var marks = passes
            .SelectMany(result => result.Marks)
            .ToArray();
        return new CmykLineScreenResult(
            channel,
            marks,
            new CmykLineScreenStats(
                options.Style.ToString().ToLowerInvariant(),
                passes.Count,
                passes.Sum(result => result.Rows),
                passes.Sum(result => result.Samples),
                passes.Sum(result => result.RowRuns),
                marks.Length,
                marks.Sum(mark => mark.Length),
                passes.Sum(result => result.DrawLengthMm)));
    }
}
