using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class LatticeFillGenerator
{
    public const int MaximumMarks = 250_000;
    public const int MaximumContours = 250_000;

    private const int CircleSegments = 18;
    private const int DotSegments = 10;
    private const double Epsilon = 1e-9;

    public static HatchFillResult Generate(
        IReadOnlyList<Point2[]> polygons,
        PlannerSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        ArgumentNullException.ThrowIfNull(settings);
        var closed = polygons
            .Where(IsClosed)
            .ToArray();
        if (closed.Length == 0)
        {
            throw new NativePlanningNotSupportedException(
                "Native lattice fill requires at least one closed artwork region.");
        }
        var size = EffectiveSize(
            settings.Fill,
            settings.Fill.Pattern);
        if (size < HatchFillGenerator.MinimumSpacingMm)
        {
            throw new NativePlanningNotSupportedException(
                $"Native lattice size {size:F3} mm is below the " +
                $"{HatchFillGenerator.MinimumSpacingMm:F2} mm density limit.");
        }
        var state = new GeneratorState(
            closed,
            settings.Fill.AngleDegrees,
            size,
            cancellationToken);
        switch (settings.Fill.Pattern)
        {
            case PlannerFillPattern.Dots:
                state.GenerateDots();
                break;
            case PlannerFillPattern.Circles:
                state.GenerateCircles();
                break;
            case PlannerFillPattern.Diamonds:
                state.GenerateDiamonds();
                break;
            case PlannerFillPattern.Hexagonal:
                state.GenerateHexagonal();
                break;
            case PlannerFillPattern.Triangular:
                state.GenerateTriangular();
                break;
            default:
                throw new NativePlanningNotSupportedException(
                    $"Native lattice fill does not support pattern {settings.Fill.Pattern}.");
        }
        var contours = state.Complete();
        return new HatchFillResult(
            contours,
            new NativeFillStats(
                settings.Fill.Pattern.ToString().ToLowerInvariant(),
                closed.Length,
                state.MarkCount,
                contours.Count,
                contours
                    .SelectMany(
                        contour => Enumerable
                            .Range(1, contour.Length - 1)
                            .Select(
                                index => contour[index - 1].DistanceTo(
                                    contour[index])))
                    .Sum()),
            new PlanMotionDiagnostic(
                "LATTICE_FILL",
                $"Generated {contours.Count} {settings.Fill.Pattern.ToString().ToLowerInvariant()} fill contours from {state.MarkCount} lattice marks."));
    }

    private static double EffectiveSize(
        PlannerFillSettings fill,
        PlannerFillPattern pattern)
    {
        var configured = pattern switch
        {
            PlannerFillPattern.Dots => fill.DotSpacingMm,
            PlannerFillPattern.Circles => fill.CircleSizeMm,
            PlannerFillPattern.Diamonds => fill.DiamondSizeMm,
            PlannerFillPattern.Hexagonal => fill.HexSizeMm,
            PlannerFillPattern.Triangular => fill.TriangleSizeMm,
            _ => 0.0
        };
        if (configured > Epsilon)
        {
            return configured;
        }
        return pattern == PlannerFillPattern.Dots
            ? fill.SpacingMm
            : fill.SpacingMm * 6.0;
    }

    private sealed class GeneratorState
    {
        private readonly Point2[][] _polygons;
        private readonly double _cosine;
        private readonly double _sine;
        private readonly double _minimumX;
        private readonly double _minimumY;
        private readonly double _maximumX;
        private readonly double _maximumY;
        private readonly double _size;
        private readonly CancellationToken _cancellationToken;
        private readonly List<Point2[]> _contours = [];
        private readonly HashSet<((double X, double Y) A, (double X, double Y) B)>
            _seenSegments = [];
        private readonly List<Point2[]> _segmentsToChain = [];

        public GeneratorState(
            Point2[][] polygons,
            double angleDegrees,
            double size,
            CancellationToken cancellationToken)
        {
            _polygons = polygons;
            _size = size;
            _cancellationToken = cancellationToken;
            var radians = angleDegrees * Math.PI / 180.0;
            _cosine = Math.Cos(radians);
            _sine = Math.Sin(radians);
            var inverseCos = Math.Cos(-radians);
            var inverseSin = Math.Sin(-radians);
            var local = polygons
                .SelectMany(polygon => polygon)
                .Select(
                    point => new Point2(
                        (point.X * inverseCos) -
                        (point.Y * inverseSin),
                        (point.X * inverseSin) +
                        (point.Y * inverseCos)))
                .ToArray();
            _minimumX = local.Min(point => point.X);
            _maximumX = local.Max(point => point.X);
            _minimumY = local.Min(point => point.Y);
            _maximumY = local.Max(point => point.Y);
        }

        public int MarkCount { get; private set; }

        public void GenerateDots()
        {
            var margin = _size * 2.0;
            var minimumX = _minimumX - margin;
            var maximumX = _maximumX + margin;
            var minimumY = _minimumY - margin;
            var maximumY = _maximumY + margin;
            var radius = Math.Max(_size * 0.055, 0.03);
            var rowStep = _size * Math.Sqrt(3.0) / 2.0;
            var y =
                Math.Floor(
                    (minimumY - margin) / rowStep) *
                rowStep +
                (rowStep * 0.5);
            var row = 0;
            while (y <= maximumY)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var origin =
                    Math.Floor(
                        (minimumX - margin) / _size) *
                    _size;
                var x =
                    origin +
                    (_size * ((row & 1) == 0 ? 0.5 : 1.0));
                while (x <= maximumX)
                {
                    CheckMarkLimit();
                    var center = World(new Point2(x, y));
                    if (RegionClipper.PointInside(center, _polygons))
                    {
                        AddClippedSegment(
                            new Point2(center.X - radius, center.Y),
                            new Point2(center.X + radius, center.Y));
                    }
                    x += _size;
                }
                y += rowStep;
                row++;
            }
        }

        public void GenerateCircles()
        {
            var radius = Math.Max(_size * 0.5, 0.05);
            var rowStep = radius * Math.Sqrt(3.0);
            var y =
                Math.Floor(
                    (_minimumY - _size * 2.0 - radius) /
                    rowStep) *
                rowStep;
            var row = 0;
            while (y <= _maximumY + _size * 2.0 + radius)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var origin =
                    Math.Floor(
                        (_minimumX - _size * 2.0 - radius) /
                        (radius * 2.0)) *
                    (radius * 2.0);
                var x = origin + ((row & 1) == 0 ? 0.0 : radius);
                while (x <= _maximumX + _size * 2.0 + radius)
                {
                    CheckMarkLimit();
                    var points = Enumerable.Range(0, CircleSegments + 1)
                        .Select(
                            index => new Point2(
                                x +
                                Math.Cos(
                                    2.0 *
                                    Math.PI *
                                    index /
                                    CircleSegments) *
                                radius,
                                y +
                                Math.Sin(
                                    2.0 *
                                    Math.PI *
                                    index /
                                    CircleSegments) *
                                radius))
                        .ToArray();
                    AddClippedPolyline(points, chain: false);
                    x += radius * 2.0;
                }
                y += rowStep;
                row++;
            }
        }

        public void GenerateHexagonal()
        {
            var radius = Math.Max(_size * 0.5, 0.05);
            var xStep = radius * 1.5;
            var yStep = radius * Math.Sqrt(3.0);
            var origin =
                Math.Floor(
                    (_minimumX - _size * 2.0 - radius) /
                    xStep) *
                xStep;
            var column = 0;
            for (var x = origin;
                 x <= _maximumX + _size * 2.0 + radius;
                 x += xStep, column++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var baseY =
                    Math.Floor(
                        (_minimumY - _size * 2.0 - radius) /
                        yStep) *
                    yStep;
                var y = baseY + (((column & 1) == 0) ? 0.0 : yStep * 0.5);
                while (y <= _maximumY + _size * 2.0 + radius)
                {
                    CheckMarkLimit();
                    var vertices = Enumerable.Range(0, 7)
                        .Select(
                            index => new Point2(
                                x +
                                Math.Cos(
                                    Math.PI / 3.0 * index) *
                                radius,
                                y +
                                Math.Sin(
                                    Math.PI / 3.0 * index) *
                                radius))
                        .ToArray();
                    for (var index = 1; index < vertices.Length; index++)
                    {
                        AddGridSegment(
                            vertices[index - 1],
                            vertices[index]);
                    }
                    y += yStep;
                }
            }
        }

        public void GenerateTriangular()
        {
            var side = Math.Max(_size, 0.05);
            var rowStep = side * Math.Sqrt(3.0) / 2.0;
            var minimumJ =
                (int)Math.Floor(
                    (_minimumY - _size * 2.0 - rowStep) /
                    rowStep) -
                1;
            var maximumJ =
                (int)Math.Ceiling(
                    (_maximumY + _size * 2.0 + rowStep) /
                    rowStep) +
                1;
            var minimumI =
                (int)Math.Floor(
                    (_minimumX - _size * 2.0 - side) /
                    side -
                    maximumJ * 0.5) -
                1;
            var maximumI =
                (int)Math.Ceiling(
                    (_maximumX + _size * 2.0 + side) /
                    side -
                    minimumJ * 0.5) +
                1;
            for (var j = minimumJ; j <= maximumJ; j++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                for (var i = minimumI; i <= maximumI; i++)
                {
                    CheckMarkLimit();
                    var point = FieldPoint(i, j, side, rowStep);
                    AddGridSegment(
                        point,
                        FieldPoint(i + 1, j, side, rowStep));
                    AddGridSegment(
                        point,
                        FieldPoint(i, j + 1, side, rowStep));
                    AddGridSegment(
                        point,
                        FieldPoint(i - 1, j + 1, side, rowStep));
                }
            }
        }

        public void GenerateDiamonds()
        {
            var half = Math.Max(_size * 0.5, 0.05);
            var minimumX =
                (int)Math.Floor(
                    (_minimumX - _size * 2.0 - half) /
                    half) -
                1;
            var maximumX =
                (int)Math.Ceiling(
                    (_maximumX + _size * 2.0 + half) /
                    half) +
                1;
            var minimumY =
                (int)Math.Floor(
                    (_minimumY - _size * 2.0 - half) /
                    half) -
                1;
            var maximumY =
                (int)Math.Ceiling(
                    (_maximumY + _size * 2.0 + half) /
                    half) +
                1;
            for (var j = minimumY; j <= maximumY; j++)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var y = j * half;
                for (var i = minimumX; i <= maximumX; i++)
                {
                    CheckMarkLimit();
                    var x = i * half;
                    AddGridSegment(
                        new Point2(x, y),
                        new Point2(x + half, y + half));
                    AddGridSegment(
                        new Point2(x, y),
                        new Point2(x + half, y - half));
                }
            }
        }

        public IReadOnlyList<Point2[]> Complete()
        {
            if (_segmentsToChain.Count > 0)
            {
                _contours.AddRange(
                    RegionClipper.ChainSegments(
                        _segmentsToChain,
                        cancellationToken: _cancellationToken));
            }
            return _contours;
        }

        private void AddClippedPolyline(
            IReadOnlyList<Point2> localPoints,
            bool chain)
        {
            var worldPoints = localPoints
                .Select(World)
                .ToArray();
            var clipped = RegionClipper.ClipPolyline(
                worldPoints,
                _polygons,
                _cancellationToken);
            if (chain)
            {
                _segmentsToChain.AddRange(clipped);
            }
            else
            {
                _contours.AddRange(clipped);
            }
            if (_contours.Count + _segmentsToChain.Count >
                MaximumContours)
            {
                throw new NativePlanningNotSupportedException(
                    $"Native lattice fill exceeded the {MaximumContours} contour limit.");
            }
        }

        private void AddGridSegment(Point2 first, Point2 second)
        {
            var firstKey = (
                Math.Round(first.X, 6),
                Math.Round(first.Y, 6));
            var secondKey = (
                Math.Round(second.X, 6),
                Math.Round(second.Y, 6));
            var key = firstKey.CompareTo(secondKey) <= 0
                ? (firstKey, secondKey)
                : (secondKey, firstKey);
            if (!_seenSegments.Add(key))
            {
                return;
            }
            AddClippedSegment(
                World(first),
                World(second));
        }

        private void AddClippedSegment(Point2 first, Point2 second)
        {
            _segmentsToChain.AddRange(
                RegionClipper.ClipSegment(
                    first,
                    second,
                    _polygons,
                    _cancellationToken));
            if (_contours.Count + _segmentsToChain.Count >
                MaximumContours)
            {
                throw new NativePlanningNotSupportedException(
                    $"Native lattice fill exceeded the {MaximumContours} contour limit.");
            }
        }

        private Point2 World(Point2 local)
        {
            return new Point2(
                (local.X * _cosine) - (local.Y * _sine),
                (local.X * _sine) + (local.Y * _cosine));
        }

        private void CheckMarkLimit()
        {
            MarkCount++;
            if (MarkCount > MaximumMarks)
            {
                throw new NativePlanningNotSupportedException(
                    $"Native lattice fill would exceed the {MaximumMarks} mark limit.");
            }
        }

        private static Point2 FieldPoint(
            int i,
            int j,
            double side,
            double rowStep)
        {
            return new Point2(
                (i + (j * 0.5)) * side,
                j * rowStep);
        }
    }

    private static bool IsClosed(IReadOnlyList<Point2> contour)
    {
        return contour.Count > 2 &&
               contour[0].DistanceTo(contour[^1]) <= 1e-7;
    }
}
