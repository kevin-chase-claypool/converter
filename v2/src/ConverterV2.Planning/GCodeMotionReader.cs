using System.Globalization;
using System.Text.RegularExpressions;
using ConverterV2.Domain.Primitives;

namespace ConverterV2.Planning;

public static partial class GCodeMotionReader
{
    public static MotionProgram ReadFile(
        string path,
        PlannerSettingsProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return ReadText(File.ReadAllText(path), Path.GetFullPath(path), profile);
    }

    public static MotionProgram ReadText(
        string gcode,
        string sourcePath,
        PlannerSettingsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(gcode);
        ArgumentNullException.ThrowIfNull(profile);
        PlannerSettingsProfiles.Validate(profile);

        var settings = profile.Settings;
        var events = new List<MotionEvent>();
        var diagnostics = new List<PlanMotionDiagnostic>();
        var current = new MachinePosition(0.0, 0.0, 0.0);
        var currentFeed = settings.Motion.FeedRateMmPerMinute;
        var penDown = false;
        var contourIndex = 0;
        var drawLength = 0.0;
        var travelLength = 0.0;
        var duration = TimeSpan.Zero;
        var pointCount = 1;

        foreach (var rawLine in gcode.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
            {
                continue;
            }
            if (ContourComment().IsMatch(line))
            {
                contourIndex++;
                continue;
            }
            if (line.StartsWith('('))
            {
                continue;
            }
            if (EndProgram().IsMatch(line))
            {
                break;
            }
            if (line.Contains("G53", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var feed = WordValue(line, 'F');
            if (feed is > 0.0)
            {
                currentFeed = feed.Value;
            }

            if (PenDownCommand().IsMatch(line))
            {
                if (!penDown)
                {
                    penDown = true;
                    events.Add(CreatePenEvent(
                        MotionEventKind.PenDown,
                        current,
                        current,
                        settings,
                        contourIndex));
                }
                continue;
            }
            if (PenUpCommand().IsMatch(line))
            {
                if (penDown)
                {
                    penDown = false;
                    events.Add(CreatePenEvent(
                        MotionEventKind.PenUp,
                        current,
                        current,
                        settings,
                        contourIndex));
                }
                continue;
            }
            if (!LinearMove().IsMatch(line))
            {
                continue;
            }

            var end = new MachinePosition(
                WordValue(line, 'X') ?? current.X,
                WordValue(line, 'Y') ?? current.Y,
                WordValue(line, 'A') ?? current.ADegrees);
            var distance = Distance(current, end);
            if (distance <= 1e-9)
            {
                current = end;
                continue;
            }

            var eventDuration =
                distance / Math.Max(currentFeed, 1e-9) * 60_000.0;
            var kind = penDown ? MotionEventKind.Draw : MotionEventKind.Travel;
            var comment = MotionComment().Match(line) is { Success: true } match
                ? match.Groups[1].Value
                : penDown ? "draw" : "travel";
            events.Add(new MotionEvent(
                kind,
                current,
                end,
                ToBedPoint(end, settings),
                end.ADegrees / settings.Theta.DriveRatio,
                contourIndex,
                currentFeed,
                eventDuration,
                comment));
            if (penDown)
            {
                drawLength += distance;
            }
            else
            {
                travelLength += distance;
            }
            duration += TimeSpan.FromMilliseconds(eventDuration);
            current = end;
            pointCount++;
        }

        if (!events.Any(motion => motion.Kind == MotionEventKind.Draw))
        {
            throw new InvalidDataException(
                "G-code readback found no pen-down drawing motion.");
        }
        diagnostics.Add(new PlanMotionDiagnostic(
            "GCODE_READBACK",
            "Motion program reconstructed from saved G-code."));
        return new MotionProgram(
            Path.GetFullPath(sourcePath),
            events,
            diagnostics,
            events
                .Where(
                    motion =>
                        motion.Kind is MotionEventKind.Travel or MotionEventKind.Draw)
                .Select(motion => motion.ContourIndex)
                .Distinct()
                .Count(),
            pointCount,
            drawLength,
            travelLength,
            duration,
            settings.ResolveRegistrationPlan());
    }

    private static MotionEvent CreatePenEvent(
        MotionEventKind kind,
        MachinePosition start,
        MachinePosition end,
        PlannerSettings settings,
        int contourIndex)
    {
        return new MotionEvent(
            kind,
            start,
            end,
            ToBedPoint(end, settings),
            end.ADegrees / settings.Theta.DriveRatio,
            contourIndex,
            settings.Motion.FeedRateMmPerMinute,
            DurationMilliseconds: 0.0,
            kind == MotionEventKind.PenDown ? "M3" : "M5");
    }

    private static Point2 ToBedPoint(
        MachinePosition position,
        PlannerSettings settings)
    {
        if (!settings.Theta.ParkedARotatesXY)
        {
            return new Point2(position.X, position.Y);
        }
        var angle = -position.ADegrees / settings.Theta.DriveRatio * Math.PI / 180.0;
        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        return new Point2(
            (position.X * cos) - (position.Y * sin),
            (position.X * sin) + (position.Y * cos));
    }

    private static double Distance(MachinePosition start, MachinePosition end)
    {
        return Math.Sqrt(
            Math.Pow(end.X - start.X, 2.0) +
            Math.Pow(end.Y - start.Y, 2.0) +
            Math.Pow(end.ADegrees - start.ADegrees, 2.0));
    }

    private static double? WordValue(string line, char word)
    {
        var match = Regex.Match(
            line,
            $@"(?:^|\s){word}(?<value>[-+]?(?:\d+(?:\.\d*)?|\.\d+))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success &&
               double.TryParse(
                   match.Groups["value"].Value,
                   NumberStyles.Float,
                   CultureInfo.InvariantCulture,
                   out var value)
            ? value
            : null;
    }

    [GeneratedRegex(@"^\(\s*contour\s+\d+", RegexOptions.IgnoreCase)]
    private static partial Regex ContourComment();

    [GeneratedRegex(@"\bM(?:2|30)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EndProgram();

    [GeneratedRegex(@"(?:^|\s)M3(?:\.\d+)?(?:\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex PenDownCommand();

    [GeneratedRegex(@"(?:^|\s)M5(?:\.\d+)?(?:\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex PenUpCommand();

    [GeneratedRegex(@"^(?:G0|G00|G1|G01)(?:\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex LinearMove();

    [GeneratedRegex(@"\(([^)]*)\)\s*$")]
    private static partial Regex MotionComment();
}
