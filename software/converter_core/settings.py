import math
import json
import dataclasses
from pathlib import Path
from collections.abc import Mapping
import re
from dataclasses import dataclass, field, fields


DEFAULT_BED_COMPENSATION_PATH = str(
    Path(__file__).resolve().parents[2]
    / "samples"
    / "gcode"
    / "bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json"
)
DEFAULT_BED_DIAMETER_MM = 15.0 * 25.4
DEFAULT_BED_MARGIN_MM = 0.25 * 25.4
DEFAULT_MACHINE_REACH_RADIUS_MM = 180.0
# The 15-inch stock permits a 14.5-inch rim-clear diameter, but the verified
# gantry envelope is tighter and therefore determines the usable field.
DEFAULT_BED_COMPENSATION_DIAMETER_MM = min(
    DEFAULT_BED_DIAMETER_MM - 2.0 * DEFAULT_BED_MARGIN_MM,
    2.0 * DEFAULT_MACHINE_REACH_RADIUS_MM,
)
DEFAULT_BED_COMPENSATION_RADIUS_MM = DEFAULT_BED_COMPENSATION_DIAMETER_MM / 2.0


# M-06 pen-free radius sweep: 75.05 s observed movement / 160.58 s model.
# This is a display-only correction for the installed RP23CNC motion profile;
# it must never alter emitted feeds or G-code.
DEFAULT_MOTION_ESTIMATE_SCALE = 75.05 / 160.58


def calibrated_motion_seconds(model_seconds, scale=DEFAULT_MOTION_ESTIMATE_SCALE):
    """Return a display-only calibrated motion duration in seconds."""
    model_seconds = float(model_seconds)
    scale = float(scale)
    if not math.isfinite(model_seconds) or model_seconds < 0.0:
        raise ValueError("model motion time must be finite and non-negative.")
    if not math.isfinite(scale) or scale <= 0.0:
        raise ValueError("motion estimate scale must be finite and greater than zero.")
    return model_seconds * scale


@dataclass(frozen=True)
class ThetaControllerLimits:
    """A-axis limits in motor-shaft units, as the converter assumes them.

    These mirror what the controller is set to, and they are deliberately lower
    than what it *could* be set to. $113 landed at 80000 motor deg/min (1333
    motor deg/s, 111 bed deg/s) and the 12:1 bed cannot follow that: the
    firmware plans it happily, the stepper stalls, and the plot drifts from the
    lost steps. 20000 motor deg/min (27.7 bed deg/s, the tangential speed limit
    expressed at a 25 mm radius) was verified on paper - a full-revolution
    out-and-back closed its circles - and the operator then settled at 15000
    (20.8 bed deg/s) for margin, with 3000 motor deg/s^2 because the drive's
    torque demand scales with acceleration and the bed is a large rotating mass.
    Keep the controller's $113/$123 equal to these: the preamble of every saved
    program prints them so the two can be compared with `$$`.
    """

    # 2026-10-13: raised 15000/3000 -> 30000/6000 on the operator's request.
    # Rationale: the outer silhouette's tight stretches demand up to ~42 motor
    # degrees per mm of pen travel, i.e. ~29,400 motor deg/min at the 700 mm/min
    # tangential target - twice the old cap, so the planner was capping those
    # moves. The controller now runs $113=30000 and $123=6000 (was already
    # 6000). Verified on paper at 20000 only: regenerate and run
    # samples/gcode/a-repeatability-test.gcode at F30000 before trusting
    # 30000; fall back to 20000/6000 if the marks do not coincide.
    max_rate_deg_min: float = 30000.0
    max_acceleration_deg_s2: float = 6000.0

