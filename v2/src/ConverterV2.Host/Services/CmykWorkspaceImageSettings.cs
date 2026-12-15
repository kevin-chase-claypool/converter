using ConverterV2.NativePlanning;

namespace ConverterV2.Host.Services;

public sealed record CmykWorkspaceImageSettings
{
    public bool AutoLevels { get; init; } = true;

    public double LevelClipPercent { get; init; } = 1.0;

    public double Saturation { get; init; } = 1.0;

    public double Contrast { get; init; } = 1.0;

    public double BrightnessPercent { get; init; } = 100.0;

    public double WhitePaperThreshold { get; init; } =
        CmykImagePreparer.DefaultWhitePaperThreshold;

    public bool Sharpen { get; init; }

    public double SharpenAmountPercent { get; init; } = 70.0;

    public double SharpenRadiusMm { get; init; } = 1.5;

    public bool KOnlyShadows { get; init; }

    public double KOnlyShadowThresholdPercent { get; init; } = 70.0;

    public double KOnlyColorTolerancePercent { get; init; } = 12.0;

    public CmykWorkspaceSeparationSettings Separation { get; init; } =
        new();
}

public sealed record CmykWorkspaceSeparationSettings
{
    public double Gcr { get; init; } = 1.0;

    public double Gamma { get; init; } = 1.0;

    public double CyanWeight { get; init; } = 1.0;

    public double MagentaWeight { get; init; } = 1.0;

    public double YellowWeight { get; init; } = 1.0;

    public double BlackWeight { get; init; } = 0.8;

    public double InkLimit { get; init; } = 3.2;

    public int Iterations { get; init; } = 8;

    public CmykWorkspaceInkProfile? InkProfile { get; init; }
}

public sealed record CmykWorkspaceInkTransmittance(
    double Red,
    double Green,
    double Blue)
{
    public double[] ToClampedArray()
    {
        return
        [
            Math.Clamp(Red, 1e-4, 1.0),
            Math.Clamp(Green, 1e-4, 1.0),
            Math.Clamp(Blue, 1e-4, 1.0)
        ];
    }
}

public sealed record CmykWorkspaceInkProfile(
    string Name,
    CmykWorkspaceInkTransmittance? Cyan,
    CmykWorkspaceInkTransmittance? Magenta,
    CmykWorkspaceInkTransmittance? Yellow,
    CmykWorkspaceInkTransmittance? Black)
{
    public IReadOnlyDictionary<CmykChannel, double[]>
        ToTransmittances()
    {
        var values =
            new Dictionary<CmykChannel, double[]>();
        Add(values, CmykChannel.Cyan, Cyan);
        Add(values, CmykChannel.Magenta, Magenta);
        Add(values, CmykChannel.Yellow, Yellow);
        Add(values, CmykChannel.Black, Black);
        return values;
    }

    private static void Add(
        Dictionary<CmykChannel, double[]> values,
        CmykChannel channel,
        CmykWorkspaceInkTransmittance? transmittance)
    {
        if (transmittance is not null)
        {
            values[channel] =
                transmittance.ToClampedArray();
        }
    }
}
