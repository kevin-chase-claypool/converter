using ConverterV2.Planning;

namespace ConverterV2.Host.ViewModels;

internal enum ConvertSettingKind
{
    Text,
    Number,
    Integer,
    Boolean,
    Choice
}

public sealed record ConvertSettingOption(
    string Label,
    object Value);

internal sealed record ConvertSettingDefinition(
    string Group,
    string Key,
    string Label,
    string HelpText,
    ConvertSettingKind Kind,
    Func<PlannerSettings, object?> Read,
    Func<PlannerSettings, object?, PlannerSettings> Write,
    IReadOnlyList<ConvertSettingOption> Options);

internal static class ConvertSettingsCatalog
{
    public static IReadOnlyList<ConvertSettingDefinition> CreateDefinitions()
    {
        return
        [
            Number(
                "Geometry",
                "scale",
                "Scale",
                "Artwork scale. Auto fit overrides this while Fill or Fit inside is selected.",
                settings => settings.Artwork.Scale,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { Scale = value }
                }),
            Choice(
                "Geometry",
                "fit_mode",
                "Fit",
                "How artwork size is chosen. Manual uses Scale.",
                settings => settings.Artwork.FitMode,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { FitMode = value }
                },
                ("Fill bed (auto)", PlannerFitMode.Fill),
                ("Fit inside (auto)", PlannerFitMode.Inside),
                ("Manual (use Scale)", PlannerFitMode.Manual)),
            Number(
                "Geometry",
                "tolerance",
                "Tolerance mm",
                "Curve flattening and bed-frame chord tolerance.",
                settings => settings.Artwork.ToleranceMm,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { ToleranceMm = value }
                }),
            Number(
                "Geometry",
                "artwork_offset_x_mm",
                "Artwork offset X mm",
                "Move the artwork center away from the registered bed center.",
                settings => settings.Artwork.OffsetXmm,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { OffsetXmm = value }
                }),
            Number(
                "Geometry",
                "artwork_offset_y_mm",
                "Artwork offset Y mm",
                "Move the artwork center away from the registered bed center.",
                settings => settings.Artwork.OffsetYmm,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { OffsetYmm = value }
                }),
            Boolean(
                "Geometry",
                "flip_y",
                "Flip SVG Y axis",
                "Map SVG downward Y to the plotter's upward page frame.",
                settings => settings.Artwork.FlipY,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { FlipY = value }
                }),
            Boolean(
                "Geometry",
                "compensate_pen_width",
                "Compensate pen stroke",
                "Compensate imported geometry for the configured physical pen width.",
                settings => settings.Geometry.CompensatePenWidth,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { CompensatePenWidth = value }
                }),
            Boolean(
                "Geometry",
                "expand_strokes",
                "Expand strokes to outlines",
                "Draw the outline of each stroked path instead of its centerline.",
                settings => settings.Geometry.ExpandStrokes,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { ExpandStrokes = value }
                }),
            Boolean(
                "Geometry",
                "fill_wide_strokes",
                "Fill wide strokes",
                "Use parallel pen passes only for strokes at least Stroke fill ratio times the pen width.",
                settings => settings.Geometry.FillWideStrokes,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { FillWideStrokes = value }
                }),
            Number(
                "Geometry",
                "stroke_fill_ratio",
                "Stroke fill ratio",
                "Width threshold for Fill wide strokes relative to the pen diameter.",
                settings => settings.Geometry.StrokeFillRatio,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { StrokeFillRatio = value }
                }),
            Boolean(
                "Geometry",
                "join_touching_contours",
                "Join touching contours",
                "Keep the pen down when one contour ends where another begins within tolerance.",
                settings => settings.Geometry.JoinTouchingContours,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { JoinTouchingContours = value }
                }),
            Number(
                "Geometry",
                "path_join_tolerance_mm",
                "Path join tolerance mm",
                "Maximum endpoint gap for joining or routing strokes. It cannot exceed the pen diameter while join modes are enabled.",
                settings => settings.Geometry.PathJoinToleranceMm,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { PathJoinToleranceMm = value }
                }),
            Boolean(
                "Geometry",
                "route_intersecting_contours",
                "Route intersecting strokes",
                "Traverse crossings and T-junctions using existing segments only. Native preview draws every segment once and lifts between separate trails; the exact Python fallback may retrace existing ink.",
                settings => settings.Geometry.RouteIntersectingContours,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { RouteIntersectingContours = value }
                }),

            Number(
                "Fill",
                "hatch_spacing_mm",
                "Fill spacing mm",
                "On-paper row spacing. Zero draws source outlines only.",
                settings => settings.Fill.SpacingMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { SpacingMm = value }
                }),
            Choice(
                "Fill",
                "hatch_pattern",
                "Fill pattern",
                "Pattern used when Fill spacing is positive or an image-tone pattern supplies its own pitch.",
                settings => settings.Fill.Pattern,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { Pattern = value }
                },
                ("linear (parallel lines)", PlannerFillPattern.Linear),
                ("crosshatch", PlannerFillPattern.Crosshatch),
                ("gradient waves (sine_gradient)", PlannerFillPattern.SineGradient),
                ("diagonal", PlannerFillPattern.Diagonal),
                ("diagonal crosshatch", PlannerFillPattern.DiagonalCrosshatch),
                ("triangular", PlannerFillPattern.Triangular),
                ("cubic (isometric)", PlannerFillPattern.Cubic),
                ("diamonds", PlannerFillPattern.Diamonds),
                ("hexagonal", PlannerFillPattern.Hexagonal),
                ("circles", PlannerFillPattern.Circles),
                ("dots", PlannerFillPattern.Dots),
                ("stipple (tone dots)", PlannerFillPattern.Stipple),
                ("halftone (variable dots)", PlannerFillPattern.Halftone),
                ("single line (TSP)", PlannerFillPattern.Tsp),
                ("waves (uniform sine rows)", PlannerFillPattern.Waves),
                ("gyroid", PlannerFillPattern.Gyroid),
                ("concentric (inset loops)", PlannerFillPattern.Concentric),
                ("terrain (topographic contours)", PlannerFillPattern.Terrain)),
            Number(
                "Fill",
                "hatch_angle_deg",
                "Fill angle deg",
                "Base direction of the selected line or pattern family.",
                settings => settings.Fill.AngleDegrees,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { AngleDegrees = value }
                }),
            Choice(
                "Fill",
                "fill_source",
                "Fill source",
                "Auto chooses source shapes or rendered tone per file.",
                settings => settings.Fill.Source,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { Source = value }
                },
                ("Auto (recommended)", PlannerFillSource.Auto),
                ("SVG shapes (stays inside)", PlannerFillSource.Shapes),
                ("Image tone (photos, gradients)", PlannerFillSource.Tone)),
            Number(
                "Fill",
                "triangle_size_mm",
                "Triangle size mm",
                "Cell size for triangular fill. Zero follows Fill spacing.",
                settings => settings.Fill.TriangleSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { TriangleSizeMm = value }
                }),
            Number(
                "Fill",
                "diamond_size_mm",
                "Diamond size mm",
                "Cell size for diamonds fill. Zero follows Fill spacing.",
                settings => settings.Fill.DiamondSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { DiamondSizeMm = value }
                }),
            Number(
                "Fill",
                "hex_size_mm",
                "Hex size mm",
                "Cell size for hexagonal fill. Zero follows Fill spacing.",
                settings => settings.Fill.HexSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { HexSizeMm = value }
                }),
            Number(
                "Fill",
                "circle_size_mm",
                "Circle size mm",
                "Cell size for circles fill. Zero follows Fill spacing.",
                settings => settings.Fill.CircleSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { CircleSizeMm = value }
                }),
            Number(
                "Fill",
                "dot_spacing_mm",
                "Dot spacing mm",
                "Minimum mark spacing for dots, stipple, halftone, and single-line tone fills.",
                settings => settings.Fill.DotSpacingMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { DotSpacingMm = value }
                }),
            Number(
                "Fill",
                "wave_size_mm",
                "Wave size mm",
                "Row pitch for waves and gradient waves. Zero follows Fill spacing.",
                settings => settings.Fill.WaveSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { WaveSizeMm = value }
                }),
            Number(
                "Fill",
                "gradient_wave_amplitude_pct",
                "Gradient wave amplitude %",
                "Crest height as a percentage of row pitch for tone-following waves.",
                settings => settings.Fill.GradientWaveAmplitudePercent,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { GradientWaveAmplitudePercent = value }
                }),
            Number(
                "Fill",
                "gradient_wave_density_pct",
                "Gradient wave density %",
                "How strongly darker pixels increase tone-wave frequency.",
                settings => settings.Fill.GradientWaveDensityPercent,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { GradientWaveDensityPercent = value }
                }),
            Number(
                "Fill",
                "gyroid_size_mm",
                "Gyroid size mm",
                "Field scale for gyroid fill. Zero follows the configured spacing.",
                settings => settings.Fill.GyroidSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { GyroidSizeMm = value }
                }),
            Number(
                "Fill",
                "cubic_size_mm",
                "Cubic size mm",
                "Cell scale for isometric cubic fill.",
                settings => settings.Fill.CubicSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { CubicSizeMm = value }
                }),
            Number(
                "Fill",
                "concentric_spacing_mm",
                "Concentric spacing mm",
                "Inset loop spacing. Zero follows the configured spacing.",
                settings => settings.Fill.ConcentricSpacingMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { ConcentricSpacingMm = value }
                }),
            Number(
                "Fill",
                "terrain_size_mm",
                "Terrain size mm",
                "Smoothing and landform scale for topographic terrain fill. Zero follows Fill spacing.",
                settings => settings.Fill.TerrainSizeMm,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { TerrainSizeMm = value }
                }),
            Integer(
                "Fill",
                "shade_levels",
                "Shade levels",
                "Number of shade bands. One disables density shading; tone-wave patterns ignore it.",
                settings => settings.Fill.ShadeLevels,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { ShadeLevels = value }
                }),
            Number(
                "Fill",
                "shade_angle_step_deg",
                "Shade angle step deg",
                "Angle change between shade levels.",
                settings => settings.Fill.ShadeAngleStepDegrees,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { ShadeAngleStepDegrees = value }
                }),
            Number(
                "Fill",
                "raster_px_per_unit",
                "Raster px/unit",
                "Sampling resolution for rendered image-tone fills.",
                settings => settings.Fill.RasterPixelsPerUnit,
                (settings, value) => settings with
                {
                    Fill = settings.Fill with { RasterPixelsPerUnit = value }
                }),
            Boolean(
                "Fill",
                "keep_down_bridges",
                "Keep pen down between fill trails",
                "Join nearby generated fill passes with short pen-down connectors inside filled regions.",
                settings => settings.Geometry.KeepDownBridges,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { KeepDownBridges = value }
                }),
            Boolean(
                "Fill",
                "sine_rows_connected",
                "Connect sine rows",
                "Serpentine-join compatible sine rows without drawing connectors across blank paper.",
                settings => settings.Geometry.SineRowsConnected,
                (settings, value) => settings with
                {
                    Geometry = settings.Geometry with { SineRowsConnected = value }
                }),

            Number(
                "Motion",
                "feed_rate",
                "Draw feed mm/min",
                "Feed rate for pen-down moves.",
                settings => settings.Motion.FeedRateMmPerMinute,
                (settings, value) => settings with
                {
                    Motion = settings.Motion with { FeedRateMmPerMinute = value }
                }),
            Number(
                "Motion",
                "travel_rate",
                "Travel rate mm/min",
                "Rate for pen-up travel moves.",
                settings => settings.Motion.TravelRateMmPerMinute,
                (settings, value) => settings with
                {
                    Motion = settings.Motion with { TravelRateMmPerMinute = value }
                }),
            Choice(
                "Motion",
                "contour_order",
                "Contour order",
                "Planner optimized shortens travel. Row orders preserve generator row sequence.",
                settings => settings.Motion.ContourOrder,
                (settings, value) => settings with
                {
                    Motion = settings.Motion with { ContourOrder = value }
                },
                ("Planner optimized (shortest travel)", PlannerContourOrder.Optimized),
                ("Rows ascending (first to last)", PlannerContourOrder.RowsAscending),
                ("Rows descending (last to first)", PlannerContourOrder.RowsDescending)),

            Number(
                "Theta kinematics",
                "theta_offset",
                "Theta offset deg",
                "Constant bed-angle offset used by the selected motion mode.",
                settings => settings.Theta.OffsetDegrees,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { OffsetDegrees = value }
                }),
            Number(
                "Theta kinematics",
                "theta_drive_ratio",
                "Theta ratio",
                "Measured motor-shaft degrees per bed revolution divided by 360. Change only from a new calibration survey.",
                settings => settings.Theta.DriveRatio,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { DriveRatio = value }
                }),
            Number(
                "Theta kinematics",
                "theta_tangential_speed_mm_min",
                "Theta tangential speed mm/min",
                "Maximum paper-speed equivalent allowed for bed rotation.",
                settings => settings.Theta.TangentialSpeedMmPerMinute,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { TangentialSpeedMmPerMinute = value }
                }),
            Choice(
                "Theta kinematics",
                "theta_mode",
                "Bed motion",
                "Xθ/Yθ uses the rotating bed; XY only parks it; tangent follows path tangent.",
                settings => settings.Theta.Mode,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { Mode = value }
                },
                ("Xθ/Yθ (rotating bed, fast)", PlannerBedMotionMode.Optimized),
                ("XY only (bed parked, precise)", PlannerBedMotionMode.Fixed),
                ("Tangent tracking", PlannerBedMotionMode.Tangent)),
            Choice(
                "Theta kinematics",
                "theta_resolver",
                "Theta resolver",
                "Solver used for contour and segment direction choices.",
                settings => settings.Theta.Resolver,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { Resolver = value }
                },
                ("rtheta (per-segment solve)", PlannerThetaResolver.Rtheta),
                ("DP/Viterbi", PlannerThetaResolver.Dp),
                ("Greedy", PlannerThetaResolver.Greedy)),
            Number(
                "Theta kinematics",
                "theta_weight",
                "Theta weight",
                "Relative cost of bed rotation versus XY motion.",
                settings => settings.Theta.Weight,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { Weight = value }
                }),
            Number(
                "Theta kinematics",
                "theta_max_step_deg",
                "Max bed step deg",
                "Largest planned bed rotation in one segment. Above this the planner parks the bed.",
                settings => settings.Theta.MaximumStepDegrees,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { MaximumStepDegrees = value }
                }),
            Number(
                "Theta kinematics",
                "theta_reversal_park_mm",
                "Bed reversal park mm",
                "Park the bed across stretches where its direction reverses more often than this distance. Zero disables.",
                settings => settings.Theta.ReversalParkMm,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { ReversalParkMm = value }
                }),
            Number(
                "Theta kinematics",
                "theta_center_hold_diameter_mm",
                "Center hold diameter mm",
                "Park the bed inside this diameter because rotation buys little reach near the center. Zero disables.",
                settings => settings.Theta.CenterHoldDiameterMm,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { CenterHoldDiameterMm = value }
                }),
            Number(
                "Theta kinematics",
                "round_bias",
                "Curve round bias",
                "Trade lowest-cost motion for rounding curves toward the path tangent.",
                settings => settings.Theta.RoundBias,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { RoundBias = value }
                }),
            Number(
                "Theta kinematics",
                "smoothness_factor",
                "Smoothness factor",
                "Lower values reduce tangent tracking and smoothing. One is the production default.",
                settings => settings.Theta.SmoothnessFactor,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { SmoothnessFactor = value }
                }),
            Integer(
                "Theta kinematics",
                "theta_smooth_window",
                "Theta smooth",
                "Moving-average half-window applied to per-contour bed orientation. Zero disables.",
                settings => settings.Theta.SmoothWindow,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { SmoothWindow = value }
                }),
            Boolean(
                "Theta kinematics",
                "monotonic_theta",
                "Monotonic theta",
                "Prefer one bed rotation direction in the r-theta style.",
                settings => settings.Theta.Monotonic,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { Monotonic = value }
                }),
            Boolean(
                "Theta kinematics",
                "theta_wrap",
                "Re-register bed each contour",
                "Subtract whole revolutions so A stays near zero. The physical bed orientation is unchanged.",
                settings => settings.Theta.Wrap,
                (settings, value) => settings with
                {
                    Theta = settings.Theta with { Wrap = value }
                }),

            Number(
                "Pen",
                "safe_z",
                "Safe Z mm",
                "Pen-up Z height when Z-axis pen motion is enabled.",
                settings => settings.Pen.SafeZMm,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { SafeZMm = value }
                }),
            Number(
                "Pen",
                "work_z",
                "Work Z mm",
                "Pen-down Z height when Z-axis pen motion is enabled.",
                settings => settings.Pen.WorkZMm,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { WorkZMm = value }
                }),
            Number(
                "Pen",
                "pen_cycle_ms",
                "Pen cycle ms",
                "Nominal complete pen-cycle estimate used in motion timing.",
                settings => settings.Pen.CycleMs,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { CycleMs = value }
                }),
            Number(
                "Pen",
                "pen_up_ms",
                "Pen up ms",
                "Dwell after M5 to clear the pen and settle before travel.",
                settings => settings.Pen.UpMs,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { UpMs = value }
                }),
            Number(
                "Pen",
                "pen_down_ms",
                "Pen down ms",
                "Dwell after each normal M3 before drawing.",
                settings => settings.Pen.DownMs,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { DownMs = value }
                }),
            Number(
                "Pen",
                "pen_down_first_ms",
                "Pen down first ms",
                "Longer dwell after the first M3, which starts from the lift switch.",
                settings => settings.Pen.FirstDownMs,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { FirstDownMs = value }
                }),
            Text(
                "Pen",
                "pen_up_command",
                "Pen up command",
                "Tool command emitted for pen clear. The machine contract uses M5.",
                settings => settings.Pen.UpCommand,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { UpCommand = value }
                }),
            Text(
                "Pen",
                "pen_down_command",
                "Pen down command",
                "Tool command emitted for pen engage. The machine contract uses M3.",
                settings => settings.Pen.DownCommand,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { DownCommand = value }
                }),
            Boolean(
                "Pen",
                "include_z",
                "Use Z axis for pen",
                "Emit Z motion instead of the normal M3/M5 contract. The installed machine normally leaves this off.",
                settings => settings.Pen.IncludeZ,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { IncludeZ = value }
                }),
            Boolean(
                "Pen",
                "toolhead_status_handshake",
                "Wait for GP27 toolhead ready",
                "Use the commissioned P115 handshake instead of fixed dwells. Enable only with matching installed firmware, wiring, and qualified contact/clear.",
                settings => settings.Pen.ToolheadStatusHandshake,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { ToolheadStatusHandshake = value }
                }),
            Boolean(
                "Pen",
                "toolhead_handshake_recover",
                "Lift and continue on GP27 timeout",
                "On timeout issue M5 lift and continue. This masks a stuck toolhead signal in exchange for a lifted-pen gap.",
                settings => settings.Pen.ToolheadHandshakeRecover,
                (settings, value) => settings with
                {
                    Pen = settings.Pen with { ToolheadHandshakeRecover = value }
                }),

            Number(
                "Machine",
                "bed_diameter_mm",
                "Bed diameter mm",
                "Physical stock diameter used by reach and boundary calculations.",
                settings => settings.Machine.BedDiameterMm,
                (settings, value) => settings with
                {
                    Machine = settings.Machine with { BedDiameterMm = value }
                }),
            Number(
                "Machine",
                "bed_margin_mm",
                "Bed margin mm",
                "Edge margin reserved inside the bed diameter.",
                settings => settings.Machine.BedMarginMm,
                (settings, value) => settings with
                {
                    Machine = settings.Machine with { BedMarginMm = value }
                }),
            Number(
                "Machine",
                "machine_reach_radius_mm",
                "Gantry reach radius mm",
                "Usable reach from registered bed center. Re-derive after registration or mechanical changes.",
                settings => settings.Machine.ReachRadiusMm,
                (settings, value) => settings with
                {
                    Machine = settings.Machine with { ReachRadiusMm = value }
                }),
            Choice(
                "Machine",
                "paper_preset",
                "Paper preset",
                "Source preserves authored page dimensions. Letter presets center a physical paper frame.",
                settings => settings.Artwork.PaperPreset,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { PaperPreset = value }
                },
                ("Source page (as authored)", PlannerPaperPreset.Source),
                ("U.S. Letter portrait (8.5 x 11 in)", PlannerPaperPreset.LetterPortrait),
                ("U.S. Letter landscape (11 x 8.5 in)", PlannerPaperPreset.LetterLandscape)),
            Number(
                "Machine",
                "three_hole_clearance_mm",
                "3-hole pen gap mm",
                "Extra clearance around nominal punched holes; half the pen width is also reserved.",
                settings => settings.Artwork.ThreeHoleClearanceMm,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { ThreeHoleClearanceMm = value }
                }),
            Choice(
                "Machine",
                "three_hole_side",
                "3-hole side",
                "Which Letter edge receives the three punched-hole keepouts.",
                settings => settings.Artwork.ThreeHoleSide,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { ThreeHoleSide = value }
                },
                ("Left / top (front side)", PlannerThreeHoleSide.Primary),
                ("Right / bottom (back side)", PlannerThreeHoleSide.Mirrored)),
            Boolean(
                "Machine",
                "three_hole_punch_keepout",
                "Keep artwork clear of 3-hole punch",
                "Fit artwork into the safe area beside the punched edge of Letter stock.",
                settings => settings.Artwork.ThreeHolePunchKeepout,
                (settings, value) => settings with
                {
                    Artwork = settings.Artwork with { ThreeHolePunchKeepout = value }
                }),
            Text(
                "Machine",
                "bed_compensation_path",
                "Bed compensation JSON",
                "Measured correction profile. An empty path disables compensation.",
                settings => settings.Compensation.ProfilePath,
                (settings, value) => settings with
                {
                    Compensation = settings.Compensation with { ProfilePath = value }
                }),
            Number(
                "Machine",
                "park_x_machine",
                "Park X machine mm",
                "End-of-print machine X position after the final pen-up.",
                settings => settings.Machine.ParkXMachineMm,
                (settings, value) => settings with
                {
                    Machine = settings.Machine with { ParkXMachineMm = value }
                }),
            Number(
                "Machine",
                "park_y_machine",
                "Park Y machine mm",
                "End-of-print machine Y position after the final pen-up.",
                settings => settings.Machine.ParkYMachineMm,
                (settings, value) => settings with
                {
                    Machine = settings.Machine with { ParkYMachineMm = value }
                }),
            Boolean(
                "Machine",
                "exact_compensated_preview",
                "Exact compensated preview (slow)",
                "Apply full compensation subdivision while building the motion preview so displayed machine coordinates match saved G-code.",
                settings => settings.Compensation.ExactPreview,
                (settings, value) => settings with
                {
                    Compensation = settings.Compensation with { ExactPreview = value }
                }),

            Number(
                "Preview settings",
                "print_speed",
                "Preview playback speed mm/s",
                "Display-only playback speed. This does not change emitted feeds or G-code.",
                settings => settings.Preview.PlaybackSpeedMmPerSecond,
                (settings, value) => settings with
                {
                    Preview = settings.Preview with { PlaybackSpeedMmPerSecond = value }
                }),
            Number(
                "Preview settings",
                "motion_estimate_scale",
                "Motion estimate scale",
                "Display-only calibration between modeled motion duration and observed machine time.",
                settings => settings.Preview.MotionEstimateScale,
                (settings, value) => settings with
                {
                    Preview = settings.Preview with { MotionEstimateScale = value }
                })
        ];
    }

    private static ConvertSettingDefinition Number(
        string group,
        string key,
        string label,
        string help,
        Func<PlannerSettings, double> read,
        Func<PlannerSettings, double, PlannerSettings> write)
    {
        return new ConvertSettingDefinition(
            group,
            key,
            label,
            help,
            ConvertSettingKind.Number,
            settings => read(settings),
            (settings, value) => write(settings, (double)value!),
            []);
    }

    private static ConvertSettingDefinition Integer(
        string group,
        string key,
        string label,
        string help,
        Func<PlannerSettings, int> read,
        Func<PlannerSettings, int, PlannerSettings> write)
    {
        return new ConvertSettingDefinition(
            group,
            key,
            label,
            help,
            ConvertSettingKind.Integer,
            settings => read(settings),
            (settings, value) => write(settings, (int)value!),
            []);
    }

    private static ConvertSettingDefinition Boolean(
        string group,
        string key,
        string label,
        string help,
        Func<PlannerSettings, bool> read,
        Func<PlannerSettings, bool, PlannerSettings> write)
    {
        return new ConvertSettingDefinition(
            group,
            key,
            label,
            help,
            ConvertSettingKind.Boolean,
            settings => read(settings),
            (settings, value) => write(settings, (bool)value!),
            []);
    }

    private static ConvertSettingDefinition Text(
        string group,
        string key,
        string label,
        string help,
        Func<PlannerSettings, string> read,
        Func<PlannerSettings, string, PlannerSettings> write)
    {
        return new ConvertSettingDefinition(
            group,
            key,
            label,
            help,
            ConvertSettingKind.Text,
            settings => read(settings),
            (settings, value) => write(settings, (string)value!),
            []);
    }

    private static ConvertSettingDefinition Choice<TEnum>(
        string group,
        string key,
        string label,
        string help,
        Func<PlannerSettings, TEnum> read,
        Func<PlannerSettings, TEnum, PlannerSettings> write,
        params (string Label, TEnum Value)[] choices)
        where TEnum : struct, Enum
    {
        return new ConvertSettingDefinition(
            group,
            key,
            label,
            help,
            ConvertSettingKind.Choice,
            settings => read(settings),
            (settings, value) => write(settings, (TEnum)value!),
            choices
                .Select(choice => new ConvertSettingOption(
                    choice.Label,
                    choice.Value))
                .ToArray());
    }
}