@dataclass
class Settings:
    scale: float = 1.0
    tolerance: float = 0.25
    # Slower pen travel means smaller, slower friction changes for the toolhead
    # force loop to absorb. 700 mm/min is the calm first-plot setting; raise it
    # once the hold is proven.
    feed_rate: float = 700.0
    travel_rate: float = 3000.0
    safe_z: float = 5.0
    work_z: float = 0.0
    theta_axis: str = "A"
    theta_offset: float = 0.0
    # Effective bed reduction: measured, not nominal. Three independent P112
    # outer-index surveys (2026-09-11 4331.818, 2026-09-24 4331.930 and
    # 2026-09-30 4332.153 A motor-degrees per bed revolution, total spread
    # 0.335) give 4331.97 / 360 = 12.03324. The hardware is nominally a
    # 60T:720T GT2 pair, but the emitted A values must use the effective ratio
    # or every commanded bed revolution lands about 1 degree short. Re-derive
    # this only from a new survey, and update the P100/P112 gate with it.
    theta_drive_ratio: float = 12.03324
    # Bed rotation drags the pen tangentially, so bound it like the draw feed.
    theta_tangential_speed_mm_min: float = 700.0
    theta_controller_limits: ThetaControllerLimits = field(default_factory=ThetaControllerLimits)
    theta_mode: str = "optimized"
    theta_resolver: str = "rtheta"
    theta_weight: float = 1.0
    # Largest bed rotation one planned segment may ask for, in bed degrees. Above
    # this the planner parks the bed and lets the gantry draw the move in X and
    # Y. Lower it when a large turn mid-stroke shows up on paper as a drag mark,
    # a slight rotation of everything after it, or a blob where the machine
    # decelerated into the junction. 15 is the value the guard was designed
    # around and is untested on paper with the guard enforced; 10 and 5 are the
    # next steps down.
    theta_max_step_deg: float = 15.0
    # Park the bed across stretches where its own planned direction reverses
    # more often than every this many mm of pen travel. The 12:1 bed cannot
    # take a take-up reversal every couple of millimetres without smearing the
    # outline: the two-pen A/B overlay of the back-of-head scallop measured a
    # ~0.5 deg net angular error plus ~0.5 mm local distortion when that
    # stretch was drawn with the bed turning, and a perfect match when it was
    # drawn with the bed parked. Smooth curves never reverse, so they keep the
    # bed; this rule only captures zigzag/scalloped edges. 0 disables it.
    theta_reversal_park_mm: float = 2.5
    # Near the bed centre the same paper move needs a huge bed rotation: at
    # r = 10 mm and 700 mm/min the A axis would need about 48000 motor
    # deg/min, above the controller limit, and the pen scrubs across the
    # paper. Park the bed for drawing inside this DIAMETER - rotation buys no
    # reach there and the gantry can draw the move exactly. The planner uses
    # half of it as the radius. 0 disables.
    theta_center_hold_diameter_mm: float = 60.0
    # Re-register the bed at every contour: subtract whole revolutions from the
    # bed angle so the commanded A never winds far from zero. Physically
    # neutral - the bed ends at the same orientation - but on a machine whose A
    # axis has a small scale error, the positional error at a feature grows
    # with the commanded angle, so this removes most of the drift that shows up
    # at high A values.
    theta_wrap: bool = True
    # Ordinary fixed-bed output rotates page geometry into the bed frame so the
    # finished artwork remains registered at the parked angle. Stationary-angle
    # Wave uses the same transform: pre-rotate each paper-frame screen into the
    # bed frame, then let parked A restore the image while tilting its sinusoids.
    parked_a_rotates_xy: bool = True
    round_bias: float = 0.05
    smoothness_factor: float = 1.0
    theta_smooth_window: int = 2
    monotonic_theta: bool = True
    bed_diameter_mm: float = DEFAULT_BED_DIAMETER_MM
    bed_margin_mm: float = DEFAULT_BED_MARGIN_MM
    # Radius the gantry can actually reach from the registered bed center, in
    # the tightest direction. The bed rotates freely, so any artwork point at
    # radius r must be reachable at every bed angle; the safe drawable area is
    # therefore a circle of this radius, not the full bed circle.
    #
    # The binding direction is +Y, and its edge is the controller's soft-limit
    # envelope rather than the switch position. grblHAL builds that envelope in
    # limits_set_work_envelope() as [max_travel + pulloff, -pulloff] for a homed
    # axis when hard limits are enabled, so $27 (homing pull-off) shrinks the
    # homed end by that much to avoid re-triggering the switch. With $130=455,
    # $131=451, $132/27=10 and the bed center registered by HOME + REGISTER at
    # machine -232.449, -195.270 (2026-09-29), the enforced work-coordinate
    # limits are X -212.551..222.449 and Y -245.730..185.270. +Y is therefore
    # 185.270 mm from the bed center, and 185.0 leaves a hair of margin.
    #
    # $21 matters as much as the travel values: with hard limits disabled the
    # pull-off term is zero and the +Y edge moves back to machine 0, i.e.
    # 195.27 mm from the same bed center. Re-derive after every registration,
    # because the bed center, not the travel, is what moves.
    #
    # 2026-10-13: re-derived against the live registration (G54 machine
    # -231.214, -193.629): the work envelope is X -233.786..221.214,
    # Y -267.371..183.629, so +Y reach is now 183.629, not 185.27 - the
    # September registration had the bed 1.6 mm further south. A CMYK set
    # auto-fitted to 185 clipped nothing but tripped Alarm 2 mid-plot and
    # forced a manual resume. 180.0 keeps >=3.6 mm margin on the tight +Y
    # side at this registration. Re-derive per the note above after any
    # re-registration; if a future registration gains headroom, 185 may be
    # entered again from the UI.
    #
    # Clip radius becomes min(bed_diameter/2 - bed_margin, this).
    machine_reach_radius_mm: float = DEFAULT_MACHINE_REACH_RADIUS_MM
    # Optional physical paper frame in the converter's on-paper millimetres.
    # "source" preserves the original SVG-page behavior. The Letter presets
    # center a known page on the registered bed and clip pen-down geometry to
    # that page, so paper size never changes the physical machine dimensions.
    paper_preset: str = "source"
    # Standard U.S. three-hole layout on Letter stock. The intact artwork is
    # fitted into a safe area beside the punched edge.
    three_hole_punch_keepout: bool = False
    # "primary" puts portrait holes on the left and landscape holes on top.
    # "mirrored" puts them on the right/bottom for the reverse side of a
    # book-style two-sided sheet.
    three_hole_side: str = "primary"
    # Extra edge-to-edge clearance around the nominal 1/4 in punch, in mm. The
    # converter also reserves half the configured pen width.
    three_hole_clearance_mm: float = 4.0
    # Measured residual map from tools/analyze_bed_error_calibration.py. The
    # application selects the centered dense-v3 profile over the gantry-limited
    # 360 mm field by default; an empty path explicitly disables correction for
    # low-level or test planning.
    bed_compensation_path: str = ""
    # CMYK Wave screens can project the measured field onto displacement that
    # is common to every parallel row. This keeps the equidistant lattice while
    # retaining the compatible part of the final bed correction. The angle is
    # the effective paper-screen angle for the current ink layer.
    row_locked_compensation: bool = False
    row_lock_screen_angle_deg: float = 0.0
    # CMYK prepares all four angle projections once and passes the matching
    # immutable object into each layer plan. This internal handoff is excluded
    # from settings comparisons and persistence because it is derived state.
    row_lock_projection: object | None = field(
        default=None, repr=False, compare=False
    )
    # A coordinate-addressable bed-angle schedule shared by a multi-file layer
    # set. Ordinary CMYK styles and multi-layer SVG sets use this so every file
    # receives the same physical A trajectory. Fixed-baseline Wave instead sets
    # one prescribed A angle per file and then parks A.
    shared_theta_schedule: object | None = field(
        default=None, repr=False, compare=False
    )
    # G-code identity for a multi-ink set's A-axis scheduling contract.
    # Ordinary CMYK files record one shared-a fingerprint. Fixed-baseline Wave
    # records one fixed-bed-angle family plus its prescribed per-ink angle map.
    a_schedule_identity: str = "per-contour"
    # Per-ink paper-space corrections used by the CMYK registration audit.
    # This is derived from the tab recipe rather than a global converter option.
    registration_pen_offsets_mm: dict = field(
        default_factory=dict,
        repr=False,
        compare=False,
    )
    # Preserve or reverse the screen generator's row-major contour order.
    # "optimized" keeps the generic nearest-endpoint/2-opt travel planner.
    # The explicit row modes bypass that reordering so each Wave row is
    # completed before the pen advances to another row band.
    contour_order: str = "optimized"
    # The preview normally uses nominal X/Y for speed. Saved G-code always
    # applies the selected profile; enabling this makes the preview pay the
    # full compensation subdivision cost so displayed points match the file.
    exact_compensated_preview: bool = False
    # Where the artwork's own center is placed relative to the registered bed
    # center, in machine millimetres. plan_program centers the artwork on the bed
    # by default; these offsets move it, which is how a drawing whose bounding
    # box is not its visual center gets placed by hand. Negative is valid.
    artwork_offset_x_mm: float = 0.0
    artwork_offset_y_mm: float = 0.0
    # Optional shared frame anchor in parsed on-paper coordinates (SVG mm
    # with y flipped and `scale` applied). Multi-pass tools set this so every
    # layer is recentered on the same point - the CMYK tab passes the page
    # centre, otherwise unequal ink coverage shifts the four passes apart.
    # None keeps the single-artwork default: center the artwork's own bbox.
    frame_center_mm: tuple | None = None
    # Optional unscaled source-page frame `(x0, y0, x1, y1)` for generators
    # whose own Artwork scale is a composition control. Bed fit sizes this
    # stable frame instead of remeasuring the already-scaled content, which
    # would cancel the local scale and make that control appear ineffective.
    fit_frame_mm: tuple | None = None
    # Outlines only by default. Line art is the common case here, and a fill
    # that is coarse relative to a small closed shape leaves one or two short
    # fragments inside it - the "random dashes" seen on 2026-09-30. A positive
    # value opts into hatching.
    hatch_spacing_mm: float = 0.0
    hatch_angle_deg: float = 45.0
    hatch_pattern: str = "crosshatch"
    triangle_size_mm: float = 0.0
    diamond_size_mm: float = 0.0
    hex_size_mm: float = 0.0
    circle_size_mm: float = 0.0
    dot_spacing_mm: float = 0.0
    wave_size_mm: float = 0.0
    # `sine_gradient` reads its amplitude from the rendered tone. This is the
    # crest height as a percentage of the row spacing, so 50 just touches the
    # neighbouring row's baseline when the artwork is fully dark.
    gradient_wave_amplitude_pct: float = 50.0
    # `sine_gradient` also reads how fast the wave wiggles from the tone, the
    # way SquiggleDraw accumulates phase from brightness: 0 keeps one
    # wavelength across a row, 100 makes the darkest areas wiggle twice as fast
    # as the lightest, 400 five times.
    gradient_wave_density_pct: float = 100.0
    gyroid_size_mm: float = 0.0
    cubic_size_mm: float = 0.0
    concentric_spacing_mm: float = 0.0
    # `terrain` only: the width of one hill, in mm. The fill spacing sets the
    # contour interval; this sets how large the landforms those contours wrap
    # around are, so the two scales can be chosen independently. 0 falls back
    # to `Fill spacing x TERRAIN_FEATURE_SCALE`.
    terrain_size_mm: float = 0.0
    shade_levels: int = 1
    shade_angle_step_deg: float = 90.0
    # Where fill geometry comes from: "auto" resolves per SVG, "shapes" always
    # hatches the vector regions (filled shapes, or regions enclosed by closed
    # outlines), and "tone" always hatches the rendered image. See
    # `resolve_fill_source`.
    fill_source: str = "auto"
    raster_px_per_unit: float = 2.0
    # How `scale` is chosen. "manual" uses the field; "fill" and "inside" size
    # the artwork to the drawable circle automatically on every build, so the
    # artwork lands on the bed without the user computing a scale by hand.
    fit_mode: str = "fill"
    # Sakura Pigma Micron 005: the pen the machine actually plots with.
    pen_diameter_mm: float = 0.20
    pen_cycle_ms: float = 100.0
    # Measured on the integrated toolhead: M3 seeks in about 1.2 s warm and
    # ~2.9 s from GP2, and M5 clears in about 0.46 s. The dwell must cover the
    # actuation, or the drawing move starts while the pen is still in the air.
    # 1000 ms is the operator-chosen default: it keeps roughly half a second
    # of margin over the measured clear time and is also the `A` fallback
    # dwell used by the P115 recovery path.
    pen_up_ms: float = 1000.0
    pen_down_ms: float = 2500.0
    # Program start only. The toolhead parks on the GP2 lift switch, so the
    # program's first M3 has to travel the whole retract distance before it
    # reaches paper, while every later M3 starts from the ~1 mm M5 clearance
    # and completes in 2-3 s. Measured at about 7 s on the installed mechanism.
    # Without this longer first dwell grblHAL begins the first stroke while the
    # pen is still descending, so the leading section of the path is drawn in
    # the air. The margin above the measured 7 s covers the release-tare
    # settling and the pen-clamp variation that changes the retract distance.
    pen_down_first_ms: float = 10000.0
    pen_up_command: str = "M5"
    pen_down_command: str = "M3"
    # Emits the controller-resident P115 acknowledgement macro after each M3/M5
    # transition, replacing the fixed G4 dwells with a closed-loop wait for the
    # toolhead's GP27 ready signal. P115 is a fatal guard: when GP27/PRB does
    # not show a fresh inactive-to-active edge inside its 0.50 s / 5.00 s
    # bounds it raises error 39 and the controller aborts the streaming program
    # mid-print. F-05A (the on-bench P115/PRB validation) passed on 2026-09-29
    # and the operator runs this machine with the handshake armed on every job,
    # so it ships on by default (2026-10-04). The intermittent timeout seen in
    # real printing is still unexplained; unchecking this box restores the
    # fixed-dwell fallback. WSW-20261004-001 records the tradeoff.
    toolhead_status_handshake: bool = True
    # Only meaningful with `toolhead_status_handshake`. Emits `G65 P115 ... A<lift> W2`
    # for the normal M3/M5 handshakes so a timeout prints a controller warning,
    # issues `M5` to lift the pen to the fail-safe state, dwells for the lift, and
    # returns instead of raising error 39 and aborting the print. The end-of-print
    # full-retract wait still uses `W1` (warn + dwell, no lift) because the pen is
    # already up and the Aux0/GP28 arm drives that retract. This masks a genuinely
    # stuck toolhead signal; the failure mode is a lifted pen plus a logged
    # warning instead of a mid-print abort, which is how this machine is run.
    toolhead_handshake_recover: bool = True
    # End-of-print park, expressed in machine coordinates (G53). After the last
    # pen-up the toolhead moves here so the pen clears the rotating bed and the
    # paper can be removed. Defaults match the installed machine's homed rest
    # position (X=0 and Y=-446 limit switches with the 10 mm $27 pull-off), and
    # must stay inside the configured software envelope ($130/$131).
    park_x_machine: float = -10.0
    park_y_machine: float = -436.0
    flip_y: bool = True
    # This machine exposes a Z slot only to enable A in the controller build;
    # its pen contract is M3/M5, not physical Z motion.
    include_z: bool = False
    compensate_pen_width: bool = True
    # Expand stroked paths into filled outlines of the stroke width. For a pen
    # plotter the pen already marks its own width, so drawing the centerline is
    # correct and produces far fewer M3/M5 cycles. Disabled by default.
    expand_strokes: bool = False
    # When enabled, a stroked path is drawn as a single centerline unless its
    # width is at least stroke_fill_ratio times the pen diameter; a stroke that
    # wide is instead filled with parallel passes so its interior is solid.
    # A pen already marks its own width, so thin strokes should stay one pass;
    # this only adds passes for strokes the pen cannot render in one line.
    fill_wide_strokes: bool = False
    stroke_fill_ratio: float = 2.0
    # Draw a short connector between two nearby generated fill trails instead of
    # lifting the pen (one M3/M5 cycle saved per joined pair). Off by default:
    # the connector is only invisible inside a filled region, so this stays an
    # explicit choice. Bridging is restricted to FillTrail contours, never the
    # artwork's own open strokes.
    keep_down_bridges: bool = False
    # Merge only contours whose endpoints already touch within this small
    # tolerance. This removes otherwise-unnecessary M3/M5 cycles without
    # joining visibly separate areas of the drawing.
    join_touching_contours: bool = False
    path_join_tolerance_mm: float = 0.02
    # Optional graph traversal through true stroke crossings and T-junctions.
    # This can retrace existing ink to keep one connected component pen-down;
    # it never invents a connector beyond the small path-join tolerance.
    route_intersecting_contours: bool = False
    # `sine_gradient` only: join the end of one sine row to the start of the
    # next so a gradient is drawn as one continuous pen-down stroke instead of
    # one M3/M5 cycle per row. A join that would cross blank paper still breaks.
    sine_rows_connected: bool = True


