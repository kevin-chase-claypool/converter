using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Preview.Rendering;
using OpenTK.Mathematics;

namespace ConverterV2.Host.Services;

/// <summary>
/// Places the raw source scene in the bed frame for interactive Prepare
/// placement. This is intentionally unclipped: Preview remains authoritative
/// and removes geometry outside the drawable envelope.
/// </summary>
public static class PrepareArtworkSceneBuilder
{
    public const double AutoFitMargin = 0.98;

    private static readonly Dictionary<string, double>
        CompensationReserveCache =
            new(StringComparer.OrdinalIgnoreCase);

    public static GpuScene Build(
        GpuScene source,
        PlannerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(settings);

        var radius = PlanningRadiusMm(settings);
        var rawBounds = source.Bounds;
        var rawCenterX = rawBounds.Center.X;
        var rawCenterY = rawBounds.Center.Y;
        var rawWidth = rawBounds.Width;
        var rawHeight = rawBounds.Height;
        var fitFactor = settings.Artwork.FitMode switch
        {
            PlannerFitMode.Fill when
                radius > 0.0 &&
                Math.Max(rawWidth, rawHeight) > 1e-9 =>
                    (2.0 * radius * AutoFitMargin) /
                    Math.Max(rawWidth, rawHeight),
            PlannerFitMode.Inside when
                radius > 0.0 &&
                RawArtworkRadius(
                    source,
                    rawCenterX,
                    rawCenterY) > 1e-9 =>
                    (radius * AutoFitMargin) /
                    RawArtworkRadius(
                        source,
                        rawCenterX,
                        rawCenterY),
            _ => 1.0
        };
        var artworkScale =
            settings.Artwork.Scale *
            fitFactor;
        var offsetX = settings.Artwork.OffsetXmm;
        var offsetY = settings.Artwork.OffsetYmm;

        var paths = source.Paths
            .Select(path => new GpuPath(
                path.Name,
                path.Vertices
                    .Select(vertex => new Vector2(
                        (float)(
                            ((vertex.X - rawCenterX) *
                             artworkScale) +
                            offsetX),
                        (float)(
                            ((vertex.Y - rawCenterY) *
                             artworkScale) +
                            offsetY)))
                    .ToArray(),
                Vector3.Zero,
                path.Primitive,
                path.BlendMode))
            .ToArray();
        var bounds = new GeometryBounds(
            ((rawBounds.MinX - rawCenterX) * artworkScale) + offsetX,
            ((rawBounds.MinY - rawCenterY) * artworkScale) + offsetY,
            ((rawBounds.MaxX - rawCenterX) * artworkScale) + offsetX,
            ((rawBounds.MaxY - rawCenterY) * artworkScale) + offsetY);
        return new GpuScene(
            source.SourceName,
            bounds,
            paths,
            guideCenter: Vector2.Zero,
            backgroundColor: Vector3.One);
    }

    public static double PlanningRadiusMm(
        PlannerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var bedRadius = Math.Max(
            (settings.Machine.BedDiameterMm / 2.0) -
            settings.Machine.BedMarginMm,
            0.0);
        var reach = settings.Machine.ReachRadiusMm;
        var envelope = reach > 0.0
            ? Math.Min(bedRadius, reach)
            : bedRadius;
        var compensationReserve =
            CompensationReserveMm(
                settings.Compensation.ProfilePath);
        var penRadius = Math.Max(
            settings.Pen.DiameterMm / 2.0,
            0.0);
        return Math.Max(
            envelope -
            compensationReserve -
            penRadius,
            0.0);
    }

    private static double RawArtworkRadius(
        GpuScene source,
        double centerX,
        double centerY)
    {
        return source.Paths
            .SelectMany(path => path.Vertices)
            .Select(vertex => Math.Sqrt(
                Math.Pow(vertex.X - centerX, 2.0) +
                Math.Pow(vertex.Y - centerY, 2.0)))
            .DefaultIfEmpty(0.0)
            .Max();
    }

    private static double CompensationReserveMm(
        string profilePath)
    {
        if (string.IsNullOrWhiteSpace(profilePath))
        {
            return 0.0;
        }
        if (CompensationReserveCache.TryGetValue(
                profilePath,
                out var cached))
        {
            return cached;
        }
        try
        {
            var reserve =
                BedCompensationProfile.LoadOptional(profilePath)
                    ?.ReachReserveMm ??
                0.0;
            CompensationReserveCache[profilePath] = reserve;
            return reserve;
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                InvalidDataException)
        {
            CompensationReserveCache[profilePath] = 0.0;
            return 0.0;
        }
    }
}
