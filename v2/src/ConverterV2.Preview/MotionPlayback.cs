using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;
using ConverterV2.Preview.Rendering;
using OpenTK.Mathematics;

namespace ConverterV2.Preview;

public sealed class MotionPlayback
{
    private readonly PlaybackSegment[] _segments;

    public MotionPlayback(MotionProgram program, double speedMillimetersPerSecond)
    {
        Program = program ?? throw new ArgumentNullException(nameof(program));
        if (!double.IsFinite(speedMillimetersPerSecond) ||
            speedMillimetersPerSecond <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(speedMillimetersPerSecond));
        }
        SpeedMillimetersPerSecond = speedMillimetersPerSecond;
        var segments = new List<PlaybackSegment>();
        var position = 0.0;
        var previousBedPoint = Point2.Origin;
        foreach (var motion in program.Events)
        {
            if (motion.Kind is MotionEventKind.Travel or MotionEventKind.Draw)
            {
                var length = Math.Sqrt(
                    Math.Pow(motion.End.X - motion.Start.X, 2.0) +
                    Math.Pow(motion.End.Y - motion.Start.Y, 2.0));
                if (length > 1e-9)
                {
                    segments.Add(new PlaybackSegment(
                        motion,
                        previousBedPoint,
                        motion.BedPoint,
                        position,
                        position + length));
                    position += length;
                }
            }
            previousBedPoint = motion.BedPoint;
        }
        _segments = segments.ToArray();
        TotalDistanceMillimeters = position;
        CurrentPosition = new MachinePosition(0.0, 0.0, 0.0);
        CurrentBedPoint = Point2.Origin;
    }

    public MotionProgram Program { get; }

    public double SpeedMillimetersPerSecond { get; }

    public double TotalDistanceMillimeters { get; }

    public double PositionMillimeters { get; private set; }

    public double Progress =>
        TotalDistanceMillimeters <= 1e-9
            ? 1.0
            : Math.Clamp(
                PositionMillimeters / TotalDistanceMillimeters,
                0.0,
                1.0);

    public bool IsComplete => Progress >= 1.0;

    public MachinePosition CurrentPosition { get; private set; }

    public Point2 CurrentBedPoint { get; private set; }

    public string CurrentCommand { get; private set; } =
        "Ready to preview";

    public void Reset()
    {
        PositionMillimeters = 0.0;
        CurrentPosition = _segments.Length == 0
            ? new MachinePosition(0.0, 0.0, 0.0)
            : _segments[0].Motion.Start;
        CurrentBedPoint = _segments.Length == 0
            ? Point2.Origin
            : _segments[0].StartBedPoint;
        CurrentCommand = "Ready to preview";
    }

    public bool Advance(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }
        if (IsComplete)
        {
            return false;
        }
        PositionMillimeters = Math.Min(
            TotalDistanceMillimeters,
            PositionMillimeters +
            (elapsed.TotalSeconds * SpeedMillimetersPerSecond));
        UpdateState();
        return !IsComplete;
    }

    public void Seek(double progress)
    {
        if (!double.IsFinite(progress))
        {
            throw new ArgumentOutOfRangeException(nameof(progress));
        }
        PositionMillimeters =
            Math.Clamp(progress, 0.0, 1.0) * TotalDistanceMillimeters;
        UpdateState();
    }

    public GpuScene BuildScene(
        bool showDrawing = true,
        bool showDrawingPath = false)
    {
        var paths = new List<GpuPath>(_segments.Length);
        var boundsSource = new List<Point2>(_segments.Length * 2);

        foreach (var segment in _segments)
        {
            if (segment.Motion.Kind == MotionEventKind.Travel)
            {
                if (showDrawingPath)
                {
                    var machineStart = new Point2(
                        segment.Motion.Start.X,
                        segment.Motion.Start.Y);
                    var machineEnd = new Point2(
                        segment.Motion.End.X,
                        segment.Motion.End.Y);
                    boundsSource.Add(machineStart);
                    boundsSource.Add(machineEnd);
                    AddSegment(
                        paths,
                        $"travel-path-{segment.Motion.ContourIndex}",
                        machineStart,
                        machineEnd,
                        new Vector3(0.15f, 0.55f, 1.0f),
                        opacity: 0.5f);
                }
                continue;
            }
            if (segment.Motion.Kind != MotionEventKind.Draw)
            {
                continue;
            }
            var start = segment.StartBedPoint;
            var end = segment.EndBedPoint;
            boundsSource.Add(start);
            boundsSource.Add(end);
            if (showDrawing)
            {
                AddSegment(
                    paths,
                    $"draw-{segment.Motion.ContourIndex}",
                    start,
                    end,
                    Vector3.Zero,
                    opacity: 1.0f);
            }
            if (showDrawingPath)
            {
                var machineStart = new Point2(
                    segment.Motion.Start.X,
                    segment.Motion.Start.Y);
                var machineEnd = new Point2(
                    segment.Motion.End.X,
                    segment.Motion.End.Y);
                boundsSource.Add(machineStart);
                boundsSource.Add(machineEnd);
                AddSegment(
                    paths,
                    $"draw-path-{segment.Motion.ContourIndex}",
                    machineStart,
                    machineEnd,
                    new Vector3(1.0f, 0.0f, 0.0f),
                    opacity: 0.5f);
            }
        }

        if (boundsSource.Count == 0)
        {
            boundsSource.Add(Point2.Origin);
        }
        var bounds = GeometryBounds.FromPoints(boundsSource);
        if (bounds.Width <= 0.0 || bounds.Height <= 0.0)
        {
            const double padding = 1.0;
            bounds = new GeometryBounds(
                bounds.MinX - padding,
                bounds.MinY - padding,
                bounds.MaxX + padding,
                bounds.MaxY + padding);
        }
        return new GpuScene(
            "Planned motion",
            bounds,
            paths,
            guideCenter: Vector2.Zero,
            backgroundColor: Vector3.One,
            overlays: [CreateGantryCross(CurrentBedPoint)]);
    }

    private void UpdateState()
    {
        if (PositionMillimeters >= TotalDistanceMillimeters)
        {
            var last = _segments.LastOrDefault();
            if (last is not null)
            {
                CurrentPosition = last.Motion.End;
                CurrentBedPoint = last.EndBedPoint;
                CurrentCommand = "Preview complete";
            }
            return;
        }

        var segment =
            _segments.FirstOrDefault(
                candidate =>
                    PositionMillimeters >= candidate.StartDistance &&
                    PositionMillimeters < candidate.EndDistance) ??
            _segments.FirstOrDefault();
        if (segment is null)
        {
            CurrentCommand = "No movement";
            return;
        }
        var fraction =
            (PositionMillimeters - segment.StartDistance) /
            (segment.EndDistance - segment.StartDistance);
        CurrentPosition = Interpolate(segment.Motion, fraction);
        CurrentBedPoint = new Point2(
            segment.StartBedPoint.X +
                ((segment.EndBedPoint.X - segment.StartBedPoint.X) *
                    fraction),
            segment.StartBedPoint.Y +
                ((segment.EndBedPoint.Y - segment.StartBedPoint.Y) *
                    fraction));
        CurrentCommand = segment.Motion.Comment;
    }

    private static MachinePosition Interpolate(
        MotionEvent motion,
        double fraction)
    {
        return new MachinePosition(
            motion.Start.X + ((motion.End.X - motion.Start.X) * fraction),
            motion.Start.Y + ((motion.End.Y - motion.Start.Y) * fraction),
            motion.Start.ADegrees +
            ((motion.End.ADegrees - motion.Start.ADegrees) * fraction));
    }

    private static void AddSegment(
        ICollection<GpuPath> paths,
        string name,
        Point2 start,
        Point2 end,
        Vector3 color,
        float opacity)
    {
        if (start.DistanceTo(end) <= 1e-9)
        {
            return;
        }
        paths.Add(new GpuPath(
            name,
            [
                new Vector2((float)start.X, (float)start.Y),
                new Vector2((float)end.X, (float)end.Y)
            ],
            color,
            Opacity: opacity));
    }

    private static GpuPath CreateGantryCross(Point2 center)
    {
        const float span = 1_000_000.0f;
        var x = (float)center.X;
        var y = (float)center.Y;
        return new GpuPath(
            "gantry-xy-axes",
            [
                new Vector2(x - span, y),
                new Vector2(x + span, y),
                new Vector2(x, y - span),
                new Vector2(x, y + span)
            ],
            new Vector3(0.25f, 0.68f, 1.0f),
            GpuPrimitive.LineList,
            GpuBlendMode.Alpha,
            Opacity: 0.22f);
    }

    private sealed record PlaybackSegment(
        MotionEvent Motion,
        Point2 StartBedPoint,
        Point2 EndBedPoint,
        double StartDistance,
        double EndDistance);
}