TEXT_FIELD_GROUPS = (
    ("Geometry", (
        ("Scale", "scale", "1.0"),
        ("Fit", "fit_mode", "fill"),
        ("Tolerance", "tolerance", "0.25"),
        # Placement belongs with the artwork geometry: these two offsets move
        # the artwork's center away from the registered bed center and therefore
        # change the emitted program, not the view.
        ("Artwork offset X mm", "artwork_offset_x_mm", "0"),
        ("Artwork offset Y mm", "artwork_offset_y_mm", "0"),
        ("Path join tolerance mm", "path_join_tolerance_mm", "0.02"),
        ("Stroke fill ratio", "stroke_fill_ratio", "2"),
    )),
    ("Fill", (
        ("Fill spacing mm", "hatch_spacing_mm", "0"),
        ("Fill pattern", "hatch_pattern", "crosshatch"),
        ("Fill angle deg", "hatch_angle_deg", "45"),
        ("Fill source", "fill_source", "auto"),
        ("Triangle size mm", "triangle_size_mm", "0"),
        ("Diamond size mm", "diamond_size_mm", "0"),
        ("Hex size mm", "hex_size_mm", "0"),
        ("Circle size mm", "circle_size_mm", "0"),
        ("Dot spacing mm", "dot_spacing_mm", "0"),
        ("Wave size mm", "wave_size_mm", "0"),
        ("Gradient wave amplitude %", "gradient_wave_amplitude_pct", "50"),
        ("Gradient wave density %", "gradient_wave_density_pct", "100"),
        ("Gyroid size mm", "gyroid_size_mm", "0"),
        ("Cubic size mm", "cubic_size_mm", "0"),
        ("Concentric spacing mm", "concentric_spacing_mm", "0"),
        ("Terrain size mm", "terrain_size_mm", "0"),
        ("Shade levels", "shade_levels", "1"),
        ("Shade angle step", "shade_angle_step_deg", "90"),
        ("Raster px/unit", "raster_px_per_unit", "2"),
    )),
    ("Motion", (
        ("Feed rate", "feed_rate", "700"),
        ("Travel rate", "travel_rate", "3000"),
    )),
    ("Theta kinematics", (
        ("Theta axis", "theta_axis", "A"),
        ("Theta offset", "theta_offset", "0"),
        ("Theta ratio", "theta_drive_ratio", "12.03324"),
        ("Theta tangential speed mm/min", "theta_tangential_speed_mm_min", "700"),
        ("Bed motion", "theta_mode", "optimized"),
        ("Theta resolver", "theta_resolver", "rtheta"),
        ("Theta weight", "theta_weight", "1.0"),
        ("Max bed step deg", "theta_max_step_deg", "15"),
        ("Bed reversal park mm", "theta_reversal_park_mm", "3"),
        ("Center hold diameter mm", "theta_center_hold_diameter_mm", "60"),
        ("Curve round bias", "round_bias", "0.05"),
        ("Smoothness factor", "smoothness_factor", "1.0"),
        ("Theta smooth", "theta_smooth_window", "2"),
    )),
    ("Pen", (
        ("Pen stroke mm", "pen_diameter_mm", "0.20"),
        ("Safe Z", "safe_z", "5"),
        ("Work Z", "work_z", "0"),
        ("Pen up ms", "pen_up_ms", "1000"),
        ("Pen down ms", "pen_down_ms", "2500"),
        ("Pen down first ms", "pen_down_first_ms", "10000"),
        ("Pen up cmd", "pen_up_command", "M5"),
        ("Pen down cmd", "pen_down_command", "M3"),
    )),
    # Bed size, reach cap, and the end-of-print park are machine setup: they
    # change the emitted program (clipping and the final G53 move), so they do
    # not belong in a preview-only group.
    ("Machine", (
        ("Bed dia mm", "bed_diameter_mm", "%g" % DEFAULT_BED_DIAMETER_MM),
        ("Bed margin mm", "bed_margin_mm", "%g" % DEFAULT_BED_MARGIN_MM),
        (
            "Gantry reach radius mm",
            "machine_reach_radius_mm",
            "%g" % DEFAULT_MACHINE_REACH_RADIUS_MM,
        ),
        ("Paper preset", "paper_preset", "source"),
        ("3-hole pen gap mm", "three_hole_clearance_mm", "4"),
        ("3-hole side", "three_hole_side", "primary"),
        (
            "Bed compensation JSON",
            "bed_compensation_path",
            DEFAULT_BED_COMPENSATION_PATH,
        ),
        ("Park X machine mm", "park_x_machine", "-10"),
        ("Park Y machine mm", "park_y_machine", "-436"),
    )),
    ("Preview settings", (
        ("Preview playback speed mm/s", "print_speed", "100"),
        ("Motion estimate scale", "motion_estimate_scale", f"{DEFAULT_MOTION_ESTIMATE_SCALE:.6f}"),
    )),
)

