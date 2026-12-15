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
        var registration = options.VerifyRegistrationMarks
            ? CmykRegistrationAuditor.Audit(
                programs,
                profile,
                options,
                compensation,
                cancellationToken)
            : new CmykRegistrationAudit(
                true,
                [],
                null,
                [],
                CmykRegistrationAuditor.RegistrationToleranceMm,
                CmykRegistrationAuditor.RegistrationRmsToleranceMm,
                new Dictionary<CmykChannel, CmykInkRegistrationAudit>(),
                "registration fiducials disabled; physical registration unverified",
                Evaluated: false);
        var errors = identity.Errors
            .Concat(registration.Errors)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var scope = new List<string>
        {
            "set_identity",
            "emitted_machine_geometry"
        };
        if (registration.Evaluated)
        {
            scope.AddRange(
            [
                "registration_marks",
                "a_rotation_reversal",
                "compensation_inversion",
                "pen_offset_single_application",
                "translation_rotation_scale"
            ]);
        }
        else
        {
            scope.AddRange(
            [
                "registration_fiducials_disabled",
                "physical_registration_unverified"
            ]);
        }
        return new CmykSetAuditReport(
            "cmyk-gcode-set-audit",
            1,
            errors.Length == 0,
            errors,
            identity,
            registration,
            scope,
            registration.PhysicalOverlay);
    }

    private static BedCompensationProfile? LoadCompensation(
        PlannerSettingsProfile profile)
    {
        return BedCompensationProfile.LoadOptional(
            profile.Settings.Compensation.ProfilePath);
    }
}
