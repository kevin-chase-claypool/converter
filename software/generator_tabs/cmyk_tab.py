"""CMYK separation tab: one screened layer per ink pen.

RGB -> CMYK separation (with gray-component replacement) and the per-channel
screening styles live in ``converter_core/cmyk.py``; the separation
math follows the MIT-licensed ohnorobo/cmyk-splitter. The tab builds four
layer SVGs, lets the shared OpenGL preview show any combination of them
through the layer checkboxes, and asks the host to analyze/save one complete
G-code program per ink.

The G-code itself is produced by the converter's normal pipeline - including
the r-theta axis-cost solver. Ordinary CMYK styles share one paper-coordinate
A trajectory. Variable-depth Wave with fixed baselines instead uses one
prescribed startup bed angle per ink, then keeps A parked while X/Y draw.
"""

from __future__ import annotations

import dataclasses
import datetime
import hashlib
import inspect
import json
import math
import os
import re
import threading
from pathlib import Path

import numpy as np
from PySide6.QtCore import QObject, QThread, Qt, Signal
from PySide6.QtGui import QCursor, QGuiApplication
from PySide6.QtWidgets import (
    QCheckBox,
    QComboBox,
    QHBoxLayout,
    QLabel,
    QPushButton,
    QSizePolicy,
    QWidget,
)

import converter_core as converter

from ._tab_common import (
    ChoiceBullets,
    GeneratorTab,
    double_spin,
    int_spin,
    scale_polylines,
    write_svg_document,
)
from .cmyk_sheet import build_sheet


TITLE = "CMYK"
ORDER = 25
PARKED_OFFSET_THETA_MODE = "fixed_ink_offsets"
BED_MOTION_CHOICES = converter.THETA_MODE_CHOICES + (
    (
        "XY only + 22.5° ink offsets (parked bed)",
        PARKED_OFFSET_THETA_MODE,
    ),
)


def format_seconds(seconds):
    """Short h/m/s form used by the cost table."""
    seconds = max(0, int(round(float(seconds))))
    hours, rem = divmod(seconds, 3600)
    minutes, secs = divmod(rem, 60)
    if hours:
        return f"{hours}h{minutes:02d}m"
    if minutes:
        return f"{minutes}m{secs:02d}s"
    return f"{secs}s"


def format_cost_summary(results):
    """One-line per-ink cost: the planner's kinematics split, or XY only."""
    parts = []
    for channel in converter.CHANNELS:
        record = results.get(channel)
        if not record:
            continue
        if record["x_count"] or record["y_count"]:
            motion = f"x{record['x_count']}/y{record['y_count']}"
        else:
            motion = "XY only"
        parts.append(
            f"{converter.CHANNEL_LABELS[channel][0]} "
            f"{motion} {format_seconds(record['seconds'])}"
        )
    return "Cost: " + ", ".join(parts) if parts else "Cost: not planned yet."


class ProgramAnalysisWorker(QObject):
    """Plan four ink programs, using shared A or parked per-ink offsets."""

    progress = Signal(int, str)
    finished = Signal(object)
    failed = Signal(str)
    cancelled = Signal()

    def __init__(
        self,
        host,
        settings,
        scale,
        entries,
        wave_style=None,
        fixed_ink_offsets=False,
    ):
        super().__init__()
        self.host = host
        self.settings = settings
        self.scale = float(scale)
        self.entries = list(entries)
        self.wave_style = str(wave_style or "")
        self.fixed_ink_offsets = bool(fixed_ink_offsets)
        self.cancel_event = threading.Event()

    def cancel(self):
        self.cancel_event.set()

    def is_cancelled(self):
        return self.cancel_event.is_set()

    def _channel_settings(
        self,
        settings,
        channel,
        row_lock_set,
        row_lock_profile=None,
    ):
        screen_angle = self._screen_angles()[channel]
        fixed_bed_angle = (
            converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
            if self.wave_style in converter.WAVE_BED_SPREAD_STYLES
            else converter.CMYK_PARKED_OFFSET_ANGLES_DEG[channel]
            if self.fixed_ink_offsets
            else None
        )
        if row_lock_profile is not None:
            row_lock_projection = converter.row_locked_bed_compensation(
                row_lock_profile,
                screen_angle,
                bed_angle_deg=fixed_bed_angle,
            )
        else:
            row_lock_projection = (
                row_lock_set.for_screen_angle(screen_angle)
                if row_lock_set is not None
                else None
            )
        return dataclasses.replace(
            settings,
            row_lock_screen_angle_deg=screen_angle,
            theta_mode=(
                "fixed"
                if fixed_bed_angle is not None
                else settings.theta_mode
            ),
            theta_offset=(
                fixed_bed_angle
                if fixed_bed_angle is not None
                else settings.theta_offset
            ),
            row_lock_projection=row_lock_projection,
        )

    def _screen_angles(self):
        if (
            self.fixed_ink_offsets
            and self.wave_style not in converter.WAVE_BED_SPREAD_STYLES
        ):
            return converter.CMYK_PARKED_OFFSET_ANGLES_DEG
        return converter.wave_screen_angles_for_style(self.wave_style)

    def _can_plan_loaded_set(self):
        """Whether the host exposes the operations needed to parse once."""
        return all(
            callable(getattr(self.host, name, None))
            for name in (
                "fit_frame_contours",
                "fitted_settings",
                "load_contours",
            )
        )

    def _resolve_fit_settings(self, svg_path, settings):
        """Apply the same one-time fit that ``analyze_program`` would use."""
        auto_fit = (
            str(getattr(settings, "fit_mode", "manual"))
            .strip()
            .lower()
            in ("fill", "inside")
        )
        if not auto_fit:
            return settings
        fit_frame = self.host.fit_frame_contours(settings)
        if fit_frame:
            return self.host.fitted_settings(settings, fit_frame)
        if converter.is_raster_image(svg_path):
            fit_by_bounds = getattr(
                self.host,
                "fitted_settings_for_artwork_bounds",
                None,
            )
            if callable(fit_by_bounds):
                return fit_by_bounds(settings, svg_path)
            return settings
        outlines = self.host.load_contours(
            svg_path,
            settings,
            self.is_cancelled,
            fill=False,
        )
        if outlines:
            return self.host.fitted_settings(settings, outlines)
        fit_by_bounds = getattr(
            self.host,
            "fitted_settings_for_artwork_bounds",
            None,
        )
        if callable(fit_by_bounds):
            return fit_by_bounds(settings, svg_path)
        return settings

    def _record_program(self, data, fallback_settings):
        final_settings = data.get("settings", fallback_settings)
        moves = data["moves"]
        estimate = converter.estimate_program_time(moves, self.scale)
        counts = estimate["strategy_counts"]
        lengths = estimate["strategy_mm"]
        checks = converter.analyse_gcode(
            data["gcode"], final_settings
        )
        record = {
            "marks": len(data["contours"]),
            "moves": len(moves),
            "gcode": data["gcode"],
            "identity": converter.gcode_program_identity(
                data["gcode"]
            ),
            "lines": len(data["gcode"].splitlines()),
            "x_count": counts.get("x_theta", 0),
            "y_count": counts.get("y_theta", 0),
            "x_mm": lengths.get("x_theta", 0.0),
            "y_mm": lengths.get("y_theta", 0.0),
            "draw_mm": estimate["draw_mm"],
            "seconds": estimate["total_seconds"],
            "checks": checks,
            "final_scale": float(
                getattr(final_settings, "scale", 1.0)
            ),
            "fit_mode": str(
                getattr(final_settings, "fit_mode", "manual")
            ),
            "frame_center_mm": (
                tuple(final_settings.frame_center_mm)
                if getattr(
                    final_settings,
                    "frame_center_mm",
                    None,
                ) is not None
                else None
            ),
            "a_schedule_identity": str(
                getattr(
                    final_settings,
                    "a_schedule_identity",
                    "per-contour",
                )
            ),
            "wave_baseline_grid": data.get(
                "wave_baseline_grid"
            ),
        }
        trajectory = data.get("shared_a_trajectory")
        if trajectory is not None:
            record["shared_a_trajectory"] = dict(trajectory)
        compensation = data.get("bed_compensation")
        if getattr(compensation, "row_locked", False):
            record["compensation"] = {
                "mode": "row_locked_projection",
                "profile_fingerprint": (
                    compensation.full_profile_fingerprint
                ),
                "projected_max_correction_mm": (
                    compensation.max_correction_mm
                ),
                "screen_angle_deg": compensation.screen_angle_deg,
                "raw_translation_means_mm": [
                    list(value)
                    for value in compensation.raw_translation_means_mm
                ],
                "common_translation_mm": list(
                    compensation.common_translation_mm
                ),
                "translation_domain_radius_mm": (
                    compensation.translation_domain_radius_mm
                ),
                "translation_samples_per_axis": (
                    compensation.translation_samples_per_axis
                ),
            }
        return record

    def _load_shared_fitted_layers(
        self,
        row_lock_set,
        row_lock_profile=None,
    ):
        """Load every ink once against one shared fitted page frame."""
        if not self.entries:
            return {}, {}, {}
        fitted_settings = self._resolve_fit_settings(
            self.entries[0][1],
            self.settings,
        )
        # The host analyzer must use this resolved scale, not fit the already
        # fitted page a second time when it parses each layer below.
        fitted_settings = dataclasses.replace(
            fitted_settings,
            fit_mode="manual",
        )
        total = max(1, len(self.entries))
        layer_contours = {}
        channel_settings = {}
        for index, (channel, svg_path) in enumerate(self.entries):
            converter.check_cancelled(self.is_cancelled)
            label = converter.CHANNEL_LABELS[channel]
            self.progress.emit(
                4 + int(42 * index / total),
                f"Reading {label} layer...",
            )
            channel_setting = self._channel_settings(
                fitted_settings,
                channel,
                row_lock_set,
                row_lock_profile,
            )
            contours = self.host.load_contours(
                svg_path,
                channel_setting,
                self.is_cancelled,
            )
            if not contours:
                raise ValueError(
                    f"{label} layer contains no drawable contours"
                )
            layer_contours[channel] = contours
            channel_settings[channel] = channel_setting
        return fitted_settings, layer_contours, channel_settings

    def _plan_shared_loaded_programs(self, row_lock_set):
        """Evaluate the four layers together for one common A trajectory."""
        (
            fitted_settings,
            layer_contours,
            channel_settings,
        ) = self._load_shared_fitted_layers(row_lock_set)
        if not channel_settings:
            return {}

        converter.check_cancelled(self.is_cancelled)
        self.progress.emit(48, "Planning one shared A trajectory...")
        schedule_settings = dataclasses.replace(
            fitted_settings,
            row_locked_compensation=False,
            row_lock_projection=None,
        )
        shared = converter.plan_shared_a_trajectory(
            layer_contours.values(),
            schedule_settings,
            self.is_cancelled,
        )
        schedule = shared["schedule"]
        identity = shared["a_schedule_identity"]
        trajectory_summary = {
            "fingerprint": schedule["fingerprint"],
            "peak_bed_deg": schedule["peak_deg"],
            "travel_bed_deg": schedule["travel_deg"],
            "max_step_deg": schedule["max_step_deg"],
            "angle_deg": schedule["angle_deg"],
        }

        total = max(1, len(self.entries))
        results = {}
        for index, (channel, svg_path) in enumerate(self.entries):
            converter.check_cancelled(self.is_cancelled)
            label = converter.CHANNEL_LABELS[channel]
            self.progress.emit(
                52 + int(46 * index / total),
                f"Planning {label}...",
            )
            locked_settings = dataclasses.replace(
                channel_settings[channel],
                shared_theta_schedule=schedule,
                a_schedule_identity=identity,
                theta_wrap=False,
            )
            data = self.host.analyze_program(
                svg_path,
                locked_settings,
                self.is_cancelled,
            )
            data["shared_a_trajectory"] = dict(trajectory_summary)
            results[channel] = self._record_program(
                data,
                locked_settings,
            )
        return results

    def _plan_parked_offset_programs(
        self,
        row_lock_set,
        row_lock_profile=None,
    ):
        """Plan one fixed-angle parked program per ink on a shared page frame."""
        (
            _fitted_settings,
            _layer_contours,
            channel_settings,
        ) = self._load_shared_fitted_layers(
            row_lock_set,
            row_lock_profile,
        )
        if not channel_settings:
            return {}
        total = max(1, len(self.entries))
        results = {}
        for index, (channel, svg_path) in enumerate(self.entries):
            converter.check_cancelled(self.is_cancelled)
            label = converter.CHANNEL_LABELS[channel]
            self.progress.emit(
                52 + int(46 * index / total),
                f"Planning {label}...",
            )
            data = self.host.analyze_program(
                svg_path,
                channel_settings[channel],
                self.is_cancelled,
            )
            results[channel] = self._record_program(
                data,
                channel_settings[channel],
            )
        return results

    def _plan_per_channel_programs(
        self,
        row_lock_set,
        row_lock_profile=None,
    ):
        """Compatibility path for lightweight test hosts."""
        results = {}
        total = max(1, len(self.entries))
        for index, (channel, svg_path) in enumerate(self.entries):
            if self.is_cancelled():
                self.cancelled.emit()
                return None
            self.progress.emit(
                int(100 * index / total),
                f"Planning {converter.CHANNEL_LABELS[channel]}...",
            )
            channel_settings = self._channel_settings(
                self.settings,
                channel,
                row_lock_set,
                row_lock_profile,
            )
            data = self.host.analyze_program(
                svg_path,
                channel_settings,
                self.is_cancelled,
            )
            results[channel] = self._record_program(
                data,
                data.get("settings", channel_settings),
            )
        return results

    def run(self):
        try:
            base_profile = None
            row_lock_set = None
            row_lock_profile = None
            if self.settings.bed_compensation_path:
                base_profile = converter.load_bed_compensation(
                    self.settings.bed_compensation_path
                )
            if (
                self.settings.row_locked_compensation
                and base_profile is not None
            ):
                if (
                    self.wave_style in converter.WAVE_BED_SPREAD_STYLES
                    and not base_profile.identity
                ):
                    row_lock_profile = base_profile
                elif self.wave_style not in converter.WAVE_BED_SPREAD_STYLES:
                    row_angles = tuple(self._screen_angles().values())
                    row_lock_set = converter.row_locked_bed_compensation_set(
                        base_profile,
                        row_angles,
                        bed_angle_deg=(
                            float(self.settings.theta_offset)
                            if str(
                                self.settings.theta_mode
                            ).strip().lower()
                            == "fixed"
                            else None
                        ),
                    )
            if self.wave_style in converter.WAVE_BED_SPREAD_STYLES:
                results = self._plan_per_channel_programs(
                    row_lock_set,
                    row_lock_profile,
                )
            elif self.fixed_ink_offsets and self._can_plan_loaded_set():
                results = self._plan_parked_offset_programs(
                    row_lock_set,
                    row_lock_profile,
                )
            else:
                results = (
                    self._plan_shared_loaded_programs(row_lock_set)
                    if self._can_plan_loaded_set()
                    else self._plan_per_channel_programs(
                        row_lock_set,
                        row_lock_profile,
                    )
                )
            if results is None:
                return
            converter.validate_program_set_identity(
                {
                    channel: record["gcode"]
                    for channel, record in results.items()
                },
                expected_row_angles=(
                    {
                        channel: self._screen_angles()[channel]
                        for channel in results
                    }
                    if row_lock_set is not None
                    or row_lock_profile is not None
                    else None
                ),
                expected_frame_center_mm=next(
                    (
                        record["frame_center_mm"]
                        for record in results.values()
                        if record.get("frame_center_mm") is not None
                    ),
                    self.settings.frame_center_mm,
                ),
                expected_profile_fingerprint=(
                    base_profile.fingerprint
                    if base_profile is not None
                    else None
                ),
                expected_reach_radius_mm=(
                    self.settings.machine_reach_radius_mm
                ),
            )
            self.finished.emit(results)
        except converter.OperationCancelled:
            self.cancelled.emit()
        except Exception as exc:  # noqa: BLE001 - surfaced to the tab status
            self.failed.emit(str(exc))


