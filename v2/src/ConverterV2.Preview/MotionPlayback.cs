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
                        position,
                        position + length));
                    position += length;
                }
            }
        }
        _segments = segments.ToArray();
        TotalDistanceMillimeters = position;
        CurrentPosition = new MachinePosition(0.0, 0.0, 0.0);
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

    public string CurrentCommand { get; private set; } =
        "Ready to preview";

    public void Reset()
    {
        PositionMillimeters = 0.0;
        CurrentPosition = _segments.Length == 0
            ? new MachinePosition(0.0, 0.0, 0.0)
            : _segments[0].Motion.Start;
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

    public GpuScene BuildScene()
    {
        var paths = new List<GpuPath>(Math.Max(1, _segments.Length * 2));
        var boundsSource = new List<Point2>(_segments.Length * 2);
        var completedDraw = new Vector3(0.12f, 0.82f, 0.92f);
        var completedTravel = new Vector3(0.78f, 0.51f, 0.16f);
        var pendingDraw = new Vector3(0.20f, 0.28f, 0.35f);
        var pendingTravel = new Vector3(0.10f, 0.15f, 0.21f);
        var headColor = new Vector3(1.0f, 0.12f, 0.06f);

        foreach (var segment in _segments)
        {
            var start = ToPoint(segment.Motion.Start);
            var end = ToPoint(segment.Motion.End);
            boundsSource.Add(start);
            boundsSource.Add(end);
            var completedColor = segment.Motion.Kind == MotionEventKind.Draw
                ? completedDraw
                : completedTravel;
            var pending = segment.Motion.Kind == MotionEventKind.Draw
                ? pendingDraw
                : pendingTravel;

            if (PositionMillimeters >= segment.EndDistance - 1e-9)
            {
                AddSegment(paths, segment.Motion, start, end, completedColor);
            }
            else if (PositionMillimeters <= segment.StartDistance + 1e-9)
            {
                AddSegment(paths, segment.Motion, start, end, pending);
            }
            else
            {
                var fraction =
                    (PositionMillimeters - segment.StartDistance) /
                    (segment.EndDistance - segment.StartDistance);
                var currentPoint = ToPoint(Interpolate(segment.Motion, fraction));
                AddSegment(
                    paths,
                    segment.Motion,
                    start,
                    currentPoint,
                    completedColor);
                AddSegment(
                    paths,
                    segment.Motion,
                    currentPoint,
                    end,
                    pending);
            }
        }

        var currentVector = new Vector2(
            (float)CurrentPosition.X,
            (float)CurrentPosition.Y);
        var markerRadius = (float)(_segments.Length == 0
            ? 1.0
            : Math.Max(
                0.35,
                Math.Max(
                    boundsSource.Max(point => Math.Abs(point.X)),
                    boundsSource.Max(point => Math.Abs(point.Y))) * 0.012));
        paths.Add(new GpuPath(
            "playback-head-x",
            [
                currentVector - new Vector2(markerRadius, 0.0f),
                currentVector + new Vector2(markerRadius, 0.0f)
            ],
            headColor));
        paths.Add(new GpuPath(
            "playback-head-y",
            [
                currentVector - new Vector2(0.0f, markerRadius),
                currentVector + new Vector2(0.0f, markerRadius)
            ],
            headColor));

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
            guideCenter: Vector2.Zero);
    }

    private void UpdateState()
    {
        if (PositionMillimeters >= TotalDistanceMillimeters)
        {
            var last = _segments.LastOrDefault();
            if (last is not null)
            {
                CurrentPosition = last.Motion.End;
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
        MotionEvent motion,
        Point2 start,
        Point2 end,
        Vector3 color)
    {
        if (start.DistanceTo(end) <= 1e-9)
        {
            return;
        }
        paths.Add(new GpuPath(
            $"{motion.Kind.ToString().ToLowerInvariant()}-{motion.ContourIndex}",
            [
                new Vector2((float)start.X, (float)start.Y),
                new Vector2((float)end.X, (float)end.Y)
            ],
            color));
    }

    private static Point2 ToPoint(MachinePosition position)
    {
        return new Point2(position.X, position.Y);
    }

    private sealed record PlaybackSegment(
        MotionEvent Motion,
        double StartDistance,
        double EndDistance);
}
