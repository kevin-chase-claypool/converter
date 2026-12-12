using ConverterV2.Domain.Primitives;

namespace ConverterV2.Domain.Geometry;

public abstract record GeometrySegment;

public sealed record LineSegment(Point2 Start, Point2 End) : GeometrySegment;

public sealed record CubicBezierSegment(
    Point2 Start,
    Point2 FirstControl,
    Point2 SecondControl,
    Point2 End) : GeometrySegment;

public sealed record QuadraticBezierSegment(
    Point2 Start,
    Point2 Control,
    Point2 End) : GeometrySegment;

public sealed record ArcSegment(
    Point2 Start,
    Point2 End,
    double RadiusX,
    double RadiusY,
    double RotationDegrees,
    bool LargeArc,
    bool Sweep) : GeometrySegment;