CHECKBOX_FIELDS = (
    ("Geometry", "flip_y", "Flip SVG Y axis", True),
    ("Geometry", "compensate_pen_width", "Compensate pen stroke", True),
    ("Geometry", "expand_strokes", "Expand strokes to outlines", False),
    ("Geometry", "fill_wide_strokes", "Fill wide strokes", False),
    ("Geometry", "join_touching_contours", "Join touching contours (keep pen down)", False),
    ("Geometry", "route_intersecting_contours", "Route intersecting strokes (keep pen down)", False),
    ("Fill", "keep_down_bridges", "Keep pen down between fill trails", False),
    ("Fill", "sine_rows_connected", "Connect sine rows (one continuous stroke)", True),
    ("Theta kinematics", "monotonic_theta", "Monotonic theta (r-theta style)", True),
    (
        "Theta kinematics",
        "theta_wrap",
        "Re-register the bed each contour (keep A small)",
        True,
    ),
    ("Pen", "include_z", "Use Z axis for pen up/down", False),
    ("Pen", "toolhead_status_handshake", "Wait for GP27 toolhead ready (commissioned only)", True),
    ("Pen", "toolhead_handshake_recover", "Lift pen and continue if the GP27 handshake times out", True),
    (
        "Machine",
        "three_hole_punch_keepout",
        "Keep artwork clear of 3-hole punch",
        False,
    ),
    (
        "Machine",
        "exact_compensated_preview",
        "Exact compensated preview (slow)",
        False,
    ),
)

