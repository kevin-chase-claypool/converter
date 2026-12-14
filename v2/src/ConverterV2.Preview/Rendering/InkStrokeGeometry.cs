using ConverterV2.Domain.Primitives;
using OpenTK.Mathematics;

namespace ConverterV2.Preview.Rendering;

public static class InkStrokeGeometry
{
    private const double DuplicateTolerance = 1e-9;
    private const double DefaultMiterLimit = 4.0;

    public static Vector2[] CreateTriangleRibbons(
        IEnumerable<IReadOnlyList<Point2>> contours,
        float halfWidth,
        float miterLimit = (float)DefaultMiterLimit)
    {
        ArgumentNullException.ThrowIfNull(contours);
        if (!float.IsFinite(halfWidth) ||
            halfWidth <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(halfWidth),
                "Ink ribbon half width must be finite and positive.");
        }
        if (!float.IsFinite(miterLimit) ||
            miterLimit < 1.0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(miterLimit),
                "Ink ribbon miter limit must be finite and at least one.");
        }

        var vertices = new List<Vector2>();
        foreach (var contour in contours)
        {
            AppendContour(
                vertices,
                contour,
                halfWidth,
                miterLimit);
        }
        return vertices.ToArray();
    }

    private static void AppendContour(
        List<Vector2> vertices,
        IReadOnlyList<Point2> contour,
        float halfWidth,
        float miterLimit)
    {
        var points = new List<Vector2d>(
            contour.Count);
        foreach (var point in contour)
        {
            if (!double.IsFinite(point.X) ||
                !double.IsFinite(point.Y))
            {
                continue;
            }
            var candidate =
                new Vector2d(point.X, point.Y);
            if (points.Count == 0 ||
                Vector2d.Distance(
                    points[^1],
                    candidate) >
                    DuplicateTolerance)
            {
                points.Add(candidate);
            }
        }
        if (points.Count < 2)
        {
            return;
        }

        var segmentNormals =
            new List<Vector2d>(
                points.Count - 1);
        for (var index = 1;
             index < points.Count;
             index++)
        {
            var delta =
                points[index] -
                points[index - 1];
            var length = delta.Length;
            var tangent = delta / length;
            segmentNormals.Add(
                new Vector2d(
                    -tangent.Y,
                    tangent.X));
        }

        var vertexNormals =
            new List<Vector2d>(
                points.Count)
            {
                segmentNormals[0]
            };
        for (var index = 1;
             index < segmentNormals.Count;
             index++)
        {
            var previous =
                segmentNormals[index - 1];
            var following =
                segmentNormals[index];
            var sum = previous + following;
            var length = sum.Length;
            if (length <= DuplicateTolerance)
            {
                vertexNormals.Add(following);
                continue;
            }
            var bisector = sum / length;
            var along = Math.Abs(
                Vector2d.Dot(
                    bisector,
                    following));
            var scale = Math.Min(
                miterLimit,
                1.0 / Math.Max(
                    along,
                    DuplicateTolerance));
            vertexNormals.Add(
                bisector * scale);
        }
        vertexNormals.Add(segmentNormals[^1]);

        var left = new Vector2d[points.Count];
        var right = new Vector2d[points.Count];
        for (var index = 0;
             index < points.Count;
             index++)
        {
            var offset =
                vertexNormals[index] *
                halfWidth;
            left[index] = points[index] + offset;
            right[index] = points[index] - offset;
        }

        for (var index = 0;
             index < points.Count - 1;
             index++)
        {
            Add(vertices, left[index]);
            Add(vertices, right[index]);
            Add(vertices, left[index + 1]);
            Add(vertices, right[index]);
            Add(vertices, right[index + 1]);
            Add(vertices, left[index + 1]);
        }
    }

    private static void Add(
        List<Vector2> vertices,
        Vector2d point)
    {
        vertices.Add(
            new Vector2(
                (float)point.X,
                (float)point.Y));
    }
}
