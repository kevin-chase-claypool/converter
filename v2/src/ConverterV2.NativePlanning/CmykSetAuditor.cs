using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class CmykSetAuditor
{
    public static CmykSetAuditReport Audit(
        IReadOnlyDictionary<CmykChannel, string> programs,
        PlannerSettingsProfile profile,
        CmykSetAuditOptions? options = null,
        BedCompensationProfile? compensation = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(programs);
        ArgumentNullException.ThrowIfNull(profile);
        PlannerSettingsProfiles.Validate(profile);
        options ??= new CmykSetAuditOptions();
        compensation ??= LoadCompensation(profile);

        var identity = CmykSetIdentityValidator.Validate(
            programs,
            profile,
            options,
            compensation);
        var registration = CmykRegistrationAuditor.Audit(
            programs,
            profile,
            options,
            compensation,
            cancellationToken);
        IReadOnlyList<string> trajectoryErrors = [];
        if (options.ExpectedSharedATrajectoryEvidence is { } evidence)
        {
            var evidenceErrors =
                CmykSharedATrajectoryAuditor.AuditEmitted(
                    programs,
                    evidence);
            trajectoryErrors = string.Equals(
                evidence.ScheduleIdentity,
                identity.AScheduleIdentity,
                StringComparison.Ordinal)
                ? evidenceErrors
                : [
                    .. evidenceErrors,
                    "Shared-A program evidence schedule " +
                    $"{evidence.ScheduleIdentity} differs from the audited " +
                    $"{identity.AScheduleIdentity ?? "missing"} header identity."
                ];
        }
        var errors = identity.Errors
            .Concat(registration.Errors)
            .Concat(trajectoryErrors)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var scope = new List<string>
        {
            "set_identity",
            "emitted_machine_geometry",
            "registration_marks",
            "a_rotation_reversal",
            "compensation_inversion",
            "pen_offset_single_application",
            "translation_rotation_scale"
        };
        if (options.ExpectedSharedATrajectoryEvidence is not null)
        {
            scope.Add("shared_a_trajectory_pointwise");
        }
        return new CmykSetAuditReport(
            "cmyk-gcode-set-audit",
            1,
            errors.Length == 0,
            errors,
            identity,
            registration,
            scope,
            "pending physical four-pen test");
    }

    private static BedCompensationProfile? LoadCompensation(
        PlannerSettingsProfile profile)
    {
        return BedCompensationProfile.LoadOptional(
            profile.Settings.Compensation.ProfilePath);
    }
}
