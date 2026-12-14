using System.Globalization;
using System.Text.RegularExpressions;

namespace ConverterV2.NativePlanning;

public static partial class GCodeProgramIdentityReader
{
    public static CmykProgramIdentity Read(string gcode)
    {
        ArgumentNullException.ThrowIfNull(gcode);
        var frame = FrameCenterHeader().Match(gcode);
        var profile = ProfileHeader().Match(gcode);
        var reach = ReachHeader().Match(gcode);
        var rowAngle = RowAngleHeader().Match(gcode);
        var programScale = ProgramScaleHeader().Match(gcode);
        return new CmykProgramIdentity(
            HasG54().IsMatch(gcode),
            frame.Success
                ? Pair(frame)
                : null,
            profile.Success
                ? profile.Groups["fingerprint"].Value.ToLowerInvariant()
                : null,
            reach.Success
                ? Number(reach.Groups["reach"].Value)
                : null,
            reach.Success
                ? Number(reach.Groups["reserve"].Value)
                : null,
            reach.Success
                ? Number(reach.Groups["pen"].Value)
                : null,
            reach.Success
                ? Number(reach.Groups["planning"].Value)
                : null,
            rowAngle.Success
                ? Number(rowAngle.Groups["angle"].Value)
                : null,
            programScale.Success
                ? Number(programScale.Groups["scale"].Value)
                : null,
            programScale.Success
                ? programScale.Groups["schedule"].Value
                : null);
    }

    private static double[] Pair(Match match)
    {
        return
        [
            Number(match.Groups["x"].Value),
            Number(match.Groups["y"].Value)
        ];
    }

    private static double Number(string value)
    {
        return double.Parse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(
        @"^\(frame center (?<x>-?[\d.]+),(?<y>-?[\d.]+) mm, bed motion .+\)$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex FrameCenterHeader();

    [GeneratedRegex(
        @"^\(bed compensation (?<fingerprint>[0-9a-fA-F]+), coverage",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ProfileHeader();

    [GeneratedRegex(
        @"^\(reach guard (?<reach>-?[\d.]+) mm, compensation reserve " +
        @"(?<reserve>-?[\d.]+) mm, pen radius (?<pen>-?[\d.]+) mm, " +
        @"planning radius (?<planning>-?[\d.]+) mm\)$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ReachHeader();

    [GeneratedRegex(
        @"^\(program scale (?<scale>[\d.]+), A schedule " +
        @"(?<schedule>[A-Za-z0-9_.-]+)\)$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ProgramScaleHeader();

    [GeneratedRegex(
        @"at row angle (?<angle>-?[\d.]+) deg",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex RowAngleHeader();

    [GeneratedRegex(
        @"^G54\s*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex HasG54();
}
