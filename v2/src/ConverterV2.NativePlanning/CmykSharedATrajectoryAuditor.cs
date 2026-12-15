using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

internal static partial class CmykSharedATrajectoryAuditor
{
    public const int CoordinateDecimalPlaces = 6;

    private const double AngleToleranceDegrees = 0.01;
    private const int ReportedFailuresPerChannel = 3;
    private static readonly byte[] LineFeed = [10];

    public static (
        IReadOnlyList<string> Errors,
        int DrawMoveCount,
        string DrawASequenceHash) ValidatePlanned(
        CmykChannel channel,
        MotionProgram program,
        SharedThetaSchedule schedule,
        double driveRatio)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(schedule);
        if (!double.IsFinite(driveRatio) || driveRatio <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(driveRatio));
        }

        var errors = new List<string>();
        var drawMoveCount = 0;
        var failures = 0;
        var worst = 0.0;
        using var hash = IncrementalHash.CreateHash(
            HashAlgorithmName.SHA256);
        var shortName = CmykSetContract.ShortName(channel);
        foreach (var motion in program.Events)
        {
            if (motion.Kind is not
                (MotionEventKind.PenDown or MotionEventKind.Draw))
            {
                continue;
            }
            var expectedTheta = schedule.Sample(
                motion.BedPoint.X,
                motion.BedPoint.Y);
            var difference = Math.Abs(
                motion.BedAngleDegrees - expectedTheta);
            worst = Math.Max(worst, difference);
            if (difference > AngleToleranceDegrees)
            {
                failures++;
                if (failures <= ReportedFailuresPerChannel)
                {
                    errors.Add(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"{shortName} planned shared-A {MotionKind(motion.Kind)} at paper {motion.BedPoint.X:F4},{motion.BedPoint.Y:F4} mm has {motion.BedAngleDegrees:F4} deg but the common schedule requires {expectedTheta:F4} deg ({difference:F4} deg difference, limit {AngleToleranceDegrees:F2} deg)."));
                }
            }
            if (motion.Kind == MotionEventKind.Draw)
            {
                drawMoveCount++;
                AppendAngle(
                    hash,
                    motion.End.ADegrees,
                    CoordinateDecimalPlaces);
                var emittedTheta =
                    motion.End.ADegrees / driveRatio;
                if (Math.Abs(
                        emittedTheta -
                        motion.BedAngleDegrees) >
                    AngleToleranceDegrees)
                {
                    failures++;
                    if (failures <= ReportedFailuresPerChannel)
                    {
                        errors.Add(
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"{shortName} planned draw motor A {motion.End.ADegrees:F6} deg does not encode the scheduled {motion.BedAngleDegrees:F4} bed degree angle."));
                    }
                }
            }
        }
        if (drawMoveCount == 0)
        {
            errors.Add(
                $"{shortName} planned no draw moves for shared-A verification.");
        }
        else if (failures > ReportedFailuresPerChannel)
        {
            errors.Add(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{shortName} has {failures - ReportedFailuresPerChannel} additional planned shared-A mismatches (worst {worst:F4} deg)."));
        }
        var sequenceHash = Convert.ToHexStringLower(
            hash.GetHashAndReset());
        return (errors, drawMoveCount, sequenceHash);
    }

    public static IReadOnlyList<string> AuditEmitted(
        IReadOnlyDictionary<CmykChannel, string> programs,
        CmykSharedATrajectoryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(programs);
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.CoordinateDecimalPlaces is < 4 or > 6)
        {
            return
            [
                "Shared-A trajectory evidence has invalid G-code coordinate precision."
            ];
        }
        var errors = new List<string>();
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!programs.TryGetValue(channel, out var gcode))
            {
                continue;
            }
            var shortName = CmykSetContract.ShortName(channel);
            if (!evidence.DrawMoveCounts.TryGetValue(
                    channel,
                    out var expectedCount) ||
                !evidence.DrawASequenceHashes.TryGetValue(
                    channel,
                    out var expectedHash))
            {
                errors.Add(
                    $"{shortName} has no planned shared-A draw evidence.");
                continue;
            }
            var (actualCount, actualHash) = ReadDrawASequence(
                gcode,
                evidence.CoordinateDecimalPlaces);
            if (actualCount != expectedCount)
            {
                errors.Add(
                    $"{shortName} emitted {actualCount} drawing moves but the " +
                    $"shared-A plan contains {expectedCount}.");
                continue;
            }
            if (!string.Equals(
                    actualHash,
                    expectedHash,
                    StringComparison.Ordinal))
            {
                errors.Add(
                    $"{shortName} emitted draw A sequence hash {actualHash} " +
                    $"differs from the exact scheduled plan {expectedHash}.");
            }
        }
        return errors;
    }

    private static (
        int DrawMoveCount,
        string DrawASequenceHash) ReadDrawASequence(
        string gcode,
        int decimalPlaces)
    {
        var a = 0.0;
        var penDown = false;
        var drawMoveCount = 0;
        using var hash = IncrementalHash.CreateHash(
            HashAlgorithmName.SHA256);
        foreach (var rawLine in gcode
                     .Replace("\r\n", "\n")
                     .Replace('\r', '\n')
                     .Split('\n'))
        {
            var line = rawLine.Trim();
            if (PenDownCommand().IsMatch(line))
            {
                penDown = true;
                continue;
            }
            if (PenUpCommand().IsMatch(line))
            {
                penDown = false;
                continue;
            }
            if (!LinearMove().IsMatch(line) ||
                line.Contains("G53", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var nextX = WordValue(XWord(), line);
            var nextY = WordValue(YWord(), line);
            var nextA = WordValue(AWord(), line);
            if (nextX is null &&
                nextY is null &&
                nextA is null)
            {
                continue;
            }
            a = nextA ?? a;
            if (!penDown)
            {
                continue;
            }
            drawMoveCount++;
            AppendAngle(
                hash,
                a,
                decimalPlaces);
        }
        return (
            drawMoveCount,
            Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    private static void AppendAngle(
        IncrementalHash hash,
        double angleDegrees,
        int decimalPlaces)
    {
        hash.AppendData(
            Encoding.UTF8.GetBytes(
                NativeGCodeWriter.FormatNumber(
                    angleDegrees,
                    decimalPlaces)));
        hash.AppendData(LineFeed);
    }

    private static string MotionKind(
        MotionEventKind kind)
    {
        return kind == MotionEventKind.PenDown
            ? "pen-down point"
            : "draw move";
    }

    private static double? WordValue(
        Regex pattern,
        string line)
    {
        var match = pattern.Match(line);
        return match.Success &&
               double.TryParse(
                   match.Groups["value"].Value,
                   NumberStyles.Float,
                   CultureInfo.InvariantCulture,
                   out var value)
            ? value
            : null;
    }

    [GeneratedRegex(
        @"^(?:G0|G1)(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LinearMove();

    [GeneratedRegex(
        @"(?:^|\s)M3(?:\.\d+)?(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PenDownCommand();

    [GeneratedRegex(
        @"(?:^|\s)M5(?:\.\d+)?(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PenUpCommand();

    [GeneratedRegex(
        @"(?:^|\s)X(?<value>[-+]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex XWord();

    [GeneratedRegex(
        @"(?:^|\s)Y(?<value>[-+]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex YWord();

    [GeneratedRegex(
        @"(?:^|\s)A(?<value>[-+]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AWord();
}
