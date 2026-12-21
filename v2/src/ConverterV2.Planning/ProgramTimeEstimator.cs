namespace ConverterV2.Planning;

public sealed record ProgramTimeEstimate(
    TimeSpan ProjectedDuration,
    TimeSpan ModelDuration,
    TimeSpan DrawMotion,
    TimeSpan TravelMotion,
    TimeSpan PenDwells,
    double MotionEstimateScale);

/// <summary>
/// V1-compatible controller-time projection: scale modeled draw/travel motion
/// by the display calibration, then add configured pen dwells without scaling.
/// This is not playback duration or a controller completion measurement.
/// </summary>
public static class ProgramTimeEstimator
{
    public static ProgramTimeEstimate Estimate(
        MotionProgram program,
        PlannerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(settings);
        var scale = settings.Preview.MotionEstimateScale;
        if (!double.IsFinite(scale) || scale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                "Motion estimate scale must be finite and positive.");
        }

        var drawMilliseconds = 0.0;
        var travelMilliseconds = 0.0;
        var penMilliseconds = 0.0;
        var firstPenDown = true;
        foreach (var motion in program.Events)
        {
            var duration = motion.DurationMilliseconds;
            if (!double.IsFinite(duration) || duration < 0.0)
            {
                throw new InvalidDataException(
                    "Motion event duration must be finite and non-negative.");
            }
            switch (motion.Kind)
            {
                case MotionEventKind.Draw:
                    drawMilliseconds += duration;
                    break;
                case MotionEventKind.Travel:
                    travelMilliseconds += duration;
                    break;
                case MotionEventKind.PenDown:
                    penMilliseconds += duration > 0.0
                        ? duration
                        : firstPenDown
                            ? settings.Pen.FirstDownMs
                            : settings.Pen.DownMs;
                    firstPenDown = false;
                    break;
                case MotionEventKind.PenUp:
                    penMilliseconds += duration > 0.0
                        ? duration
                        : settings.Pen.UpMs;
                    break;
            }
        }

        var modelMotionSeconds =
            (drawMilliseconds + travelMilliseconds) / 1000.0;
        var calibratedMotionSeconds =
            modelMotionSeconds * scale;
        var penSeconds = penMilliseconds / 1000.0;
        return new ProgramTimeEstimate(
            TimeSpan.FromSeconds(
                calibratedMotionSeconds + penSeconds),
            TimeSpan.FromSeconds(
                modelMotionSeconds + penSeconds),
            TimeSpan.FromMilliseconds(drawMilliseconds),
            TimeSpan.FromMilliseconds(travelMilliseconds),
            TimeSpan.FromMilliseconds(penMilliseconds),
            scale);
    }
}
