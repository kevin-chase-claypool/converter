using ConverterV2.Domain.Primitives;

namespace ConverterV2.NativePlanning;

internal sealed record CmykRegistrationCross(
    string MarkId,
    string Arm,
    double[] CenterMm,
    Point2[] Points);

internal static class CmykRegistrationGeometry
{
    public static IReadOnlyList<CmykRegistrationCross> Crosses(
        double pageWidthMm,
        double pageHeightMm,
        double marginMm)
    {
        var inset = Math.Max(
            2.0,
            Math.Min(marginMm, 8.0) / 2.0);
        var half = Math.Max(
            0.5,
            Math.Min(2.5, inset - 0.4));
        var crosses = new List<CmykRegistrationCross>();
        foreach (var (corner, cx, cy) in new[]
                 {
                     ("NW", inset, pageHeightMm - inset),
                     (
                         "NE",
                         pageWidthMm - inset,
                         pageHeightMm - inset),
                     (
                         "SW",
                         inset,
                         inset),
                     (
                         "SE",
                         pageWidthMm - inset,
                         inset)
                 })
        {
            var markId = $"CORNER-{corner}";
            crosses.Add(
                new CmykRegistrationCross(
                    markId,
                    "horizontal",
                    [cx, cy],
                    [
                        new Point2(cx - half, cy),
                        new Point2(cx + half, cy)
                    ]));
            crosses.Add(
                new CmykRegistrationCross(
                    markId,
                    "vertical",
                    [cx, cy],
                    [
                        new Point2(cx, cy - half),
                        new Point2(cx, cy + half)
                    ]));
        }
        return crosses;
    }
}
