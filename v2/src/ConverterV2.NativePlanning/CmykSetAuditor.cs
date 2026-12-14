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
        var errors = identity.Errors
            .Concat(registration.Errors)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new CmykSetAuditReport(
            "cmyk-gcode-set-audit",
            1,
            errors.Length == 0,
            errors,
            identity,
            registration,
            [
                "set_identity",
                "emitted_machine_geometry",
                "registration_marks",
                "a_rotation_reversal",
                "compensation_inversion",
                "pen_offset_single_application",
                "translation_rotation_scale"
            ],
            "pending physical four-pen test");
    }

    private static BedCompensationProfile? LoadCompensation(
        PlannerSettingsProfile profile)
    {
        return BedCompensationProfile.LoadOptional(
            profile.Settings.Compensation.ProfilePath);
    }
}
