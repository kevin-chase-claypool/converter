namespace ConverterV2.Sender.Core;

public static class ControllerInputFlags
{
    public static string GetNonProbeFlags(string? inputPinFlags)
    {
        if (string.IsNullOrWhiteSpace(inputPinFlags))
        {
            return string.Empty;
        }

        return new string(
            inputPinFlags
                .Trim()
                .Where(flag => flag != 'P')
                .ToArray());
    }
}
