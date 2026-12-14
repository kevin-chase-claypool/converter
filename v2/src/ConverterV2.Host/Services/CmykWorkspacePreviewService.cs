using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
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
    IReadOnlyDictionary<CmykChannel, double[]>? InkTransmittances,
    double PenDiameterMm,
    bool SharedRotatingA,
    int PreviewResolutionPixels,
    int PreviewMarkCap,
    bool MarkCapApplied,
    string Summary);

public sealed class CmykWorkspacePreviewService
{
    public const int DefaultResolutionPixels = 512;
    public const int MaximumPreviewMarks = 5_000;
    public const int MaximumColorMatchPreviewMarks = 8_000;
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
        var artworkClipRadius =
            CmykWorkspaceExportService
                .ResolveArtworkClipRadius(
                    request.BaseProfile ??
                    PlannerSettingsProfiles.CreateDefault(),
                    settings);
        var previewMarkCap =
            settings.ScreenStyle ==
                CmykFixedAngleScreenStyle.WavesColor
                ? MaximumColorMatchPreviewMarks
                : settings.ScreenStyle is
                CmykFixedAngleScreenStyle.Halftone or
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
                        settings),
                    artworkClipRadius) with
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
        var iccStatus = prepared.EmbeddedIccProfileConverted
            ? " | embedded ICC to sRGB"
            : string.Empty;
        var transmittances =
            settings.Image.Separation.InkProfile?
                .ToTransmittances();
        return new CmykWorkspacePreviewSnapshot(
            Path.GetFileName(request.ImagePath),
            settings.PageWidthMm,
            settings.PageHeightMm,
            result.Marks,
            result.Stats,
            result.ScreenAnglesDegrees,
            transmittances,
            settings.PenDiameterMm,
            result.SharedRotatingA,
            resolution,
            previewMarkCap,
            result.MarkCapApplied,
            $"{settings.ScreenStyle} | {resolution} px preview | {rows:N0} rows | {marks:N0} marks{capStatus}{iccStatus}");
    }

    public GpuScene CreateScene(
        CmykWorkspacePreviewSnapshot snapshot,
        bool showCyan,
        bool showMagenta,
        bool showYellow,
        bool showBlack,
        bool inkSimulation,
        bool showPenMotion)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var paths = new List<GpuPath>();
        var width = (float)snapshot.PageWidthMm;
        var height = (float)snapshot.PageHeightMm;
        var visible = new Dictionary<CmykChannel, bool>
        {
            [CmykChannel.Cyan] = showCyan,
            [CmykChannel.Magenta] = showMagenta,
            [CmykChannel.Yellow] = showYellow,
            [CmykChannel.Black] = showBlack
        };
        if (inkSimulation)
        {
            paths.Add(
                new GpuPath(
                    "PAPER",
                    DrawablePaperDisc(width, height),
                    Vector3.One,
                    GpuPrimitive.Triangles));
            foreach (var channel in CmykSetContract.Channels)
            {
                if (!visible[channel])
                {
                    continue;
                }
                var displayMarks =
                    ToPreviewMarks(
                        snapshot.Marks[channel],
                        height);
                var triangles =
                    InkStrokeGeometry.CreateTriangleRibbons(
                        displayMarks,
                        (float)(snapshot.PenDiameterMm / 2.0));
                if (triangles.Length == 0)
                {
                    continue;
                }
                paths.Add(
                    new GpuPath(
                        $"INK-{CmykSetContract.ShortName(channel).ToUpperInvariant()}",
                        triangles,
                        InkTransmittanceColor(
                            channel,
                            snapshot.InkTransmittances),
                        GpuPrimitive.Triangles,
                        GpuBlendMode.Multiply));
            }
        }
        else
        {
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
        }
        if (!inkSimulation)
        {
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
                                        ToPreviewPoint(
                                            point,
                                            height))
                                .ToArray(),
                            color));
                }
            }
        }
        if (showPenMotion)
        {
            var motion = CreateMotionLines(
                snapshot,
                visible,
                height);
            if (motion.Length > 0)
            {
                paths.Add(
                    new GpuPath(
                        "PEN-MOTION",
                        motion,
                        new Vector3(0.75f, 0.07f, 0.24f),
                        GpuPrimitive.LineList));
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

    private static Vector2[] DrawablePaperDisc(
        float pageWidth,
        float pageHeight)
    {
        const int segments = 240;
        var center = new Vector2(
            pageWidth / 2.0f,
            pageHeight / 2.0f);
        var radius =
            (float)PlotterMachineGeometry.DrawAreaRadiusMm;
        var triangles = new Vector2[segments * 3];
        for (var index = 0;
             index < segments;
             index++)
        {
            var firstAngle =
                index *
                2.0 *
                Math.PI /
                segments;
            var secondAngle =
                (index + 1) *
                2.0 *
                Math.PI /
                segments;
            var offset = index * 3;
            triangles[offset] = center;
            triangles[offset + 1] = new Vector2(
                center.X +
                    ((float)Math.Cos(firstAngle) * radius),
                center.Y +
                    ((float)Math.Sin(firstAngle) * radius));
            triangles[offset + 2] = new Vector2(
                center.X +
                    ((float)Math.Cos(secondAngle) * radius),
                center.Y +
                    ((float)Math.Sin(secondAngle) * radius));
        }
        return triangles;
    }

    private static Vector2[] CreateMotionLines(
        CmykWorkspacePreviewSnapshot snapshot,
        IReadOnlyDictionary<CmykChannel, bool> visible,
        float pageHeight)
    {
        var lines = new List<Vector2>();
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!visible[channel])
            {
                continue;
            }
            foreach (var mark in snapshot.Marks[channel])
            {
                for (var index = 1;
                     index < mark.Length;
                     index++)
                {
                    var start = mark[index - 1];
                    var end = mark[index];
                    if (!double.IsFinite(start.X) ||
                        !double.IsFinite(start.Y) ||
                        !double.IsFinite(end.X) ||
                        !double.IsFinite(end.Y))
                    {
                        continue;
                    }
                    lines.Add(
                        ToPreviewPoint(
                            start,
                            pageHeight));
                    lines.Add(
                        ToPreviewPoint(
                            end,
                            pageHeight));
                }
            }
        }
        return lines.ToArray();
    }

    private static Point2[][] ToPreviewMarks(
        Point2[][] marks,
        float pageHeight)
    {
        return marks
            .Select(
                mark => mark
                    .Select(
                        point =>
                            new Point2(
                                point.X,
                                pageHeight - point.Y))
                    .ToArray())
            .ToArray();
    }

    private static Vector2 ToPreviewPoint(
        Point2 point,
        float pageHeight)
    {
        return new Vector2(
            (float)point.X,
            pageHeight - (float)point.Y);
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

    private static Vector3 InkTransmittanceColor(
        CmykChannel channel,
        IReadOnlyDictionary<CmykChannel, double[]>?
            overrides)
    {
        if (overrides is not null &&
            overrides.TryGetValue(
                channel,
                out var custom) &&
            custom.Length == 3)
        {
            return new Vector3(
                (float)Math.Clamp(custom[0], 1e-4, 1.0),
                (float)Math.Clamp(custom[1], 1e-4, 1.0),
                (float)Math.Clamp(custom[2], 1e-4, 1.0));
        }
        return channel switch
        {
            CmykChannel.Cyan =>
                new Vector3(
                    0.0f,
                    174.0f / 255.0f,
                    239.0f / 255.0f),
            CmykChannel.Magenta =>
                new Vector3(
                    236.0f / 255.0f,
                    0.0f,
                    140.0f / 255.0f),
            CmykChannel.Yellow =>
                new Vector3(1.0f, 1.0f, 0.0f),
            CmykChannel.Black =>
                new Vector3(
                    35.0f / 255.0f,
                    31.0f / 255.0f,
                    32.0f / 255.0f),
            _ => throw new ArgumentOutOfRangeException(
                nameof(channel))
        };
    }
}
