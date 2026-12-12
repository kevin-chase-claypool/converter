using ConverterV2.Domain.Geometry;
using ConverterV2.Domain.Primitives;

namespace ConverterV2.Domain.Scene;

public sealed record SvgParseDiagnostic(
    string ElementType,
    string? ElementId,
    string Reason);

public sealed class SvgScene
{
    private readonly GeometryPath[] _paths;
    private readonly SvgParseDiagnostic[] _diagnostics;

    public SvgScene(
        string sourceName,
        double pageWidth,
        double pageHeight,
        IEnumerable<GeometryPath> paths,
        IEnumerable<SvgParseDiagnostic>? diagnostics = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentNullException.ThrowIfNull(paths);

        SourceName = sourceName;
        PageWidth = pageWidth;
        PageHeight = pageHeight;
        _paths = paths.ToArray();
        _diagnostics = diagnostics?.ToArray() ?? [];
    }

    public string SourceName { get; }

    public double PageWidth { get; }

    public double PageHeight { get; }

    public IReadOnlyList<GeometryPath> Paths => _paths;

    public IReadOnlyList<SvgParseDiagnostic> Diagnostics => _diagnostics;

    public GeometryBounds? CalculateBounds(double tolerance = 0.01)
    {
        return GeometryBounds.Union(Paths.Select(path => (GeometryBounds?)path.CalculateBounds(tolerance)));
    }
}
