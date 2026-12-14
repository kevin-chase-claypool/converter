namespace ConverterV2.NativePlanning;

internal static class CmykPenOffsets
{
    public static IReadOnlyDictionary<CmykChannel, double[]>
        Resolve(
            IReadOnlyDictionary<CmykChannel, double[]>? values)
    {
        return CmykSetContract.Channels.ToDictionary(
            channel => channel,
            channel =>
            {
                var value =
                    values is not null &&
                    values.TryGetValue(
                        channel,
                        out var configured)
                        ? configured
                        : [0.0, 0.0];
                if (value.Length != 2 ||
                    value.Any(
                        component =>
                            !double.IsFinite(component)))
                {
                    throw new ArgumentException(
                        $"{CmykSetContract.Label(channel)} pen offset must contain two finite values.");
                }
                return (double[])value.Clone();
            });
    }
}