# Human-readable labels for `fill_source`. The Qt combo shows the label and
# stores the value, so the setting stays a short stable string.
FILL_SOURCE_CHOICES = (
    ("Auto (recommended)", "auto"),
    ("SVG shapes (stays inside)", "shapes"),
    ("Image tone (photos, gradients)", "tone"),
)

# Human-readable labels for `fit_mode`. "Fill bed" is the default because
# settings are not persisted across launches: a manual scale would have to be
# re-derived every session.
FIT_MODE_CHOICES = (
    ("Fill bed (auto)", "fill"),
    ("Fit inside (auto)", "inside"),
    ("Manual (use Scale)", "manual"),
)

PAPER_PRESET_CHOICES = (
    ("Source page (as authored)", "source"),
    ("U.S. Letter portrait (8.5 x 11 in)", "letter_portrait"),
    ("U.S. Letter landscape (11 x 8.5 in)", "letter_landscape"),
)
THREE_HOLE_SIDE_CHOICES = (
    ("Left / top (front side)", "primary"),
    ("Right / bottom (back side)", "mirrored"),
)
THREE_HOLE_SIDES = tuple(
    choice for _label, choice in THREE_HOLE_SIDE_CHOICES
)
THREE_HOLE_PAPER_PRESETS = frozenset(
    {"letter_portrait", "letter_landscape"}
)

# Human-readable bullets for `theta_mode`, the kinematic either/or the Qt apps
# show as a radio pair. The stored ids stay stable: "optimized" is the
# rotating-bed x-theta/y-theta solver and "fixed" parks the bed so the gantry
# draws everything in X and Y. "tangent" stays a valid settings-file/API value.
THETA_MODE_CHOICES = (
    ("Xθ/Yθ (rotating bed, fast)", "optimized"),
    ("XY only (bed parked, precise)", "fixed"),
)

# Fields whose valid values are a fixed list. The Qt sidebar renders these as
# combos so invalid or misspelled values cannot be entered, and `validate_settings`
# checks them again for programmatic callers.
HATCH_PATTERNS = (
    "linear",
    "crosshatch",
    # Near the top on purpose: the sidebar shows this tuple in order, and the
    # gradient fill was effectively invisible at the bottom of the list.
    "sine_gradient",
    "diagonal",
    "diagonal_crosshatch",
    "triangular",
    "cubic",
    "diamonds",
    "hexagonal",
    "circles",
    "dots",
    "stipple",
    "halftone",
    "tsp",
    "waves",
    "gyroid",
    "concentric",
    "terrain",
)

# "optimized" is the per-contour resolver; "fixed" and "tangent" pin the bed
# orientation. The Qt apps present this as the two-bullet kinematics choice
# (THETA_MODE_CHOICES); "tangent" remains a valid settings-file/API value.
# The experimental cost resolvers stay selectable through `theta_resolver`.
THETA_MODES = ("optimized", "fixed", "tangent")
THETA_RESOLVERS = ("rtheta", "dp", "greedy")
CONTOUR_ORDER_CHOICES = (
    ("Planner optimized (shortest travel)", "optimized"),
    ("Rows ascending (first to last)", "rows_ascending"),
    ("Rows descending (last to first)", "rows_descending"),
)
CONTOUR_ORDERS = tuple(choice for _label, choice in CONTOUR_ORDER_CHOICES)

VALUE_CHOICE_FIELDS = {
    "hatch_pattern": HATCH_PATTERNS,
    "theta_mode": THETA_MODES,
    "theta_resolver": THETA_RESOLVERS,
    "contour_order": CONTOUR_ORDERS,
    "paper_preset": tuple(
        choice for _label, choice in PAPER_PRESET_CHOICES
    ),
    "three_hole_side": THREE_HOLE_SIDES,
}

# Readable combo labels for the values above. The stored value stays the short
# canonical id, so settings files, the cache key, and `validate_settings` all
# keep one spelling and `normalized_hatch_pattern` can read either form.
HATCH_PATTERN_LABELS = {
    "linear": "linear (parallel lines)",
    "cubic": "cubic (isometric)",
    "waves": "waves (uniform sine rows)",
    "sine_gradient": "gradient waves (sine_gradient)",
    "concentric": "concentric (inset loops)",
    "terrain": "terrain (topographic contours)",
    "stipple": "stipple (tone dots)",
    "halftone": "halftone (variable dots)",
    "tsp": "single line (tsp)",
}

PAPER_PRESET_LABELS = {
    choice: label for label, choice in PAPER_PRESET_CHOICES
}
THREE_HOLE_SIDE_LABELS = {
    choice: label for label, choice in THREE_HOLE_SIDE_CHOICES
}

VALUE_CHOICE_LABELS = {
    "hatch_pattern": HATCH_PATTERN_LABELS,
    "paper_preset": PAPER_PRESET_LABELS,
    "three_hole_side": THREE_HOLE_SIDE_LABELS,
}

