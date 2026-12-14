namespace ConverterV2.Host.Services;

public sealed record CmykWorkspaceImageSettings
{
    public bool AutoLevels { get; init; } = true;

    public double LevelClipPercent { get; init; } = 1.0;

    public double Saturation { get; init; } = 1.0;

    public double Contrast { get; init; } = 1.0;

    public double BrightnessPercent { get; init; } = 100.0;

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
}