class CmykTab(GeneratorTab):
    NAME = "cmyk"
    GROUP = "Photo-based"
    DESCRIPTION = "Split an image into four ink layers, one G-code each."
    # The tab draws its own halftone marks; the Convert-tab fill must not
    # hatch every dot outline a second time.
    SELF_SCREENED = True
    # CMYK is a production page, so its generated bounds use the converter's
    # global Fill bed / Fit inside policy instead of a hidden 1:1 override.
    USES_BED_FIT_DEFAULT = True

    def __init__(self, host):
        super().__init__(host)
        image = self.add_group("Image")
        self.image_label = QLabel()
        self.image_label.setWordWrap(True)
        image.addRow("Artwork", self.image_label)
        self.save_image_defaults_button = QPushButton(
            "Save defaults for this image"
        )
        self.save_image_defaults_button.setToolTip(
            "Write this image's current CMYK controls, page, scale, "
            "kinematics, pen offsets, layer selections, and artwork placement "
            "to its .theta-layout.json sidecar. The recipe is restored whenever "
            "this exact image is opened again."
        )
        self.save_image_defaults_button.clicked.connect(
            self.save_image_defaults
        )
        image.addRow("Defaults", self.save_image_defaults_button)

        options = self.add_group("Image options")
        self.auto_button = QPushButton("Auto (photo)")
        self.auto_button.setToolTip(
            "Analyze the artwork and set auto levels, brightness, contrast, "
            "saturation, GCR, and a starting gamma for a faithful photo "
            "representation. Wave screens use an exposure-preserving setup; "
            "tweak gamma for print lightness afterwards."
        )
        self.auto_button.clicked.connect(self.apply_auto_settings)
        options.addRow("Auto", self.auto_button)
        self.auto_levels = QCheckBox("Stretch tonality")
        self.auto_levels.setChecked(True)
        self.auto_levels.setToolTip(
            "Stretch the image luminance between its 1st and 99th percentiles "
            "before separation, so a low-key or hazy photo uses the full tonal "
            "range instead of screening into one flat mid-tone."
        )
        options.addRow("Auto levels", self.auto_levels)
        self.saturation = double_spin(115, 0, 200, 5, 0, " %")
        options.addRow("Saturation", self.saturation)
        self.contrast = double_spin(285, 25, 300, 5, 0, " %")
        self.contrast.setToolTip(
            "Soft S-curve contrast up to 300 %: above 200 % the curve keeps "
            "steepening instead of clipping, so colour punch keeps "
            "increasing without blown highlights."
        )
        options.addRow("Contrast", self.contrast)
        self.brightness = double_spin(170, 20, 200, 5, 0, " %")
        self.brightness.setToolTip(
            "Shadow-weighted brightness lift (a gamma curve that keeps the "
            "black and white points). Raise it when the plot reads too dark, "
            "lower it toward 100 % for the untouched tone."
        )
        options.addRow("Brightness", self.brightness)
        self.sharpen = QCheckBox("Unsharp mask")
        self.sharpen.setChecked(True)
        self.sharpen.setToolTip(
            "Restore small facial and edge detail before CMYK separation. "
            "The mask is applied to luminance only, so it sharpens structure "
            "without changing the ink balance. Turn it off for soft artwork "
            "or an already-sharp source."
        )
        options.addRow("Sharpen", self.sharpen)
        self.sharpen_amount = double_spin(70, 10, 200, 5, 0, " %")
        self.sharpen_amount.setToolTip(
            "Unsharp-mask strength. 70 % is the photo default; lower it if "
            "edges show halos, and raise it for fine features that still "
            "disappear into the screen."
        )
        options.addRow("Sharpen amount", self.sharpen_amount)
        self.sharpen_radius = double_spin(1.5, 0.2, 5.0, 0.1, 1, " mm")
        self.sharpen_radius.setToolTip(
            "Radius of the luminance blur, in final on-paper millimetres. "
            "A small radius restores fine detail; a larger radius emphasizes "
            "broader local contrast and can create visible halos."
        )
        options.addRow("Sharpen radius", self.sharpen_radius)
        self.sharpen.toggled.connect(self._update_sharpen_controls)
        self._update_sharpen_controls()
        self.gamma = double_spin(1.40, 0.2, 3.0, 0.05, 2)
        options.addRow("Ink gamma", self.gamma)
        self.gcr = double_spin(95, 0, 100, 5, 0, " %")
        options.addRow("Black (GCR)", self.gcr)
        self.k_only_shadows = QCheckBox("Use black-only neutral shadows")
        self.k_only_shadows.setChecked(False)
        self.k_only_shadows.setToolTip(
            "Replace dark, locally neutral C/M/Y overlap with K before "
            "screening. The mask is smoothed over about half the pen width "
            "and preserves composite luminance where the black ink can "
            "reproduce it. Saturated darks stay on their color plates."
        )
        options.addRow("Shadow cleanup", self.k_only_shadows)
        self.k_only_shadow_threshold = double_spin(
            70,
            40,
            95,
            1,
            0,
            " %",
        )
        self.k_only_shadow_threshold.setToolTip(
            "Smoothed image darkness where K-only neutral replacement starts; "
            "it reaches full strength 10 percentage points darker."
        )
        options.addRow("K-only shadow start", self.k_only_shadow_threshold)
        self.k_only_color_tolerance = double_spin(
            12,
            2,
            30,
            1,
            0,
            " %",
        )
        self.k_only_color_tolerance.setToolTip(
            "Maximum smoothed RGB chroma treated as neutral. The transition "
            "fades out before twice this value so skin and saturated cloth "
            "keep their color separation."
        )
        options.addRow("K-only color tolerance", self.k_only_color_tolerance)
        self.k_only_shadows.toggled.connect(self._update_k_only_controls)
        self._update_k_only_controls()
        self.resolution = int_spin(10000, 200, 100000, 50)
        self.resolution.setToolTip(
            "Longest side of the sampling image in pixels. The source is "
            "only ever downsampled, never upsampled, so values at or above "
            "the source size keep full detail; memory grows with the source "
            "size you keep."
        )
        options.addRow("Resolution px", self.resolution)
        self.weight_c = double_spin(100, 0, 150, 5, 0, " %")
        self.weight_m = double_spin(100, 0, 150, 5, 0, " %")
        self.weight_y = double_spin(100, 0, 150, 5, 0, " %")
        self.weight_k = double_spin(100, 0, 150, 5, 0, " %")
        options.addRow("Cyan weight", self.weight_c)
        options.addRow("Magenta weight", self.weight_m)
        options.addRow("Yellow weight", self.weight_y)
        options.addRow("Black weight", self.weight_k)

        screen = self.add_group("Screen")
        self.style = QComboBox()
        self.style.addItem("Halftone dots", "halftone")
        self.style.addItem("Stipple dots", "stipple")
        self.style.addItem("Line screen (tone pitch)", "lines")
        self.style.addItem("Rectilinear fill (joined rows)", "rectilinear")
        self.style.addItem("Crosshatch levels", "crosshatch")
        self.style.addItem("Wave screen - equidistant rows", "waves_even")
        self.style.addItem(
            "Variable-depth Wave - fixed baselines",
            "waves_fixed",
        )
        self.style.addItem(
            "Variable-depth Wave - fidelity (tone density)",
            "waves_fidelity",
        )
        self.style.addItem(
            "Wave screen - legacy phase-locked depth (diagnostic)",
            "waves_zero",
        )
        self.style.addItem("Interference (gyroid)", "gyroid")
        self.style.addItem("Single line (TSP)", "tsp")
        self.style.addItem("Topographic contours", "contours")
        self.style.setToolTip(
            "Dot styles use the dot pitch and dot size; line, rectilinear, "
            "wave, gyroid, TSP and contour styles use the same pitch as "
            "their local mark spacing. Rectilinear joins consecutive rows "
            "over ink so one M3/M5 cycle covers a whole connected region. "
            "Wave screen - equidistant rows translates one common waveform "
            "across equal row baselines, while each row integrates its own "
            "tone-driven amplitude and wavelength. "
            "Variable-depth Wave keeps the same equally spaced "
            "row baselines but lets scene depth vary each row's waveform, so "
            "visible gaps vary by design. Fidelity adds deterministic "
            "tone-density row selection on that same baseline lattice and "
            "uses local scene tone for per-row wave density, absolute scene "
            "darkness for broad depth, and immediate contrast for sharp "
            "amplitude spikes. Fixed baselines use a darkest-row carrier with "
            "a bounded per-row tonal warp; fidelity retains antiphase nesting. "
            "Strong contrast cells retain alternating rows so the spike has "
            "physical room instead of being flattened by the pen envelope. "
            "All three production Wave styles start each CMYK "
            "file at its prescribed parked bed angle; equidistant rows use a "
            "fixed row count, while fidelity varies row density with tone. The "
            "explicitly labeled legacy "
            "diagnostic restores the old raw-compensation comparison. Stored "
            "legacy values from older settings are promoted to an "
            "equidistant layout when regenerated."
        )
        self.style.setCurrentIndex(self.style.findData("rectilinear"))
        screen.addRow("Style", self.style)
        self.leave_white_empty = QCheckBox("Leave white areas empty")
        self.leave_white_empty.setChecked(True)
        self.leave_white_empty.setToolTip(
            "Make source white (FFFFFF and adjacent 8-bit white values) "
            "produce no marks in every selected ink, including sinusoidal "
            "Wave rows. Turn this off to retain the lightest possible "
            "coverage in white areas."
        )
        screen.addRow("White paper", self.leave_white_empty)
        pitch_row = QWidget()
        pitch_layout = QHBoxLayout(pitch_row)
        pitch_layout.setContentsMargins(0, 0, 0, 0)
        pitch_layout.setSpacing(4)
        self.pitch = double_spin(0.1, 0.1, 8.0, 0.1, 2, " mm")
        pitch_layout.addWidget(self.pitch, 1)
        self.match_pen_button = QPushButton("Match pen")
        self.match_pen_button.setToolTip(
            "Set Dot pitch at the current artwork scale. Wave screens include "
            "the required edge gap beyond the pen width; other screens target "
            "one pen width."
        )
        self.match_pen_button.clicked.connect(self.match_pen_pitch)
        pitch_layout.addWidget(self.match_pen_button)
        self.effective_pitch_label = QLabel("")
        self.effective_pitch_label.setToolTip(
            "On-paper row spacing: Dot pitch x Artwork scale. This is the "
            "number to compare with the screen's minimum pen clearance."
        )
        self.effective_pitch_label.setWordWrap(True)
        self.effective_pitch_label.setSizePolicy(
            QSizePolicy.Ignored,
            QSizePolicy.Preferred,
        )
        screen.addRow("Dot pitch", pitch_row)
        screen.addRow(self.effective_pitch_label)
        self.preserve_wave_pitch = QCheckBox(
            "Preserve exact row pitch"
        )
        self.preserve_wave_pitch.setChecked(True)
        self.preserve_wave_pitch.setToolTip(
            "Wave screens project the full measured bed-compensation mesh onto "
            "one displacement common to every parallel row. Compatible "
            "positional correction remains active while the row baselines "
            "stay fixed. With Xθ/Yθ plus an explicit row order, all rows also "
            "share one bed-angle schedule and spacing-aware subdivision. "
            "Uncheck only to apply the raw two-dimensional field and accept "
            "nonuniform baselines."
        )
        screen.addRow("Spacing guard", self.preserve_wave_pitch)
        self.row_pitch_status = QLabel()
        self.row_pitch_status.setWordWrap(True)
        self.row_pitch_status.setMinimumWidth(0)
        self.row_pitch_status.setSizePolicy(
            QSizePolicy.Ignored,
            QSizePolicy.Preferred,
        )
        self.row_pitch_status.setAccessibleName("Wave row-pitch status")
        screen.addRow("Row-pitch status", self.row_pitch_status)
        self.vary_wave_frequency = QCheckBox(
            "Vary Wave frequency across image (break banding)"
        )
        self.vary_wave_frequency.setChecked(True)
        self.vary_wave_frequency.setToolTip(
            "Smoothly varies the Wave carrier frequency across the artwork. "
            "For equidistant rows the phase and displacement remain shared; "
            "for fixed-baseline depth all four inks share one nested row "
            "lattice and scene-tone response. It does not apply to the legacy "
            "diagnostic."
        )
        screen.addRow("Wave carrier", self.vary_wave_frequency)
        self.wave_period = double_spin(
            converter.DEFAULT_WAVE_PERIOD_PITCHES,
            0.5,
            12.0,
            0.1,
            1,
            " x pitch",
        )
        self.wave_period.setToolTip(
            "Base width of one complete Wave period, measured in row pitches. "
            "Dark image tone shortens the period and light tone lengthens it "
            "when Period variation is above 0 %. Equidistant rows keep equal "
            "baselines while sampling tone separately on every row."
        )
        screen.addRow("Wave period", self.wave_period)
        self.wave_period_variation = double_spin(
            converter.DEFAULT_WAVE_PERIOD_VARIATION * 100.0,
            0.0,
            150.0,
            5.0,
            0,
            " %",
        )
        self.wave_period_variation.setToolTip(
            "How strongly image tone changes the Wave period. 0 % keeps one "
            "period everywhere, while higher values make dark regions denser "
            "and light regions longer. Equidistant rows keep equal baselines "
            "but each row follows its own shared-scene-tone samples. Fixed "
            "rows use each CMYK plate's own tone field. Both apply the "
            "pen-plus-edge clearance budget locally."
        )
        screen.addRow(
            "Period variation",
            self.wave_period_variation,
        )
        self.wave_row_density = double_spin(
            converter.DEFAULT_WAVE_FIDELITY_DENSITY_GAIN * 100.0,
            25.0,
            300.0,
            25.0,
            0,
            " %",
        )
        self.wave_row_density.setToolTip(
            "How strongly shared scene darkness controls how many candidate "
            "Wave rows survive. Higher values fill more light and middle "
            "tones while preserving their order against shadows; ink coverage "
            "still masks where each color may draw. This applies to fidelity "
            "mode and never changes row pitch."
        )
        screen.addRow("Wave density", self.wave_row_density)
        self.wave_depth_intensity = double_spin(
            converter.DEFAULT_WAVE_DEPTH_INTENSITY * 100.0,
            0.0,
            300.0,
            10.0,
            0,
            " %",
        )
        self.wave_depth_intensity.setToolTip(
            "Strength of image-driven Wave amplitude. Equidistant rows "
            "normalize the visible shared scene tone per row so dark regions "
            "receive tall waves and light regions flatten independently. "
            "Fidelity uses absolute "
            "scene darkness for broad wave height and local tone for denser "
            "dark cycles, with immediate adjacent contrast adding narrow "
            "spikes. Shared scene darkness controls row retention while "
            "per-ink coverage masks where each pen may draw. 100 % is neutral; "
            "higher values make dark/light depth and winding more decisive. "
            "Fidelity rows nest in antiphase. Fixed rows use each plate's own "
            "tone, a darkest-row carrier with bounded local period warp, and "
            "exact pen clearance."
        )
        screen.addRow("Depth intensity", self.wave_depth_intensity)
        self.dot_size = double_spin(100, 20, 140, 5, 0, " %")
        screen.addRow("Dot size", self.dot_size)
        self.solid_dots = QCheckBox("Solid dots")
        self.solid_dots.setChecked(False)
        self.solid_dots.setToolTip(
            "Draw each halftone dot as a two-turn spiral so it reads as a "
            "filled dot at pen width instead of an open ring."
        )
        screen.addRow("", self.solid_dots)
        self.levels = int_spin(8, 2, 9)
        self.levels.setToolTip(
            "Crosshatch levels: 2 draws one line family, each extra level adds "
            "a family at the next tone threshold. The first four families "
            "step +45 degrees; further families spread evenly across the "
            "half turn so every direction stays distinct."
        )
        screen.addRow("Hatch levels", self.levels)
        self.overdraw = int_spin(1, 1, 3)
        self.overdraw.setToolTip(
            "Draw every mark 1-3 times with a sub-pen offset so ballpoint ink "
            "reads darker without changing the geometry."
        )
        screen.addRow("Overdraw", self.overdraw)
        # Cap 1.2 -> 6.0 mm (2026-10-13): the brush end of a Tombow Dual Brush
        # water-based pen lays 1-6 mm wide strokes depending on pressure, and the
        # model already accepts up to 8 mm downstream. The fine nib (~0.8 mm)
        # still sits inside the range.
        self.pen_width = double_spin(0.3, 0.1, 6.0, 0.05, 2, " mm")
        screen.addRow("Pen width", self.pen_width)
        # Path-fidelity budget for this tab's output: each emitted move is
        # subdivided so the bed-frame path stays within this of a straight
        # line (the rotating bed bows single moves). The main tab's Geometry
        # Tolerance does the same job but resets to 0.25 every launch, which
        # was too coarse for the halftone rows near the centre.
        self.path_tolerance = double_spin(0.15, 0.05, 1.0, 0.05, 2, " mm")
        self.path_tolerance.setToolTip(
            "Path-fidelity budget: limits both rotating-bed bow and visible "
            "facets in sine-wave rows. Lower values produce smoother waves and "
            "straighter paths at the cost of more moves. Overrides the main "
            "tab's Tolerance for CMYK output only."
        )
        screen.addRow("Path tolerance", self.path_tolerance)
        self.max_marks = int_spin(40000, 200, 200000, 500)
        screen.addRow("Max marks/ink", self.max_marks)
        self.seed = int_spin(7, 0, 999_999)
        screen.addRow("Seed (stipple)", self.seed)

        # This tab's own kinematic either/or. The main tab's bullets set the
        # Convert page; a CMYK print keeps its own choice so a precision
        # (XY-only) pass does not depend on whichever page was used before.
        kinematics = self.add_group("Kinematics")
        self.theta_mode = ChoiceBullets(
            BED_MOTION_CHOICES,
            "optimized",
            converter.FIELD_TOOLTIPS.get("theta_mode", "")
            + " The third choice parks each CMYK ink at additive 22.5-degree "
            "bed angles, then keeps A fixed while X/Y do all drawing.",
        )
        kinematics.addRow("Bed motion", self.theta_mode)
        self.contour_order = QComboBox()
        for label, value in converter.CONTOUR_ORDER_CHOICES:
            self.contour_order.addItem(label, value)
        self.contour_order.setToolTip(
            "Wave rows are generated in one screen-frame direction. Planner "
            "optimized may return to disconnected areas in an earlier row; "
            "the ascending and descending modes keep every row band together "
            "so the pen completes one band before moving to the next."
        )
        kinematics.addRow("Row order", self.contour_order)
        self.center_hold = double_spin(60.0, 0.0, 200.0, 1.0, 0, " mm")
        self.center_hold.setToolTip(
            converter.FIELD_TOOLTIPS.get("theta_center_hold_diameter_mm", "")
        )
        kinematics.addRow("Center hold", self.center_hold)
        kinematics_hint = QLabel(
            "Xθ/Yθ rotates the bed per segment (fast; every bed-angle error "
            "prints). XY only parks the bed and draws with the gantry "
            "(slower; the bed cannot add error) - use it for precision "
            "prints. Applies to the four ink programs and the calibration "
            "sheet. The additive-offset option parks each ink at Y 0 / C 22.5 "
            "/ K 45 / M 67.5 degrees so the bed supplies that starting angle "
            "and X/Y do every drawing move. "
            "Center hold parks the bed inside that diameter, where the "
            "same paper move would otherwise demand a huge bed rotation and "
            "fine rows can wobble. Variable-depth Wave instead starts at "
            "K 0 / Y 22.5 / C 45 / M 67.5 degrees and keeps A parked."
        )
        kinematics_hint.setWordWrap(True)
        kinematics_hint.setStyleSheet("color: #475569;")
        kinematics.addRow("", kinematics_hint)

        alignment = self.add_group("Pen alignment")
        self.offset_spins = {}
        for channel in converter.CHANNELS:
            row = QWidget()
            row_layout = QHBoxLayout(row)
            row_layout.setContentsMargins(0, 0, 0, 0)
            row_layout.setSpacing(4)
            x_spin = double_spin(0.0, -20.0, 20.0, 0.01, 2, " mm")
            y_spin = double_spin(0.0, -20.0, 20.0, 0.01, 2, " mm")
            x_spin.setToolTip(
                "X correction for this pen, in paper millimetres. Positive "
                "moves this ink toward +X; use the measured-alignment helper "
                "to convert a measured displacement."
            )
            y_spin.setToolTip(
                "Y correction for this pen, in paper millimetres. Positive "
                "moves this ink toward +Y."
            )
            row_layout.addWidget(QLabel("X"))
            row_layout.addWidget(x_spin)
            row_layout.addWidget(QLabel("Y"))
            row_layout.addWidget(y_spin)
            row_layout.addStretch(1)
            alignment.addRow(
                f"{converter.CHANNEL_LABELS[channel][0]} offset", row
            )
            self.offset_spins[channel] = (x_spin, y_spin)

        measured_hint = QLabel(
            "Measured cross positions from cmyk-pen-alignment.gcode, "
            "relative to cyan (positive = landed toward +X/+Y)."
        )
        measured_hint.setWordWrap(True)
        measured_hint.setStyleSheet("color: #475569;")
        alignment.addRow("", measured_hint)
        self.measured_spins = {}
        for channel in converter.CHANNELS:
            row = QWidget()
            row_layout = QHBoxLayout(row)
            row_layout.setContentsMargins(0, 0, 0, 0)
            row_layout.setSpacing(4)
            x_spin = double_spin(0.0, -20.0, 20.0, 0.01, 2, " mm")
            y_spin = double_spin(0.0, -20.0, 20.0, 0.01, 2, " mm")
            row_layout.addWidget(QLabel("X"))
            row_layout.addWidget(x_spin)
            row_layout.addWidget(QLabel("Y"))
            row_layout.addWidget(y_spin)
            row_layout.addStretch(1)
            alignment.addRow(
                f"{converter.CHANNEL_LABELS[channel][0]} measured", row
            )
            self.measured_spins[channel] = (x_spin, y_spin)
        self.use_measured_button = QPushButton("Use measured offsets")
        self.use_measured_button.setToolTip(
            "Set each ink's correction to the opposite of its measured "
            "displacement from cyan. Cyan is the reference and stays at 0,0."
        )
        self.use_measured_button.clicked.connect(self._apply_measured_offsets)
        alignment.addRow("", self.use_measured_button)
        offset_hint = QLabel(
            "Offsets apply to the artwork programs and the preview. The "
            "calibration sheet keeps its geometric layout so the scan "
            "manifest stays valid."
        )
        offset_hint.setWordWrap(True)
        offset_hint.setStyleSheet("color: #475569;")
        alignment.addRow("", offset_hint)

        layers = self.add_group("Layers")
        self.preview_boxes = {}
        preview_row = QWidget()
        preview_layout = QHBoxLayout(preview_row)
        preview_layout.setContentsMargins(0, 0, 0, 0)
        for channel in converter.CHANNELS:
            box = QCheckBox(converter.CHANNEL_LABELS[channel][0])
            box.setChecked(True)
            box.setToolTip(f"Show {converter.CHANNEL_LABELS[channel]} in the preview")
            box.toggled.connect(self._on_preview_layer_toggled)
            self.preview_boxes[channel] = box
            preview_layout.addWidget(box)
        layers.addRow("Preview", preview_row)
        self.write_boxes = {}
        write_row = QWidget()
        write_layout = QHBoxLayout(write_row)
        write_layout.setContentsMargins(0, 0, 0, 0)
        for channel in converter.CHANNELS:
            box = QCheckBox(converter.CHANNEL_LABELS[channel][0])
            box.setChecked(True)
            box.setToolTip(f"Write {converter.CHANNEL_LABELS[channel]} G-code")
            self.write_boxes[channel] = box
            write_layout.addWidget(box)
        layers.addRow("Write files", write_row)

        calibration = self.add_group("Calibration")
        self.calibration_mode = QCheckBox(
            "Test sheet (tune against a real print)"
        )
        self.calibration_mode.setToolTip(
            "Build a calibration sheet instead of the artwork: "
            "per-ink coverage and overdraw ladders, a dot-size, line-pitch, "
            "or hatch-level ladder for the chosen sheet screen, a GCR ramp, "
            "dense full-tone mixes (pairs, triple, quad) and single-ink "
            "spots, blank paper, and four corner fiducials. The sheet prints "
            "only a two-line "
            "identification header; the cell values live in the calibration "
            "manifest, which Save writes for tools\\cmyk_calibrate.py."
        )
        calibration.addRow("Test sheet", self.calibration_mode)
        self.calibration_screen = QComboBox()
        self.calibration_screen.addItem("Match the Screen style", "match")
        self.calibration_screen.addItem(
            "Line screen (straight strokes)", "lines"
        )
        self.calibration_screen.addItem(
            "Rectilinear fill (joined rows)", "rectilinear"
        )
        self.calibration_screen.addItem("Crosshatch levels", "crosshatch")
        self.calibration_screen.addItem("Halftone dots", "halftone")
        self.calibration_screen.setToolTip(
            "Marks used by the calibration sheet. Matching your art's Screen "
            "style makes the ladders calibrate exactly what you print: dot "
            "size for halftone, line pitch for the line screen, hatch levels "
            "for crosshatch."
        )
        calibration.addRow("Sheet screen", self.calibration_screen)
        self.calibration_hint = QLabel(
            "Sheet mode uses the current pitch, dot size, pen width, "
            "overdraw, GCR, gamma, and weights; the sheet screen follows "
            "your Screen style by default. Only the page/screen header is "
            "printed; raise the pitch for a faster calibration plot."
        )
        self.calibration_hint.setWordWrap(True)
        self.calibration_hint.setStyleSheet("color: #475569;")
        calibration.addRow("", self.calibration_hint)

        page = self.add_group("Page")
        self.page_w = double_spin(200, 50, 1000, 10, 0, " mm")
        page.addRow("Width", self.page_w)
        self.page_h = double_spin(200, 50, 1000, 10, 0, " mm")
        page.addRow("Height", self.page_h)
        self.margin = double_spin(6, 0, 50, 1, 0, " mm")
        page.addRow("Margin", self.margin)
        self.scale_pct = double_spin(280, 10, 1000, 5, 0, " %")
        self.scale_pct.setToolTip(
            "Scales the screened result about the page centre. The effective "
            "line pitch scales with it, so 200 % doubles the spacing between "
            "rows - halve Dot pitch to keep the same density. Bed fit sizes "
            "the page frame, so this control zooms/crops the artwork inside a "
            "stable, centered print area."
        )
        page.addRow("Artwork scale", self.scale_pct)
        # Live effective-pitch readout: Dot pitch x Artwork scale is what lands
        # on paper, and it is the number that should sit next to the pen width.
        self.pitch.valueChanged.connect(self._update_effective_pitch)
        self.scale_pct.valueChanged.connect(self._update_effective_pitch)
        self.pen_width.valueChanged.connect(self._update_effective_pitch)
        self.wave_period.valueChanged.connect(
            self._update_effective_pitch
        )
        self.wave_period_variation.valueChanged.connect(
            self._update_effective_pitch
        )
        self.wave_depth_intensity.valueChanged.connect(
            self._update_effective_pitch
        )
        for spin in (
            self.pitch,
            self.scale_pct,
            self.pen_width,
            self.dot_size,
            self.wave_period,
            self.wave_period_variation,
            self.wave_depth_intensity,
        ):
            spin.valueChanged.connect(
                lambda *_: self._update_wave_spacing_guard()
            )
        self._update_effective_pitch()
        self.registration_marks = QCheckBox("Corner crosses (all inks)")
        self.registration_marks.setChecked(True)
        self.registration_marks.setToolTip(
            "Draw four small crosses in the page margin, one set per ink "
            "layer, so the four passes can be checked for alignment. Keep "
            "the sheet still between passes. Save requires these marks so the "
            "emitted G-code can prove software registration before release."
        )
        page.addRow("Registration", self.registration_marks)

        actions = self.add_group("G-code (4 files)")
        self.save_button = QPushButton("Save 4 G-code files...")
        self.save_button.clicked.connect(self.save_all)
        actions.addRow("", self.save_button)
        self.allow_nonuniform_wave_output = QCheckBox(
            "Allow nonuniform Wave diagnostic output"
        )
        self.allow_nonuniform_wave_output.setToolTip(
            "Required only when deliberately saving a legacy Wave screen or "
            "raw compensation without the row-pitch guard. This bypasses the "
            "Wave row-spacing safety preflight; it is never saved in the "
            "per-image recipe."
        )
        actions.addRow("", self.allow_nonuniform_wave_output)
        self.cancel_button = QPushButton("Cancel planning")
        self.cancel_button.setEnabled(False)
        self.cancel_button.clicked.connect(self.cancel_analysis)
        actions.addRow("", self.cancel_button)
        self.cost_label = QLabel(
            "Preview plans the four ink programs in the background. Ordinary "
            "styles use the Bed motion choice above; the additive-offset "
            "option parks each ink at Y 0 / C 22.5 / K 45 / M 67.5 degrees. "
            "Variable-depth Wave uses K 0 / Y 22.5 / C 45 / M 67.5 degrees."
        )
        self.cost_label.setWordWrap(True)
        self.cost_label.setStyleSheet("color: #475569;")
        actions.addRow("", self.cost_label)
        self.pass_summary = QLabel()
        self.pass_summary.setWordWrap(True)
        self.pass_summary.setStyleSheet("color: #334155;")
        actions.addRow("Pass summary", self.pass_summary)
        self.theta_mode.changed.connect(
            lambda _value: self.cost_label.setText(
                "Bed motion changed; the next Preview or Save re-plans the "
                "four inks."
            )
        )

        self._layers = {}
        self._layer_files = {}
        self._preview_layers = {}
        self._preview_layer_files = {}
        self._preview_visible = []
        self._layers_key = None
        self._layers_manifest = None
        self._ink_transmittances = None
        self._analysis = None
        self._analysis_key = None
        self._thread = None
        self._worker = None
        self._pending_save = False
        for channel in converter.CHANNELS:
            for spin in self.offset_spins[channel]:
                spin.valueChanged.connect(lambda *_: self._refresh_pass_summary())
        for spin in (self.center_hold, self.page_w, self.page_h, self.margin):
            spin.valueChanged.connect(lambda *_: self._refresh_pass_summary())
        self.registration_marks.toggled.connect(
            lambda *_: self._refresh_pass_summary()
        )
        self.style.currentIndexChanged.connect(
            self._update_wave_spacing_guard
        )
        self.preserve_wave_pitch.toggled.connect(
            self._update_wave_spacing_guard
        )
        self.vary_wave_frequency.toggled.connect(
            self._update_wave_spacing_guard
        )
        self.wave_period_variation.valueChanged.connect(
            lambda *_: self._update_wave_spacing_guard()
        )
        self.contour_order.currentIndexChanged.connect(
            self._update_wave_spacing_guard
        )
        self.allow_nonuniform_wave_output.toggled.connect(
            self._update_wave_spacing_guard
        )
        self.calibration_mode.toggled.connect(
            self._update_wave_spacing_guard
        )
        self.theta_mode.changed.connect(
            lambda *_: self._update_wave_spacing_guard()
        )
        self._update_wave_spacing_guard()
        self._refresh_pass_summary()
        self.finish_controls()

    def showEvent(self, event):
        super().showEvent(event)
        self._refresh_artwork()

    def _refresh_artwork(self):
        path = ""
        if self.host is not None and hasattr(self.host, "artwork_path"):
            path = self.host.artwork_path()
        self._artwork = path
        self.image_label.setText(
            os.path.basename(path)
            if path
            else "(use Browse in the Artwork row above)"
        )
        self.save_image_defaults_button.setEnabled(bool(path))

    def save_image_defaults(self, _checked=False):
        """Persist this image's current converter recipe immediately."""
        del _checked
        self._refresh_artwork()
        if not self._artwork:
            self.report_error(
                "Open an image before saving image-specific defaults."
            )
            return
        save = getattr(self.host, "save_artwork_layout", None)
        if not callable(save):
            self.report_error(
                "The host window cannot save image-specific defaults."
            )
            return
        if not save():
            self.report_error(
                "Could not save defaults for this image; see the log."
            )
            return
        message = (
            f"Saved CMYK defaults and placement for "
            f"{os.path.basename(self._artwork)}."
        )
        self.status.setText(message)
        if self.host is not None and hasattr(self.host, "generator_status"):
            self.host.generator_status(message)

    def _weights(self):
        return {
            "c": self.weight_c.value() / 100.0,
            "m": self.weight_m.value() / 100.0,
            "y": self.weight_y.value() / 100.0,
            "k": self.weight_k.value() / 100.0,
        }

    def _apply_white_paper_gate(self, tones):
        """Remove every ink from source-white pixels when requested."""
        if (
            not self.leave_white_empty.isChecked()
            or "paper_mask" not in tones
        ):
            return tones
        paper_mask = np.asarray(tones["paper_mask"], dtype=bool)
        gated = dict(tones)
        for channel in converter.CHANNELS:
            gated[channel] = np.where(
                paper_mask,
                0.0,
                tones[channel],
            ).astype(np.float32)
        return gated

    def _pen_offsets(self):
        """Per-ink X/Y corrections in paper millimetres."""
        return {
            channel: (
                float(self.offset_spins[channel][0].value()),
                float(self.offset_spins[channel][1].value()),
            )
            for channel in converter.CHANNELS
        }

    def _measured_offsets(self):
        """Measured cross displacement relative to cyan, in millimetres."""
        return {
            channel: (
                float(self.measured_spins[channel][0].value()),
                float(self.measured_spins[channel][1].value()),
            )
            for channel in converter.CHANNELS
        }

    def _apply_measured_offsets(self):
        """Convert measured displacement into the opposite correction."""
        for channel in converter.CHANNELS:
            dx, dy = self._measured_offsets()[channel]
            if channel == converter.CHANNELS[0]:
                dx = dy = 0.0
            self.offset_spins[channel][0].setValue(-dx)
            self.offset_spins[channel][1].setValue(-dy)
        self._refresh_pass_summary()

    def _translate_marks(self, marks, dx, dy):
        if not dx and not dy:
            return marks
        translated = []
        for line in marks:
            registration_center = getattr(
                line,
                "registration_mark_center_mm",
                None,
            )
            shifted = converter.retag_contour(
                line,
                [(x + dx, y + dy) for x, y in line],
                point_transform=lambda point: (
                    point[0] + dx,
                    point[1] + dy,
                ),
            )
            if registration_center is not None:
                # The marker center is the pre-offset reference. The final
                # audit proves that the path contains exactly one offset by
                # adding the declared offset to this center itself.
                shifted.registration_mark_center_mm = tuple(
                    registration_center
                )
            translated.append(shifted)
        return translated

    def apply_auto_settings(self, _checked=False):
        """Fit the Image-options controls to the loaded photo."""
        self._refresh_artwork()
        if not self._artwork:
            self.report_error("Import an image with the Artwork row above first.")
            return
        try:
            values = converter.auto_photo_settings(
                self._artwork,
                pen_width_mm=self.pen_width.value(),
                effective_pitch_mm=(
                    self.pitch.value() * self.scale_pct.value() / 100.0
                ),
                style=self.style.currentData(),
                dot_pitch_mm=self.pitch.value(),
            )
        except Exception as exc:  # noqa: BLE001 - user-facing setup error
            self.report_error(f"Auto settings failed: {exc}")
            return
        self.auto_levels.setChecked(bool(values["auto_levels"]))
        self.saturation.setValue(values["saturation"])
        self.contrast.setValue(values["contrast"])
        self.brightness.setValue(values["brightness"])
        self.gamma.setValue(values["gamma"])
        self.gcr.setValue(values["gcr"])
        if "dot_pitch_mm" in values:
            self.pitch.setValue(values["dot_pitch_mm"])
        if "sharpen" in values:
            self.sharpen.setChecked(bool(values["sharpen"]))
            self.sharpen_amount.setValue(values["sharpen_pct"])
            self.sharpen_radius.setValue(values["sharpen_radius_mm"])
        message = (
            f"Auto: brightness {values['brightness']} %, contrast "
            f"{values['contrast']} %, saturation {values['saturation']} %, "
            f"GCR {values['gcr']} %, gamma {values['gamma']:.2f}"
            + (
                f", sharpen {values['sharpen_pct']:.0f} % at "
                f"{values['sharpen_radius_mm']:.1f} mm"
                if "sharpen_pct" in values
                else ""
            )
            + (
                f"; Dot pitch set to {self.pitch.value():.2f} mm"
                if "dot_pitch_mm" in values
                else f"; Dot pitch left at {self.pitch.value():.2f} mm"
            )
            + f" (Match pen would suggest "
            f"{self.pen_pitch_mm():.2f} mm for the {self.pen_width.value():.2f} "
            f"mm pen at {self.scale_pct.value():.0f} % scale) - tweak gamma "
            "for print lightness, then press Preview."
        )
        self.status.setText(message)
        if self.host is not None:
            self.host.generator_status(message)

    def set_ink_transmittances(self, colors):
        """Use measured ink response for separation and the shared preview."""
        if colors is None:
            normalized = None
        else:
            normalized = {
                str(channel): tuple(float(value) for value in values[:3])
                for channel, values in colors.items()
                if channel in converter.CHANNELS
                and isinstance(values, (list, tuple))
                and len(values) >= 3
            }
            if not normalized:
                normalized = None
        if normalized == self._ink_transmittances:
            return
        self._ink_transmittances = normalized
        self._layers = {}
        self._layer_files = {}
        self._preview_layers = {}
        self._preview_layer_files = {}
        self._layers_key = None
        self._layers_manifest = None
        self._analysis = None
        self._analysis_key = None

    def pen_clearance_mm(self):
        """Minimum on-paper centre-line clearance for the active screen."""
        clearance = max(0.0, self.pen_width.value())
        if self.style.currentData() in (
            "waves",
            "waves_even",
            "waves_fixed",
            "waves_fidelity",
            "waves_zero",
        ):
            clearance += (
                converter.WAVE_FIDELITY_MIN_EDGE_GAP_MM
                if self.style.currentData() == "waves_fidelity"
                else converter.WAVE_MIN_EDGE_GAP_MM
            )
        return clearance

    def pen_pitch_mm(self):
        """Dot pitch that satisfies the active screen's pen clearance."""
        scale = max(0.01, self.scale_pct.value() / 100.0)
        if (
            self.style.currentData() in ("waves_fixed", "waves_fidelity")
            or self._per_row_even_tone_active()
        ):
            minimum_effective = converter.fixed_wave_minimum_pitch_mm(
                self.pen_clearance_mm(),
                tight_lattice=(
                    self.style.currentData() == "waves_fidelity"
                ),
                period_pitches=self.wave_period.value(),
                period_variation=(
                    self.wave_period_variation.value() / 100.0
                ),
                frequency_variation=(
                    converter.WAVE_FREQUENCY_VARIATION
                    if self._variable_wave_frequency_active()
                    else 0.0
                ),
                amplitude_scale=self.dot_size.value() / 100.0,
            )
            source_pitch = minimum_effective / scale
        else:
            source_pitch = self.pen_clearance_mm() / scale
        return max(0.1, min(8.0, math.ceil(source_pitch * 100.0) / 100.0))

    def _update_effective_pitch(self, *_args):
        """Show the on-paper row spacing next to the Dot pitch field."""
        effective = self.pitch.value() * self.scale_pct.value() / 100.0
        clearance = self.pen_clearance_mm()
        if clearance > 0.0:
            ratio = effective / clearance
            relation = (
                "below pen clearance" if ratio < 1.0 else
                "at pen clearance" if ratio < 1.05 else
                "slight gap" if ratio < 1.6 else
                "separated rows" if ratio < 2.6 else
                "wide gaps"
            )
            text = "= %.2f mm on paper (%s)" % (effective, relation)
        else:
            text = "= %.2f mm on paper" % effective
        if (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in ("waves_fixed", "waves_fidelity")
        ):
            base_period = effective * self.wave_period.value()
            variation = self.wave_period_variation.value() / 100.0
            dark_period = base_period / (1.0 + variation * 0.5)
            light_period = base_period / max(
                0.1,
                1.0 - variation * 0.5,
            )
            text += "; period %.2f mm (dark %.2f / light %.2f)" % (
                base_period,
                dark_period,
                light_period,
            )
            required_effective = (
                converter.fixed_wave_minimum_pitch_mm(
                    clearance,
                    tight_lattice=(
                        self.style.currentData() == "waves_fidelity"
                    ),
                    period_pitches=self.wave_period.value(),
                    period_variation=(
                        self.wave_period_variation.value() / 100.0
                    ),
                    frequency_variation=(
                        converter.WAVE_FREQUENCY_VARIATION
                        if self._variable_wave_frequency_active()
                        else 0.0
                    ),
                    amplitude_scale=self.dot_size.value() / 100.0,
                )
            )
            text += "; minimum %.2f mm" % required_effective
        self.effective_pitch_label.setText(text)

    def _update_sharpen_controls(self, *_args):
        """Enable the mask settings only while sharpening is selected."""
        enabled = self.sharpen.isChecked()
        self.sharpen_amount.setEnabled(enabled)
        self.sharpen_radius.setEnabled(enabled)

    def _update_k_only_controls(self, *_args):
        """Enable the neutral-shadow thresholds with the replacement."""
        enabled = self.k_only_shadows.isChecked()
        self.k_only_shadow_threshold.setEnabled(enabled)
        self.k_only_color_tolerance.setEnabled(enabled)

    def match_pen_pitch(self, _checked=False):
        """Set Dot pitch to the active screen's safe pen clearance."""
        self.pitch.setValue(self.pen_pitch_mm())
        effective = (
            self.pitch.value() * self.scale_pct.value() / 100.0
        )
        mode_text = (
            "Wave-safe baseline pitch"
            if self.style.currentData() in ("waves_fixed", "waves_fidelity")
            else "Dot pitch"
        )
        self.status.setText(
            f"{mode_text} {self.pitch.value():.2f} mm gives "
            f"{effective:.2f} mm on-paper clearance for the "
            f"{self.pen_width.value():.2f} mm pen at "
            f"{self.scale_pct.value():.0f} % artwork scale."
        )

    def _registration_crosses(self, channel="c", pen_offset=None):
        """Four small crosses every ink draws, for four-pass alignment."""
        width = self.page_w.value()
        height = self.page_h.value()
        margin = self.margin.value()
        inset = max(2.0, min(margin, 8.0) / 2.0)
        half = max(0.5, min(2.5, inset - 0.4))
        pen_offset = tuple(pen_offset or (0.0, 0.0))
        crosses = []
        for corner, cx, cy in (
            ("NW", inset, inset),
            ("NE", width - inset, inset),
            ("SW", inset, height - inset),
            ("SE", width - inset, height - inset),
        ):
            mark_id = "CORNER-" + corner
            crosses.append(
                converter.RegistrationMarkTrail(
                    [(cx - half, cy), (cx + half, cy)],
                    registration_mark_id=mark_id,
                    registration_mark_arm="horizontal",
                    registration_mark_center_mm=(cx, cy),
                    registration_mark_pen_offset_mm=pen_offset,
                )
            )
            crosses.append(
                converter.RegistrationMarkTrail(
                    [(cx, cy - half), (cx, cy + half)],
                    registration_mark_id=mark_id,
                    registration_mark_arm="vertical",
                    registration_mark_center_mm=(cx, cy),
                    registration_mark_pen_offset_mm=pen_offset,
                )
            )
        return crosses

    def _a_schedule_identity(self, settings):
        """Return one common A-planning identity for the four ink programs."""
        fixed_ink_offsets = self._fixed_ink_offsets_active()
        family = (
            "shared-wave-row-angle"
            if (
                self._wave_spacing_guard_active()
                and str(settings.theta_mode).strip().lower() != "fixed"
            )
            else "fixed-bed-angle"
            if str(settings.theta_mode).strip().lower() == "fixed"
            else "per-contour-rotating-bed"
        )
        payload = {
            "family": family,
            "theta_axis": settings.theta_axis,
            "theta_offset_deg": settings.theta_offset,
            "fixed_bed_angles_deg": (
                dict(converter.WAVE_FIXED_BED_ANGLES_DEG)
                if self.style.currentData() in converter.WAVE_BED_SPREAD_STYLES
                else dict(converter.CMYK_PARKED_OFFSET_ANGLES_DEG)
                if fixed_ink_offsets
                else None
            ),
            "theta_drive_ratio": settings.theta_drive_ratio,
            "theta_tangential_speed_mm_min": (
                settings.theta_tangential_speed_mm_min
            ),
            "theta_max_rate_deg_min": (
                settings.theta_controller_limits.max_rate_deg_min
            ),
            "theta_max_acceleration_deg_s2": (
                settings.theta_controller_limits.max_acceleration_deg_s2
            ),
            "theta_mode": settings.theta_mode,
            "parked_a_rotates_xy": getattr(
                settings,
                "parked_a_rotates_xy",
                True,
            ),
            "theta_resolver": settings.theta_resolver,
            "theta_weight": settings.theta_weight,
            "theta_max_step_deg": settings.theta_max_step_deg,
            "theta_reversal_park_mm": settings.theta_reversal_park_mm,
            "theta_center_hold_diameter_mm": (
                settings.theta_center_hold_diameter_mm
            ),
            "theta_wrap": settings.theta_wrap,
            "round_bias": settings.round_bias,
            "smoothness_factor": settings.smoothness_factor,
            "theta_smooth_window": settings.theta_smooth_window,
            "monotonic_theta": settings.monotonic_theta,
            "contour_order": (
                self.contour_order.currentData()
                if self._wave_row_order_active()
                else "optimized"
            ),
        }
        digest = hashlib.sha256(
            json.dumps(
                payload,
                sort_keys=True,
                separators=(",", ":"),
            ).encode("utf-8")
        ).hexdigest()[:12]
        return "%s-%s" % (family, digest)

    def apply_tab_settings(self, settings):
        """Overrides the host applies to this tab's preview and programs.

        Pen width drives the ink-simulation stroke width and the tone math;
        Path tolerance drives the polar subdivision. The shared page frame
        makes every ink layer (and the preview) recenter on the page centre
        rather than on its own ink coverage, so the four passes overlay at
        any Artwork scale. The host calls this from settings_for_source, so
        preview, analysis and saved files agree.
        """
        scale = float(settings.scale)
        stationary_wave_angles = (
            self.style.currentData() in converter.WAVE_BED_SPREAD_STYLES
        )
        fixed_ink_offsets = self._fixed_ink_offsets_active()
        settings = dataclasses.replace(
            settings,
            tolerance=self.path_tolerance.value(),
            pen_diameter_mm=self.pen_width.value(),
            compensate_pen_width=(
                False
                if fixed_ink_offsets
                or self.style.currentData() in (
                    "waves_even",
                    "waves_fixed",
                    "waves_fidelity",
                )
                else settings.compensate_pen_width
            ),
            theta_mode=(
                "fixed"
                if stationary_wave_angles or fixed_ink_offsets
                else self.theta_mode.value()
            ),
            # Pre-rotate each stationary screen into the parked bed frame.
            # The bed rotation then restores the image position while rotating
            # only the sinusoid direction on paper.
            parked_a_rotates_xy=True,
            theta_offset=(
                0.0
                if stationary_wave_angles or fixed_ink_offsets
                else settings.theta_offset
            ),
            theta_center_hold_diameter_mm=self.center_hold.value(),
            fit_frame_mm=(
                0.0,
                0.0,
                self.page_w.value(),
                self.page_h.value(),
            ),
            frame_center_mm=(
                self.page_w.value() / 2.0 * scale,
                self.page_h.value() / 2.0 * scale,
            ),
        )
        settings = dataclasses.replace(
            settings,
            row_locked_compensation=self._wave_spacing_guard_active(),
            contour_order=(
                self.contour_order.currentData()
                if self._wave_row_order_active()
                else "optimized"
            ),
            a_schedule_identity=self._a_schedule_identity(settings),
            registration_pen_offsets_mm={
                channel: tuple(offset)
                for channel, offset in self._pen_offsets().items()
            },
        )
        return settings

    def artwork_layout_state(self):
        """Return this artwork's complete CMYK recipe for the layout sidecar."""
        return {
            "kind": "cmyk-recipe",
            "version": 1,
            "image_options": {
                "auto_levels": self.auto_levels.isChecked(),
                "saturation_pct": self.saturation.value(),
                "contrast_pct": self.contrast.value(),
                "brightness_pct": self.brightness.value(),
                "sharpen": self.sharpen.isChecked(),
                "sharpen_pct": self.sharpen_amount.value(),
                "sharpen_radius_mm": self.sharpen_radius.value(),
                "gamma": self.gamma.value(),
                "gcr_pct": self.gcr.value(),
                "k_only_shadows": {
                    "enabled": self.k_only_shadows.isChecked(),
                    "shadow_threshold_pct": (
                        self.k_only_shadow_threshold.value()
                    ),
                    "color_tolerance_pct": (
                        self.k_only_color_tolerance.value()
                    ),
                },
                "resolution_px": self.resolution.value(),
                "weights_pct": {
                    "c": self.weight_c.value(),
                    "m": self.weight_m.value(),
                    "y": self.weight_y.value(),
                    "k": self.weight_k.value(),
                },
            },
            "screen": {
                "style": self.style.currentData(),
                "leave_white_empty": self.leave_white_empty.isChecked(),
                "dot_pitch_mm": self.pitch.value(),
                "preserve_wave_pitch": self.preserve_wave_pitch.isChecked(),
                "vary_wave_frequency": self.vary_wave_frequency.isChecked(),
                "wave_period_pitches": self.wave_period.value(),
                "wave_period_variation_pct": (
                    self.wave_period_variation.value()
                ),
                "wave_row_density_pct": (
                    self.wave_row_density.value()
                ),
                "wave_depth_intensity_pct": (
                    self.wave_depth_intensity.value()
                ),
                "contour_order": self.contour_order.currentData(),
                "dot_size_pct": self.dot_size.value(),
                "solid_dots": self.solid_dots.isChecked(),
                "levels": self.levels.value(),
                "overdraw": self.overdraw.value(),
                "pen_width_mm": self.pen_width.value(),
                "path_tolerance_mm": self.path_tolerance.value(),
                "max_marks": self.max_marks.value(),
                "seed": self.seed.value(),
            },
            "kinematics": {
                "theta_mode": self.theta_mode.value(),
                "center_hold_diameter_mm": self.center_hold.value(),
            },
            "pen_offsets_mm": {
                channel: list(self._pen_offsets()[channel])
                for channel in converter.CHANNELS
            },
            "measured_offsets_mm": {
                channel: list(self._measured_offsets()[channel])
                for channel in converter.CHANNELS
            },
            "layers": {
                "preview": {
                    channel: self.preview_boxes[channel].isChecked()
                    for channel in converter.CHANNELS
                },
                "write": {
                    channel: self.write_boxes[channel].isChecked()
                    for channel in converter.CHANNELS
                },
            },
            "calibration": {
                "enabled": self.calibration_mode.isChecked(),
                "sheet_screen": self.calibration_screen.currentData(),
            },
            "page": {
                "width_mm": self.page_w.value(),
                "height_mm": self.page_h.value(),
                "margin_mm": self.margin.value(),
                "artwork_scale_pct": self.scale_pct.value(),
                "registration_marks": self.registration_marks.isChecked(),
            },
        }

    def restore_artwork_layout_state(self, state):
        """Restore a saved CMYK recipe without rebuilding its generated layers."""
        if (
            not isinstance(state, dict)
            or state.get("kind") != "cmyk-recipe"
            or int(state.get("version", 0)) != 1
        ):
            return False
        try:
            image = state["image_options"]
            self.auto_levels.setChecked(bool(image["auto_levels"]))
            self.saturation.setValue(float(image["saturation_pct"]))
            self.contrast.setValue(float(image["contrast_pct"]))
            self.brightness.setValue(float(image["brightness_pct"]))
            self.sharpen.setChecked(bool(image["sharpen"]))
            self.sharpen_amount.setValue(float(image["sharpen_pct"]))
            self.sharpen_radius.setValue(float(image["sharpen_radius_mm"]))
            self.gamma.setValue(float(image["gamma"]))
            self.gcr.setValue(float(image["gcr_pct"]))
            shadow_cleanup = image.get("k_only_shadows", {})
            self.k_only_shadows.setChecked(
                bool(shadow_cleanup.get("enabled", False))
            )
            self.k_only_shadow_threshold.setValue(
                float(shadow_cleanup.get("shadow_threshold_pct", 70.0))
            )
            self.k_only_color_tolerance.setValue(
                float(shadow_cleanup.get("color_tolerance_pct", 12.0))
            )
            self.resolution.setValue(int(image["resolution_px"]))
            weights = image["weights_pct"]
            self.weight_c.setValue(float(weights["c"]))
            self.weight_m.setValue(float(weights["m"]))
            self.weight_y.setValue(float(weights["y"]))
            self.weight_k.setValue(float(weights["k"]))

            screen = state["screen"]
            style_index = self.style.findData(str(screen["style"]))
            if style_index < 0:
                raise ValueError("saved CMYK screen style is unavailable")
            self.style.setCurrentIndex(style_index)
            self.leave_white_empty.setChecked(
                bool(screen.get("leave_white_empty", True))
            )
            self.pitch.setValue(float(screen["dot_pitch_mm"]))
            self.preserve_wave_pitch.setChecked(
                bool(screen["preserve_wave_pitch"])
            )
            self.vary_wave_frequency.setChecked(
                bool(screen["vary_wave_frequency"])
            )
            self.wave_period.setValue(
                float(
                    screen.get(
                        "wave_period_pitches",
                        converter.DEFAULT_WAVE_PERIOD_PITCHES,
                    )
                )
            )
            self.wave_period_variation.setValue(
                float(
                    screen.get(
                        "wave_period_variation_pct",
                        converter.DEFAULT_WAVE_PERIOD_VARIATION * 100.0,
                    )
                )
            )
            self.wave_row_density.setValue(
                float(
                    screen.get(
                        "wave_row_density_pct",
                        converter.DEFAULT_WAVE_FIDELITY_DENSITY_GAIN
                        * 100.0,
                    )
                )
            )
            self.wave_depth_intensity.setValue(
                float(
                    screen.get(
                        "wave_depth_intensity_pct",
                        converter.DEFAULT_WAVE_DEPTH_INTENSITY * 100.0,
                    )
                )
            )
            order_index = self.contour_order.findData(
                str(screen["contour_order"])
            )
            if order_index < 0:
                raise ValueError("saved CMYK row order is unavailable")
            self.contour_order.setCurrentIndex(order_index)
            self.dot_size.setValue(float(screen["dot_size_pct"]))
            self.solid_dots.setChecked(bool(screen["solid_dots"]))
            self.levels.setValue(int(screen["levels"]))
            self.overdraw.setValue(int(screen["overdraw"]))
            self.pen_width.setValue(float(screen["pen_width_mm"]))
            self.path_tolerance.setValue(
                float(screen["path_tolerance_mm"])
            )
            self.max_marks.setValue(int(screen["max_marks"]))
            self.seed.setValue(int(screen["seed"]))

            kinematics = state["kinematics"]
            self.theta_mode.set_value(str(kinematics["theta_mode"]))
            self.center_hold.setValue(
                float(kinematics["center_hold_diameter_mm"])
            )
            for channel in converter.CHANNELS:
                x_mm, y_mm = state["pen_offsets_mm"][channel]
                self.offset_spins[channel][0].setValue(float(x_mm))
                self.offset_spins[channel][1].setValue(float(y_mm))
                x_mm, y_mm = state["measured_offsets_mm"][channel]
                self.measured_spins[channel][0].setValue(float(x_mm))
                self.measured_spins[channel][1].setValue(float(y_mm))
            for channel in converter.CHANNELS:
                self.preview_boxes[channel].setChecked(
                    bool(state["layers"]["preview"][channel])
                )
                self.write_boxes[channel].setChecked(
                    bool(state["layers"]["write"][channel])
                )

            calibration = state["calibration"]
            self.calibration_mode.setChecked(bool(calibration["enabled"]))
            screen_index = self.calibration_screen.findData(
                str(calibration["sheet_screen"])
            )
            if screen_index >= 0:
                self.calibration_screen.setCurrentIndex(screen_index)
            page = state["page"]
            self.page_w.setValue(float(page["width_mm"]))
            self.page_h.setValue(float(page["height_mm"]))
            self.margin.setValue(float(page["margin_mm"]))
            self.scale_pct.setValue(float(page["artwork_scale_pct"]))
            self.registration_marks.setChecked(
                bool(page["registration_marks"])
            )
        except (
            KeyError,
            TypeError,
            ValueError,
            AttributeError,
        ):
            return False
        self._layers = {}
        self._layer_files = {}
        self._preview_layers = {}
        self._preview_layer_files = {}
        self._layers_key = None
        self._analysis = None
        self._analysis_key = None
        self._update_wave_spacing_guard()
        self._refresh_pass_summary()
        return True

    def _effective_settings(self):
        """Host settings with this tab's overrides applied."""
        settings = (
            self.host.settings_for_source(self)
            if self.host is not None and hasattr(self.host, "settings_for_source")
            else converter.Settings()
        )
        return self.apply_tab_settings(settings)

    def _control_key(self):
        settings_key = ""
        if self.host is not None and hasattr(self.host, "settings_for_source"):
            settings_key = repr(self._effective_settings())
        return (
            getattr(self, "_artwork", ""),
            self.page_w.value(),
            self.page_h.value(),
            self.margin.value(),
            self.scale_pct.value(),
            self.registration_marks.isChecked(),
            self.auto_levels.isChecked(),
            self.saturation.value(),
            self.contrast.value(),
            self.brightness.value(),
            self.sharpen.isChecked(),
            self.sharpen_amount.value(),
            self.sharpen_radius.value(),
            self.gamma.value(),
            self.gcr.value(),
            self.k_only_shadows.isChecked(),
            self.k_only_shadow_threshold.value(),
            self.k_only_color_tolerance.value(),
            self.resolution.value(),
            repr(self._ink_transmittances),
            tuple(self._weights().items()),
            self.style.currentData(),
            self.leave_white_empty.isChecked(),
            self.pitch.value(),
            self.wave_period.value(),
            self.wave_period_variation.value(),
            self.wave_row_density.value(),
            self.wave_depth_intensity.value(),
            self._wave_spacing_guard_active(),
            self._variable_wave_frequency_active(),
            self._wave_row_order_active(),
            self.contour_order.currentData(),
            self.dot_size.value(),
            self.solid_dots.isChecked(),
            self.theta_mode.value(),
            self.center_hold.value(),
            tuple(
                (channel,) + self._pen_offsets()[channel]
                for channel in converter.CHANNELS
            ),
            self.pen_width.value(),
            self.path_tolerance.value(),
            self.levels.value(),
            self.overdraw.value(),
            self.max_marks.value(),
            self.seed.value(),
            tuple(
                channel
                for channel in converter.CHANNELS
                if self.write_boxes[channel].isChecked()
            ),
            self.calibration_mode.isChecked(),
            self.calibration_screen.currentData(),
            settings_key,
        )

    def _fixed_ink_offsets_active(self):
        """Whether each ordinary ink uses its own parked bed angle."""
        return (
            self.theta_mode.value() == PARKED_OFFSET_THETA_MODE
            and self.style.currentData()
            not in converter.WAVE_BED_SPREAD_STYLES
        )

    def _bed_motion_label(self):
        if self.style.currentData() in converter.WAVE_BED_SPREAD_STYLES:
            return (
                "XY only with fixed starting bed angles "
                "K 0 / Y 22.5 / C 45 / M 67.5"
            )
        value = self.theta_mode.value()
        if value == PARKED_OFFSET_THETA_MODE:
            return (
                "XY only with additive ink offsets "
                "Y 0 / C 22.5 / K 45 / M 67.5"
            )
        for label, choice in BED_MOTION_CHOICES:
            if choice == value:
                return label
        return str(value)

    def _screen_angles(self):
        if (
            self._fixed_ink_offsets_active()
            and self.style.currentData()
            not in converter.WAVE_BED_SPREAD_STYLES
        ):
            return converter.CMYK_PARKED_OFFSET_ANGLES_DEG
        return converter.wave_screen_angles_for_style(
            self.style.currentData()
        )

    def _preflight_errors(self, results):
        problems = self._wave_output_preflight_errors(results)
        shared_records = {
            channel: record
            for channel, record in results.items()
            if record.get("shared_a_trajectory")
        }
        if shared_records and len(shared_records) != len(results):
            problems.append(
                "Not every ink used the set's shared A trajectory"
            )
        if shared_records:
            identities = {
                str(record.get("a_schedule_identity", ""))
                for record in shared_records.values()
            }
            fingerprints = {
                str(
                    record["shared_a_trajectory"].get(
                        "fingerprint",
                        "",
                    )
                )
                for record in shared_records.values()
            }
            if (
                len(identities) != 1
                or len(fingerprints) != 1
                or not next(iter(identities), "").startswith("shared-a-")
            ):
                problems.append(
                    "CMYK inks do not share one A trajectory identity"
                )
        for channel, record in results.items():
            checks = record.get("checks")
            if not checks:
                continue
            for problem in converter.preflight_problems(checks):
                problems.append(
                    f"{converter.CHANNEL_LABELS[channel][0]}: {problem}"
                )
        return problems

    def _preflight_warnings(self, results):
        warnings = []
        if (
            self._wave_output_block_reason()
            and self.allow_nonuniform_wave_output.isChecked()
        ):
            warnings.append(
                "Wave rows are nonuniform by explicit diagnostic override"
            )
        limited_channels = []
        for channel, record in results.items():
            grid = record.get("wave_baseline_grid") or {}
            scale = grid.get("minimum_clearance_scale")
            if scale is None:
                continue
            if float(scale) < 0.35:
                limited_channels.append(
                    converter.CHANNEL_LABELS[channel][0]
                )
        if limited_channels:
            warnings.append(
                "Wave period/amplitude was locally limited by pen clearance "
                "on %s; increase Dot pitch or reduce Period variation for "
                "stronger row depth"
                % "/".join(limited_channels)
            )
        for channel, record in results.items():
            checks = record.get("checks")
            if not checks:
                continue
            if checks.get("over_tolerance"):
                warnings.append(
                    "%s: %d moves exceed %.3f mm tolerance"
                    % (
                        converter.CHANNEL_LABELS[channel][0],
                        checks["over_tolerance"],
                        checks["tolerance"],
                    )
                )
        return warnings

    def _wave_screen_active(self):
        """Whether the selected screen uses fixed Wave row baselines."""
        return (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in (
                "waves_even",
                "waves_fixed",
                "waves_fidelity",
                "waves_zero",
            )
        )

    def _per_row_even_tone_active(self):
        """Whether equidistant rows are integrating separate tone paths."""
        return (
            not self.calibration_mode.isChecked()
            and self.style.currentData() == "waves_even"
            and self.wave_period_variation.value() > 0.0
        )

    def _wave_output_block_reason(self):
        """Return why final Wave row pitch is not guaranteed, if it is not."""
        if not self._wave_screen_active():
            return ""
        style = self.style.currentData()
        if style == "waves_zero":
            return (
                "legacy diagnostic - raw selected profile can vary row pitch"
            )
        if not self._wave_spacing_guard_active():
            return "OFF - raw compensation may alter the row baselines"
        if (
            style in ("waves_fixed", "waves_fidelity")
            or self._per_row_even_tone_active()
        ):
            effective_pitch = (
                self.pitch.value()
                * self.scale_pct.value()
                / 100.0
            )
            required_pitch = converter.fixed_wave_minimum_pitch_mm(
                self.pen_clearance_mm(),
                tight_lattice=(style == "waves_fidelity"),
                period_pitches=self.wave_period.value(),
                period_variation=(
                    self.wave_period_variation.value() / 100.0
                ),
                frequency_variation=(
                    converter.WAVE_FREQUENCY_VARIATION
                    if self._variable_wave_frequency_active()
                    else 0.0
                ),
                amplitude_scale=self.dot_size.value() / 100.0,
            )
            if effective_pitch < required_pitch - 1e-9:
                return (
                    "effective pitch %.2f mm is below the %.2f mm required "
                    "for the selected Wave period and tonal variation"
                    % (effective_pitch, required_pitch)
                )
        if (
            self.theta_mode.value() != "fixed"
            and self.contour_order.currentData()
            not in ("rows_ascending", "rows_descending")
        ):
            return (
                "raw compensation is row-locked, but Row order must be "
                "Rows ascending or Rows descending to share one A schedule"
            )
        return ""

    def _wave_output_status(self):
        """Return ``(state, explanation)`` for the visible row-pitch contract."""
        if not self._wave_screen_active():
            return (
                "neutral",
                "Not applicable: select a Wave screen to enforce row pitch.",
            )
        reason = self._wave_output_block_reason()
        if not reason:
            shared = (
                " Every row also shares one A schedule."
                if self.theta_mode.value() != "fixed"
                else ""
            )
            if self.style.currentData() == "waves_even":
                detail = (
                    "PASS: all inks keep one paper-frame image and "
                    "equidistant row baselines; shared scene tone drives "
                    "normalized wave amplitude and each row's own local "
                    "frequency. Exact pen clearance damps only conflicts. "
                    "The sinusoid direction "
                    "follows K 0 / Y 22.5 / C 45 / M 67.5 degrees. Bed A "
                    "starts at that angle, then remains parked. Row-lock bed "
                    "compensation is enforced. Base period %.1f x pitch; "
                    "tone variation %.0f %%; depth intensity %.0f %%."
                    % (
                        self.wave_period.value(),
                        self.wave_period_variation.value(),
                        self.wave_depth_intensity.value(),
                    )
                )
            elif self.style.currentData() == "waves_fidelity":
                detail = (
                    "PASS: tone-density gating skips light candidate rows "
                    "on fixed, equally spaced baselines while local scene tone "
                    "tightens dark-region cycles, stretches light cycles, and "
                    "drives absolute wave depth. Adjacent rows nest in "
                    "antiphase. The image stays in one paper frame while "
                    "sinusoid directions follow "
                    "K 0 / Y 22.5 / C 45 / M 67.5 degrees. Bed A starts at "
                    "that angle, then remains parked. Visible wavy gaps vary "
                    "by design; row-lock bed compensation is enforced. "
                    "Base period %.1f x pitch; row density %.0f %%; tone "
                    "variation %.0f %%; depth intensity %.0f %%."
                    % (
                        self.wave_period.value(),
                        self.wave_row_density.value(),
                        self.wave_period_variation.value(),
                        self.wave_depth_intensity.value(),
                    )
                )
            else:
                detail = (
                    "PASS: all inks keep one paper-frame image with fixed, "
                    "equally spaced baselines; sinusoid directions follow "
                    "K 0 / Y 22.5 / C 45 / M 67.5 degrees. Bed A starts at "
                    "that angle, then remains parked. Visible wavy gaps vary "
                    "by design. Each plate's own tone drives amplitude and "
                    "the darkest-row carrier period; bounded row-local warp "
                    "preserves tonal variation, and exact clearance damps "
                    "only local conflicts. Row-lock bed compensation is "
                    "enforced. Base "
                    "period %.1f x pitch; tone variation "
                    "%.0f %%; depth intensity %.0f %%."
                    % (
                        self.wave_period.value(),
                        self.wave_period_variation.value(),
                        self.wave_depth_intensity.value(),
                    )
                )
            return (
                "pass",
                detail + shared,
            )
        if self.allow_nonuniform_wave_output.isChecked():
            return (
                "warning",
                "DIAGNOSTIC OVERRIDE: nonuniform Wave rows may be saved. "
                f"{reason}.",
            )
        return (
            "blocked",
            "WAVE BASELINE INVALID: Save is blocked because "
            f"{reason}. Choose a production Wave mode, enable the spacing "
            "guard, and use Rows ascending or Rows descending for Xθ/Yθ.",
        )

    def _refresh_row_pitch_status(self):
        """Make the Wave spacing contract conspicuous and status-colored."""
        if not hasattr(self, "row_pitch_status"):
            return
        state, text = self._wave_output_status()
        styles = {
            "pass": (
                "color: #166534; background: #dcfce7; "
                "border: 1px solid #86efac; border-radius: 4px; padding: 6px;"
            ),
            "warning": (
                "color: #92400e; background: #fef3c7; "
                "border: 1px solid #fcd34d; border-radius: 4px; padding: 6px;"
            ),
            "blocked": (
                "color: #991b1b; background: #fee2e2; "
                "border: 1px solid #fca5a5; border-radius: 4px; padding: 6px;"
            ),
            "neutral": (
                "color: #475569; background: #f8fafc; "
                "border: 1px solid #cbd5e1; border-radius: 4px; padding: 6px;"
            ),
        }
        self.row_pitch_status.setProperty("feedback_state", state)
        self.row_pitch_status.setStyleSheet(styles[state])
        self.row_pitch_status.setText(text)

    def _wave_output_preflight_errors(self, results):
        """Validate the configured contract and the emitted G-code headers."""
        if not self._wave_screen_active():
            return []
        errors = []
        reason = self._wave_output_block_reason()
        if reason and not self.allow_nonuniform_wave_output.isChecked():
            errors.append("Wave row pitch is not guaranteed: " + reason)
            return errors
        if reason:
            return errors

        settings = self._effective_settings()
        active_profile = bool(settings.bed_compensation_path)
        rotating_bed = settings.theta_mode != "fixed"
        for channel, record in results.items():
            text = str(record.get("gcode", ""))
            if not any(
                line.strip().startswith("M3")
                for line in text.splitlines()
            ):
                continue
            label = converter.CHANNEL_LABELS[channel][0]
            if (
                (
                    self.style.currentData()
                    in ("waves_fixed", "waves_fidelity")
                    or self._per_row_even_tone_active()
                )
                and "Wave fixed baselines" not in text
            ):
                errors.append(
                    f"{label}: final G-code has no fixed-baseline Wave header"
                )
            if active_profile and "row-locked projection" not in text:
                errors.append(
                    f"{label}: final G-code has no row-locked projection header"
                )
            if (
                self.style.currentData() in converter.WAVE_BED_SPREAD_STYLES
                and (
                    "fixed A angle" not in text
                    or "A schedule fixed-bed-angle-" not in text
                )
            ):
                errors.append(
                    f"{label}: final G-code has no fixed starting bed angle"
                )
            if self.style.currentData() in converter.WAVE_BED_SPREAD_STYLES:
                actual_a = [
                    float(value)
                    for value in re.findall(
                        r"^\s*G[01]\b[^\n(]*\bA(-?\d+(?:\.\d+)?)\b",
                        text,
                        flags=re.MULTILINE,
                    )
                ]
                expected_a = (
                    converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
                    * settings.theta_drive_ratio
                )
                if (
                    len(actual_a) != 1
                    or abs(actual_a[0] - expected_a) > 0.01
                ):
                    errors.append(
                        f"{label}: final G-code must set one prescribed "
                        "startup A angle and no later A motion"
                    )
            if rotating_bed and not any(
                marker in text
                for marker in (
                    "shared A trajectory",
                    "shared Wave row angles",
                )
            ):
                errors.append(
                    f"{label}: final G-code has no shared A trajectory header"
                )
        return errors

    def _wave_spacing_guard_active(self):
        """Whether to project compensation onto the Wave row lattice."""
        return (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in (
                "waves_even",
                "waves_fixed",
                "waves_fidelity",
            )
            and self.preserve_wave_pitch.isChecked()
        )

    def _update_wave_spacing_guard(self, _value=None):
        """Keep the guard meaningful for the selected screen style."""
        equal_wave_selected = (
            not self.calibration_mode.isChecked()
            and self.style.currentData() == "waves_even"
        )
        fixed_baseline_selected = (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in ("waves_fixed", "waves_fidelity")
        )
        wave_selected = (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in (
                "waves_even",
                "waves_fixed",
                "waves_fidelity",
                "waves_zero",
            )
        )
        fixed_bed_angles = (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in converter.WAVE_BED_SPREAD_STYLES
        )
        per_row_even_tone = (
            equal_wave_selected
            and self.wave_period_variation.value() > 0.0
        )
        if fixed_bed_angles and self.theta_mode.value() != "fixed":
            self.theta_mode.set_value("fixed")
        self.theta_mode.setEnabled(not fixed_bed_angles)
        self.preserve_wave_pitch.setText(
            "Preserve fixed row baselines (row-lock bed compensation)"
            if fixed_baseline_selected or per_row_even_tone
            else "Preserve exact row pitch (row-lock bed compensation)"
        )
        self.preserve_wave_pitch.setEnabled(
            equal_wave_selected or fixed_baseline_selected
        )
        self.vary_wave_frequency.setEnabled(
            equal_wave_selected or fixed_baseline_selected
        )
        self.wave_period.setEnabled(
            equal_wave_selected or fixed_baseline_selected
        )
        self.wave_period_variation.setEnabled(
            equal_wave_selected or fixed_baseline_selected
        )
        self.wave_depth_intensity.setEnabled(
            equal_wave_selected or fixed_baseline_selected
        )
        self.contour_order.setEnabled(wave_selected)
        nonuniform_wave = bool(self._wave_output_block_reason())
        self.allow_nonuniform_wave_output.setVisible(nonuniform_wave)
        if not nonuniform_wave and self.allow_nonuniform_wave_output.isChecked():
            self.allow_nonuniform_wave_output.setChecked(False)
        self._refresh_row_pitch_status()
        if hasattr(self, "pass_summary"):
            self._refresh_pass_summary()
        self._update_effective_pitch()

    def _variable_wave_frequency_active(self):
        """Whether the production Wave carrier varies frequency."""
        return (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in (
                "waves_even",
                "waves_fixed",
                "waves_fidelity",
            )
            and self.vary_wave_frequency.isChecked()
        )

    def _wave_row_order_active(self):
        """Whether Wave output uses the explicit monotonic source order."""
        return (
            not self.calibration_mode.isChecked()
            and self.style.currentData() in (
                "waves_even",
                "waves_fixed",
                "waves_fidelity",
                "waves_zero",
            )
            and self.contour_order.currentData() != "optimized"
        )

    def _legacy_wave_screen_active(self):
        """Whether the diagnostic tone-varying Wave geometry is selected."""
        return (
            not self.calibration_mode.isChecked()
            and self.style.currentData() == "waves_zero"
        )

    def _summary_text(self, results=None):
        offsets = self._pen_offsets()
        offset_parts = [
            "%s %+.2f/%+.2f"
            % (converter.CHANNEL_LABELS[channel][0], offsets[channel][0], offsets[channel][1])
            for channel in converter.CHANNELS
            if offsets[channel][0] or offsets[channel][1]
        ]
        wave_state, _wave_text = self._wave_output_status()
        wave_reason = self._wave_output_block_reason()
        if wave_state == "pass":
            row_lock_status = "enforced"
        elif wave_state == "warning":
            row_lock_status = "DIAGNOSTIC OVERRIDE - " + wave_reason
        elif wave_state == "blocked":
            row_lock_status = "BLOCKED - " + wave_reason
        else:
            row_lock_status = "not applicable"
        parts = [
            f"page {self.page_w.value():g}x{self.page_h.value():g} mm",
            "frame %.1f,%.1f"
            % (self.page_w.value() / 2.0, self.page_h.value() / 2.0),
            "bed motion %s" % self._bed_motion_label(),
            "center hold %g mm diameter" % self.center_hold.value(),
            "row lock %s"
            % (
                row_lock_status
                + (
                    ", shared A"
                    if wave_state == "pass"
                    and self.theta_mode.value() != "fixed"
                    and self._wave_row_order_active()
                    else ""
                )
            ),
            "K-only shadows %s"
            % (
                "%.0f%% / %.0f%%"
                % (
                    self.k_only_shadow_threshold.value(),
                    self.k_only_color_tolerance.value(),
                )
                if self.k_only_shadows.isChecked()
                else "off"
            ),
            "wave frequency %s"
            % (
                "varied"
                if self._variable_wave_frequency_active()
                else "constant"
            ),
            "row order %s" % self.contour_order.currentText().lower(),
            "crosses %s" % ("on" if self.registration_marks.isChecked() else "off"),
            "pen offsets %s" % (", ".join(offset_parts) if offset_parts else "none"),
        ]
        if results is not None:
            errors = self._preflight_errors(results)
            warnings = self._preflight_warnings(results)
            if errors:
                parts.append("preflight BLOCKED: " + "; ".join(errors))
            elif warnings:
                parts.append("preflight warning: " + "; ".join(warnings))
            else:
                parts.append("preflight OK")
        return " | ".join(parts)

    def _refresh_pass_summary(self):
        self.pass_summary.setText(self._summary_text())
        state, _text = self._wave_output_status()
        colors = {
            "pass": "#166534",
            "warning": "#92400e",
            "blocked": "#991b1b",
            "neutral": "#334155",
        }
        self.pass_summary.setStyleSheet(
            "color: %s;" % colors[state]
        )

    def _preview_channels(self):
        return [
            channel
            for channel in converter.CHANNELS
            if self.preview_boxes[channel].isChecked()
        ]

    def _write_channels(self):
        return [
            channel
            for channel in converter.CHANNELS
            if self.write_boxes[channel].isChecked()
        ]

    def _paper_preview_layers(self):
        """Return the fixed-image paper composition for the live preview."""
        return self._layers

    def _ensure_layers(self):
        self._refresh_artwork()
        key = self._control_key()
        if self._layers_key == key and self._layers:
            return
        if self.calibration_mode.isChecked():
            layers, files, manifest = self._build_calibration_layers()
        else:
            layers, files, manifest = self._build_artwork_layers()
        self._layers = layers
        self._layer_files = files
        self._preview_layers = {}
        self._preview_layer_files = {}
        self._layers_manifest = manifest
        self._layers_key = key

    def _build_artwork_layers(self):
        path = self._artwork
        if not path:
            raise ValueError("Import an image with the Artwork row above first.")
        factor = self.scale_pct.value() / 100.0
        tones, geometry = converter.prepare_image_tones(
            path,
            self.page_w.value(),
            self.page_h.value(),
            margin_mm=self.margin.value(),
            brightness=self.brightness.value(),
            resolution_px=self.resolution.value(),
            saturation=self.saturation.value() / 100.0,
            contrast=self.contrast.value() / 100.0,
            gcr=self.gcr.value() / 100.0,
            weights=self._weights(),
            gamma=self.gamma.value(),
            transmittances=self._ink_transmittances,
            auto_levels=self.auto_levels.isChecked(),
            sharpen_pct=(
                self.sharpen_amount.value()
                if self.sharpen.isChecked()
                else 0.0
            ),
            sharpen_radius_mm=self.sharpen_radius.value() / factor,
            k_only_shadows=self.k_only_shadows.isChecked(),
            k_only_shadow_threshold_pct=(
                self.k_only_shadow_threshold.value()
            ),
            k_only_color_tolerance_pct=(
                self.k_only_color_tolerance.value()
            ),
            k_only_radius_mm=self.pen_width.value() / factor / 2.0,
        )
        tones = self._apply_white_paper_gate(tones)
        width = self.page_w.value()
        height = self.page_h.value()
        stroke = self.pen_width.value()
        style = self.style.currentData()
        angular_wave_rows = style in converter.WAVE_BED_SPREAD_STYLES
        layers = {}
        files = {}
        for index, channel in enumerate(converter.CHANNELS):
            marks = converter.screen_channel(
                tones[channel],
                geometry,
                style=style,
                spacing_mm=self.pitch.value(),
                dot_scale=self.dot_size.value() / 100.0,
                angle_deg=(
                    converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
                    if angular_wave_rows
                    else converter.SCREEN_ANGLES_DEG[channel]
                ),
                seed=(
                    self.seed.value()
                    if angular_wave_rows
                    else self.seed.value() + index
                ),
                max_marks=self.max_marks.value(),
                pen_diameter_mm=self.pen_width.value(),
                levels=self.levels.value(),
                overdraw=self.overdraw.value(),
                solid=self.solid_dots.isChecked(),
                path_tolerance_mm=self.path_tolerance.value() / factor,
                depth_tone=(
                    tones[channel]
                    if style == "waves_fixed"
                    else tones.get("depth")
                ),
                blank_tone=(
                    tones.get("paper_mask")
                    if self.leave_white_empty.isChecked()
                    else None
                ),
                row_clearance_mm=(
                    self.pen_clearance_mm() / factor
                ),
                wave_frequency_variation=(
                    converter.WAVE_FREQUENCY_VARIATION
                    if self._variable_wave_frequency_active()
                    else 0.0
                ),
                wave_period_pitches=self.wave_period.value(),
                wave_period_variation=(
                    self.wave_period_variation.value() / 100.0
                ),
                wave_depth_intensity=(
                    self.wave_depth_intensity.value() / 100.0
                ),
                fidelity_density_gain=(
                    self.wave_row_density.value() / 100.0
                ),
                allow_variable_wave_spacing=(style == "waves_zero"),
                per_row_tone_spacing=(
                    style == "waves_even"
                    and self.wave_period_variation.value() > 0.0
                ),
            )
            # Generator pages are plotted 1:1, so the tab's Artwork scale is
            # applied to the screened marks about the page centre here.
            marks = scale_polylines(marks, factor, width, height)
            if self.registration_marks.isChecked():
                marks = list(marks) + self._registration_crosses(
                    channel,
                    self._pen_offsets()[channel],
                )
            # Absolute paper-space corrections for this pen. Applied after
            # scaling so an offset is not multiplied by Artwork scale, and to
            # the registration crosses as well, so a corrected pen brings its
            # crosses onto the reference.
            dx, dy = self._pen_offsets()[channel]
            marks = self._translate_marks(marks, dx, dy)
            layers[channel] = marks
            document = converter.svg_document(
                {channel: marks}, width, height, stroke, order=[channel]
            )
            files[channel] = str(
                write_svg_document(f"cmyk-{channel}", document)
            )
        return layers, files, None

    def _build_calibration_layers(self):
        width = self.page_w.value()
        height = self.page_h.value()
        screen = self.calibration_screen.currentData()
        if screen == "match":
            style = self.style.currentData()
            screen = (
                style
                if style in ("lines", "rectilinear", "crosshatch")
                else "halftone"
            )
        layers, manifest = build_sheet(
            width,
            height,
            margin_mm=self.margin.value(),
            pitch_mm=self.pitch.value(),
            dot_scale=self.dot_size.value() / 100.0,
            pen_width_mm=self.pen_width.value(),
            solid=self.solid_dots.isChecked(),
            gcr_pct=self.gcr.value(),
            weights=self._weights(),
            gamma=self.gamma.value(),
            overdraw=self.overdraw.value(),
            screen=screen,
            levels=self.levels.value(),
        )
        stroke = self.pen_width.value()
        files = {}
        for channel in converter.CHANNELS:
            document = converter.svg_document(
                {channel: layers[channel]}, width, height, stroke,
                order=[channel],
            )
            files[channel] = str(
                write_svg_document(f"cmyk-calibration-{channel}", document)
            )
        return layers, files, manifest

    def build_svg(self):
        self._ensure_layers()
        visible = self._preview_channels()
        self._preview_visible = list(visible)
        QGuiApplication.setOverrideCursor(QCursor(Qt.WaitCursor))
        try:
            preview_layers = self._paper_preview_layers()
            if preview_layers is not self._layers:
                self._preview_layer_files = {
                    channel: str(
                        write_svg_document(
                            f"cmyk-preview-{channel}",
                            converter.svg_document(
                                {channel: preview_layers[channel]},
                                self.page_w.value(),
                                self.page_h.value(),
                                self.pen_width.value(),
                                order=[channel],
                            ),
                        )
                    )
                    for channel in converter.CHANNELS
                }
                self._preview_layers = preview_layers
            else:
                self._preview_layer_files = dict(self._layer_files)
                self._preview_layers = self._layers
            document = converter.svg_document(
                {
                    channel: preview_layers[channel]
                    for channel in converter.CHANNELS
                },
                self.page_w.value(),
                self.page_h.value(),
                self.pen_width.value(),
                order=list(converter.CHANNELS),
            )
            path = str(write_svg_document(f"{self.NAME}-preview", document))
        finally:
            QGuiApplication.restoreOverrideCursor()
        counts = (
            ", ".join(
                f"{converter.CHANNEL_LABELS[channel]} "
                f"{len(self._layers[channel])}"
                for channel in visible
            )
            if visible
            else "all inks hidden"
        )
        if self.calibration_mode.isChecked():
            self.status.setText(f"Calibration sheet: {counts} marks.")
        else:
            self.status.setText(f"Screened marks: {counts}.")
        if self.host is not None:
            self.host.generator_status(f"CMYK screened: {counts}.")
        return path

    def preview_layers(self):
        """Ordered ``(ink, svg_path)`` pairs for the shared colour preview.

        Called from the preview thread after ``build_svg()`` cached the layers
        on the GUI thread, so this only reads cached state. Every layer is
        returned - including unchecked ones - so the preview checkboxes can
        filter the loaded layers live via ``preview_visible_inks()`` without
        re-screening or re-planning.
        """
        return [
            (
                channel,
                getattr(self, "_preview_layer_files", {}).get(
                    channel,
                    self._layer_files[channel],
                ),
            )
            for channel in converter.CHANNELS
            if channel in self._layer_files
        ]

    def preview_visible_inks(self):
        """Ink keys the Preview checkboxes currently show."""
        return self._preview_channels()

    def _on_preview_layer_toggled(self, _checked=False):
        """Apply a Preview checkbox to the shared preview immediately."""
        notify = getattr(self.host, "update_preview_visibility", None)
        if callable(notify):
            notify()

    def on_preview_finished(self):
        """Keep the fast preview responsive and defer exact G-code planning.

        The four exact per-ink programs can be expensive on dense screens and
        are only required when the operator saves. Starting them automatically
        made a completed preview look permanently busy, so Save starts and
        owns that work instead.
        """
        message = (
            "Preview ready. Exact four-ink programs will be planned when you "
            "save."
        )
        self.cost_label.setText(message)
        self.status.setText(message)
        if self.host is not None and hasattr(self.host, "generator_status"):
            self.host.generator_status(message)

    def start_analysis(self):
        if self._thread is not None:
            return
        if self._analysis is not None and self._analysis_key == self._control_key():
            return
        if getattr(self.host, "preview_thread", None) is not None:
            self.report_error("Finish or cancel the running preview before planning.")
            return
        try:
            self._ensure_layers()
        except Exception as exc:  # noqa: BLE001 - user-facing setup error
            self.report_error(str(exc))
            return
        channels = self._write_channels()
        if not channels:
            self.report_error("Tick at least one ink to write.")
            return
        if self.host is None or not hasattr(self.host, "analyze_program"):
            self.report_error("The host window does not provide program analysis.")
            return
        entries = [(channel, self._layer_files[channel]) for channel in channels]
        settings = self._effective_settings()
        scale = (
            self.host.motion_estimate_scale()
            if hasattr(self.host, "motion_estimate_scale")
            else converter.DEFAULT_MOTION_ESTIMATE_SCALE
        )
        self._analysis_key = self._control_key()
        self._worker = ProgramAnalysisWorker(
            self.host,
            settings,
            scale,
            entries,
            wave_style=self.style.currentData(),
            fixed_ink_offsets=self._fixed_ink_offsets_active(),
        )
        self._thread = QThread(self)
        self._worker.moveToThread(self._thread)
        self._thread.started.connect(self._worker.run)
        self._worker.progress.connect(self._on_progress)
        self._worker.finished.connect(self._on_finished)
        self._worker.failed.connect(self._on_failed)
        self._worker.cancelled.connect(self._on_cancelled)
        self._worker.finished.connect(self._thread.quit)
        self._worker.failed.connect(self._thread.quit)
        self._worker.cancelled.connect(self._thread.quit)
        self._thread.finished.connect(self._worker.deleteLater)
        self._thread.finished.connect(self._thread.deleteLater)
        self._thread.finished.connect(self._on_thread_finished)
        self._set_planning_state(True)
        self.cost_label.setText("Planning the four ink programs...")
        self.status.setText("Planning the four ink programs...")
        self._thread.start()

    def _set_planning_state(self, running):
        self.cancel_button.setEnabled(bool(running))
        self.save_button.setEnabled(not bool(running))
        notify = getattr(self.host, "generator_planning_changed", None)
        if callable(notify):
            notify(self, bool(running))

    def cancel_analysis(self):
        if self._worker is not None:
            self._worker.cancel()
            self.cancel_button.setEnabled(False)
            self.status.setText("Cancelling planning...")

    def analysis_running(self):
        """True while the layer analysis worker is planning programs."""
        return self._thread is not None

    def _on_progress(self, percent, text):
        self.cost_label.setText(f"{text} {percent}%")
        self.status.setText(text)

    def _on_finished(self, results):
        self._analysis = results
        self.cost_label.setText(format_cost_summary(results))
        self.pass_summary.setText(self._summary_text(results))
        summary = ", ".join(
            f"{converter.CHANNEL_LABELS[channel]} {format_seconds(record['seconds'])}"
            for channel, record in results.items()
        )
        message = f"CMYK per-ink plan ready: {summary}."
        self.status.setText(message)
        if self.host is not None:
            self.host.generator_status(message)
            if hasattr(self.host, "log"):
                for channel, record in results.items():
                    motion = (
                        "x_theta %d / y_theta %d"
                        % (record["x_count"], record["y_count"])
                        if record["x_count"] or record["y_count"]
                        else "XY only (bed parked)"
                    )
                    self.host.log.append(
                        "CMYK %s: %d marks, %s, "
                        "draw %.1f mm, estimate %s."
                        % (
                            converter.CHANNEL_LABELS[channel],
                            record["marks"],
                            motion,
                            record["draw_mm"],
                            format_seconds(record["seconds"]),
                        )
                    )
                errors = self._preflight_errors(results)
                warnings = self._preflight_warnings(results)
                if errors:
                    self.host.log.append(
                        "CMYK preflight BLOCKED: " + "; ".join(errors)
                    )
                elif warnings:
                    self.host.log.append(
                        "CMYK preflight warning: " + "; ".join(warnings)
                    )
        if self._pending_save:
            self._pending_save = False
            self._write_files(results)

    def _on_failed(self, message):
        self.report_error(f"Per-ink planning failed: {message}")
        self.cost_label.setText("Per-ink planning failed.")
        self._pending_save = False

    def _on_cancelled(self):
        self.status.setText("Planning cancelled.")
        self.cost_label.setText("Planning cancelled; the last result is kept.")
        self._pending_save = False
        if self.host is not None and hasattr(self.host, "generator_status"):
            self.host.generator_status("CMYK planning cancelled.")

    def _on_thread_finished(self):
        self._thread = None
        self._worker = None
        self._set_planning_state(False)

    def shutdown_background(self):
        """Cancel and join the background planner (window close)."""
        if self._worker is not None:
            self._worker.cancel()
        if self._thread is not None:
            self._thread.quit()
            self._thread.wait(5000)

    def save_all(self, _checked=False):
        del _checked
        wave_errors = self._wave_output_preflight_errors({})
        if wave_errors:
            message = "CMYK preflight blocked save: " + "; ".join(wave_errors)
            self.report_error(message)
            self.cost_label.setText(message)
            self.pass_summary.setText(self._summary_text())
            return
        channels = self._write_channels()
        if not channels:
            self.report_error("Tick at least one ink to write.")
            return
        if self._analysis is None or self._analysis_key != self._control_key():
            self._pending_save = True
            self.status.setText("Planning the four ink programs before save...")
            self.start_analysis()
            return
        self._write_files(self._analysis)

    def _write_files(self, results):
        ordered_channels = [
            channel
            for channel in converter.CHANNELS
            if channel in results
        ]
        entries = [
            (converter.CHANNEL_LABELS[channel].lower(), results[channel]["gcode"])
            for channel in ordered_channels
        ]
        if not entries:
            self.report_error("Nothing to save; preview first.")
            return
        errors = self._preflight_errors(results)
        if errors:
            message = "CMYK preflight blocked save: " + "; ".join(errors)
            self.report_error(message)
            self.cost_label.setText(message)
            self.pass_summary.setText(self._summary_text(results))
            return
        sheet = bool(self.calibration_mode.isChecked())
        registration_audit = (
            None if sheet else self._registration_preflight(results)
        )
        if (
            registration_audit is not None
            and not registration_audit["passed"]
        ):
            message = (
                "CMYK software registration/identity BLOCKED before write: "
                + "; ".join(registration_audit["errors"])
            )
            self.report_error(message)
            self.cost_label.setText(message)
            self.pass_summary.setText(self._summary_text(results))
            return
        stem = ""
        if getattr(self, "_artwork", ""):
            stem = os.path.splitext(os.path.basename(self._artwork))[0]
        base = ""
        if sheet:
            base = f"{stem or 'cmyk'}-calibration.gcode"
        elif stem:
            base = f"{stem}-cmyk.gcode"
        export = getattr(self.host, "export_program_set", None)
        if not callable(export):
            self.report_error("The host window does not provide batch saving.")
            return
        manifest_sources = [
            results[channel].get("job_source")
            for channel in ordered_channels
        ]
        if (
            any(source is not None for source in manifest_sources)
            and "manifest_sources" in inspect.signature(export).parameters
        ):
            written = export(
                entries,
                None,
                base,
                manifest_sources=manifest_sources,
            )
        else:
            written = export(entries, None, base)
        manifest_path = None
        set_manifest_path = None
        overlay_report = None
        overlay_error = ""
        if written and not sheet:
            by_label = dict(
                zip(
                    [label for label, _gcode in entries],
                    written,
                )
            )
            by_channel = {
                channel: by_label[
                    converter.CHANNEL_LABELS[channel].lower()
                ]
                for channel in converter.CHANNELS
                if channel in results
                and converter.CHANNEL_LABELS[channel].lower()
                in by_label
            }
            first = Path(written[0])
            overlay_stem = first.parent / (
                self._set_stem_from_path(first) + "-overlay"
            )
            first_identity = next(
                (
                    record.get("identity", {})
                    for record in results.values()
                    if record.get("identity")
                ),
                {},
            )
            # Only row-locked Wave output embeds "at row angle" in its
            # compensation header. Fixed-offset ordinary screens park the bed
            # at a different angle, but their rows are not a row-locked
            # compensation lattice, so demanding that header makes a valid set
            # fail its post-write audit.
            expected_row_angles = (
                self._screen_angles()
                if self._wave_spacing_guard_active()
                else None
            )
            try:
                overlay_report = converter.write_cmyk_gcode_overlay(
                    by_channel,
                    overlay_stem,
                    self._effective_settings(),
                    expected_pen_offsets_mm=self._pen_offsets(),
                    expected_row_angles=expected_row_angles,
                    expected_frame_center_mm=first_identity.get(
                        "frame_center_mm"
                    ),
                )
            except Exception as exc:  # noqa: BLE001 - files already exist
                overlay_error = str(exc)
                overlay_report = {
                    "passed": False,
                    "errors": [overlay_error],
                    "overlay_png": "",
                    "overlay_json": "",
                }
        if written and sheet and self._layers_manifest is not None:
            manifest_path = self._write_manifest(written[0], entries[0][0])
        elif written:
            set_manifest_path = self._write_set_manifest(
                written,
                results,
                overlay_report,
            )
        if written:
            names = ", ".join(os.path.basename(path) for path in written)
            overlay_text = ""
            if overlay_report is not None:
                if overlay_report.get("passed"):
                    overlay_text = (
                        " Software registration PASS (physical overlay "
                        "test pending); identity/reach PASS: %s."
                        % Path(overlay_report["overlay_png"]).name
                    )
                else:
                    overlay_text = (
                        " Software registration/identity/reach BLOCKED - do "
                        "not print this set: %s."
                        % "; ".join(
                            overlay_report.get(
                                "errors", ["unknown audit error"]
                            )
                        )
                    )
                    if self.host is not None and hasattr(self.host, "log"):
                        self.host.log.append(overlay_text.strip())
            extra = (
                f" Calibration manifest: {manifest_path.name}."
                if manifest_path
                else f" Set manifest: {set_manifest_path.name}."
                if set_manifest_path
                else ""
            )
            if overlay_report is not None and not overlay_report.get(
                "passed",
                False,
            ):
                self.status.setText(
                    f"Save verification FAILED ({names}). Files remain for "
                    f"diagnosis and must not be printed as a CMYK set."
                    f"{extra}{overlay_text}"
                )
            else:
                self.status.setText(
                    f"Saved {len(written)} G-code files ({names}).{extra}"
                    f"{overlay_text}"
                )

    def _registration_preflight(self, results):
        """Audit final emitted geometry before any set file is released."""
        programs = {
            channel: record["gcode"]
            for channel, record in results.items()
        }
        if not programs:
            return {
                "passed": False,
                "errors": ["no programs selected"],
                "identity": {},
                "registration": {
                    "passed": False,
                    "errors": ["no programs selected"],
                    "mark_count": 0,
                    "inks": {},
                },
            }
        settings = self._effective_settings()
        first_identity = next(
            (
                record.get("identity", {})
                for record in results.values()
            ),
            {},
        )
        row_angles = {
            channel: record.get("identity", {}).get("row_angle_deg")
            for channel, record in results.items()
        }
        expected_row_angles = (
            row_angles
            if (
                settings.row_locked_compensation
                and all(value is not None for value in row_angles.values())
            )
            else None
        )
        return converter.audit_cmyk_gcode_set(
            programs,
            settings,
            expected_pen_offsets_mm=self._pen_offsets(),
            expected_row_angles=expected_row_angles,
            expected_frame_center_mm=first_identity.get(
                "frame_center_mm"
            ),
            expected_profile_fingerprint=first_identity.get(
                "profile_fingerprint"
            ),
            expected_reach_radius_mm=settings.machine_reach_radius_mm,
        )

    def _write_manifest(self, first_path, first_label):
        """Write the calibration manifest next to the saved G-code files."""
        first = Path(first_path)
        tail = f"-{first_label}.gcode"
        stem = first.name[: -len(tail)] if first.name.endswith(tail) else first.stem
        path = first.parent / f"{stem}-calibration.json"
        path.write_text(
            json.dumps(self._layers_manifest, indent=2) + "\n",
            encoding="utf-8",
        )
        return path

    @staticmethod
    def _set_stem_from_path(path):
        stem = Path(path).stem
        for channel in converter.CHANNELS:
            suffix = "-" + converter.CHANNEL_LABELS[channel].lower()
            if stem.endswith(suffix):
                return stem[: -len(suffix)]
        return stem

    def _write_set_manifest(self, written, results, overlay_report=None):
        """Record the complete print recipe and output hashes for a set."""
        first = Path(written[0])
        stem = self._set_stem_from_path(first)
        path = first.parent / f"{stem}-set.json"
        channels = [channel for channel in converter.CHANNELS if channel in results]
        settings = self._effective_settings()
        factor = self.scale_pct.value() / 100.0
        weights = self._weights()
        style = self.style.currentData()
        channel_wave_grids = {
            channel: results[channel].get("wave_baseline_grid")
            for channel in converter.CHANNELS
            if channel in results
            and isinstance(
                results[channel].get("wave_baseline_grid"),
                dict,
            )
        }
        final_pitches = sorted(
            float(grid["pitch_mm"])
            for grid in channel_wave_grids.values()
            if grid.get("pitch_mm") is not None
        )
        final_baseline_pitch = (
            final_pitches[len(final_pitches) // 2]
            if final_pitches
            else self.pitch.value() * factor
        )
        final_scales = sorted(
            float(results[channel].get("final_scale", 1.0))
            for channel in converter.CHANNELS
            if channel in results
        )
        final_fit_scale = (
            final_scales[len(final_scales) // 2]
            if final_scales
            else 1.0
        )
        fixed_baseline_mode = style in (
            "waves_even",
            "waves_fixed",
            "waves_fidelity",
        )
        fixed_ink_offsets = self._fixed_ink_offsets_active()
        fixed_bed_angles = (
            dict(converter.WAVE_FIXED_BED_ANGLES_DEG)
            if style in converter.WAVE_BED_SPREAD_STYLES
            else dict(converter.CMYK_PARKED_OFFSET_ANGLES_DEG)
            if fixed_ink_offsets
            else None
        )
        per_row_even_tone = (
            style == "waves_even"
            and self.wave_period_variation.value() > 0.0
        )
        source_value = getattr(self, "_artwork", "")
        if not source_value:
            artwork_path = getattr(self.host, "artwork_path", None)
            if callable(artwork_path):
                source_value = artwork_path() or ""
        source_path = Path(source_value) if source_value else None
        compensation_path = settings.bed_compensation_path
        row_locked = bool(
            compensation_path and self._wave_spacing_guard_active()
        )
        profile_fingerprint = ""
        full_max_correction_mm = None
        if compensation_path:
            try:
                profile = converter.load_bed_compensation(compensation_path)
            except (OSError, ValueError):
                profile = None
            if profile is not None:
                profile_fingerprint = profile.fingerprint
                full_max_correction_mm = profile.max_correction_mm
        compensation_mode = (
            "row_locked_projection"
            if row_locked
            else "raw_unconstrained"
            if compensation_path
            else "none"
        )
        row_lock_records = {
            channel: results[channel]["compensation"]
            for channel in converter.CHANNELS
            if channel in results
            and results[channel].get("compensation", {}).get("mode")
            == "row_locked_projection"
        }
        a_schedule_identity = next(
            (
                record["a_schedule_identity"]
                for record in results.values()
                if record.get("a_schedule_identity")
            ),
            "",
        )
        shared_a_trajectory = next(
            (
                record["shared_a_trajectory"]
                for record in results.values()
                if record.get("shared_a_trajectory")
            ),
            None,
        )
        translation_sample = next(
            iter(row_lock_records.values()), None
        )
        row_pitch_state, row_pitch_message = self._wave_output_status()
        row_pitch_status = {
            "pass": "enforced",
            "warning": "diagnostic_override",
            "blocked": "blocked",
            "neutral": "not_applicable",
        }[row_pitch_state]
        data = {
            "kind": "cmyk-print-set",
            "version": 7,
            "created": datetime.datetime.now().isoformat(timespec="seconds"),
            "source": {
                "file": source_path.name if source_path else "",
                "sha256": (
                    _sha256_file(source_path)
                    if source_path is not None and source_path.is_file()
                    else ""
                ),
            },
            "page": {
                "width_mm": self.page_w.value(),
                "height_mm": self.page_h.value(),
                "margin_mm": self.margin.value(),
            },
            "frame_center_mm": list(
                next(
                    (
                        record["frame_center_mm"]
                        for record in results.values()
                        if record.get("frame_center_mm") is not None
                    ),
                    (
                        self.page_w.value() / 2.0,
                        self.page_h.value() / 2.0,
                    ),
                )
            ),
            "bed_motion": self._bed_motion_label(),
            "bed_motion_mode": self.theta_mode.value(),
            "center_hold_diameter_mm": self.center_hold.value(),
            "theta_mode": settings.theta_mode,
            "row_theta_lock": converter.wave_row_theta_lock_enabled(settings),
            "row_pitch_preflight": {
                "status": row_pitch_status,
                "message": row_pitch_message,
                "diagnostic_override": (
                    self.allow_nonuniform_wave_output.isChecked()
                ),
            },
            "bed_compensation_path": settings.bed_compensation_path,
            "a_schedule_identity": a_schedule_identity,
            "shared_a_trajectory": shared_a_trajectory,
            "a_trajectory_mode": (
                "fixed_per_ink_bed_angles"
                if fixed_bed_angles is not None
                else "shared_paper_x_schedule"
            ),
            "xy_geometry_mode": (
                "shared_paper_frame_bed_rotated_xy"
                if fixed_bed_angles is not None
                else "bed_frame_with_theta"
            ),
            "parked_a_rotates_xy": bool(
                getattr(settings, "parked_a_rotates_xy", True)
            ),
            "fixed_bed_angles_deg": (
                fixed_bed_angles
            ),
            "bed_compensation": {
                "mode": compensation_mode,
                "profile_fingerprint": profile_fingerprint,
                "full_max_correction_mm": full_max_correction_mm,
                "screen_angles_deg": (
                    (
                        dict(converter.WAVE_FIXED_BED_ANGLES_DEG)
                        if style in converter.WAVE_BED_SPREAD_STYLES
                        else dict(converter.CMYK_PARKED_OFFSET_ANGLES_DEG)
                        if fixed_ink_offsets
                        else dict(converter.SCREEN_ANGLES_DEG)
                    )
                    if row_locked
                    else {}
                ),
                "projection": (
                    {
                        "axis": "along-row position",
                        "along_samples": converter.ROW_LOCK_ALONG_SAMPLES,
                        "across_samples": converter.ROW_LOCK_ACROSS_SAMPLES,
                    }
                    if row_locked
                    else None
                ),
                "translation_normalization": (
                    {
                        "mode": "shared_zero_mean",
                        "domain": "compensation_coverage_disk",
                        "radius_mm": translation_sample[
                            "translation_domain_radius_mm"
                        ],
                        "samples_per_axis": translation_sample[
                            "translation_samples_per_axis"
                        ],
                        "common_mean_mm": list(
                            translation_sample["common_translation_mm"]
                        ),
                        "p100_reason": (
                            "The profile fiducial fit already removed common "
                            "registration translation; P100 remains its owner."
                        ),
                    }
                    if translation_sample is not None
                    else None
                ),
                "per_channel_raw_translation_means_mm": {
                    channel: record["raw_translation_means_mm"]
                    for channel, record in row_lock_records.items()
                },
                "per_channel_max_correction_mm": {
                    channel: results[channel]["compensation"][
                        "projected_max_correction_mm"
                    ]
                    for channel in converter.CHANNELS
                    if channel in results
                    and results[channel].get("compensation", {}).get("mode")
                    == "row_locked_projection"
                },
            },
            "program_identity": {
                channel: record.get(
                    "identity",
                    converter.gcode_program_identity(
                        str(record.get("gcode", ""))
                    ),
                )
                for channel, record in results.items()
            },
            "overlay_audit": overlay_report,
            "registration_audit": (
                overlay_report.get("registration")
                if overlay_report is not None
                else None
            ),
            "software_registration_passed": (
                bool(
                    overlay_report.get("registration_passed", False)
                )
                if overlay_report is not None
                else False
            ),
            "physical_overlay": "pending physical four-pen test",
            "registration_crosses": self.registration_marks.isChecked(),
            "pen_offsets_mm": {
                channel: list(self._pen_offsets()[channel])
                for channel in converter.CHANNELS
            },
            "screen": {
                "style": style,
                "style_label": self.style.currentText(),
                "crosshatch_connector_max_pitches": (
                    converter.CROSSHATCH_CONNECT_MAX_PITCHES
                    if style == "crosshatch"
                    else None
                ),
                "crosshatch_connector_min_savings_pct": (
                    converter.CROSSHATCH_CONNECT_MIN_REDUCTION * 100.0
                    if style == "crosshatch"
                    else None
                ),
                "leave_white_empty": self.leave_white_empty.isChecked(),
                "dot_pitch_mm": self.pitch.value(),
                "artwork_scale_pct": self.scale_pct.value(),
                "effective_pitch_mm": (
                    final_baseline_pitch
                    if fixed_baseline_mode
                    else self.pitch.value() * factor
                ),
                "tab_effective_pitch_before_fit_mm": (
                    self.pitch.value() * factor
                ),
                "final_baseline_pitch_mm": final_baseline_pitch,
                "final_fit_scale": final_fit_scale,
                "row_layout": (
                    "fixed_baselines_tone_density"
                    if style == "waves_fidelity"
                    else
                    "fixed_baselines_variable_instantaneous_gaps"
                    if style == "waves_fixed"
                    else "per_row_tone_baselines_variable_instantaneous_gaps"
                    if per_row_even_tone
                    else "translated_rows_constant_instantaneous_gaps"
                    if style == "waves_even"
                    else "not_applicable"
                ),
                "preserve_exact_row_pitch": (
                    style == "waves_even"
                    and not per_row_even_tone
                    and self._wave_spacing_guard_active()
                ),
                "preserve_fixed_row_baselines": (
                    (fixed_baseline_mode or per_row_even_tone)
                    and self._wave_spacing_guard_active()
                ),
                "wave_frequency_mode": (
                    "darkest_row_carrier_with_bounded_row_warp"
                    if style == "waves_fixed"
                    else "row_phase_scene_tone"
                    if style == "waves_fidelity"
                    else "per_row_tone_frequency"
                    if per_row_even_tone
                    else "shared_phase_modulated"
                    if self._variable_wave_frequency_active()
                    else "constant"
                ),
                "wave_frequency_variation_pct": (
                    converter.WAVE_FREQUENCY_VARIATION * 100.0
                    if self._variable_wave_frequency_active()
                    else 0.0
                ),
                "wave_period_pitches": self.wave_period.value(),
                "wave_period_variation_pct": (
                    self.wave_period_variation.value()
                ),
                "wave_depth_intensity_pct": (
                    self.wave_depth_intensity.value()
                ),
                "wave_row_density_pct": (
                    self.wave_row_density.value()
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_density_mode": (
                    "shared_scene_tone_with_channel_duty_guard"
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_channel_duty_full_ratio": (
                    converter.WAVE_FIDELITY_CHANNEL_DUTY_FULL_RATIO
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_lattice_min_edge_gap_mm": (
                    converter.WAVE_FIDELITY_MIN_EDGE_GAP_MM
                    if style == "waves_fidelity"
                    else converter.WAVE_MIN_EDGE_GAP_MM
                    if style in converter.WAVE_BED_SPREAD_STYLES
                    else None
                ),
                "wave_tight_lattice": style == "waves_fidelity",
                "wave_amplitude_mode": (
                    "absolute_scene_tone_with_local_contrast_spikes"
                    if style == "waves_fidelity"
                    else "per_ink_tone_depth_with_bounded_phase"
                    if style == "waves_fixed"
                    else "smoothed_row_depth"
                    if style in ("waves", "waves_zero")
                    else "normalized_per_row_tone_with_clearance"
                    if per_row_even_tone
                    else "translated_shared_carrier"
                    if style == "waves_even"
                    else "not_applicable"
                ),
                "wave_contrast_spike_gain": (
                    converter.WAVE_FIDELITY_CONTRAST_GAIN
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_amplitude_at_source_white": (
                    0.0
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_contrast_row_stride": (
                    2 if style == "waves_fidelity" else None
                ),
                "wave_contrast_row_thinning_threshold": (
                    converter.WAVE_FIDELITY_CONTRAST_CONTINUITY_THRESHOLD
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_fidelity_carrier_scale": (
                    converter.WAVE_FIDELITY_CARRIER_SCALE
                    if style == "waves_fidelity"
                    else None
                ),
                "wave_fixed_phase_window_wavelengths": (
                    converter.WAVE_FIXED_ROW_PHASE_WINDOW_WAVELENGTHS
                    if style == "waves_fixed"
                    else None
                ),
                "wave_fixed_phase_limit_rad": (
                    converter.WAVE_FIXED_ROW_PHASE_LIMIT_RAD
                    if style == "waves_fixed"
                    else None
                ),
                "wave_clearance_damping": (
                    "localized_offset_aware_column_scaling"
                    if style == "waves_fixed" or per_row_even_tone
                    else None
                ),
                "base_wave_period_mm": (
                    final_baseline_pitch * self.wave_period.value()
                ),
                "contour_order": (
                    self.contour_order.currentData()
                    if self._wave_row_order_active()
                    else "optimized"
                ),
                "pen_width_mm": self.pen_width.value(),
                "dot_size_pct": self.dot_size.value(),
                "path_tolerance_mm": self.path_tolerance.value(),
                "minimum_centerline_clearance_mm": (
                    converter.WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM
                    if style == "waves_fidelity"
                    else self.pen_width.value()
                    + converter.WAVE_MIN_EDGE_GAP_MM
                    if style in converter.WAVE_BED_SPREAD_STYLES
                    else 0.0
                ),
                "wave_clearance_mode": (
                    "centerline_nonintersection"
                    if style == "waves_fidelity"
                    else "pen_plus_edge"
                    if style in converter.WAVE_BED_SPREAD_STYLES
                    else "not_applicable"
                ),
                "centerline_contact_policy": (
                    "tangent_allowed_crossing_forbidden"
                    if style == "waves_fidelity"
                    else None
                ),
                "levels": self.levels.value(),
                "overdraw": self.overdraw.value(),
                "solid_dots": self.solid_dots.isChecked(),
                "seed": self.seed.value(),
                "max_marks": self.max_marks.value(),
                "screen_angles_deg": (
                    dict(converter.WAVE_FIXED_BED_ANGLES_DEG)
                    if style in converter.WAVE_BED_SPREAD_STYLES
                    else dict(converter.CMYK_PARKED_OFFSET_ANGLES_DEG)
                    if fixed_ink_offsets
                    else dict(converter.SCREEN_ANGLES_DEG)
                ),
                "wave_row_lattice_mode": (
                    "paper_frame_per_ink_tone_rows_rotated_by_parked_a"
                    if style == "waves_fixed"
                    else "paper_frame_per_row_tone_rows_rotated_by_parked_a"
                    if per_row_even_tone
                    else "paper_frame_equidistant_rows_rotated_by_parked_a"
                    if style == "waves_even"
                    else "paper_frame_tone_density_rows_rotated_by_parked_a"
                    if style == "waves_fidelity"
                    else "per_ink_screen_angles_rotated_by_parked_a"
                    if fixed_ink_offsets
                    else "per_ink_screen_angles"
                ),
                "fixed_bed_angles_deg": (
                    fixed_bed_angles
                ),
                "wave_phase_mode": {
                    "waves": "bounded_row_depth",
                    "waves_even": (
                        "per_row_tone_variable_period_with_clearance"
                        if per_row_even_tone
                        else "identical_translated_rows"
                    ),
                    "waves_fixed": (
                        "darkest_row_carrier_with_bounded_per_row_warp"
                    ),
                    "waves_fidelity": (
                        "per_row_scene_tone_variable_period_noncrossing_density"
                    ),
                    "waves_zero": "shared_zero_anchored",
                }.get(style),
            },
            "wave_baseline_grid": (
                {
                    "mode": (
                        "fixed_baselines"
                        if (
                            style in ("waves_fixed", "waves_fidelity")
                            or per_row_even_tone
                        )
                        else "constant_baselines"
                    ),
                    "pitch_mm": final_baseline_pitch,
                    "tab_effective_pitch_before_fit_mm": (
                        self.pitch.value() * factor
                    ),
                    "final_fit_scale": final_fit_scale,
                    "instantaneous_gap_semantics": (
                        "varies_by_design_with_tone_density"
                        if style == "waves_fidelity"
                        else "varies_by_design"
                        if style == "waves_fixed" or per_row_even_tone
                        else "constant"
                    ),
                    "per_channel": {
                        channel: dict(grid)
                        for channel, grid in channel_wave_grids.items()
                    },
                }
                if fixed_baseline_mode
                else None
            ),
            "ink_processing": {
                "auto_levels": self.auto_levels.isChecked(),
                "saturation_pct": self.saturation.value(),
                "contrast_pct": self.contrast.value(),
                "brightness_pct": self.brightness.value(),
                "gamma": self.gamma.value(),
                "gcr_pct": self.gcr.value(),
                "k_only_shadows": {
                    "enabled": self.k_only_shadows.isChecked(),
                    "shadow_threshold_pct": (
                        self.k_only_shadow_threshold.value()
                    ),
                    "color_tolerance_pct": (
                        self.k_only_color_tolerance.value()
                    ),
                    "radius_mm": self.pen_width.value() / factor / 2.0,
                },
                "resolution_px": self.resolution.value(),
                "weights": weights,
                "sharpening": {
                    "enabled": self.sharpen.isChecked(),
                    "amount_pct": self.sharpen_amount.value(),
                    "radius_mm": self.sharpen_radius.value(),
                },
            },
            "notes": (
                "Pen offsets apply to artwork programs and the preview only; "
                "the calibration sheet keeps its geometric layout."
            ),
            "files": {
                channel: Path(path_value).name
                for channel, path_value in zip(channels, written)
            },
            "file_sha256": {
                channel: _sha256_file(Path(path_value))
                for channel, path_value in zip(channels, written)
                if Path(path_value).is_file()
            },
            "preflight": {
                channel: results[channel].get("checks")
                for channel in channels
            },
        }
        path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
        return path


def _sha256_file(path):
    digest = hashlib.sha256()
    with Path(path).open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def create_tab(host):
    return CmykTab(host)
