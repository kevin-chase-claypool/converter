using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public enum CmykChannel
{
    Cyan,
    Magenta,
    Yellow,
    Black
}

public static class CmykSetContract
{
    public static IReadOnlyList<CmykChannel> Channels { get; } =
    [
        CmykChannel.Cyan,
        CmykChannel.Magenta,
        CmykChannel.Yellow,
        CmykChannel.Black
    ];

    public static IReadOnlyDictionary<CmykChannel, double>
        FixedParkedBedAnglesDegrees { get; } =
            new Dictionary<CmykChannel, double>
            {
                [CmykChannel.Cyan] = 45.0,
                [CmykChannel.Magenta] = 67.5,
                [CmykChannel.Yellow] = 22.5,
                [CmykChannel.Black] = 0.0
            };

    public static string ShortName(CmykChannel channel)
    {
        return channel switch
        {
            CmykChannel.Cyan => "c",
            CmykChannel.Magenta => "m",
            CmykChannel.Yellow => "y",
            CmykChannel.Black => "k",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }

    public static string Label(CmykChannel channel)
    {
        return channel switch
        {
            CmykChannel.Cyan => "Cyan",
            CmykChannel.Magenta => "Magenta",
            CmykChannel.Yellow => "Yellow",
            CmykChannel.Black => "Black",
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }

    public static double DefaultScreenAngleDegrees(
        CmykChannel channel)
    {
        return channel switch
        {
            CmykChannel.Cyan => 15.0,
            CmykChannel.Magenta => 75.0,
            CmykChannel.Yellow => 0.0,
            CmykChannel.Black => 45.0,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }
}

public sealed record CmykProgramIdentity(
    bool HasG54,
    double[]? FrameCenterMm,
    string? ProfileFingerprint,
    double? MachineReachRadiusMm,
    double? CompensationReserveMm,
    double? PenRadiusMm,
    double? PlanningRadiusMm,
    double? RowAngleDegrees,
    double? FinalScale,
    string? AScheduleIdentity);

public sealed record CmykSetIdentityAudit(
    bool Passed,
    IReadOnlyList<string> Errors,
    CmykChannel? ReferenceChannel,
    double[]? FrameCenterMm,
    string? ProfileFingerprint,
    double? MachineReachRadiusMm,
    double? CompensationReserveMm,
    double? PenRadiusMm,
    double? PlanningRadiusMm,
    double? FinalScale,
    string? AScheduleIdentity,
    IReadOnlyDictionary<CmykChannel, CmykProgramIdentity> Programs);

public sealed record CmykRegistrationArm(
    string Arm,
    double[] CenterMm,
    IReadOnlyList<double[]> EndpointsMm);

public sealed record CmykRegistrationMark(
    string MarkId,
    double[] ObservedCenterMm,
    double[] NormalizedCenterMm,
    double[] ExpectedCenterMm,
    double[] PenOffsetMm,
    double ResidualMm,
    IReadOnlyDictionary<string, CmykRegistrationArm> Arms);

public sealed record CmykInkRegistrationAudit(
    CmykChannel Channel,
    bool Passed,
    IReadOnlyList<string> Errors,
    int MarkCount,
    int MatchedMarkCount,
    double[] CentroidMm,
    double[] TranslationMm,
    double RotationDegrees,
    double Scale,
    double RotationToleranceDegrees,
    double ScaleTolerance,
    double RmsResidualMm,
    double MaximumResidualMm,
    double PenOffsetMaximumErrorMm,
    IReadOnlyDictionary<string, CmykRegistrationMark> Marks);

public sealed record CmykRegistrationAudit(
    bool Passed,
    IReadOnlyList<string> Errors,
    CmykChannel? ReferenceChannel,
    IReadOnlyList<string> MarkIds,
    double ToleranceMm,
    double RmsToleranceMm,
    IReadOnlyDictionary<CmykChannel, CmykInkRegistrationAudit> Inks,
    string PhysicalOverlay,
    bool Evaluated = true);

public sealed record CmykSetAuditReport(
    string Kind,
    int Version,
    bool Passed,
    IReadOnlyList<string> Errors,
    CmykSetIdentityAudit Identity,
    CmykRegistrationAudit Registration,
    IReadOnlyList<string> Scope,
    string PhysicalOverlay);

public sealed record CmykSetAuditOptions
{
    public double[]? ExpectedFrameCenterMm { get; init; }

    public string? ExpectedProfileFingerprint { get; init; }

    public double? ExpectedReachRadiusMm { get; init; }

    public IReadOnlyDictionary<CmykChannel, double[]>? ExpectedPenOffsetsMm
    {
        get;
        init;
    }

    public IReadOnlyDictionary<CmykChannel, double>? ExpectedRowAnglesDeg
    {
        get;
        init;
    }

    public IReadOnlyDictionary<CmykChannel, double>?
        ExpectedFixedBedAnglesDeg
    {
        get;
        init;
    }

    public bool VerifyRegistrationMarks { get; init; } = true;
}

public sealed record CmykSetPublicationRequest(
    string BaseOutputPath,
    IReadOnlyDictionary<CmykChannel, string> Programs,
    PlannerSettingsProfile Profile,
    CmykSetAuditOptions? AuditOptions = null,
    string? SourcePath = null,
    SharedThetaSchedule? SharedThetaTrajectory = null,
    CmykInkProfileEvidence? InkProfileEvidence = null);

public sealed record CmykInkProfileEvidence(
    string Name,
    IReadOnlyDictionary<CmykChannel, double[]> Transmittances);

public sealed record CmykPublishedProgram(
    CmykChannel Channel,
    string Path,
    string Sha256,
    long Bytes);

public sealed record CmykPublicationResult(
    string ManifestPath,
    IReadOnlyList<CmykPublishedProgram> Programs,
    CmykSetAuditReport Audit,
    string TransactionId);

public sealed class CmykPublicationBlockedException : Exception
{
    public CmykPublicationBlockedException(CmykSetAuditReport audit)
        : base(
            "CMYK set publication was blocked: " +
            string.Join("; ", audit.Errors))
    {
        Audit = audit;
    }

    public CmykSetAuditReport Audit { get; }
}
