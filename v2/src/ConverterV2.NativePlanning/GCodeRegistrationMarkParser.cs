using System.Globalization;
using System.Text.RegularExpressions;
using ConverterV2.Domain.Primitives;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

internal sealed record ParsedRegistrationArm(
    CmykChannel Channel,
    string MarkId,
    string Arm,
    double[] ExpectedCenterMm,
    double[] PenOffsetMm,
    Point2 CenterMm,
    IReadOnlyList<double[]> EndpointsMm);

internal sealed record ParsedRegistrationChannel(
    double? ThetaRatio,
    IReadOnlyDictionary<(string MarkId, string Arm), ParsedRegistrationArm> Arms,
    IReadOnlyList<string> Errors);

internal static partial class GCodeRegistrationMarkParser
{
    private const int MaximumInverseIterations = 40;
    private const double InverseToleranceMm = 1e-10;

    public static ParsedRegistrationChannel Parse(
        CmykChannel channel,
        string gcode,
        PlannerSettings settings,
        IBedCompensationMap? compensation,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var ratioMatch = ThetaRatioHeader().Match(gcode);
        double? ratio = null;
        if (!ratioMatch.Success)
        {
            errors.Add(
                $"{CmykSetContract.ShortName(channel)} G-code has no theta-ratio identity.");
        }
        else
        {
            ratio = Number(ratioMatch.Groups["ratio"].Value);
        }

        var arms = new Dictionary<
            (string MarkId, string Arm),
            ParsedRegistrationArm>();
        ParsedMarker? current = null;
        var penDown = false;
        MachinePoint? previous = null;
        var drawPoints = new List<MachinePoint>();
        var lastA = 0.0;

        void FinishArm()
        {
            if (current is null ||
                drawPoints.Count < 2)
            {
                current = null;
                drawPoints.Clear();
                return;
            }
            if (ratio is null)
            {
                current = null;
                drawPoints.Clear();
                return;
            }

            try
            {
                var first = RecoverBedPoint(
                    drawPoints[0],
                    ratio.Value,
                    settings.Theta.ParkedARotatesXY,
                    compensation);
                var last = RecoverBedPoint(
                    drawPoints[^1],
                    ratio.Value,
                    settings.Theta.ParkedARotatesXY,
                    compensation);
                var center = new Point2(
                    (first.X + last.X) / 2.0,
                    (first.Y + last.Y) / 2.0);
                var key = (current.MarkId, current.Arm);
                if (arms.ContainsKey(key))
                {
                    errors.Add(
                        $"{CmykSetContract.ShortName(channel)} repeats registration " +
                        $"mark {current.MarkId}/{current.Arm}.");
                }
                else
                {
                    arms[key] = new ParsedRegistrationArm(
                        channel,
                        current.MarkId,
                        current.Arm,
                        current.ExpectedCenterMm,
                        current.PenOffsetMm,
                        center,
                        [
                            [first.X, first.Y],
                            [last.X, last.Y]
                        ]);
                }
            }
            catch (Exception exception)
                when (exception is InvalidDataException or OverflowException)
            {
                errors.Add(
                    $"{CmykSetContract.ShortName(channel)} marker " +
                    $"{current.MarkId}/{current.Arm} could not be recovered: " +
                    exception.Message);
            }
            current = null;
            drawPoints.Clear();
        }

        var lineNumber = 0;
        foreach (var rawLine in gcode
                     .Replace("\r\n", "\n")
                     .Replace('\r', '\n')
                     .Split('\n'))
        {
            lineNumber++;
            if ((lineNumber & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var line = rawLine.Trim();
            var marker = RegistrationMarkComment().Match(line);
            if (marker.Success)
            {
                if (current is not null)
                {
                    FinishArm();
                }
                current = new ParsedMarker(
                    marker.Groups["id"].Value,
                    marker.Groups["arm"].Value,
                    [
                        Number(marker.Groups["centerX"].Value),
                        Number(marker.Groups["centerY"].Value)
                    ],
                    [
                        Number(marker.Groups["offsetX"].Value),
                        Number(marker.Groups["offsetY"].Value)
                    ]);
                penDown = false;
                previous = null;
                drawPoints.Clear();
                continue;
            }
            if (PenDownCommand().IsMatch(line))
            {
                penDown = true;
                drawPoints.Clear();
                if (previous is not null)
                {
                    drawPoints.Add(previous.Value);
                }
                continue;
            }
            if (PenUpCommand().IsMatch(line))
            {
                if (current is not null)
                {
                    FinishArm();
                }
                penDown = false;
                continue;
            }

            var lineA = AWord().Match(line);
            if (lineA.Success)
            {
                lastA = Number(lineA.Groups["a"].Value);
            }
            var move = LinearMove().Match(line);
            if (!move.Success)
            {
                continue;
            }
            var x = Number(move.Groups["x"].Value);
            var y = Number(move.Groups["y"].Value);
            if (move.Groups["a"].Success)
            {
                lastA = Number(move.Groups["a"].Value);
            }
            previous = new MachinePoint(x, y, lastA);
            if (penDown &&
                current is not null &&
                string.Equals(
                    move.Groups["kind"].Value,
                    "1",
                    StringComparison.Ordinal))
            {
                drawPoints.Add(previous.Value);
            }
        }
        if (current is not null)
        {
            FinishArm();
        }
        return new ParsedRegistrationChannel(
            ratio,
            arms,
            errors);
    }

    private static Point2 RecoverBedPoint(
        MachinePoint machine,
        double thetaRatio,
        bool parkedARotatesXY,
        IBedCompensationMap? compensation)
    {
        var theta = machine.ADegrees / thetaRatio;
        if (compensation is null)
        {
            return parkedARotatesXY
                ? Rotate(
                    new Point2(machine.X, machine.Y),
                    -theta)
                : new Point2(machine.X, machine.Y);
        }

        var bed = parkedARotatesXY
            ? Rotate(
                new Point2(machine.X, machine.Y),
                -theta)
            : new Point2(machine.X, machine.Y);
        for (var iteration = 0;
             iteration < MaximumInverseIterations;
             iteration++)
        {
            var profilePoint = parkedARotatesXY
                ? bed
                : Rotate(bed, -theta);
            var correction = compensation.Correction(
                theta,
                profilePoint.X,
                profilePoint.Y);
            var candidate = parkedARotatesXY
                ? Rotate(
                    new Point2(
                        machine.X - correction.X,
                        machine.Y - correction.Y),
                    -theta)
                : new Point2(
                    machine.X - correction.X,
                    machine.Y - correction.Y);
            if (candidate.DistanceTo(bed) <=
                InverseToleranceMm)
            {
                return candidate;
            }
            bed = candidate;
        }
        throw new InvalidDataException(
            string.Create(
                CultureInfo.InvariantCulture,
                $"compensation inversion did not converge at " +
                $"{machine.X:F6},{machine.Y:F6} mm"));
    }

    private static Point2 Rotate(Point2 point, double degrees)
    {
        var radians = degrees * Math.PI / 180.0;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        return new Point2(
            (point.X * cosine) - (point.Y * sine),
            (point.X * sine) + (point.Y * cosine));
    }

    private static double Number(string value)
    {
        return double.Parse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture);
    }

    private sealed record ParsedMarker(
        string MarkId,
        string Arm,
        double[] ExpectedCenterMm,
        double[] PenOffsetMm);

    private readonly record struct MachinePoint(
        double X,
        double Y,
        double ADegrees);

    [GeneratedRegex(
        @"^\(registration mark id=(?<id>[A-Za-z0-9_.-]+) " +
        @"arm=(?<arm>[A-Za-z0-9_.-]+) " +
        @"center=(?<centerX>-?[\d.]+),(?<centerY>-?[\d.]+) " +
        @"offset=(?<offsetX>-?[\d.]+),(?<offsetY>-?[\d.]+) mm\)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex RegistrationMarkComment();

    [GeneratedRegex(
        @"^\(theta ratio (?<ratio>[\d.]+) motor deg per bed deg, " +
        @"offset -?[\d.]+\)$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ThetaRatioHeader();

    [GeneratedRegex(
        @"(?:^|\s)M3(?:\.\d+)?(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PenDownCommand();

    [GeneratedRegex(
        @"(?:^|\s)M5(?:\.\d+)?(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PenUpCommand();

    [GeneratedRegex(
        @"^\s*G[01]\b[^(]*\bA(?<a>-?[\d.]+)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AWord();

    [GeneratedRegex(
        @"^G(?<kind>[01])\s+X(?<x>-?[\d.]+)\s+Y(?<y>-?[\d.]+)" +
        @"(?:\s+A(?<a>-?[\d.]+))?(?:\s+F[\d.]+)?",
        RegexOptions.CultureInvariant)]
    private static partial Regex LinearMove();
}
