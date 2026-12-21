using System.IO;
using ConverterV2.Host.ViewModels;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class ConvertSettingsViewModelTests
{
    [Fact]
    public void Editor_exposes_the_v1_convert_controls_through_typed_settings()
    {
        var viewModel = CreateMainViewModel();
        string[] expectedKeys =
        [
            "scale",
            "fit_mode",
            "tolerance",
            "artwork_offset_x_mm",
            "artwork_offset_y_mm",
            "path_join_tolerance_mm",
            "stroke_fill_ratio",
            "flip_y",
            "compensate_pen_width",
            "expand_strokes",
            "fill_wide_strokes",
            "join_touching_contours",
            "route_intersecting_contours",
            "hatch_spacing_mm",
            "hatch_pattern",
            "hatch_angle_deg",
            "fill_source",
            "triangle_size_mm",
            "diamond_size_mm",
            "hex_size_mm",
            "circle_size_mm",
            "dot_spacing_mm",
            "wave_size_mm",
            "gradient_wave_amplitude_pct",
            "gradient_wave_density_pct",
            "gyroid_size_mm",
            "cubic_size_mm",
            "concentric_spacing_mm",
            "terrain_size_mm",
            "shade_levels",
            "shade_angle_step_deg",
            "raster_px_per_unit",
            "keep_down_bridges",
            "sine_rows_connected",
            "feed_rate",
            "travel_rate",
            "contour_order",
            "theta_offset",
            "theta_drive_ratio",
            "theta_tangential_speed_mm_min",
            "theta_mode",
            "theta_resolver",
            "theta_weight",
            "theta_max_step_deg",
            "theta_reversal_park_mm",
            "theta_center_hold_diameter_mm",
            "round_bias",
            "smoothness_factor",
            "theta_smooth_window",
            "monotonic_theta",
            "theta_wrap",
            "safe_z",
            "work_z",
            "pen_cycle_ms",
            "pen_up_ms",
            "pen_down_ms",
            "pen_down_first_ms",
            "pen_up_command",
            "pen_down_command",
            "include_z",
            "toolhead_status_handshake",
            "toolhead_handshake_recover",
            "bed_diameter_mm",
            "bed_margin_mm",
            "machine_reach_radius_mm",
            "paper_preset",
            "three_hole_clearance_mm",
            "three_hole_side",
            "three_hole_punch_keepout",
            "bed_compensation_path",
            "park_x_machine",
            "park_y_machine",
            "exact_compensated_preview",
            "print_speed",
            "motion_estimate_scale"
        ];

        Assert.Equal(75, viewModel.ConvertSettings.FieldCount);
        Assert.Equal(
            expectedKeys.Order(StringComparer.Ordinal),
            viewModel.ConvertSettings.Groups
                .SelectMany(group => group.Fields)
                .Select(field => field.Key)
                .Order(StringComparer.Ordinal));
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Geometry" && group.Fields.Count == 13);
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Fill" && group.Fields.Count == 21);
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Motion" && group.Fields.Count == 3);
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Theta kinematics" && group.Fields.Count == 14);
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Pen" && group.Fields.Count == 11);
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Machine" && group.Fields.Count == 11);
        Assert.Contains(
            viewModel.ConvertSettings.Groups,
            group => group.Title == "Preview settings" && group.Fields.Count == 2);
    }

    [Fact]
    public void Settings_groups_partition_between_feature_and_process_panels()
    {
        var settings = CreateMainViewModel().ConvertSettings;

        Assert.Equal(
            ["Geometry", "Fill"],
            settings.FeatureGroups.Select(group => group.Title));
        Assert.Equal(
            [
                "Motion",
                "Theta kinematics",
                "Pen",
                "Machine",
                "Preview settings"
            ],
            settings.ProcessGroups.Select(group => group.Title));
        Assert.Equal(
            34,
            settings.FeatureGroups.Sum(group => group.Fields.Count));
        Assert.Equal(
            41,
            settings.ProcessGroups.Sum(group => group.Fields.Count));
        Assert.Equal(
            settings.Groups,
            settings.FeatureGroups.Concat(settings.ProcessGroups));
    }

    [Fact]
    public void Edits_reach_the_typed_profile_fingerprint_and_python_values()
    {
        var viewModel = CreateMainViewModel();
        var initialFingerprint = viewModel.SettingsFingerprint;

        viewModel.ConvertSettings.Field("tolerance").TextValue = "0.08";
        viewModel.ConvertSettings.Field("hatch_spacing_mm").TextValue = "3.5";
        viewModel.ConvertSettings.Field("hatch_pattern").SelectedOption =
            Option(viewModel, "hatch_pattern", PlannerFillPattern.Linear);
        viewModel.ConvertSettings.Field("theta_mode").SelectedOption =
            Option(viewModel, "theta_mode", PlannerBedMotionMode.Fixed);
        viewModel.ConvertSettings.Field("feed_rate").TextValue = "650";
        viewModel.ConvertSettings.Field("compensate_pen_width").BoolValue = false;

        Assert.True(
            viewModel.TryCreatePlanningProfile(
                out var profile,
                out var error),
            error);
        Assert.NotNull(profile);
        Assert.Equal(0.08, profile.Settings.Artwork.ToleranceMm);
        Assert.Equal(3.5, profile.Settings.Fill.SpacingMm);
        Assert.Equal(
            PlannerFillPattern.Linear,
            profile.Settings.Fill.Pattern);
        Assert.Equal(
            PlannerBedMotionMode.Fixed,
            profile.Settings.Theta.Mode);
        Assert.Equal(650.0, profile.Settings.Motion.FeedRateMmPerMinute);
        Assert.False(profile.Settings.Geometry.CompensatePenWidth);

        var resolved = PlannerSettingsProfiles.ResolveForPython(profile);
        Assert.Equal(0.08, Assert.IsType<double>(resolved.Values["tolerance"]));
        Assert.Equal(
            3.5,
            Assert.IsType<double>(resolved.Values["hatch_spacing_mm"]));
        Assert.Equal("linear", resolved.Values["hatch_pattern"]);
        Assert.Equal("fixed", resolved.Values["theta_mode"]);
        Assert.NotEqual(initialFingerprint, viewModel.SettingsFingerprint);
        Assert.Equal(
            resolved.Fingerprint,
            viewModel.SettingsFingerprint);
    }

    [Fact]
    public void Invalid_edit_blocks_planning_until_it_is_corrected()
    {
        var viewModel = CreateMainViewModel();

        viewModel.ConvertSettings.Field("tolerance").TextValue = "0";

        Assert.True(viewModel.ConvertSettings.HasValidationMessage);
        Assert.Contains(
            "Tolerance",
            viewModel.ConvertSettings.ValidationMessage,
            StringComparison.Ordinal);
        Assert.False(
            viewModel.TryCreatePlanningProfile(
                out _,
                out var error));
        Assert.Contains(
            "Tolerance",
            error,
            StringComparison.Ordinal);

        viewModel.ConvertSettings.Field("feed_rate").TextValue = "800";
        Assert.True(viewModel.ConvertSettings.HasValidationMessage);
        Assert.False(
            viewModel.TryCreatePlanningProfile(
                out _,
                out error));
        Assert.Contains(
            "Tolerance",
            error,
            StringComparison.Ordinal);

        viewModel.ConvertSettings.Field("tolerance").TextValue = "0.1";

        Assert.False(viewModel.ConvertSettings.HasValidationMessage);
        Assert.True(
            viewModel.TryCreatePlanningProfile(
                out var profile,
                out error),
            error);
        Assert.Equal(0.1, profile!.Settings.Artwork.ToleranceMm);
        Assert.Equal(800.0, profile.Settings.Motion.FeedRateMmPerMinute);
    }

    [Fact]
    public void Reset_restores_profile_and_pen_width_to_the_loaded_defaults()
    {
        var viewModel = CreateMainViewModel();
        var originalFingerprint = viewModel.SettingsFingerprint;

        viewModel.PenWidthText = "0.35";
        viewModel.ConvertSettings.Field("theta_mode").SelectedOption =
            Option(viewModel, "theta_mode", PlannerBedMotionMode.Fixed);
        viewModel.ConvertSettings.Field("feed_rate").TextValue = "500";
        Assert.NotEqual(originalFingerprint, viewModel.SettingsFingerprint);

        viewModel.ConvertSettings.ResetCommand.Execute(null);

        Assert.Equal("0.15", viewModel.PenWidthText);
        Assert.Equal(originalFingerprint, viewModel.SettingsFingerprint);
        Assert.True(
            viewModel.TryCreatePlanningProfile(
                out var profile,
                out var error),
            error);
        Assert.Equal(0.15, profile!.Settings.Pen.DiameterMm);
        Assert.Equal(
            PlannerBedMotionMode.Optimized,
            profile.Settings.Theta.Mode);
        Assert.Equal(1000.0, profile.Settings.Motion.FeedRateMmPerMinute);
    }

    [Fact]
    public void Preview_only_controls_do_not_change_planning_fingerprint()
    {
        var viewModel = CreateMainViewModel();
        var originalFingerprint = viewModel.SettingsFingerprint;

        viewModel.ConvertSettings.Field("print_speed").TextValue = "250";
        viewModel.ConvertSettings.Field("motion_estimate_scale").TextValue =
            "0.5";

        Assert.Equal(originalFingerprint, viewModel.SettingsFingerprint);
        Assert.True(
            viewModel.TryCreatePlanningProfile(
                out var profile,
                out var error),
            error);
        Assert.Equal(
            250.0,
            profile!.Settings.Preview.PlaybackSpeedMmPerSecond);
        Assert.Equal(
            0.5,
            profile.Settings.Preview.MotionEstimateScale);
    }

    [Fact]
    public void Dragging_updates_both_artwork_offset_fields_atomically()
    {
        var viewModel = CreateMainViewModel();
        var originalFingerprint = viewModel.SettingsFingerprint;

        Assert.True(
            viewModel.ConvertSettings.MoveArtworkBy(
                deltaXmm: 12.5,
                deltaYmm: -4.0));

        Assert.Equal(
            "12.5",
            viewModel.ConvertSettings
                .Field("artwork_offset_x_mm")
                .TextValue);
        Assert.Equal(
            "-4",
            viewModel.ConvertSettings
                .Field("artwork_offset_y_mm")
                .TextValue);
        Assert.True(
            viewModel.TryCreatePlanningProfile(
                out var profile,
                out var error),
            error);
        Assert.Equal(12.5, profile!.Settings.Artwork.OffsetXmm);
        Assert.Equal(-4.0, profile.Settings.Artwork.OffsetYmm);
        Assert.NotEqual(originalFingerprint, viewModel.SettingsFingerprint);
    }

    private static MainViewModel CreateMainViewModel()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.SetSettingsProfile(
            PlannerSettingsProfiles.CreateProductionDefault(
                Path.Combine(
                    Path.GetTempPath(),
                    "convert-settings-test-compensation.json")));
        return viewModel;
    }

    private static ConvertSettingOption Option<T>(
        MainViewModel viewModel,
        string key,
        T value)
        where T : struct, Enum
    {
        return viewModel.ConvertSettings
            .Field(key)
            .Options
            .Single(option => Equals(option.Value, value));
    }
}
