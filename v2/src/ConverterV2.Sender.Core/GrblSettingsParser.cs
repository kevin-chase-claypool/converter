using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ConverterV2.Sender.Core;

public static partial class GrblSettingsParser
{
    private static readonly IReadOnlyDictionary<int, SettingDescriptor> Catalog =
        CreateCatalog();

    public static IReadOnlyList<ControllerSettingValue> Parse(
        IEnumerable<string> responseLines)
    {
        ArgumentNullException.ThrowIfNull(responseLines);
        var settings = new SortedDictionary<int, ControllerSettingValue>();
        foreach (var rawLine in responseLines)
        {
            if (rawLine is null)
            {
                continue;
            }

            var line = rawLine.Trim();
            if (line.Length == 0 ||
                line.StartsWith('<') ||
                line.StartsWith(';') ||
                string.Equals(line, "ok", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("$N", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("$I", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("$G", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (line.StartsWith("error:", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("ALARM:", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Controller rejected the settings read: {line}");
            }

            if (!line.StartsWith('$'))
            {
                continue;
            }

            var match = SettingLine().Match(line);
            if (!match.Success)
            {
                throw new InvalidDataException(
                    $"Malformed grblHAL setting line: {line}");
            }

            var id = int.Parse(
                match.Groups["id"].Value,
                CultureInfo.InvariantCulture);
            var rawValue = match.Groups["value"].Value.Trim();
            if (rawValue.Length == 0)
            {
                throw new InvalidDataException(
                    $"grblHAL setting ${id} has no value.");
            }

            if (settings.ContainsKey(id))
            {
                throw new InvalidDataException(
                    $"grblHAL settings response contains duplicate ${id}.");
            }

            var descriptor = Catalog.TryGetValue(id, out var known)
                ? known
                : SettingDescriptor.Unknown;
            if (descriptor.IsNumeric &&
                (!double.TryParse(
                    rawValue,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var numeric) ||
                 !double.IsFinite(numeric)))
            {
                throw new InvalidDataException(
                    $"grblHAL setting ${id} must be numeric; received '{rawValue}'.");
            }

            settings.Add(
                id,
                new ControllerSettingValue(
                    id,
                    descriptor.LabelFor(id),
                    rawValue,
                    descriptor.Group,
                    descriptor.Unit,
                    IsReadOnly: true));
        }

        return settings.Values.ToArray();
    }

    public static ControllerConfigurationSnapshot CreateSnapshot(
        string mode,
        string identity,
        string? firmware,
        IEnumerable<string> responseLines,
        DateTimeOffset capturedAt,
        long revision = 1)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        ArgumentException.ThrowIfNullOrWhiteSpace(identity);
        ArgumentOutOfRangeException.ThrowIfLessThan(revision, 1);
        var settings = Parse(responseLines);
        return new ControllerConfigurationSnapshot(
            mode.Trim(),
            identity.Trim(),
            string.IsNullOrWhiteSpace(firmware) ? null : firmware.Trim(),
            capturedAt,
            revision,
            ComputeFingerprint(settings),
            IsFresh: true,
            Error: null,
            settings);
    }

    public static string ComputeFingerprint(
        IReadOnlyList<ControllerSettingValue> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var canonical = new StringBuilder();
        foreach (var setting in settings.OrderBy(item => item.Id))
        {
            canonical.Append(
                FormattableString.Invariant(
                    $"${setting.Id}={setting.RawValue}\n"));
        }

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(canonical.ToString()));
        return Convert.ToHexString(hash)
            .ToLowerInvariant()[..12];
    }

    private static IReadOnlyDictionary<int, SettingDescriptor> CreateCatalog()
    {
        var catalog = new Dictionary<int, SettingDescriptor>
        {
            [10] = new(
                "Status report options",
                "Reporting",
                IsNumeric: true),
            [11] = new(
                "Junction deviation",
                "Motion",
                "mm",
                true),
            [12] = new(
                "Arc tolerance",
                "Motion",
                "mm",
                true),
            [13] = new(
                "Report in inches",
                "Reporting",
                IsNumeric: true),
            [20] = new(
                "Homing enable mask",
                "Homing",
                IsNumeric: true),
            [21] = new(
                "Hard limits enable",
                "Homing",
                IsNumeric: true),
            [22] = new(
                "Homing cycle enable",
                "Homing",
                IsNumeric: true),
            [23] = new(
                "Homing direction invert mask",
                "Homing",
                IsNumeric: true),
            [24] = new(
                "Homing feed",
                "Homing",
                "mm/min",
                true),
            [25] = new(
                "Homing seek",
                "Homing",
                "mm/min",
                true),
            [26] = new(
                "Homing debounce",
                "Homing",
                "ms",
                true),
            [27] = new(
                "Homing pull-off",
                "Homing",
                "mm",
                true),
            [60] = new(
                "Restore overrides",
                "Runtime overrides",
                IsNumeric: true),
            [63] = new(
                "Feed hold actions",
                "Runtime overrides",
                IsNumeric: true),
            [70] = new(
                "Network services",
                "Communication",
                IsNumeric: true)
        };

        foreach (var (axisIndex, axis) in new[]
                 {
                     "X",
                     "Y",
                     "Z",
                     "A",
                     "B"
                 }.Select((axis, index) => (index, axis)))
        {
            catalog[100 + axisIndex] = new(
                $"{axis}-axis steps/mm",
                "Axes and geometry",
                "steps/mm",
                true);
            catalog[110 + axisIndex] = new(
                $"{axis}-axis max rate",
                "Motion rates",
                "mm/min",
                true);
            catalog[120 + axisIndex] = new(
                $"{axis}-axis acceleration",
                "Motion rates",
                "mm/s²",
                true);
            catalog[130 + axisIndex] = new(
                $"{axis}-axis max travel",
                "Axes and geometry",
                "mm",
                true);
        }

        return catalog;
    }

    [GeneratedRegex(
        @"^\$(?<id>\d+)\s*=\s*(?<value>.*)$",
        RegexOptions.CultureInvariant)]
    private static partial Regex SettingLine();

    private sealed record SettingDescriptor(
        string Label,
        string Group,
        string? Unit,
        bool IsNumeric)
    {
        public static SettingDescriptor Unknown { get; } =
            new(string.Empty, "Other / unknown", null, IsNumeric: false);

        public SettingDescriptor(
            string label,
            string group,
            bool IsNumeric)
            : this(label, group, null, IsNumeric)
        {
        }

        public string LabelFor(int id)
        {
            return string.IsNullOrEmpty(Label) ? $"${id}" : Label;
        }
    }
}
