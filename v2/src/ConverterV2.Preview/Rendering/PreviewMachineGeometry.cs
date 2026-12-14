using ConverterV2.Domain.Primitives;
using OpenTK.Mathematics;

namespace ConverterV2.Preview.Rendering;

public static class PreviewMachineGeometry
{
    public const double MillimetersPerInch =
        PlotterMachineGeometry.MillimetersPerInch;
    public const double BedBoundaryDiameterInches =
        PlotterMachineGeometry.BedBoundaryDiameterInches;
    public const double DrawAreaDiameterInches =
        PlotterMachineGeometry.DrawAreaDiameterInches;
    public const double BedBoundaryDiameterMm =
        PlotterMachineGeometry.BedBoundaryDiameterMm;
    public const double DrawAreaDiameterMm =
        PlotterMachineGeometry.DrawAreaDiameterMm;
    public const double BedBoundaryRadiusMm =
        PlotterMachineGeometry.BedBoundaryRadiusMm;
    public const double DrawAreaRadiusMm =
        PlotterMachineGeometry.DrawAreaRadiusMm;

    private const int CircleSegments = 240;

    public static IReadOnlyList<GpuPath> CreateGuides(
        Vector2 center)
    {
        return
        [
            Circle(
                "GUIDE-BED-BOUNDARY",
                center,
                (float)BedBoundaryRadiusMm,
                new Vector3(0.58f, 0.64f, 0.72f)),
            Circle(
                "GUIDE-DRAW-AREA",
                center,
                (float)DrawAreaRadiusMm,
                new Vector3(0.31f, 0.69f, 0.45f))
        ];
    }

    public static GeometryBounds IncludeReferenceBounds(
        GeometryBounds contentBounds,
        Vector2 center)
    {
        var minX = Math.Min(
            contentBounds.MinX,
            center.X - BedBoundaryRadiusMm);
        var minY = Math.Min(
            contentBounds.MinY,
            center.Y - BedBoundaryRadiusMm);
        var maxX = Math.Max(
            contentBounds.MaxX,
            center.X + BedBoundaryRadiusMm);
        var maxY = Math.Max(
            contentBounds.MaxY,
            center.Y + BedBoundaryRadiusMm);
        return new GeometryBounds(
            minX,
            minY,
            maxX,
            maxY);
    }

    private static GpuPath Circle(
        string name,
        Vector2 center,
        float radius,
        Vector3 color)
    {
        var points = new Vector2[CircleSegments + 1];
        for (var index = 0;
             index <= CircleSegments;
             index++)
        {
            var angle =
                (index / (double)CircleSegments) *
                Math.PI *
                2.0;
            points[index] = new Vector2(
                center.X +
                    ((float)Math.Cos(angle) * radius),
                center.Y +
                    ((float)Math.Sin(angle) * radius));
        }
        return new GpuPath(name, points, color);
    }
}
