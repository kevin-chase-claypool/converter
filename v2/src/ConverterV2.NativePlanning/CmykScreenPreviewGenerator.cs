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
        CancellationToken cancellationToken = default,
        bool includeRegistrationMarks = true)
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
            : CmykScreenAngles.ResolveFixedScreen(
                options.ScreenAnglesDegrees,
                options.ScreenStyle);
        var registration =
            CmykRegistrationGeometry.Crosses(
                options.PageWidthMm,
                options.PageHeightMm,
                options.MarginMm);
        var offsets =
            CmykPenOffsets.Resolve(options.PenOffsetsMm);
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
            var placedMarks =
                CmykArtworkPlacement.TransformMarks(
                    limited,
                    options.PageWidthMm,
                    options.PageHeightMm,
                    options.ArtworkFitMode,
                    options.ArtworkScale,
                    options.PlacementOffsetXmm,
                    options.PlacementOffsetYmm,
                    options.ArtworkClipRadiusMm);
            if (placedMarks.Length > options.MaximumMarks)
            {
                placedMarks = placedMarks
                    .Take(options.MaximumMarks)
                    .ToArray();
                markCapApplied = true;
            }
            stats[channel] =
                CmykArtworkPlacement.DescribeTransformedStats(
                    screened.Stats,
                    placedMarks);
            var pageMarks = placedMarks.ToList();
            if (includeRegistrationMarks)
            {
                pageMarks.AddRange(
                    registration.Select(cross => cross.Points));
            }
            var offset = offsets[channel];
            marks[channel] = Translate(
                pageMarks.ToArray(),
                offset[0],
                offset[1]);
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

    private static Point2[][] Translate(
        Point2[][] marks,
        double dx,
        double dy)
    {
        if (dx == 0.0 && dy == 0.0)
        {
            return marks;
        }
        return marks
            .Select(
                mark => mark
                    .Select(
                        point => new Point2(
                            point.X + dx,
                            point.Y + dy))
                    .ToArray())
            .ToArray();
    }

}
