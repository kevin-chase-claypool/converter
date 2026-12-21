namespace ConverterV2.Sender.Core;

public static class ControllerInputFlags
{
    private const string PreferredFlagOrder = "XYZABCUVW";

    public static string GetNonProbeFlags(string? inputPinFlags)
    {
        if (string.IsNullOrWhiteSpace(inputPinFlags))
        {
            return string.Empty;
        }

        return Normalize(
            inputPinFlags
                .Trim()
                .Where(flag => flag != 'P'));
    }

    public static ControllerInputFlagEvaluation Evaluate(
        string? inputPinFlags,
        string? expectedAssertedInputPinFlags)
    {
        var observed = GetNonProbeFlags(inputPinFlags);
        var expected = Normalize(
            (expectedAssertedInputPinFlags ?? string.Empty)
                .Trim()
                .Where(flag => flag != 'P'));
        return new ControllerInputFlagEvaluation(
            observed,
            expected,
            string.Equals(observed, expected, StringComparison.Ordinal));
    }

    public static string NormalizeExpectedBaseline(string? expectedFlags)
    {
        return Normalize(
            (expectedFlags ?? string.Empty)
                .Trim()
                .Where(flag => flag != 'P'));
    }

    private static string Normalize(IEnumerable<char> flags)
    {
        return new string(
            flags
                .Distinct()
                .OrderBy(flag =>
                {
                    var index = PreferredFlagOrder.IndexOf(flag);
                    return index >= 0 ? index : PreferredFlagOrder.Length + flag;
                })
                .ToArray());
    }
}

public sealed record ControllerInputFlagEvaluation(
    string ObservedNonProbeFlags,
    string ExpectedNonProbeFlags,
    bool MatchesExactly);
