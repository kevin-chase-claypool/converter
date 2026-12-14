using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

internal static class CmykSetIdentityValidator
{
    private const double IdentityTolerance = 1e-6;
    private const double FrameCenterHeaderToleranceMm = 0.0005 + 1e-9;

    public static CmykSetIdentityAudit Validate(
        IReadOnlyDictionary<CmykChannel, string> programs,
        PlannerSettingsProfile profile,
        CmykSetAuditOptions options,
        BedCompensationProfile? compensation)
    {
        var errors = new List<string>();
        ValidateChannels(programs, errors);
        var identities = programs.ToDictionary(
            pair => pair.Key,
            pair => GCodeProgramIdentityReader.Read(pair.Value));
        if (identities.Count == 0)
        {
            errors.Add("program set identity check received no programs");
            return Empty(errors);
        }

        var referenceChannel = CmykSetContract.Channels
            .FirstOrDefault(identities.ContainsKey);
        var reference = identities[referenceChannel];
        foreach (var (channel, identity) in identities)
        {
            ValidateRequired(channel, identity, errors);
            if (!identity.HasG54)
            {
                errors.Add(
                    $"{CmykSetContract.ShortName(channel)} does not declare G54.");
            }
        }

        if (reference.FrameCenterMm is not null)
        {
            var expectedFrameCenter =
                options.ExpectedFrameCenterMm ??
                profile.Settings.Artwork.FrameCenterMm;
            if (expectedFrameCenter is not null)
            {
                if (expectedFrameCenter.Length != 2 ||
                    expectedFrameCenter.Any(
                        value => !double.IsFinite(value)))
                {
                    errors.Add(
                        "Expected CMYK frame center must contain two finite values.");
                }
                else if (
                    Math.Abs(
                        reference.FrameCenterMm[0] -
                        expectedFrameCenter[0]) >
                    FrameCenterHeaderToleranceMm ||
                    Math.Abs(
                        reference.FrameCenterMm[1] -
                        expectedFrameCenter[1]) >
                    FrameCenterHeaderToleranceMm)
                {
                    errors.Add(
                        $"{CmykSetContract.ShortName(referenceChannel)} frame center " +
                        $"{FormatPoint(reference.FrameCenterMm)} differs from configured " +
                        FormatPoint(expectedFrameCenter) + ".");
                }
            }
        }

        var expectedProfileFingerprint =
            options.ExpectedProfileFingerprint ??
            compensation?.Fingerprint;
        if (!string.IsNullOrWhiteSpace(expectedProfileFingerprint) &&
            !string.Equals(
                reference.ProfileFingerprint,
                expectedProfileFingerprint,
                StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                $"{CmykSetContract.ShortName(referenceChannel)} profile fingerprint " +
                $"{reference.ProfileFingerprint ?? "missing"} differs from configured " +
                $"{expectedProfileFingerprint}.");
        }

        var expectedReach =
            options.ExpectedReachRadiusMm ??
            profile.Settings.Machine.ReachRadiusMm;
        if (reference.MachineReachRadiusMm is not null &&
            Math.Abs(
                reference.MachineReachRadiusMm.Value -
                expectedReach) >
            IdentityTolerance)
        {
            errors.Add(
                $"{CmykSetContract.ShortName(referenceChannel)} machine reach " +
                $"{reference.MachineReachRadiusMm:F6} differs from configured " +
                $"{expectedReach:F6}.");
        }

        foreach (var (channel, identity) in identities)
        {
            if (reference.FrameCenterMm is not null &&
                identity.FrameCenterMm is not null &&
                Distance(
                    identity.FrameCenterMm,
                    reference.FrameCenterMm) >
                IdentityTolerance)
            {
                errors.Add(
                    $"{CmykSetContract.ShortName(channel)} frame center " +
                    $"{FormatPoint(identity.FrameCenterMm)} differs from " +
                    $"{CmykSetContract.ShortName(referenceChannel)} " +
                    $"{FormatPoint(reference.FrameCenterMm)}.");
            }
            if (!string.Equals(
                    identity.ProfileFingerprint,
                    reference.ProfileFingerprint,
                    StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(
                    $"{CmykSetContract.ShortName(channel)} profile fingerprint " +
                    $"{identity.ProfileFingerprint ?? "missing"} differs from " +
                    $"{CmykSetContract.ShortName(referenceChannel)} " +
                    $"{reference.ProfileFingerprint ?? "missing"}.");
            }
            Compare(
                channel,
                referenceChannel,
                identity.MachineReachRadiusMm,
                reference.MachineReachRadiusMm,
                "machine reach",
                errors);
            Compare(
                channel,
                referenceChannel,
                identity.CompensationReserveMm,
                reference.CompensationReserveMm,
                "compensation reserve",
                errors);
            Compare(
                channel,
                referenceChannel,
                identity.PenRadiusMm,
                reference.PenRadiusMm,
                "pen radius",
                errors);
            Compare(
                channel,
                referenceChannel,
                identity.PlanningRadiusMm,
                reference.PlanningRadiusMm,
                "planning radius",
                errors);
            Compare(
                channel,
                referenceChannel,
                identity.FinalScale,
                reference.FinalScale,
                "final scale",
                errors);
            if (!string.Equals(
                    identity.AScheduleIdentity,
                    reference.AScheduleIdentity,
                    StringComparison.Ordinal))
            {
                errors.Add(
                    $"{CmykSetContract.ShortName(channel)} A schedule " +
                    $"{identity.AScheduleIdentity ?? "missing"} differs from " +
                    $"{CmykSetContract.ShortName(referenceChannel)} " +
                    $"{reference.AScheduleIdentity ?? "missing"}.");
            }
        }

        if (options.ExpectedRowAnglesDeg is not null)
        {
            foreach (var (channel, expectedAngle) in
                     options.ExpectedRowAnglesDeg)
            {
                if (!identities.TryGetValue(channel, out var identity) ||
                    identity.RowAngleDegrees is null)
                {
                    errors.Add(
                        $"{CmykSetContract.ShortName(channel)} has no row angle identity.");
                    continue;
                }
                if (Math.Abs(
                        identity.RowAngleDegrees.Value -
                        NormalizeHalfTurn(expectedAngle)) >
                    IdentityTolerance)
                {
                    errors.Add(
                        $"{CmykSetContract.ShortName(channel)} row angle " +
                        $"{identity.RowAngleDegrees:F3} differs from expected " +
                        $"{NormalizeHalfTurn(expectedAngle):F3}.");
                }
            }
        }

        return new CmykSetIdentityAudit(
            errors.Count == 0,
            errors,
            referenceChannel,
            reference.FrameCenterMm,
            reference.ProfileFingerprint,
            reference.MachineReachRadiusMm,
            reference.CompensationReserveMm,
            reference.PenRadiusMm,
            reference.PlanningRadiusMm,
            reference.FinalScale,
            reference.AScheduleIdentity,
            identities);
    }

    internal static void ValidateChannels(
        IReadOnlyDictionary<CmykChannel, string> programs,
        ICollection<string> errors)
    {
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!programs.ContainsKey(channel))
            {
                errors.Add(
                    $"CMYK set is missing {CmykSetContract.Label(channel)} G-code.");
            }
        }
        foreach (var unknown in programs.Keys.Except(CmykSetContract.Channels))
        {
            errors.Add($"CMYK set contains unsupported channel {unknown}.");
        }
        foreach (var (channel, gcode) in programs)
        {
            if (string.IsNullOrWhiteSpace(gcode))
            {
                errors.Add(
                    $"{CmykSetContract.Label(channel)} G-code is empty.");
            }
        }
    }

    private static void ValidateRequired(
        CmykChannel channel,
        CmykProgramIdentity identity,
        ICollection<string> errors)
    {
        var name = CmykSetContract.ShortName(channel);
        if (identity.FrameCenterMm is null)
        {
            errors.Add($"{name} has no frame center safety identity.");
        }
        if (identity.MachineReachRadiusMm is null ||
            identity.PlanningRadiusMm is null)
        {
            errors.Add($"{name} has no reach guard safety identity.");
        }
        if (identity.FinalScale is null)
        {
            errors.Add($"{name} has no final scale safety identity.");
        }
        if (identity.AScheduleIdentity is null)
        {
            errors.Add($"{name} has no A schedule safety identity.");
        }
    }

    private static void Compare(
        CmykChannel channel,
        CmykChannel referenceChannel,
        double? actual,
        double? expected,
        string name,
        ICollection<string> errors)
    {
        if (actual is null || expected is null)
        {
            return;
        }
        if (Math.Abs(actual.Value - expected.Value) >
            IdentityTolerance)
        {
            errors.Add(
                $"{CmykSetContract.ShortName(channel)} {name} " +
                $"{actual.Value:F6} differs from " +
                $"{CmykSetContract.ShortName(referenceChannel)} " +
                $"{expected.Value:F6}.");
        }
    }

    private static double Distance(
        IReadOnlyList<double> first,
        IReadOnlyList<double> second)
    {
        return Math.Sqrt(
            Math.Pow(first[0] - second[0], 2.0) +
            Math.Pow(first[1] - second[1], 2.0));
    }

    private static double NormalizeHalfTurn(double value)
    {
        var angle = value % 180.0;
        return angle < 0.0 ? angle + 180.0 : angle;
    }

    private static string FormatPoint(IReadOnlyList<double> point)
    {
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"({point[0]:0.000},{point[1]:0.000})");
    }

    private static CmykSetIdentityAudit Empty(
        IReadOnlyList<string> errors)
    {
        return new CmykSetIdentityAudit(
            false,
            errors,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            new Dictionary<CmykChannel, CmykProgramIdentity>());
    }
}
