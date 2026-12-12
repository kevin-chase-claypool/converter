using ConverterV2.Domain.Geometry;
using ConverterV2.Domain.Primitives;
using ConverterV2.Domain.Scene;
using Svg;
using Svg.Pathing;

namespace ConverterV2.Svg;

public sealed class SvgSceneReader
{
    private const double GeometryTolerance = 1e-9;

    private readonly List<GeometryPath> _paths = [];
    private readonly List<SvgParseDiagnostic> _diagnostics = [];
    private int _unnamedPathCounter;

    private SvgSceneReader()
    {
    }

    public static SvgScene ReadFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        return ReadText(File.ReadAllText(fullPath), Path.GetFileName(fullPath));
    }

    public static SvgScene ReadText(
        string svgText,
        string sourceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(svgText);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        var document = SvgDocument.FromSvg<SvgDocument>(svgText);
        var reader = new SvgSceneReader();
        reader.Visit(document, Affine2D.Identity, RgbColor.Black, referenced: false, []);

        var pageWidth = document.Width.Value > 0.0
            ? document.Width.Value
            : document.ViewBox.Width;
        var pageHeight = document.Height.Value > 0.0
            ? document.Height.Value
            : document.ViewBox.Height;

        return new SvgScene(
            sourceName,
            pageWidth,
            pageHeight,
            reader._paths,
            reader._diagnostics);
    }

    private void Visit(
        SvgElement element,
        Affine2D parentTransform,
        RgbColor inheritedColor,
        bool referenced,
        HashSet<string> referenceChain)
    {
        if (!IsVisible(element))
        {
            return;
        }

        var transform = parentTransform * LocalTransform(element);
        var color = ResolveColor(element, inheritedColor);

        if (element is SvgUse use)
        {
            VisitUse(use, transform, color, referenceChain);
            return;
        }

        if (element is SvgDefinitionList or SvgSymbol && !referenced)
        {
            return;
        }

        if (HasUnsupportedCompositing(element))
        {
            AddDiagnostic(
                element,
                "Clip paths, masks, and filters are not implemented by the V2 preview yet.");
            return;
        }

        if (TryCreateElementPaths(element, transform, color, out var elementPaths))
        {
            _paths.AddRange(elementPaths);
        }
        else if (element is SvgText or SvgTextSpan or SvgImage or SvgForeignObject)
        {
            AddDiagnostic(element, "This visual element type is not supported by the V2 preview yet.");
        }

        foreach (var child in element.Children)
        {
            Visit(child, transform, color, referenced, referenceChain);
        }
    }

    private void VisitUse(
        SvgUse use,
        Affine2D transform,
        RgbColor color,
        HashSet<string> referenceChain)
    {
        var reference = use.ReferencedElement?.OriginalString;
        if (string.IsNullOrWhiteSpace(reference) || !reference.StartsWith('#'))
        {
            AddDiagnostic(use, "Only same-document <use> references are supported.");
            return;
        }

        var id = reference[1..];
        if (!referenceChain.Add(id))
        {
            AddDiagnostic(use, $"Cyclic <use> reference '#{id}' was ignored.");
            return;
        }

        var target = use.OwnerDocument?
            .Descendants()
            .FirstOrDefault(element => string.Equals(element.ID, id, StringComparison.Ordinal));
        if (target is null)
        {
            AddDiagnostic(use, $"Referenced element '#{id}' was not found.");
            return;
        }

        var withUseCoordinates =
            transform *
            Affine2D.CreateTranslation(use.X.Value, use.Y.Value);
        Visit(target, withUseCoordinates, color, referenced: true, referenceChain);
        referenceChain.Remove(id);
    }

    private bool TryCreateElementPaths(
        SvgElement element,
        Affine2D transform,
        RgbColor color,
        out IReadOnlyList<GeometryPath> paths)
    {
        switch (element)
        {
            case SvgPath path:
                paths = CreatePathGeometry(path, transform, color);
                return paths.Count > 0;
            case SvgLine line:
                paths = CreateLine(line, transform, color);
                return true;
            case SvgPolyline polyline:
                paths = CreatePointCollection(polyline, transform, color, close: false);
                return paths.Count > 0;
            case SvgPolygon polygon:
                paths = CreatePointCollection(polygon, transform, color, close: true);
                return paths.Count > 0;
            case SvgRectangle rectangle:
                paths = CreateRectangle(rectangle, transform, color);
                return paths.Count > 0;
            case SvgCircle circle:
                paths = CreateEllipse(
                    circle.ID,
                    circle.CenterX.Value,
                    circle.CenterY.Value,
                    circle.Radius.Value,
                    circle.Radius.Value,
                    transform,
                    color);
                return true;
            case SvgEllipse ellipse:
                paths = CreateEllipse(
                    ellipse.ID,
                    ellipse.CenterX.Value,
                    ellipse.CenterY.Value,
                    ellipse.RadiusX.Value,
                    ellipse.RadiusY.Value,
                    transform,
                    color);
                return true;
            default:
                paths = [];
                return false;
        }
    }

    private IReadOnlyList<GeometryPath> CreatePathGeometry(
        SvgPath path,
        Affine2D transform,
        RgbColor color)
    {
        var result = new List<GeometryPath>();
        var segments = new List<GeometrySegment>();
        var current = Point2.Origin;
        var subpathStart = Point2.Origin;
        var closed = false;
        var partNumber = 0;

        void Flush()
        {
            if (segments.Count == 0)
            {
                return;
            }

            partNumber++;
            result.Add(new GeometryPath(
                BuildElementName(path.ID, "path", partNumber),
                segments.ToArray(),
                transform,
                closed,
                color));
            segments.Clear();
            closed = false;
        }

        foreach (var segment in path.PathData)
        {
            switch (segment)
            {
                case SvgMoveToSegment move:
                    Flush();
                    current = Absolute(move.End, move.IsRelative, current);
                    subpathStart = current;
                    break;
                case SvgLineSegment line:
                    var lineEnd = Absolute(line.End, line.IsRelative, current);
                    segments.Add(new LineSegment(current, lineEnd));
                    current = lineEnd;
                    break;
                case SvgCubicCurveSegment cubic:
                    var cubicEnd = Absolute(cubic.End, cubic.IsRelative, current);
                    segments.Add(new CubicBezierSegment(
                        current,
                        Absolute(cubic.FirstControlPoint, cubic.IsRelative, current),
                        Absolute(cubic.SecondControlPoint, cubic.IsRelative, current),
                        cubicEnd));
                    current = cubicEnd;
                    break;
                case SvgQuadraticCurveSegment quadratic:
                    var quadraticEnd = Absolute(
                        quadratic.End,
                        quadratic.IsRelative,
                        current);
                    segments.Add(new QuadraticBezierSegment(
                        current,
                        Absolute(quadratic.ControlPoint, quadratic.IsRelative, current),
                        quadraticEnd));
                    current = quadraticEnd;
                    break;
                case SvgArcSegment arc:
                    var arcEnd = Absolute(arc.End, arc.IsRelative, current);
                    segments.Add(new ArcSegment(
                        current,
                        arcEnd,
                        arc.RadiusX,
                        arc.RadiusY,
                        arc.Angle,
                        arc.Size == SvgArcSize.Large,
                        arc.Sweep == SvgArcSweep.Positive));
                    current = arcEnd;
                    break;
                case SvgClosePathSegment:
                    if (current.DistanceTo(subpathStart) > GeometryTolerance)
                    {
                        segments.Add(new LineSegment(current, subpathStart));
                    }

                    current = subpathStart;
                    closed = true;
                    Flush();
                    break;
            }
        }

        Flush();
        return result;
    }

    private IReadOnlyList<GeometryPath> CreateLine(
        SvgLine line,
        Affine2D transform,
        RgbColor color)
    {
        var start = new Point2(line.StartX.Value, line.StartY.Value);
        var end = new Point2(line.EndX.Value, line.EndY.Value);
        if (start.DistanceTo(end) <= GeometryTolerance)
        {
            return [];
        }

        return
        [
            new GeometryPath(
                BuildElementName(line.ID, "line"),
                [new LineSegment(start, end)],
                transform,
                isClosed: false,
                color)
        ];
    }

    private IReadOnlyList<GeometryPath> CreatePointCollection(
        SvgPolygon polygon,
        Affine2D transform,
        RgbColor color,
        bool close)
    {
        var units = polygon.Points;
        var points = new List<Point2>(units.Count / 2);
        for (var index = 0; index + 1 < units.Count; index += 2)
        {
            points.Add(new Point2(units[index].Value, units[index + 1].Value));
        }

        if (points.Count < 2)
        {
            return [];
        }

        var segments = new List<GeometrySegment>(points.Count);
        for (var index = 1; index < points.Count; index++)
        {
            segments.Add(new LineSegment(points[index - 1], points[index]));
        }

        if (close && points[^1].DistanceTo(points[0]) > GeometryTolerance)
        {
            segments.Add(new LineSegment(points[^1], points[0]));
        }

        return
        [
            new GeometryPath(
                BuildElementName(polygon.ID, close ? "polygon" : "polyline"),
                segments,
                transform,
                close,
                color)
        ];
    }

    private IReadOnlyList<GeometryPath> CreateRectangle(
        SvgRectangle rectangle,
        Affine2D transform,
        RgbColor color)
    {
        var x = rectangle.X.Value;
        var y = rectangle.Y.Value;
        var width = rectangle.Width.Value;
        var height = rectangle.Height.Value;
        if (width <= 0.0 || height <= 0.0)
        {
            return [];
        }

        var radiusX = Math.Max(rectangle.CornerRadiusX.Value, 0.0);
        var radiusY = Math.Max(rectangle.CornerRadiusY.Value, 0.0);
        if (radiusX > 0.0 && radiusY <= 0.0)
        {
            radiusY = radiusX;
        }
        else if (radiusY > 0.0 && radiusX <= 0.0)
        {
            radiusX = radiusY;
        }

        radiusX = Math.Min(radiusX, width / 2.0);
        radiusY = Math.Min(radiusY, height / 2.0);

        List<GeometrySegment> segments;
        if (radiusX <= GeometryTolerance || radiusY <= GeometryTolerance)
        {
            var topLeft = new Point2(x, y);
            var topRight = new Point2(x + width, y);
            var bottomRight = new Point2(x + width, y + height);
            var bottomLeft = new Point2(x, y + height);
            segments =
            [
                new LineSegment(topLeft, topRight),
                new LineSegment(topRight, bottomRight),
                new LineSegment(bottomRight, bottomLeft),
                new LineSegment(bottomLeft, topLeft)
            ];
        }
        else
        {
            radiusX = Math.Min(radiusX, width / 2.0);
            radiusY = Math.Min(radiusY, height / 2.0);
            var left = x + radiusX;
            var right = x + width - radiusX;
            var top = y + radiusY;
            var bottom = y + height - radiusY;
            segments =
            [
                new LineSegment(new Point2(left, y), new Point2(right, y)),
                new ArcSegment(new Point2(right, y), new Point2(x + width, top), radiusX, radiusY, 0.0, false, true),
                new LineSegment(new Point2(x + width, top), new Point2(x + width, bottom)),
                new ArcSegment(new Point2(x + width, bottom), new Point2(right, y + height), radiusX, radiusY, 0.0, false, true),
                new LineSegment(new Point2(right, y + height), new Point2(left, y + height)),
                new ArcSegment(new Point2(left, y + height), new Point2(x, bottom), radiusX, radiusY, 0.0, false, true),
                new LineSegment(new Point2(x, bottom), new Point2(x, top)),
                new ArcSegment(new Point2(x, top), new Point2(left, y), radiusX, radiusY, 0.0, false, true)
            ];
        }

        return
        [
            new GeometryPath(
                BuildElementName(rectangle.ID, "rect"),
                segments,
                transform,
                isClosed: true,
                color)
        ];
    }

    private IReadOnlyList<GeometryPath> CreateEllipse(
        string? id,
        double centerX,
        double centerY,
        double radiusX,
        double radiusY,
        Affine2D transform,
        RgbColor color)
    {
        if (radiusX <= 0.0 || radiusY <= 0.0)
        {
            return [];
        }

        var right = new Point2(centerX + radiusX, centerY);
        var bottom = new Point2(centerX, centerY + radiusY);
        var left = new Point2(centerX - radiusX, centerY);
        var top = new Point2(centerX, centerY - radiusY);
        return
        [
            new GeometryPath(
                BuildElementName(id, "ellipse"),
                [
                    new ArcSegment(right, bottom, radiusX, radiusY, 0.0, false, true),
                    new ArcSegment(bottom, left, radiusX, radiusY, 0.0, false, true),
                    new ArcSegment(left, top, radiusX, radiusY, 0.0, false, true),
                    new ArcSegment(top, right, radiusX, radiusY, 0.0, false, true)
                ],
                transform,
                isClosed: true,
                color)
        ];
    }

    private static Point2 ToPoint(System.Drawing.PointF point)
    {
        return new Point2(point.X, point.Y);
    }

    private static Point2 Absolute(
        System.Drawing.PointF point,
        bool relative,
        Point2 current)
    {
        var local = ToPoint(point);
        return relative ? current + local : local;
    }

    private string BuildElementName(string? id, string elementType, int partNumber = 0)
    {
        var name = string.IsNullOrWhiteSpace(id)
            ? $"{elementType}-{++_unnamedPathCounter}"
            : id;
        return partNumber > 0 ? $"{name}#{partNumber}" : name;
    }

    private static Affine2D LocalTransform(SvgElement element)
    {
        if (element.Transforms is not { Count: > 0 } transforms)
        {
            return Affine2D.Identity;
        }

        var values = transforms.GetMatrix().Elements;
        return new Affine2D(
            values[0],
            values[1],
            values[2],
            values[3],
            values[4],
            values[5]);
    }

    private static bool IsVisible(SvgElement element)
    {
        if (string.Equals(element.Display?.Trim(), "none", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !string.Equals(element.Visibility?.Trim(), "hidden", StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(element.Visibility?.Trim(), "collapse", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasUnsupportedCompositing(SvgElement element)
    {
        if (element is not SvgVisualElement visual)
        {
            return false;
        }

        var clip = visual.Clip?.Trim();
        var hasClip =
            !string.IsNullOrWhiteSpace(clip) &&
            !string.Equals(clip, "auto", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(clip, "none", StringComparison.OrdinalIgnoreCase);
        return visual.ClipPath is { OriginalString.Length: > 0 } ||
               visual.Filter is { OriginalString.Length: > 0 } ||
               hasClip;
    }

    private RgbColor ResolveColor(SvgElement element, RgbColor inherited)
    {
        var stroke = ResolveColor(element.Stroke);
        if (stroke is { } strokeColor)
        {
            return strokeColor;
        }

        var fill = ResolveColor(element.Fill);
        if (fill is { } fillColor && fillColor != RgbColor.White)
        {
            return fillColor;
        }

        return inherited;
    }

    private RgbColor? ResolveColor(SvgPaintServer? server)
    {
        switch (server)
        {
            case SvgColourServer color when color.Colour.A > 0:
                return new RgbColor(color.Colour.R, color.Colour.G, color.Colour.B);
            case SvgDeferredPaintServer deferred:
                return ResolveColor(deferred.FallbackServer);
            case null:
                return null;
            default:
                AddDiagnostic(
                    new SvgParseDiagnostic(
                        server.GetType().Name,
                        null,
                        "Gradient and pattern paint servers are rendered with the inherited color."));
                return null;
        }
    }

    private void AddDiagnostic(SvgElement element, string reason)
    {
        AddDiagnostic(new SvgParseDiagnostic(element.GetType().Name, element.ID, reason));
    }

    private void AddDiagnostic(SvgParseDiagnostic diagnostic)
    {
        if (!_diagnostics.Any(existing =>
                existing.ElementType == diagnostic.ElementType &&
                existing.ElementId == diagnostic.ElementId &&
                existing.Reason == diagnostic.Reason))
        {
            _diagnostics.Add(diagnostic);
        }
    }
}