# Short in-UI explanations for the settings that are otherwise easy to
# misread. Qt shows these as tooltips.
FIELD_TOOLTIPS = {
    "scale": "Artwork scale. 1.0 plots the SVG at its document size in millimetres.",
    "tolerance": "How far a curve may deviate from a straight move, in mm. Larger is faster and coarser.",
    "artwork_offset_x_mm": "Move the artwork's center off the registered bed center, in machine mm. You can also drag the artwork in the preview.",
    "artwork_offset_y_mm": "Move the artwork's center off the registered bed center, in machine mm. You can also drag the artwork in the preview.",
    "stroke_fill_ratio": "With 'Fill wide strokes', a stroke is filled only when its width is at least this many pen diameters.",
    "keep_down_bridges": "Draw a connector between two nearby generated fill trails instead of lifting the pen. Only applies between fill trails, never across the artwork's own strokes, and off by default because a connector in blank space leaves a visible mark.",
    "join_touching_contours": "Merge open contours whose endpoints touch within the join tolerance into one pen-down path. This removes unnecessary M3/M5 cycles without connecting visibly separate parts of the artwork.",
    "route_intersecting_contours": "Opt in to routing through T-junctions and crossings in existing artwork. The pen retraces existing ink when graph topology requires it; hatches and visible ink can become darker.",
    "path_join_tolerance_mm": "Maximum endpoint gap treated as touching. Keep this below the pen width; larger values add a short visible connector.",
    "hatch_spacing_mm": "Distance between fill lines in mm on paper. 0 (the default) plots outlines only.",
    "hatch_pattern": "Fill pattern drawn inside each filled region. 'gradient waves (sine_gradient)' carries tone as wave amplitude and needs the image-tone fill source.",
    "hatch_angle_deg": "Rotation of the fill line family.",
    "dot_spacing_mm": "Pitch for the dot-based photo styles (dots, stipple, halftone, single line). 0 follows Fill spacing mm; a non-zero value overrides it. For stipple and single line this is the minimum distance between marks.",
    "wave_size_mm": "Wave and sine-gradient row pitch in mm on paper. 0 follows Fill spacing mm; a non-zero value overrides it. The wavelength is twice this pitch and the amplitude percentage is taken from it, so this one field scales the whole wave.",
    "terrain_size_mm": "Terrain only. On image tone (photos, gradients) this is the smoothing radius in mm - larger values turn the shading into broader landforms - and 0 follows Fill spacing mm / 2. On flat SVG shapes it is the width of one synthetic hill, 0 following Fill spacing mm x 8.",
    "fill_source": "Auto hatches the SVG's own shapes, and switches to image tone only when the artwork's tone comes from an embedded image or gradient. 'SVG shapes' always stays inside the drawn regions; 'Image tone' hatches the rendered pixels.",
    "fit_mode": "How Scale is chosen. 'Fill bed' sizes the artwork's bounds to the drawable circle on every build, 'Fit inside' keeps every point inside it, and 'Manual' uses the Scale field. Both auto fits override Scale, which is why the Scale box is read-only while one is selected.",
    "scale": "Artwork scale. Set by the Fit mode while an auto fit is selected; choose Manual to type a value.",
    "shade_levels": "Density steps for tone: darker fill colour or image tone receives more fill families.",
    "shade_angle_step_deg": "Angle between the fill families that darker tone adds.",
    "gradient_wave_amplitude_pct": "Sine gradient only: crest height as a percentage of Fill spacing / Wave size mm. 50 makes a fully dark area's waves just touch the next row.",
    "gradient_wave_density_pct": "Sine gradient only: how much darker tone tightens the squiggle. 0 keeps one wavelength across the row, 100 (the default) makes the darkest areas wiggle twice as fast as the lightest, 400 five times.",
    "sine_rows_connected": "Sine gradient only: join the end of one sine row to the start of the next so a gradient is drawn as one continuous stroke. Rows stay separate where the join would cross blank paper.",
    "raster_px_per_unit": "Image-tone sampling resolution in pixels per mm. Higher is more accurate and slower.",
    "feed_rate": "Maximum X/Y draw speed in mm/min.",
    "travel_rate": "Pen-up travel speed in mm/min.",
    "theta_mode": "Xθ/Yθ rotates the bed per segment so the gantry moves one axis at a time - fastest, but every bed-angle error (tilt, runout, drag) prints. XY only parks the bed at the Theta offset angle (0 = artwork axes on machine axes) and draws with the gantry - slower, and the bed cannot add error, so use it for precision passes.",
    "theta_max_step_deg": "Largest bed rotation one move may ask for, in bed degrees. Beyond this the bed parks and the gantry takes the move in X and Y. Lower it if a large turn mid-stroke leaves a drag mark, a blob, or a slight rotation of everything after it; 0 parks the bed whenever a turn is needed.",
    "theta_reversal_park_mm": "Park the bed across stretches where its own direction would reverse more often than every this many mm of pen travel. Smooth curves never reverse and keep the bed turning; this only parks zigzag/scalloped edges, where reversing the 12:1 bed every couple of millimetres smears the outline. 0 disables the rule.",
    "theta_center_hold_diameter_mm": "Park the bed for drawing inside this diameter (the default 60 mm is a 30 mm radius), where a straight paper move needs a very large bed rotation (at r = 10 mm and 700 mm/min the A axis would need about 48000 motor deg/min). The gantry draws those moves exactly; parking removes the A-rate saturation, scrub and reversal wobble that shows up as wavy lines near the centre. 0 disables.",
    "theta_resolver": "Per-segment theta solver. rtheta is the installed default; dp and greedy are fallback experiments.",
    "theta_wrap": "Subtract whole bed revolutions at every contour so the commanded A stays near zero. The bed ends in the same place, but any small A-axis scale error stops accumulating with angle - turn this off to match older programs.",
    "pen_diameter_mm": "Physical pen tip width. Used for ink-size reporting, pen-width compensation, and the 'Fill wide strokes' threshold.",
    "safe_z": "Z height for pen-up simulation. Only used when 'Use Z axis' is enabled.",
    "work_z": "Z height for pen-down simulation. Only used when 'Use Z axis' is enabled.",
    "pen_up_ms": "Dwell after M5/M3 lift. This is a fixed G4 wait; the pen height itself is owned by the toolhead.",
    "pen_down_ms": "Dwell after M3 engage. Covers the toolhead's warm contact seek from the M5 clearance.",
    "pen_down_first_ms": "Dwell after the program's first M3 only, because that seek starts at the GP2 lift switch.",
    "pen_up_command": "Pen-up command. M5 for this machine.",
    "pen_down_command": "Pen-down command. M3 for this machine.",
    "bed_diameter_mm": "Physical stock diameter in mm. The default 381.0 mm (15 in) round stock minus the default 6.35 mm rim margin leaves a 368.3 mm (14.5 in) rim-clear diameter. The 180 mm gantry reach remains the tighter usable limit.",
    "bed_margin_mm": "Keeps the pen clear of the stock rim by this many mm. With 15-inch stock, the default 6.35 mm margin leaves 14.5 inches of rim-clear diameter.",
    "machine_reach_radius_mm": "Radius the gantry can reach from the registered bed center. Artwork beyond it is clipped so soft limits are not tripped.",
    "paper_preset": "Physical paper frame centered on the bed. Source page preserves the authored SVG behavior; U.S. Letter portrait and landscape clip pen-down paths to that page and make auto-fit target the paper instead of the bed circle.",
    "three_hole_punch_keepout": "Fit the intact drawing into a safe area beside the standard U.S. three-hole layout. Nothing is clipped at a punch hole; an intersecting manual layout is rejected.",
    "three_hole_side": "Front side puts portrait holes on the left and landscape holes on top. Back side mirrors them to the right/bottom for a sheet flipped like a book.",
    "three_hole_clearance_mm": "Visible ink-free gap from the edge of each nominal 1/4 in punched hole to the pen edge. The converter also reserves the configured pen radius around the hole.",
    "bed_compensation_path": "Default 360 mm centered dense-v3 theta-bed-compensation-v2 JSON. It keeps the measured 165.1 mm field and extends its local-affine fit to the 180 mm gantry reach. Browse to choose another profile, click Default to restore this one, or clear the path to disable correction.",
    "exact_compensated_preview": "Use the full bed-compensation lookup while previewing. Exact previews can be dramatically slower on dense CMYK artwork. Saved G-code is always fully compensated.",
    "park_x_machine": "End-of-program park X in machine (G53) coordinates.",
    "park_y_machine": "End-of-program park Y in machine (G53) coordinates.",
    "print_speed": "Preview playback speed only. It does not change the emitted program.",
    "motion_estimate_scale": "Display-only calibration of the time estimate for this machine.",
}

