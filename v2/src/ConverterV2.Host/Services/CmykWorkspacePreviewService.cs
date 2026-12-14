using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Preview.Rendering;
using OpenTK.Mathematics;

namespace ConverterV2.Host.Services;

public sealed record CmykWorkspacePreviewSnapshot(
    string SourceName,
    double PageWidthMm,
    double PageHeightMm,
    IReadOnlyDictionary<CmykChannel, Point2[][]> Marks,
    IReadOnlyDictionary<CmykChannel, CmykFixedAngleScreenStats> Stats,
    IReadOnlyDictionary<CmykChannel, double> ScreenAnglesDegrees,
    bool SharedRotatingA,
    int PreviewResolutionPixels,
    int PreviewMarkCap,
    bool MarkCapApplied,
    string Summary);

public sealed class CmykWorkspacePreviewService
{
    public const int DefaultResolutionPixels = 256;
    public const int MaximumPreviewMarks = 5_000;
    public const double MinimumPreviewSpacingMm = 0.75;

    public CmykWorkspacePreviewSnapshot Generate(
        CmykWorkspacePreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.ImagePath);
        CmykWorkspaceExportService.ValidateSettings(
            request.Settings);
        if (request.Settings.ScreenSpacingMm <
            MinimumPreviewSpacingMm)
        {
            throw new NotSupportedException(
                $"Live vector preview requires screen spacing of at least {MinimumPreviewSpacingMm:0.00} mm. Export still uses the exact configured spacing.");
        }
        cancellationToken.ThrowIfCancellationRequested();
        var settings = request.Settings;
        var resolution = Math.Clamp(
            Math.Min(
                settings.ResolutionPixels,
                request.ResolutionPixels),
            16,
            CmykImagePreparer.MaximumResolutionPixels);
        var prepared =
            CmykWorkspaceExportService.Prepare(
                request.ImagePath,
                settings,
                resolution,
                cancellationToken);
        var previewMarkCap =
            settings.ScreenStyle is
                CmykFixedAngleScreenStyle.Halftone or
                CmykFixedAngleScreenStyle.Stipple or
                CmykFixedAngleScreenStyle.Tsp
                ? Math.Min(
                    settings.MaximumMarks,
                    MaximumPreviewMarks)
                : MaximumPreviewMarks;
        var screenOptions =
            CmykWorkspaceExportService
                .CreateFixedOptions(
                    settings,
                    CmykWorkspaceExportService.FrameCenter(
                        settings)) with
                {
                    MaximumMarks = previewMarkCap,
                    FieldMaximumCells = Math.Min(
                        settings.FieldMaximumCells,
                        250_000)
                };
        var result = CmykScreenPreviewGenerator.Generate(
            prepared,
            screenOptions,
            settings.PenDiameterMm,
            settings.MotionMode ==
                CmykWorkspaceMotionMode.SharedRotatingA,
            cancellationToken);
        var marks = result.Marks.Values.Sum(channel => channel.Length);
        var rows = result.Stats.Values.Sum(stats => stats.Rows);
        var capStatus = result.MarkCapApplied
            ? " | mark cap applied"
            : string.Empty;
        return new CmykWorkspacePreviewSnapshot(
            Path.GetFileName(request.ImagePath),
            settings.PageWidthMm,
            settings.PageHeightMm,
            result.Marks,
            result.Stats,
            result.ScreenAnglesDegrees,
            result.SharedRotatingA,
            resolution,
            previewMarkCap,
            result.MarkCapApplied,
            $"{settings.ScreenStyle} | {resolution} px preview | {rows:N0} rows | {marks:N0} marks{capStatus}");
    }

    public GpuScene CreateScene(
        CmykWorkspacePreviewSnapshot snapshot,
        bool showCyan,
        bool showMagenta,
        bool showYellow,
        bool showBlack)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var paths = new List<GpuPath>();
        var width = (float)snapshot.PageWidthMm;
        var height = (float)snapshot.PageHeightMm;
        paths.Add(
            new GpuPath(
                "PAGE",
                [
                    new Vector2(0.0f, 0.0f),
                    new Vector2(width, 0.0f),
                    new Vector2(width, height),
                    new Vector2(0.0f, height),
                    new Vector2(0.0f, 0.0f)
                ],
                new Vector3(0.12f, 0.22f, 0.29f)));
        var visible = new Dictionary<CmykChannel, bool>
        {
            [CmykChannel.Cyan] = showCyan,
            [CmykChannel.Magenta] = showMagenta,
            [CmykChannel.Yellow] = showYellow,
            [CmykChannel.Black] = showBlack
        };
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!visible[channel])
            {
                continue;
            }
            var color = PreviewColor(channel);
            var marks = snapshot.Marks[channel];
            for (var index = 0;
                 index < marks.Length;
                 index++)
            {
                if (marks[index].Length < 2)
                {
                    continue;
                }
                paths.Add(
                    new GpuPath(
                        $"{CmykSetContract.ShortName(channel)}-{index}",
                        marks[index]
                            .Select(
                                point =>
                                    new Vector2(
                                        (float)point.X,
                                        (float)point.Y))
                            .ToArray(),
                        color));
            }
        }
        return new GpuScene(
            snapshot.SourceName,
            new GeometryBounds(
                0.0,
                0.0,
                snapshot.PageWidthMm,
                snapshot.PageHeightMm),
            paths);
    }

    private static Vector3 PreviewColor(
        CmykChannel channel)
    {
        return channel switch
        {
            CmykChannel.Cyan =>
                new Vector3(0.10f, 0.78f, 0.95f),
            CmykChannel.Magenta =>
                new Vector3(0.95f, 0.18f, 0.62f),
            CmykChannel.Yellow =>
                new Vector3(1.00f, 0.86f, 0.16f),
            CmykChannel.Black =>
                new Vector3(0.78f, 0.83f, 0.88f),
            _ => throw new ArgumentOutOfRangeException(
                nameof(channel))
        };
    }
}
