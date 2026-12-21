using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ConverterV2.Planning;

public sealed record ResolvedPythonPlannerSettings(
    string ProfileId,
    string SettingsJson,
    string Fingerprint,
    IReadOnlyDictionary<string, object?> Values);

public static class PlannerSettingsProfiles
{
    public const string DefaultCompensationProfile =
        "samples/gcode/bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json";

    public const double ProductionPenDiameterMm = 0.15;

    public const double ProductionFeedRateMmPerMinute = 1000.0;

    public const double ProductionTravelRateMmPerMinute = 3000.0;

    private static readonly JsonSerializerOptions ProfileJsonOptions = CreateProfileJsonOptions();

    public static PlannerSettingsProfile CreateDefault(
        string compensationProfile = "")
    {
        var profile = new PlannerSettingsProfile
        {
            Settings = new PlannerSettings
            {
                Compensation = new PlannerCompensationSettings
                {
                    ProfilePath = compensationProfile
                }
            }
        };
        Validate(profile);
        return profile;
    }

    public static PlannerSettingsProfile CreateProductionDefault(string bedCompensationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bedCompensationPath);
        var profile = CreateDefault(
            Path.GetFullPath(bedCompensationPath));
        return profile with
        {
            Settings = profile.Settings with
            {
                Pen = profile.Settings.Pen with
                {
                    DiameterMm =
                        ProductionPenDiameterMm
                },
                Motion = profile.Settings.Motion with
                {
                    FeedRateMmPerMinute =
                        ProductionFeedRateMmPerMinute,
                    TravelRateMmPerMinute =
                        ProductionTravelRateMmPerMinute
                },
                Theta = profile.Settings.Theta with
                {
                    TangentialSpeedMmPerMinute =
                        ProductionFeedRateMmPerMinute
                }
            }
        };
    }

    public static PlannerSettingsProfile WithPenDiameter(
        PlannerSettingsProfile profile,
        double diameterMm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!double.IsFinite(diameterMm) ||
            diameterMm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(diameterMm),
                "Pen width must be a finite positive value.");
        }
        var updated = profile with
        {
            Settings = profile.Settings with
            {
                Pen = profile.Settings.Pen with
                {
                    DiameterMm = diameterMm
                }
            }
        };
        Validate(updated);
        return updated;
    }

    public static PlannerSettingsProfile Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var content = File.ReadAllText(path);
        var profile = JsonSerializer.Deserialize<PlannerSettingsProfile>(
            content,
            ProfileJsonOptions);
        if (profile is null)
        {
            throw new InvalidDataException("Planner settings profile was empty.");
        }
        Validate(profile);
        return profile;
    }

    public static void Save(PlannerSettingsProfile profile, string path)
    {
        Validate(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(profile, ProfileJsonOptions) + "\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static ResolvedPythonPlannerSettings ResolveForPython(
        PlannerSettingsProfile profile)
    {
        Validate(profile);
        var values = Flatten(profile.Settings);
        var fingerprint = CreateFingerprint(values);
        var settingsJson = JsonSerializer.Serialize(
            values,
            new JsonSerializerOptions
            {
                WriteIndented = true
            });
        return new ResolvedPythonPlannerSettings(
            profile.ProfileId,
            settingsJson,
            fingerprint,
            values);
    }

    public static void Validate(PlannerSettingsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.SchemaVersion != PlannerSettingsProfile.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Planner settings schema {profile.SchemaVersion} is not supported.");
        }
        if (string.IsNullOrWhiteSpace(profile.ProfileId) ||
            profile.ProfileId.Any(char.IsWhiteSpace))
        {
            throw new InvalidDataException(
                "Planner settings profile id must be a non-empty token.");
        }
        if (string.IsNullOrWhiteSpace(profile.DisplayName))
        {
            throw new InvalidDataException(
                "Planner settings profile display name is required.");
        }

        var settings = profile.Settings
            ?? throw new InvalidDataException("Planner settings are required.");
        var artwork = settings.Artwork
            ?? throw new InvalidDataException("Artwork settings are required.");
        var geometry = settings.Geometry
            ?? throw new InvalidDataException("Geometry settings are required.");
        var fill = settings.Fill
            ?? throw new InvalidDataException("Fill settings are required.");
        var pen = settings.Pen
            ?? throw new InvalidDataException("Pen settings are required.");
        var motion = settings.Motion
            ?? throw new InvalidDataException("Motion settings are required.");
        var theta = settings.Theta
            ?? throw new InvalidDataException("Theta settings are required.");
        var machine = settings.Machine
            ?? throw new InvalidDataException("Machine settings are required.");
        var compensation = settings.Compensation
            ?? throw new InvalidDataException("Compensation settings are required.");
        _ = settings.Preview
            ?? throw new InvalidDataException("Preview settings are required.");
        RequirePositive(
            settings.Preview.PlaybackSpeedMmPerSecond,
            "preview.playbackSpeedMmPerSecond");
        RequirePositive(
            settings.Preview.MotionEstimateScale,
            "preview.motionEstimateScale");

        RequirePositive(artwork.Scale, "artwork.scale");
        RequirePositive(artwork.ToleranceMm, "artwork.toleranceMm");
        RequireFinite(artwork.OffsetXmm, "artwork.offsetXmm");
        RequireFinite(artwork.OffsetYmm, "artwork.offsetYmm");
        RequireNonNegative(artwork.ThreeHoleClearanceMm, "artwork.threeHoleClearanceMm");
        ValidatePair(artwork.FrameCenterMm, "artwork.frameCenterMm", 2);
        ValidatePositiveQuad(artwork.FitFrameMm, "artwork.fitFrameMm");

        RequireNonNegative(geometry.StrokeFillRatio, "geometry.strokeFillRatio");
        RequireNonNegative(geometry.PathJoinToleranceMm, "geometry.pathJoinToleranceMm");
        if (geometry.PathJoinToleranceMm > 5.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(profile),
                "geometry.pathJoinToleranceMm cannot exceed 5 mm.");
        }
        if ((geometry.JoinTouchingContours || geometry.RouteIntersectingContours) &&
            geometry.PathJoinToleranceMm > pen.DiameterMm + 1e-9)
        {
            throw new ArgumentOutOfRangeException(
                nameof(profile),
                "geometry.pathJoinToleranceMm cannot exceed the pen diameter.");
        }

        RequireNonNegative(fill.SpacingMm, "fill.spacingMm");
        RequireFinite(fill.AngleDegrees, "fill.angleDegrees");
        RequireNonNegative(fill.TriangleSizeMm, "fill.triangleSizeMm");
        RequireNonNegative(fill.DiamondSizeMm, "fill.diamondSizeMm");
        RequireNonNegative(fill.HexSizeMm, "fill.hexSizeMm");
        RequireNonNegative(fill.CircleSizeMm, "fill.circleSizeMm");
        RequireNonNegative(fill.DotSpacingMm, "fill.dotSpacingMm");
        RequireNonNegative(fill.WaveSizeMm, "fill.waveSizeMm");
        RequireNonNegative(
            fill.GradientWaveAmplitudePercent,
            "fill.gradientWaveAmplitudePercent");
        RequireNonNegative(
            fill.GradientWaveDensityPercent,
            "fill.gradientWaveDensityPercent");
        RequireNonNegative(fill.GyroidSizeMm, "fill.gyroidSizeMm");
        RequireNonNegative(fill.CubicSizeMm, "fill.cubicSizeMm");
        RequireNonNegative(fill.ConcentricSpacingMm, "fill.concentricSpacingMm");
        RequireNonNegative(fill.TerrainSizeMm, "fill.terrainSizeMm");
        RequirePositive(fill.RasterPixelsPerUnit, "fill.rasterPixelsPerUnit");
        if (fill.ShadeLevels < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(profile),
                "fill.shadeLevels must be at least one.");
        }
        RequireFinite(fill.ShadeAngleStepDegrees, "fill.shadeAngleStepDegrees");
        if (fill.GradientWaveAmplitudePercent > 100.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(profile),
                "fill.gradientWaveAmplitudePercent cannot exceed 100.");
        }
        if (fill.GradientWaveDensityPercent > 400.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(profile),
                "fill.gradientWaveDensityPercent cannot exceed 400.");
        }

        RequireNonNegative(pen.DiameterMm, "pen.diameterMm");
        RequireNonNegative(pen.CycleMs, "pen.cycleMs");
        RequireNonNegative(pen.UpMs, "pen.upMs");
        RequireNonNegative(pen.DownMs, "pen.downMs");
        RequireNonNegative(pen.FirstDownMs, "pen.firstDownMs");
        RequireFinite(pen.SafeZMm, "pen.safeZMm");
        RequireFinite(pen.WorkZMm, "pen.workZMm");
        if (pen.ToolheadStatusHandshake)
        {
            if (pen.IncludeZ)
            {
                throw new InvalidDataException(
                    "Toolhead handshake requires the M3/M5 pen contract, not Z motion.");
            }
            if (!ContainsCommand(pen.UpCommand, "M5") ||
                !ContainsCommand(pen.DownCommand, "M3"))
            {
                throw new InvalidDataException(
                    "Toolhead handshake requires an M5 up command and M3 down command.");
            }
        }

        RequirePositive(motion.FeedRateMmPerMinute, "motion.feedRateMmPerMinute");
        RequirePositive(motion.TravelRateMmPerMinute, "motion.travelRateMmPerMinute");

        if (!string.Equals(theta.Axis, "A", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("theta.axis must be A.");
        }
        RequirePositive(theta.DriveRatio, "theta.driveRatio");
        RequireNonNegative(
            theta.TangentialSpeedMmPerMinute,
            "theta.tangentialSpeedMmPerMinute");
        RequireNonNegative(theta.Weight, "theta.weight");
        RequireRange(theta.MaximumStepDegrees, 0.0, 180.0, "theta.maximumStepDegrees");
        RequireRange(theta.ReversalParkMm, 0.0, 100.0, "theta.reversalParkMm");
        RequireNonNegative(
            theta.CenterHoldDiameterMm,
            "theta.centerHoldDiameterMm");
        RequireNonNegative(theta.RoundBias, "theta.roundBias");
        RequireNonNegative(theta.SmoothnessFactor, "theta.smoothnessFactor");
        if (theta.SmoothWindow < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(profile),
                "theta.smoothWindow cannot be negative.");
        }
        RequirePositive(
            theta.ControllerLimits.MaximumRateDegreesPerMinute,
            "theta.controllerLimits.maximumRateDegreesPerMinute");
        RequirePositive(
            theta.ControllerLimits.MaximumAccelerationDegreesPerSecondSquared,
            "theta.controllerLimits.maximumAccelerationDegreesPerSecondSquared");

        RequirePositive(machine.BedDiameterMm, "machine.bedDiameterMm");
        RequireNonNegative(machine.BedMarginMm, "machine.bedMarginMm");
        RequireNonNegative(machine.ReachRadiusMm, "machine.reachRadiusMm");
        RequireFinite(machine.ParkXMachineMm, "machine.parkXMachineMm");
        RequireFinite(machine.ParkYMachineMm, "machine.parkYMachineMm");
        if (machine.BedMarginMm * 2.0 >= machine.BedDiameterMm)
        {
            throw new InvalidDataException(
                "Machine bed margin must leave a positive drawable radius.");
        }

        if (!string.IsNullOrWhiteSpace(compensation.ProfilePath))
        {
            RequireFinite(
                compensation.RowLockScreenAngleDegrees,
                "compensation.rowLockScreenAngleDegrees");
        }

        HashSet<string> generatorIds = new(StringComparer.OrdinalIgnoreCase);
        foreach (var recipe in profile.GeneratorRecipes)
        {
            if (string.IsNullOrWhiteSpace(recipe.GeneratorId) ||
                recipe.GeneratorId.Any(char.IsWhiteSpace))
            {
                throw new InvalidDataException(
                    "Generator recipe id must be a non-empty token.");
            }
            if (recipe.SchemaVersion < 1)
            {
                throw new InvalidDataException(
                    $"Generator recipe {recipe.GeneratorId} has an invalid schema version.");
            }
            if (!generatorIds.Add(recipe.GeneratorId))
            {
                throw new InvalidDataException(
                    $"Generator recipe {recipe.GeneratorId} is duplicated.");
            }
        }
    }

    private static Dictionary<string, object?> Flatten(PlannerSettings settings)
    {
        var artwork = settings.Artwork;
        var geometry = settings.Geometry;
        var fill = settings.Fill;
        var pen = settings.Pen;
        var motion = settings.Motion;
        var theta = settings.Theta;
        var machine = settings.Machine;
        var compensation = settings.Compensation;

        return new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["scale"] = artwork.Scale,
            ["fit_mode"] = snake(artwork.FitMode),
            ["tolerance"] = artwork.ToleranceMm,
            ["artwork_offset_x_mm"] = artwork.OffsetXmm,
            ["artwork_offset_y_mm"] = artwork.OffsetYmm,
            ["flip_y"] = artwork.FlipY,
            ["paper_preset"] = snake(artwork.PaperPreset),
            ["three_hole_punch_keepout"] = artwork.ThreeHolePunchKeepout,
            ["three_hole_side"] = snake(artwork.ThreeHoleSide),
            ["three_hole_clearance_mm"] = artwork.ThreeHoleClearanceMm,
            ["frame_center_mm"] = artwork.FrameCenterMm,
            ["fit_frame_mm"] = artwork.FitFrameMm,
            ["compensate_pen_width"] = geometry.CompensatePenWidth,
            ["expand_strokes"] = geometry.ExpandStrokes,
            ["fill_wide_strokes"] = geometry.FillWideStrokes,
            ["stroke_fill_ratio"] = geometry.StrokeFillRatio,
            ["keep_down_bridges"] = geometry.KeepDownBridges,
            ["join_touching_contours"] = geometry.JoinTouchingContours,
            ["path_join_tolerance_mm"] = geometry.PathJoinToleranceMm,
            ["route_intersecting_contours"] = geometry.RouteIntersectingContours,
            ["sine_rows_connected"] = geometry.SineRowsConnected,
            ["hatch_spacing_mm"] = fill.SpacingMm,
            ["hatch_angle_deg"] = fill.AngleDegrees,
            ["hatch_pattern"] = snake(fill.Pattern),
            ["triangle_size_mm"] = fill.TriangleSizeMm,
            ["diamond_size_mm"] = fill.DiamondSizeMm,
            ["hex_size_mm"] = fill.HexSizeMm,
            ["circle_size_mm"] = fill.CircleSizeMm,
            ["dot_spacing_mm"] = fill.DotSpacingMm,
            ["wave_size_mm"] = fill.WaveSizeMm,
            ["gradient_wave_amplitude_pct"] = fill.GradientWaveAmplitudePercent,
            ["gradient_wave_density_pct"] = fill.GradientWaveDensityPercent,
            ["gyroid_size_mm"] = fill.GyroidSizeMm,
            ["cubic_size_mm"] = fill.CubicSizeMm,
            ["concentric_spacing_mm"] = fill.ConcentricSpacingMm,
            ["terrain_size_mm"] = fill.TerrainSizeMm,
            ["shade_levels"] = fill.ShadeLevels,
            ["shade_angle_step_deg"] = fill.ShadeAngleStepDegrees,
            ["fill_source"] = snake(fill.Source),
            ["raster_px_per_unit"] = fill.RasterPixelsPerUnit,
            ["pen_diameter_mm"] = pen.DiameterMm,
            ["pen_cycle_ms"] = pen.CycleMs,
            ["pen_up_ms"] = pen.UpMs,
            ["pen_down_ms"] = pen.DownMs,
            ["pen_down_first_ms"] = pen.FirstDownMs,
            ["pen_up_command"] = pen.UpCommand,
            ["pen_down_command"] = pen.DownCommand,
            ["toolhead_status_handshake"] = pen.ToolheadStatusHandshake,
            ["toolhead_handshake_recover"] = pen.ToolheadHandshakeRecover,
            ["include_z"] = pen.IncludeZ,
            ["safe_z"] = pen.SafeZMm,
            ["work_z"] = pen.WorkZMm,
            ["feed_rate"] = motion.FeedRateMmPerMinute,
            ["travel_rate"] = motion.TravelRateMmPerMinute,
            ["contour_order"] = snake(motion.ContourOrder),
            ["theta_axis"] = theta.Axis,
            ["theta_offset"] = theta.OffsetDegrees,
            ["theta_drive_ratio"] = theta.DriveRatio,
            ["theta_tangential_speed_mm_min"] = theta.TangentialSpeedMmPerMinute,
            ["theta_controller_limits"] = new Dictionary<string, object?>
            {
                ["max_rate_deg_min"] =
                    theta.ControllerLimits.MaximumRateDegreesPerMinute,
                ["max_acceleration_deg_s2"] =
                    theta.ControllerLimits.MaximumAccelerationDegreesPerSecondSquared
            },
            ["theta_mode"] = snake(theta.Mode),
            ["theta_resolver"] = snake(theta.Resolver),
            ["theta_weight"] = theta.Weight,
            ["theta_max_step_deg"] = theta.MaximumStepDegrees,
            ["theta_reversal_park_mm"] = theta.ReversalParkMm,
            ["theta_center_hold_diameter_mm"] = theta.CenterHoldDiameterMm,
            ["theta_wrap"] = theta.Wrap,
            ["parked_a_rotates_xy"] = theta.ParkedARotatesXY,
            ["round_bias"] = theta.RoundBias,
            ["smoothness_factor"] = theta.SmoothnessFactor,
            ["theta_smooth_window"] = theta.SmoothWindow,
            ["monotonic_theta"] = theta.Monotonic,
            ["bed_diameter_mm"] = machine.BedDiameterMm,
            ["bed_margin_mm"] = machine.BedMarginMm,
            ["machine_reach_radius_mm"] = machine.ReachRadiusMm,
            ["park_x_machine"] = machine.ParkXMachineMm,
            ["park_y_machine"] = machine.ParkYMachineMm,
            ["bed_compensation_path"] = compensation.ProfilePath,
            ["row_locked_compensation"] = compensation.RowLocked,
            ["row_lock_screen_angle_deg"] = compensation.RowLockScreenAngleDegrees,
            ["exact_compensated_preview"] = compensation.ExactPreview
        };
    }

    private static string CreateFingerprint(IReadOnlyDictionary<string, object?> values)
    {
        var json = JsonSerializer.Serialize(values);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static string snake<T>(T value)
        where T : struct, Enum
    {
        return JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());
    }

    private static void RequirePositive(double value, string name)
    {
        RequireFinite(value, name);
        if (value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be positive.");
        }
    }

    private static void RequireNonNegative(double value, string name)
    {
        RequireFinite(value, name);
        if (value < 0.0)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} cannot be negative.");
        }
    }

    private static void RequireFinite(double value, string name)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite.");
        }
    }

    private static void RequireRange(
        double value,
        double minimum,
        double maximum,
        string name)
    {
        RequireFinite(value, name);
        if (value < minimum || value > maximum)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"{name} must be between {minimum.ToString(CultureInfo.InvariantCulture)} and {maximum.ToString(CultureInfo.InvariantCulture)}.");
        }
    }

    private static void ValidatePair(
        double[]? values,
        string name,
        int length)
    {
        if (values is null)
        {
            return;
        }
        if (values.Length != length || values.Any(value => !double.IsFinite(value)))
        {
            throw new InvalidDataException($"{name} must contain {length} finite values.");
        }
    }

    private static void ValidatePositiveQuad(double[]? values, string name)
    {
        if (values is null)
        {
            return;
        }
        if (values.Length != 4 ||
            values.Any(value => !double.IsFinite(value)) ||
            values[2] <= values[0] ||
            values[3] <= values[1])
        {
            throw new InvalidDataException(
                $"{name} must contain four finite bounds with positive width and height.");
        }
    }

    private static bool ContainsCommand(string command, string token)
    {
        return command
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Any(part => string.Equals(part, token, StringComparison.OrdinalIgnoreCase));
    }

    private static JsonSerializerOptions CreateProfileJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true
        };
        options.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        return options;
    }
}