SETTING_TYPES = {field.name: field.type for field in fields(Settings)}
PROFILE_DERIVED_FIELDS = frozenset({
    "row_lock_projection",
    "shared_theta_schedule",
    "a_schedule_identity",
    "registration_pen_offsets_mm",
})
PROFILE_FIELD_NAMES = tuple(
    field.name for field in fields(Settings)
    if field.name not in PROFILE_DERIVED_FIELDS
)

PATTERN_SIZE_FIELDS = {
    "triangular": "triangle_size_mm",
    "diamonds": "diamond_size_mm",
    "hexagonal": "hex_size_mm",
    "circles": "circle_size_mm",
    "dots": "dot_spacing_mm",
    "stipple": "dot_spacing_mm",
    "halftone": "dot_spacing_mm",
    "tsp": "dot_spacing_mm",
    "waves": "wave_size_mm",
    "sine_gradient": "wave_size_mm",
    "gyroid": "gyroid_size_mm",
    "cubic": "cubic_size_mm",
    "concentric": "concentric_spacing_mm",
    "terrain": "terrain_size_mm",
}

# Lattice patterns treat their dedicated "size" as the side/diameter of one
# cell, not a line spacing. If that size is left at 0 the converter currently
# falls back to `Fill spacing`, but a 5 mm line spacing interpreted as a 5 mm
# cell produces an extremely dense (and slow) lattice. Scale the fallback so an
# unset cell size lands near the visual density of the equivalent line hatch.
CELL_PATTERNS = frozenset({"triangular", "diamonds", "hexagonal", "circles"})
CELL_SPACING_SCALE = 6.0

# `terrain` fallback hill size as a multiple of the fill spacing: at 8 the
# default fill spacing draws a handful of landforms across a typical region
# instead of one hill or a field of pimples.
TERRAIN_FEATURE_SCALE = 8.0


def pattern_size_values(settings):
    return {pattern: float(getattr(settings, field, 0.0)) for pattern, field in PATTERN_SIZE_FIELDS.items()}


def pattern_size_override(pattern, fallback, values=None):
    value = 0.0
    if values:
        value = float(values.get(pattern, 0.0))
    if value > 0.0:
        return value
    fallback = float(fallback)
    if pattern in CELL_PATTERNS:
        return max(fallback * CELL_SPACING_SCALE, 1e-6)
    return fallback


def coerce_setting(name, text):
    kind = SETTING_TYPES[name]
    if kind is bool:
        return bool(text)
    if kind is int:
        return int(float(text))
    if kind is float:
        return float(text)
    return str(text)


def default_settings():
    """Return production defaults, including the verified bed profile."""
    return validate_settings(
        Settings(bed_compensation_path=DEFAULT_BED_COMPENSATION_PATH)
    )


def settings_from_values(text_values, bool_values):
    kwargs = {}
    for field in fields(Settings):
        if field.name in bool_values:
            kwargs[field.name] = bool(bool_values[field.name])
        elif field.name in text_values:
            kwargs[field.name] = coerce_setting(field.name, text_values[field.name])
    return validate_settings(Settings(**kwargs))


def settings_from_mapping(values, base=None):
    """Merge a JSON-compatible settings mapping over a validated profile."""
    if not isinstance(values, Mapping):
        raise ValueError("settings document must be a JSON object.")
    unknown = sorted(set(values) - set(PROFILE_FIELD_NAMES))
    if unknown:
        raise ValueError(
            "settings document contains unsupported fields: "
            + ", ".join(unknown)
        )

    kwargs = {}
    for field in fields(Settings):
        if field.name in PROFILE_DERIVED_FIELDS or field.name not in values:
            continue
        value = values[field.name]
        field_type = SETTING_TYPES[field.name]
        if field.name == "theta_controller_limits":
            if not isinstance(value, Mapping):
                raise ValueError("theta_controller_limits must be an object.")
            allowed = {
                "max_rate_deg_min",
                "max_acceleration_deg_s2",
            }
            extra = sorted(set(value) - allowed)
            if extra:
                raise ValueError(
                    "theta_controller_limits contains unsupported fields: "
                    + ", ".join(extra)
                )
            value = ThetaControllerLimits(
                max_rate_deg_min=float(value.get("max_rate_deg_min", 30000.0)),
                max_acceleration_deg_s2=float(
                    value.get("max_acceleration_deg_s2", 6000.0)
                ),
            )
        elif field_type is bool:
            if not isinstance(value, bool):
                raise ValueError(f"{field.name} must be true or false.")
        elif field_type is int:
            if isinstance(value, bool) or not isinstance(value, int):
                raise ValueError(f"{field.name} must be an integer.")
        elif field_type is float:
            if isinstance(value, bool) or not isinstance(value, (int, float)):
                raise ValueError(f"{field.name} must be numeric.")
            value = float(value)
        elif field_type is str:
            if not isinstance(value, str):
                raise ValueError(f"{field.name} must be a string.")
        elif field_type == tuple | None:
            if value is not None:
                if not isinstance(value, list):
                    raise ValueError(f"{field.name} must be an array or null.")
                value = tuple(value)
        kwargs[field.name] = value

    baseline = default_settings() if base is None else validate_settings(base)
    return validate_settings(dataclasses.replace(baseline, **kwargs))


