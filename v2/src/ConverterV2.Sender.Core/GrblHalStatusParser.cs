using System.Globalization;

namespace ConverterV2.Sender.Core;

public static class GrblHalStatusParser
{
    public static bool TryParseCoordinateSystemOffset(
        IEnumerable<string> lines,
        string coordinateSystem,
        out GrblHalMachinePosition? offset)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateSystem);
        offset = null;
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }
            var start = line.IndexOf('[');
            var end = line.LastIndexOf(']');
            if (start < 0 || end <= start)
            {
                continue;
            }
            var content = line[(start + 1)..end];
            var separator = content.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }
            var key = content[..separator].Trim();
            if (!string.Equals(
                    key,
                    coordinateSystem,
                    StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(
                    key,
                    "$" + coordinateSystem,
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            offset = ParsePosition(content[(separator + 1)..]);
            return true;
        }
        return false;
    }

    public static bool TryParse(string line, out GrblHalStatusReport? report)
    {
        report = null;
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var start = line.IndexOf('<');
        var end = line.LastIndexOf('>');
        if (start < 0 || end <= start)
        {
            return false;
        }

        var content = line[(start + 1)..end];
        var fields = content.Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length == 0 || string.IsNullOrWhiteSpace(fields[0]))
        {
            return false;
        }

        var rawState = fields[0].Trim();
        GrblHalMachinePosition? position = null;
        GrblHalMachinePosition? workCoordinateOffset = null;
        GrblHalMachinePosition? workPosition = null;
        int? feedOverridePercent = null;
        string? inputPinFlags = null;
        foreach (var field in fields.Skip(1))
        {
            var separator = field.IndexOf(':');
            if (separator <= 0)
            {
                continue;
            }

            var key = field[..separator];
            var value = field[(separator + 1)..];
            if (string.Equals(key, "MPos", StringComparison.OrdinalIgnoreCase))
            {
                position = ParsePosition(value);
                continue;
            }

            if (string.Equals(key, "WCO", StringComparison.OrdinalIgnoreCase))
            {
                workCoordinateOffset = ParsePosition(value);
                continue;
            }

            if (string.Equals(key, "WPos", StringComparison.OrdinalIgnoreCase))
            {
                workPosition = ParsePosition(value);
                continue;
            }

            if (string.Equals(key, "Ov", StringComparison.OrdinalIgnoreCase))
            {
                feedOverridePercent = ParseOverride(value);
                continue;
            }

            if (string.Equals(key, "Pn", StringComparison.OrdinalIgnoreCase))
            {
                inputPinFlags = string.IsNullOrWhiteSpace(value)
                    ? null
                    : value.Trim();
            }
        }

        report = new GrblHalStatusReport(
            ParseState(rawState),
            rawState,
            position,
            line.Trim(),
            feedOverridePercent,
            inputPinFlags,
            workCoordinateOffset,
            workPosition);
        return true;
    }

    private static GrblHalControllerState ParseState(string value)
    {
        var stateName = value
            .Split(':', 2, StringSplitOptions.TrimEntries)[0]
            .ToLowerInvariant();
        return stateName switch
        {
            "idle" => GrblHalControllerState.Idle,
            "run" => GrblHalControllerState.Run,
            "hold" => GrblHalControllerState.Hold,
            "jog" => GrblHalControllerState.Jog,
            "alarm" => GrblHalControllerState.Alarm,
            "door" => GrblHalControllerState.Door,
            "check" => GrblHalControllerState.Check,
            "home" => GrblHalControllerState.Home,
            "sleep" => GrblHalControllerState.Sleep,
            "tool" => GrblHalControllerState.Tool,
            _ => GrblHalControllerState.Unknown
        };
    }

    private static GrblHalMachinePosition ParsePosition(string value)
    {
        var values = value.Split(',');
        return new GrblHalMachinePosition(
            ParseCoordinate(values, 0),
            ParseCoordinate(values, 1),
            ParseCoordinate(values, 2),
            ParseCoordinate(values, 3),
            ParseCoordinate(values, 4));
    }

    private static double? ParseCoordinate(string[] values, int index)
    {
        if (index >= values.Length ||
            !double.TryParse(
                values[index],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var value))
        {
            return null;
        }

        return value;
    }

    private static int? ParseOverride(string value)
    {
        var first = value.Split(',', 2)[0];
        return int.TryParse(
            first,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var percent)
                ? Math.Clamp(percent, 0, 300)
                : null;
    }
}
