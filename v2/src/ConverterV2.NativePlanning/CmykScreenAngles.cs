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
        CumulativeParkedAngles =
            new Dictionary<CmykChannel, double>
            {
                [CmykChannel.Cyan] = 45.0,
                [CmykChannel.Magenta] = 67.5,
                [CmykChannel.Yellow] = 22.5,
                [CmykChannel.Black] = 0.0
            };

    private static readonly IReadOnlyDictionary<CmykChannel, double>
        WaveMachineYScreenAngles =
            CumulativeParkedAngles.ToDictionary(
                pair => pair.Key,
                pair => MachineYComplement(
                    pair.Value));

    public static IReadOnlyDictionary<CmykChannel, double>
        ResolveFixedScreen(
            IReadOnlyDictionary<CmykChannel, double>? values,
            CmykFixedAngleScreenStyle style)
    {
        return Resolve(
            values,
            style == CmykFixedAngleScreenStyle.WavesColor
                ? WaveMachineYScreenAngles
                : UsesWaveBedSpread(style)
                    ? CumulativeParkedAngles
                    : FixedAngles);
    }

    public static IReadOnlyDictionary<CmykChannel, double>
        ResolveFixedBed(
            IReadOnlyDictionary<CmykChannel, double>? values,
            CmykFixedAngleScreenStyle style)
    {
        _ = style;
        return Resolve(values, CumulativeParkedAngles);
    }

    public static IReadOnlyDictionary<CmykChannel, double>
        ResolveShared(
            IReadOnlyDictionary<CmykChannel, double>? values,
            CmykFixedAngleScreenStyle style)
    {
        var defaults =
            style == CmykFixedAngleScreenStyle.WavesColor
                ? WaveMachineYScreenAngles
                : UsesWaveBedSpread(style)
                    ? CumulativeParkedAngles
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

    private static double MachineYComplement(double bedAngleDegrees)
    {
        var angle = (90.0 - bedAngleDegrees) % 180.0;
        return angle < 0.0 ? angle + 180.0 : angle;
    }
}