def settings_from_json_file(path, base=None):
    """Load and validate a converter settings JSON object from disk."""
    try:
        payload = json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        raise ValueError(f"could not read settings document {path}: {error}") from error
    return settings_from_mapping(payload, base=base)


def settings_to_profile_mapping(settings):
    """Return the editable, JSON-compatible subset of a Settings instance."""
    settings = validate_settings(settings)
    payload = {}
    for name in PROFILE_FIELD_NAMES:
        value = getattr(settings, name)
        if name == "theta_controller_limits":
            value = {
                "max_rate_deg_min": float(value.max_rate_deg_min),
                "max_acceleration_deg_s2": float(value.max_acceleration_deg_s2),
            }
        elif isinstance(value, tuple):
            value = list(value)
        payload[name] = value
    return payload


def validate_settings(settings):
    """Reject values that cannot produce a safe, meaningful machine program."""
    positive = (
        "scale",
        "tolerance",
        "feed_rate",
        "travel_rate",
        "theta_drive_ratio",
        "bed_diameter_mm",
        "raster_px_per_unit",
    )
    nonnegative = (
        "theta_tangential_speed_mm_min",
        "theta_weight",
        "round_bias",
        "smoothness_factor",
        "hatch_spacing_mm",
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
        "pen_diameter_mm",
        "stroke_fill_ratio",
        "pen_up_ms",
        "pen_down_ms",
        "pen_down_first_ms",
        "path_join_tolerance_mm",
        "bed_margin_mm",
        "machine_reach_radius_mm",
        "theta_center_hold_diameter_mm",
        "three_hole_clearance_mm",
    )
    for name in positive:
        value = float(getattr(settings, name))
        if not math.isfinite(value) or value <= 0.0:
            raise ValueError(f"{name.replace('_', ' ')} must be greater than zero.")
    for name in nonnegative:
        value = float(getattr(settings, name))
        if not math.isfinite(value) or value < 0.0:
            raise ValueError(f"{name.replace('_', ' ')} cannot be negative.")
    # Placement offsets are deliberately signed, so only finiteness is enforced.
    for name in ("artwork_offset_x_mm", "artwork_offset_y_mm"):
        value = float(getattr(settings, name))
        if not math.isfinite(value):
            raise ValueError(f"{name.replace('_', ' ')} must be a finite number.")
    frame_center = getattr(settings, "frame_center_mm", None)
    if frame_center is not None:
        try:
            frame_x, frame_y = (float(value) for value in frame_center)
        except (TypeError, ValueError):
            raise ValueError(
                "frame center must be a pair of finite numbers or empty."
            ) from None
        if not (math.isfinite(frame_x) and math.isfinite(frame_y)):
            raise ValueError("frame center must be a pair of finite numbers.")
    fit_frame = getattr(settings, "fit_frame_mm", None)
    if fit_frame is not None:
        try:
            frame_x0, frame_y0, frame_x1, frame_y1 = (
                float(value) for value in fit_frame
            )
        except (TypeError, ValueError):
            raise ValueError(
                "fit frame must be four finite numbers or empty."
            ) from None
        if not all(
            math.isfinite(value)
            for value in (frame_x0, frame_y0, frame_x1, frame_y1)
        ):
            raise ValueError("fit frame must contain finite numbers.")
        if frame_x1 <= frame_x0 or frame_y1 <= frame_y0:
            raise ValueError(
                "fit frame must have positive width and height."
            )
    if int(settings.shade_levels) < 1:
        raise ValueError("shade levels must be at least one.")
    if not 0.0 <= float(settings.theta_max_step_deg) <= 180.0:
        raise ValueError("max bed step must be between 0 and 180 degrees.")
    if not 0.0 <= float(settings.theta_reversal_park_mm) <= 100.0:
        raise ValueError("bed reversal park must be between 0 and 100 mm.")
    if float(settings.path_join_tolerance_mm) > 5.0:
        raise ValueError("path join tolerance must not exceed 5 mm.")
    if (
        (
            settings.join_touching_contours
            or settings.route_intersecting_contours
        )
        and float(settings.path_join_tolerance_mm)
        > float(settings.pen_diameter_mm) + 1e-9
    ):
        raise ValueError(
            "path join tolerance must not exceed the physical pen width."
        )
    if float(settings.gradient_wave_amplitude_pct) > 100.0:
        raise ValueError(
            "gradient wave amplitude must not exceed 100 percent of the row spacing."
        )
    if float(settings.gradient_wave_density_pct) > 400.0:
        raise ValueError(
            "gradient wave density must not exceed 400 percent of the base wiggle."
        )
    if int(settings.theta_smooth_window) < 0:
        raise ValueError("theta smooth window cannot be negative.")
    if float(settings.bed_margin_mm) * 2.0 >= float(settings.bed_diameter_mm):
        raise ValueError("bed margin must leave a positive drawable bed radius.")
    if str(settings.theta_axis).strip().upper() != "A":
        raise ValueError("theta axis must be A for this X/Y/A plotter.")
    if str(settings.fill_source).strip().lower() not in ("auto", "shapes", "tone"):
        raise ValueError("fill source must be auto, shapes, or tone.")
    if str(settings.fit_mode).strip().lower() not in ("fill", "inside", "manual"):
        raise ValueError("fit mode must be fill, inside, or manual.")
    if (
        bool(getattr(settings, "three_hole_punch_keepout", False))
        and str(getattr(settings, "paper_preset", "source")).strip().lower()
        not in THREE_HOLE_PAPER_PRESETS
    ):
        raise ValueError(
            "three-hole punch keep-out requires a U.S. Letter paper preset."
        )
    for name, choices in VALUE_CHOICE_FIELDS.items():
        value = str(getattr(settings, name)).strip().lower()
        if value not in choices:
            raise ValueError(f"{name.replace('_', ' ')} must be one of: {', '.join(choices)}.")
    if settings.toolhead_status_handshake:
        if settings.include_z:
            raise ValueError(
                "GP27 toolhead-ready waiting requires the M3/M5 pen contract; disable Use Z axis."
            )
        if not re.search(r"\bM5\b", str(settings.pen_up_command), flags=re.IGNORECASE):
            raise ValueError(
                "GP27 toolhead-ready waiting requires an M5 pen-up command."
            )
        if not re.search(r"\bM3\b", str(settings.pen_down_command), flags=re.IGNORECASE):
            raise ValueError(
                "GP27 toolhead-ready waiting requires an M3 pen-down command."
            )
    return settings
