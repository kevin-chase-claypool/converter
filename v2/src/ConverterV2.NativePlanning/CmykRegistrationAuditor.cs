using System.Globalization;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public static class CmykRegistrationAuditor
{
    public const double RegistrationToleranceMm = 0.10;
    public const double RegistrationRmsToleranceMm = 0.05;
    public const int MinimumRegistrationMarks = 4;

    public static CmykRegistrationAudit Audit(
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

        var errors = new List<string>();
        CmykSetIdentityValidator.ValidateChannels(
            programs,
            errors);

        var expectedOffsets =
            options.ExpectedPenOffsetsMm ??
            new Dictionary<CmykChannel, double[]>();
        var marksByChannel =
            new Dictionary<CmykChannel, Dictionary<string, InternalMark>>();
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!programs.TryGetValue(channel, out var gcode))
            {
                continue;
            }
            cancellationToken.ThrowIfCancellationRequested();
            var identity =
                GCodeProgramIdentityReader.Read(gcode);
            var rowAngle =
                identity.RowAngleDegrees ??
                (options.ExpectedRowAnglesDeg is not null &&
                 options.ExpectedRowAnglesDeg.TryGetValue(
                     channel,
                     out var expectedRowAngle)
                    ? expectedRowAngle
                    : CmykSetContract.DefaultScreenAngleDegrees(channel));
            IBedCompensationMap? channelCompensation = compensation;
            if (compensation is not null &&
                profile.Settings.Compensation.RowLocked)
            {
                try
                {
                    double? fixedBedAngle =
                        options.ExpectedFixedBedAnglesDeg is not null &&
                        options.ExpectedFixedBedAnglesDeg.TryGetValue(
                            channel,
                            out var expectedBedAngle)
                            ? expectedBedAngle
                            : null;
                    channelCompensation =
                        RowLockedBedCompensation.FromProfile(
                            compensation,
                            rowAngle,
                            bedAngleDegrees: fixedBedAngle);
                }
                catch (Exception exception)
                    when (exception is InvalidDataException or ArgumentException)
                {
                    errors.Add(
                        $"{CmykSetContract.ShortName(channel)} row-locked " +
                        $"compensation could not be reconstructed: {exception.Message}");
                    channelCompensation = compensation;
                }
            }

            var parsed = GCodeRegistrationMarkParser.Parse(
                channel,
                gcode,
                profile.Settings,
                channelCompensation,
                cancellationToken);
            errors.AddRange(parsed.Errors);
            var (marks, markErrors) = MarksFromArms(
                parsed.Arms.Values);
            errors.AddRange(
                markErrors.Select(
                    message =>
                        $"{CmykSetContract.ShortName(channel)}: {message}"));
            if (marks.Count < MinimumRegistrationMarks)
            {
                errors.Add(
                    $"{CmykSetContract.ShortName(channel)} has {marks.Count} " +
                    $"identified registration marks; at least " +
                    $"{MinimumRegistrationMarks} four-corner-equivalent marks " +
                    "are required.");
            }
            marksByChannel[channel] = marks;
        }

        var referenceChannel =
            programs.ContainsKey(CmykChannel.Cyan)
                ? CmykChannel.Cyan
                : CmykSetContract.Channels.FirstOrDefault(programs.ContainsKey);
        var referenceMarks =
            marksByChannel.GetValueOrDefault(referenceChannel) ??
            new Dictionary<string, InternalMark>();
        var referenceIds = new HashSet<string>(
            referenceMarks.Keys,
            StringComparer.Ordinal);
        var referenceNonCollinear =
            NonCollinear(referenceMarks.Values);
        if (referenceIds.Count > 0 && !referenceNonCollinear)
        {
            errors.Add(
                $"{CmykSetContract.ShortName(referenceChannel)} registration " +
                "marks are collinear or coincident.");
        }

        var inks =
            new Dictionary<CmykChannel, CmykInkRegistrationAudit>();
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!programs.ContainsKey(channel))
            {
                continue;
            }
            cancellationToken.ThrowIfCancellationRequested();
            var marks = marksByChannel[channel];
            var inkErrors = new List<string>();
            if (!referenceIds.SetEquals(marks.Keys))
            {
                inkErrors.Add(
                    $"{CmykSetContract.ShortName(channel)} registration mark " +
                    $"IDs differ from {CmykSetContract.ShortName(referenceChannel)}.");
            }
            if (expectedOffsets.TryGetValue(
                    channel,
                    out var expectedPenOffset))
            {
                foreach (var (markId, mark) in marks)
                {
                    if (Distance(
                            mark.ExpectedPenOffsetMm,
                            expectedPenOffset) >
                        1e-6)
                    {
                        inkErrors.Add(
                            $"{CmykSetContract.ShortName(channel)} {markId} " +
                            "emitted pen offset does not match the configured " +
                            $"{CmykSetContract.ShortName(channel)} offset.");
                        break;
                    }
                }
            }

            var commonIds = referenceIds
                .Intersect(marks.Keys, StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToArray();
            var referencePoints = new List<double[]>();
            var points = new List<double[]>();
            var residuals = new List<double>();
            var markReports =
                new Dictionary<string, CmykRegistrationMark>();
            var penOffsetMaximumError = 0.0;
            foreach (var markId in commonIds)
            {
                var mark = marks[markId];
                var reference = referenceMarks[markId];
                if (Distance(
                        mark.ExpectedCenterMm,
                        reference.ExpectedCenterMm) >
                    RegistrationToleranceMm)
                {
                    inkErrors.Add(
                        $"{CmykSetContract.ShortName(channel)} {markId} expected " +
                        $"registration center differs from " +
                        $"{CmykSetContract.ShortName(referenceChannel)} by " +
                        $"{Distance(mark.ExpectedCenterMm, reference.ExpectedCenterMm):F3} mm.");
                }
                var expectedObserved = new[]
                {
                    mark.ExpectedCenterMm[0] +
                    mark.ExpectedPenOffsetMm[0],
                    mark.ExpectedCenterMm[1] +
                    mark.ExpectedPenOffsetMm[1]
                };
                var offsetError = Distance(
                    mark.ObservedCenterMm,
                    expectedObserved);
                penOffsetMaximumError = Math.Max(
                    penOffsetMaximumError,
                    offsetError);
                if (offsetError > RegistrationToleranceMm)
                {
                    inkErrors.Add(
                        $"{CmykSetContract.ShortName(channel)} {markId} pen " +
                        $"offset applied {offsetError:F3} mm off the declared " +
                        "single application.");
                }

                var normalized = new[]
                {
                    mark.ObservedCenterMm[0] -
                    mark.ExpectedPenOffsetMm[0],
                    mark.ObservedCenterMm[1] -
                    mark.ExpectedPenOffsetMm[1]
                };
                var referenceNormalized = new[]
                {
                    reference.ObservedCenterMm[0] -
                    reference.ExpectedPenOffsetMm[0],
                    reference.ObservedCenterMm[1] -
                    reference.ExpectedPenOffsetMm[1]
                };
                referencePoints.Add(referenceNormalized);
                points.Add(normalized);
                var residual = Distance(
                    normalized,
                    referenceNormalized);
                residuals.Add(residual);
                markReports[markId] =
                    new CmykRegistrationMark(
                        markId,
                        mark.ObservedCenterMm,
                        normalized,
                        mark.ExpectedCenterMm,
                        mark.ExpectedPenOffsetMm,
                        residual,
                        mark.Arms.ToDictionary(
                            pair => pair.Key,
                            pair => new CmykRegistrationArm(
                                pair.Value.Arm,
                                pair.Value.CenterMm,
                                pair.Value.EndpointsMm)));
            }

            var similarity = Similarity(
                referencePoints,
                points);
            var referenceCentroid = Mean(referencePoints);
            var referenceRadius = referencePoints
                .Select(point => Distance(point, referenceCentroid))
                .DefaultIfEmpty(0.0)
                .Max();
            var rotationTolerance =
                referenceRadius > RegistrationToleranceMm
                    ? Math.Asin(
                        Math.Min(
                            1.0,
                            RegistrationToleranceMm /
                            referenceRadius)) *
                      180.0 /
                      Math.PI
                    : 0.0;
            var scaleTolerance =
                referenceRadius > RegistrationToleranceMm
                    ? RegistrationToleranceMm / referenceRadius
                    : 0.0;
            var rms = Math.Sqrt(
                Mean(residuals.Select(value => value * value)));
            var maximum =
                residuals.DefaultIfEmpty(0.0).Max();
            if (referenceIds.Count > 0 &&
                !referenceNonCollinear)
            {
                inkErrors.Add(
                    "registration marks are collinear or coincident");
            }
            if (Math.Sqrt(
                    (similarity.TranslationMm[0] *
                     similarity.TranslationMm[0]) +
                    (similarity.TranslationMm[1] *
                     similarity.TranslationMm[1])) >
                RegistrationToleranceMm)
            {
                inkErrors.Add(
                    $"{CmykSetContract.ShortName(channel)} translation " +
                    $"{Math.Sqrt(
                        (similarity.TranslationMm[0] *
                         similarity.TranslationMm[0]) +
                        (similarity.TranslationMm[1] *
                         similarity.TranslationMm[1])):F3} mm exceeds " +
                    $"{RegistrationToleranceMm:F3} mm.");
            }
            if (Math.Abs(similarity.RotationDegrees) >
                rotationTolerance)
            {
                inkErrors.Add(
                    $"{CmykSetContract.ShortName(channel)} rotation " +
                    $"{similarity.RotationDegrees:F4} deg exceeds " +
                    $"{rotationTolerance:F4} deg.");
            }
            if (Math.Abs(similarity.Scale - 1.0) >
                scaleTolerance)
            {
                inkErrors.Add(
                    $"{CmykSetContract.ShortName(channel)} scale " +
                    $"{similarity.Scale:F6} differs by more than " +
                    $"{scaleTolerance:F6}.");
            }
            if (maximum > RegistrationToleranceMm)
            {
                inkErrors.Add(
                    $"{CmykSetContract.ShortName(channel)} maximum registration " +
                    $"residual {maximum:F3} mm exceeds " +
                    $"{RegistrationToleranceMm:F3} mm.");
            }
            if (rms > RegistrationRmsToleranceMm)
            {
                inkErrors.Add(
                    $"{CmykSetContract.ShortName(channel)} registration RMS " +
                    $"{rms:F3} mm exceeds " +
                    $"{RegistrationRmsToleranceMm:F3} mm.");
            }
            errors.AddRange(inkErrors);
            inks[channel] =
                new CmykInkRegistrationAudit(
                    channel,
                    inkErrors.Count == 0,
                    inkErrors,
                    marks.Count,
                    commonIds.Length,
                    similarity.CentroidMm,
                    similarity.TranslationMm,
                    similarity.RotationDegrees,
                    similarity.Scale,
                    rotationTolerance,
                    scaleTolerance,
                    rms,
                    maximum,
                    penOffsetMaximumError,
                    markReports);
        }

        var markIds = referenceIds
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
        return new CmykRegistrationAudit(
            errors.Count == 0,
            errors,
            referenceChannel,
            markIds,
            RegistrationToleranceMm,
            RegistrationRmsToleranceMm,
            inks,
            "pending physical four-pen test");
    }

    private static (
        Dictionary<string, InternalMark> Marks,
        IReadOnlyList<string> Errors) MarksFromArms(
        IEnumerable<ParsedRegistrationArm> arms)
    {
        var grouped =
            new Dictionary<string, List<ParsedRegistrationArm>>(
                StringComparer.Ordinal);
        foreach (var arm in arms)
        {
            if (!grouped.TryGetValue(
                    arm.MarkId,
                    out var list))
            {
                list = [];
                grouped[arm.MarkId] = list;
            }
            list.Add(arm);
        }

        var marks =
            new Dictionary<string, InternalMark>(
                StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var (markId, markArms) in grouped)
        {
            if (!markArms.Select(arm => arm.Arm)
                    .ToHashSet(StringComparer.Ordinal)
                    .SetEquals(["horizontal", "vertical"]))
            {
                errors.Add(
                    $"registration mark {markId} does not have both " +
                    "horizontal and vertical arms");
                continue;
            }

            var expectedCenter =
                markArms[0].ExpectedCenterMm;
            var penOffset = markArms[0].PenOffsetMm;
            if (markArms.Any(
                    arm => Distance(
                        arm.ExpectedCenterMm,
                        expectedCenter) >
                    1e-6))
            {
                errors.Add(
                    $"registration mark {markId} arms declare different centers");
            }
            if (markArms.Any(
                    arm => Distance(
                        arm.PenOffsetMm,
                        penOffset) >
                    1e-6))
            {
                errors.Add(
                    $"registration mark {markId} arms declare different pen offsets");
            }
            var observedCenter = new[]
            {
                markArms.Average(arm => arm.CenterMm.X),
                markArms.Average(arm => arm.CenterMm.Y)
            };
            marks[markId] =
                new InternalMark(
                    markId,
                    observedCenter,
                    expectedCenter,
                    penOffset,
                    markArms.ToDictionary(
                        arm => arm.Arm,
                        arm => new InternalArm(
                            arm.Arm,
                            [arm.CenterMm.X, arm.CenterMm.Y],
                            arm.EndpointsMm),
                        StringComparer.Ordinal));
        }
        return (marks, errors);
    }

    private static bool NonCollinear(
        IEnumerable<InternalMark> marks)
    {
        var centroid = Mean(
            marks.Select(mark => mark.ObservedCenterMm));
        var xx = 0.0;
        var xy = 0.0;
        var yy = 0.0;
        foreach (var mark in marks)
        {
            var dx =
                mark.ObservedCenterMm[0] - centroid[0];
            var dy =
                mark.ObservedCenterMm[1] - centroid[1];
            xx += dx * dx;
            xy += dx * dy;
            yy += dy * dy;
        }
        return ((xx * yy) - (xy * xy)) > 1e-9;
    }

    private static SimilarityResult Similarity(
        IReadOnlyList<double[]> referencePoints,
        IReadOnlyList<double[]> points)
    {
        var referenceCentroid = Mean(referencePoints);
        var centroid = Mean(points);
        var denominator = 0.0;
        var dot = 0.0;
        var cross = 0.0;
        for (var index = 0;
             index < referencePoints.Count;
             index++)
        {
            var referenceX =
                referencePoints[index][0] - referenceCentroid[0];
            var referenceY =
                referencePoints[index][1] - referenceCentroid[1];
            var pointX =
                points[index][0] - centroid[0];
            var pointY =
                points[index][1] - centroid[1];
            denominator +=
                (referenceX * referenceX) +
                (referenceY * referenceY);
            dot +=
                (referenceX * pointX) +
                (referenceY * pointY);
            cross +=
                (referenceX * pointY) -
                (referenceY * pointX);
        }

        var scale = 1.0;
        var rotation = 0.0;
        if (denominator > 1e-12)
        {
            var cosine = dot / denominator;
            var sine = cross / denominator;
            scale = Math.Sqrt(
                (cosine * cosine) + (sine * sine));
            rotation =
                Math.Atan2(sine, cosine) *
                180.0 /
                Math.PI;
        }
        return new SimilarityResult(
            centroid,
            [
                centroid[0] - referenceCentroid[0],
                centroid[1] - referenceCentroid[1]
            ],
            rotation,
            scale);
    }

    private static double[] Mean(
        IEnumerable<double[]> points)
    {
        var count = 0;
        var x = 0.0;
        var y = 0.0;
        foreach (var point in points)
        {
            x += point[0];
            y += point[1];
            count++;
        }
        return count == 0
            ? [0.0, 0.0]
            : [x / count, y / count];
    }

    private static double Mean(
        IEnumerable<double> values)
    {
        var count = 0;
        var total = 0.0;
        foreach (var value in values)
        {
            total += value;
            count++;
        }
        return count == 0 ? 0.0 : total / count;
    }

    private static double Distance(
        IReadOnlyList<double> first,
        IReadOnlyList<double> second)
    {
        return Math.Sqrt(
            Math.Pow(first[0] - second[0], 2.0) +
            Math.Pow(first[1] - second[1], 2.0));
    }

    private sealed record InternalArm(
        string Arm,
        double[] CenterMm,
        IReadOnlyList<double[]> EndpointsMm);

    private sealed record InternalMark(
        string MarkId,
        double[] ObservedCenterMm,
        double[] ExpectedCenterMm,
        double[] ExpectedPenOffsetMm,
        IReadOnlyDictionary<string, InternalArm> Arms);

    private sealed record SimilarityResult(
        double[] CentroidMm,
        double[] TranslationMm,
        double RotationDegrees,
        double Scale);
}
