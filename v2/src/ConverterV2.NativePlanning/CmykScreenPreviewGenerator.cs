using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

public sealed record CmykScreenPreviewResult(
    IReadOnlyDictionary<CmykChannel, Point2[][]> Marks,
    IReadOnlyDictionary<CmykChannel, CmykFixedAngleScreenStats> Stats,
    IReadOnlyDictionary<CmykChannel, double> ScreenAnglesDegrees,
    CmykImageGeometry Geometry,
    double[] FrameCenterMm,
    bool SharedRotatingA,
    bool MarkCapApplied);

public static class CmykScreenPreviewGenerator
{
    public static CmykScreenPreviewResult Generate(
        CmykPreparedImage prepared,
        CmykFixedAngleGCodeOptions options,
        double penDiameterMm,
        bool sharedRotatingA,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(options);
        if (!double.IsFinite(penDiameterMm) ||
            penDiameterMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(penDiameterMm),
                "CMYK preview pen diameter must be finite and positive.");
        }
        if (sharedRotatingA &&
            CmykScreenAngles.UsesWaveBedSpread(options.ScreenStyle))
        {
            throw new NativePlanningNotSupportedException(
                "Production Wave screens use fixed parked bed angles.");
        }
        CmykFixedAngleGCodeGenerator.ValidateOptions(
            options);
        CmykFixedAngleGCodeGenerator.ValidatePreparedPage(
            prepared,
            options);
        var angles = sharedRotatingA
            ? CmykScreenAngles.ResolveShared(
                options.ScreenAnglesDegrees,
                options.ScreenStyle)
            : CmykScreenAngles.ResolveFixed(
                options.ScreenAnglesDegrees,
                options.ScreenStyle);
        var registration =
            CmykRegistrationGeometry.Crosses(
                options.PageWidthMm,
                options.PageHeightMm,
                options.MarginMm);
        var marks =
            new Dictionary<CmykChannel, Point2[][]>();
        var stats =
            new Dictionary<CmykChannel, CmykFixedAngleScreenStats>();
        var markCapApplied = false;
        foreach (var channel in CmykSetContract.Channels)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var screened =
                CmykFixedAngleGCodeGenerator.ScreenChannel(
                    prepared,
                    channel,
                    options,
                    angles[channel],
                    penDiameterMm,
                    cancellationToken);
            var limited = screened.Marks.Count > options.MaximumMarks
                ? screened.Marks
                    .Take(options.MaximumMarks)
                    .ToArray()
                : screened.Marks;
            markCapApplied |=
                limited.Count != screened.Marks.Count;
            stats[channel] = limited.Count ==
                screened.Marks.Count
                ? screened.Stats
                : LimitStats(screened.Stats, limited);
            marks[channel] = limited
                .Concat(
                    registration.Select(cross => cross.Points))
                .ToArray();
        }
        return new CmykScreenPreviewResult(
            marks,
            stats,
            angles,
            prepared.Geometry,
            [
                options.PageWidthMm / 2.0,
                options.PageHeightMm / 2.0
            ],
            sharedRotatingA,
            markCapApplied);
    }

    private static CmykFixedAngleScreenStats LimitStats(
        CmykFixedAngleScreenStats stats,
        IReadOnlyList<Point2[]> marks)
    {
        var points = 0;
        var drawLength = 0.0;
        foreach (var mark in marks)
        {
            points += mark.Length;
            for (var index = 1;
                 index < mark.Length;
                 index++)
            {
                var dx = mark[index].X - mark[index - 1].X;
                var dy = mark[index].Y - mark[index - 1].Y;
                drawLength += Math.Sqrt(
                    (dx * dx) + (dy * dy));
            }
        }
        return stats with
        {
            Marks = marks.Count,
            Points = points,
            DrawLengthMm = drawLength
        };
    }
}
