namespace ConverterV2.NativePlanning;

internal static class CmykScreenAngles
{
    private static readonly IReadOnlyDictionary<CmykChannel, double>
        FixedAngles =
            new Dictionary<CmykChannel, double>
            {
                [CmykChannel.Cyan] = 22.5,
                [CmykChannel.Magenta] = 67.5,
                [CmykChannel.Yellow] = 0.0,
                [CmykChannel.Black] = 45.0
            };

    private static readonly IReadOnlyDictionary<CmykChannel, double>
        WaveAngles =
            new Dictionary<CmykChannel, double>
            {
                [CmykChannel.Cyan] = 45.0,
                [CmykChannel.Magenta] = 67.5,
                [CmykChannel.Yellow] = 22.5,
                [CmykChannel.Black] = 0.0
            };

    public static IReadOnlyDictionary<CmykChannel, double>
        ResolveFixed(
            IReadOnlyDictionary<CmykChannel, double>? values,
            CmykFixedAngleScreenStyle style)
    {
        return Resolve(
            values,
            UsesWaveBedSpread(style)
                ? WaveAngles
                : FixedAngles);
    }

    public static IReadOnlyDictionary<CmykChannel, double>
        ResolveShared(
            IReadOnlyDictionary<CmykChannel, double>? values,
            CmykFixedAngleScreenStyle style)
    {
        var defaults = UsesWaveBedSpread(style)
            ? WaveAngles
            : CmykSetContract.Channels.ToDictionary(
                channel => channel,
                CmykSetContract.DefaultScreenAngleDegrees);
        return Resolve(values, defaults);
    }

    public static bool UsesWaveBedSpread(
        CmykFixedAngleScreenStyle style)
    {
        return style is
            CmykFixedAngleScreenStyle.WavesEven or
            CmykFixedAngleScreenStyle.WavesFixed or
            CmykFixedAngleScreenStyle.WavesFidelity or
            CmykFixedAngleScreenStyle.WavesColor;
    }

    private static IReadOnlyDictionary<CmykChannel, double> Resolve(
        IReadOnlyDictionary<CmykChannel, double>? values,
        IReadOnlyDictionary<CmykChannel, double> defaults)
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
                        : defaults[channel];
                if (!double.IsFinite(value))
                {
                    throw new ArgumentException(
                        $"{CmykSetContract.Label(channel)} angle must be finite.");
                }
                return value;
            });
    }
}
