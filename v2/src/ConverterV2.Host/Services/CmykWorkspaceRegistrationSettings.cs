namespace ConverterV2.Host.Services;

public sealed record CmykWorkspacePenOffset(
    double Xmm,
    double Ymm);

public sealed record CmykWorkspaceRegistrationSettings
{
    public const double MaximumOffsetMm = 20.0;

    public CmykWorkspacePenOffset Cyan { get; init; } =
        new(0.0, 0.0);

    public CmykWorkspacePenOffset Magenta { get; init; } =
        new(0.0, 0.0);

    public CmykWorkspacePenOffset Yellow { get; init; } =
        new(0.0, 0.0);

    public CmykWorkspacePenOffset Black { get; init; } =
        new(0.0, 0.0);
}
