"""Geometry regressions for the fixed-baseline Variable-depth Wave screens.

These tests exercise ``converter_core.cmyk.screen_channel`` through the
production ``waves_fixed`` path and verify the invariants the screen must
hold: it builds at the owner's saved recipe, the emitted rows are genuinely
sinusoidal across their interior, depth intensity changes the geometry
materially, the shared-phase amplitude envelope keeps adjacent rows clear,
and rendered ink coverage is at least monotone with tone.
"""

import math
import sys
import unittest
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter
from converter_core.cmyk import screen_channel
from converter_core.wave_rows import (
    WAVE_CLEARANCE_SAFETY_MARGIN_MM,
    WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
    WAVE_FIDELITY_CELL_PITCHES,
    WAVE_FIDELITY_CELL_SMOOTHING_CELLS,
    WAVE_FIDELITY_MIN_EDGE_GAP_MM,
    WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
    WAVE_MIN_EDGE_GAP_MM,
    _bound_fixed_baseline_amplitudes,
    _clearance_limited_wave_amplitude,
    _fidelity_channel_duty_scale,
    _fill_short_density_gaps,
    _interior_run_segments,
    _ordered_density_thresholds,
    _polyline_pair_is_clear,
    _polyline_segments,
    _upper_polyline_stays_above,
)


def geometry(width_mm, height_mm, pixels):
    """Return a page-millimetre geometry for a square tone array."""
    return {
        "off_x": 0.0,
        "off_y": 0.0,
        "width_mm": width_mm,
        "height_mm": height_mm,
        "pixels_w": pixels,
        "pixels_h": pixels,
    }


def screen(
    tone,
    geometry,
    spacing_mm=2.2,
    pen_mm=0.9,
    period=4.0,
    period_variation=0.4,
    depth_intensity=1.0,
    angle_deg=0.0,
    style="waves_fixed",
    depth_tone=None,
    blank_tone=None,
    density_gain=1.0,
    edge_gap_mm=WAVE_MIN_EDGE_GAP_MM,
    per_row_tone_spacing=False,
):
    """Screen a tone array through a production fixed-baseline path."""
    return screen_channel(
        tone,
        geometry,
        style=style,
        spacing_mm=spacing_mm,
        dot_scale=1.0,
        angle_deg=angle_deg,
        seed=7,
        pen_diameter_mm=pen_mm,
        levels=8,
        overdraw=1,
        solid=False,
        path_tolerance_mm=0.05,
        depth_tone=tone if depth_tone is None else depth_tone,
        blank_tone=blank_tone,
        row_clearance_mm=pen_mm + edge_gap_mm,
        wave_period_pitches=period,
        wave_period_variation=period_variation,
        wave_depth_intensity=depth_intensity,
        fidelity_density_gain=density_gain,
        per_row_tone_spacing=per_row_tone_spacing,
    )


def row_residual(marks):
    """Return per-row ``(row_index, along, across_residual)`` tuples.

    ``across_residual`` is the fitted-linear residual in the screen frame,
    which is the sine displacement that carries the wave shape.
    """
    groups = {}
    for mark in marks:
        index = getattr(mark, "wave_row_index", None)
        if index is None:
            continue
        groups.setdefault(int(index), []).extend(mark)
    result = []
    for index, points in groups.items():
        if len(points) < 8:
            continue
        values = np.asarray(points, dtype=np.float64)
        along = values[:, 0]
        across = values[:, 1]
        slope, intercept = np.polyfit(along, across, 1)
        residual = across - (slope * along + intercept)
        result.append((index, along, residual))
    result.sort(key=lambda item: item[0])
    return result


def amplitude_peak_to_peak(residual):
    if len(residual) < 3:
        return 0.0
    return float(
        np.percentile(residual, 98.0) - np.percentile(residual, 2.0)
    )


def flat_span_fraction(along, residual, threshold_mm=0.05):
    if len(along) < 8:
        return 1.0
    edges = np.linspace(along[0], along[-1], 21)
    flat = 0.0
    for low, high in zip(edges, edges[1:]):
        mask = (along >= low) & (along <= high)
        if np.count_nonzero(mask) < 2:
            continue
        span = float(
            np.percentile(residual[mask], 98.0)
            - np.percentile(residual[mask], 2.0)
        )
        if span < threshold_mm:
            flat += high - low
    return flat / max(float(along[-1] - along[0]), 1e-12)


def raster_coverage(marks, geometry, pen_mm, size=256):
    image = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(image)
    scale = size / float(geometry["width_mm"])
    width = max(1, int(round(pen_mm * scale)))
    for mark in marks:
        if len(mark) < 2:
            continue
        draw.line(
            [(p[0] * scale, p[1] * scale) for p in mark],
            fill=255,
            width=width,
        )
    return np.asarray(image, dtype=np.float32) / 255.0


class FixedBaselineBuildTests(unittest.TestCase):
    def test_builds_at_saved_recipe_without_clearance_error(self):
        size = 64
        tone = np.full((size, size), 0.45, dtype=np.float32)
        marks = screen(tone, geometry(60.0, 60.0, size))
        self.assertTrue(len(marks) > 0)
        self.assertTrue(
            all(getattr(mark, "wave_row_index", None) is not None for mark in marks)
        )

    def test_mid_tone_rows_are_wavy_across_interior(self):
        size = 64
        yy, _xx = np.mgrid[0:size, 0:size]
        tone = (0.35 + 0.30 * yy / size).astype(np.float32)
        marks = screen(tone, geometry(60.0, 60.0, size))
        rows = row_residual(marks)
        self.assertTrue(len(rows) >= 3, "expected several wave rows")
        amplitudes = []
        flats = []
        for _index, along, residual in rows:
            amplitudes.append(amplitude_peak_to_peak(residual))
            flats.append(flat_span_fraction(along, residual))
        self.assertGreater(float(np.median(amplitudes)), 0.1)
        self.assertLess(float(np.median(flats)), 0.7)

    def test_zero_tone_white_region_emits_no_sinusoid_marks(self):
        size = 80
        tone = np.zeros((size, size), dtype=np.float32)
        tone[:, size // 2:] = 0.6
        blank_tone = np.zeros_like(tone)
        blank_tone[:, : size // 2] = 1.0
        marks = screen(
            tone,
            geometry(80.0, 80.0, size),
            spacing_mm=4.0,
            pen_mm=0.8,
            period=2.0,
            period_variation=0.4,
            depth_intensity=1.0,
            blank_tone=blank_tone,
        )
        self.assertTrue(marks)
        self.assertTrue(
            all(
                x_value >= 40.0 - 1e-6
                for mark in marks
                for x_value, _y_value in mark
            ),
            "zero-tone white paper must stay outside every Wave stroke",
        )

    def test_depth_intensity_changes_geometry_materially(self):
        # A narrow mid-tone field is exactly where the bounded depth-intensity
        # curve is supposed to be decisive: neutral keeps the soft 0.45..0.55
        # structure, while high intensity stretches it toward 0 and 1.
        size = 72
        yy, xx = np.mgrid[0:size, 0:size]
        tone = (
            0.50
            + 0.05 * np.sin(2.0 * math.pi * xx / size)
            + 0.05 * np.sin(2.0 * math.pi * yy / size)
        ).astype(np.float32)
        tone = np.clip(tone, 0.0, 1.0)
        neutral = row_residual(
            screen(tone, geometry(60.0, 60.0, size), depth_intensity=1.0)
        )
        high = row_residual(
            screen(tone, geometry(60.0, 60.0, size), depth_intensity=3.0)
        )
        self.assertTrue(neutral and high)

        def rms(row):
            return float(np.sqrt(np.mean(row[2] ** 2)))

        neutral_rms = float(np.median([rms(row) for row in neutral]))
        high_rms = float(np.median([rms(row) for row in high]))
        ratio = high_rms / max(neutral_rms, 1e-12)
        # The bounded depth-intensity curve must be decisive. On the real
        # portrait it deepens the displacement; on a smooth synthetic gradient
        # the same contrast stretch can reduce the *median* RMS because the
        # shared-phase envelope re-ramps the field. The invariant is that the
        # control changes the geometry materially, not the sign of the change.
        self.assertTrue(
            ratio >= 1.1 or ratio <= 0.9,
            "depth intensity must materially change the wave displacement",
        )


class FixedBaselineProjectionTests(unittest.TestCase):
    def test_bound_amplitudes_respects_maximum_step_and_lower_bound(self):
        requested = [0.0, 1.0, 0.2, 0.9, 0.1]
        maximum_step = 0.4
        bounded = _bound_fixed_baseline_amplitudes(requested, maximum_step)
        for index in range(len(bounded)):
            self.assertGreaterEqual(bounded[index], requested[index] - 1e-12)
        for first, second in zip(bounded, bounded[1:]):
            self.assertLessEqual(abs(first - second), maximum_step + 1e-9)

    def test_clearance_limited_amplitude_is_never_larger_than_request(self):
        limited = _clearance_limited_wave_amplitude(
            2.0,
            2.2,
            1.172,
            2.2 - 1.172,
            2.0 * math.pi / (2.2 * 2.0),
        )
        self.assertGreater(limited, 0.0)
        self.assertLessEqual(limited, 2.0 + 1e-9)

    def test_tight_rows_allow_tangent_contact_but_reject_crossing(self):
        upper = [
            ((0.0, 0.0), (1.0, 0.5)),
            ((1.0, 0.5), (2.0, 0.0)),
        ]
        touching_lower = [
            ((0.0, 1.0), (1.0, 0.5)),
            ((1.0, 0.5), (2.0, 1.0)),
        ]
        crossing_lower = [
            ((0.0, 1.0), (1.0, 0.3)),
            ((1.0, 0.3), (2.0, 1.0)),
        ]
        self.assertTrue(
            _upper_polyline_stays_above(touching_lower, upper)
        )
        self.assertFalse(
            _upper_polyline_stays_above(crossing_lower, upper)
        )


class FixedBaselineCoverageTests(unittest.TestCase):
    def test_adjacent_full_tone_rows_share_phase_and_keep_clearance(self):
        size = 96
        tone = np.ones((size, size), dtype=np.float32)
        marks = screen(
            tone,
            geometry(96.0, 96.0, size),
            spacing_mm=4.0,
            pen_mm=0.8,
            period=2.0,
            period_variation=0.4,
            depth_intensity=1.0,
        )
        rows = [list(row) for row in marks]
        self.assertGreaterEqual(len(rows), 2)
        first, second = rows[0], rows[1]
        self.assertEqual(len(first), len(second))
        first_base = marks[0].wave_baseline_mm[1]
        second_base = marks[1].wave_baseline_mm[1]
        first_offsets = np.asarray([y - first_base for _x, y in first])
        second_offsets = np.asarray([y - second_base for _x, y in second])
        active = np.abs(first_offsets) >= 0.05
        self.assertGreaterEqual(np.count_nonzero(active), 8)
        residual = np.abs(first_offsets[active] - second_offsets[active])
        self.assertLess(float(np.median(residual)), 1e-6)
        self.assertTrue(
            np.all(np.sign(first_offsets[active]) == np.sign(second_offsets[active])),
            "equal-tone adjacent rows must translate together so dark tone "
            "retains its amplitude",
        )

    def test_even_rows_share_tone_driven_period_and_amplitude(self):
        size = 192
        width_mm = 144.0
        height_mm = 40.0
        yy, xx = np.mgrid[0:size, 0:size]
        x_mm = xx / (size - 1) * width_mm
        base_tone = np.where(
            x_mm < 48.0,
            0.15,
            np.where(
                x_mm < 96.0,
                0.50,
                0.85,
            ),
        )
        row_tone = 0.16 * np.sin(2.0 * np.pi * yy / 9.0)
        depth = np.clip(base_tone + row_tone, 0.0, 1.0).astype(
            np.float32
        )
        marks = screen(
            np.ones((size, size), dtype=np.float32),
            geometry(width_mm, height_mm, size),
            spacing_mm=1.43,
            pen_mm=0.95,
            period=2.0,
            period_variation=1.0,
            depth_intensity=1.0,
            style="waves_even",
            depth_tone=depth,
            per_row_tone_spacing=True,
        )
        rows = row_residual(marks)
        self.assertGreaterEqual(len(rows), 20)

        def region_metrics(row, minimum_x, maximum_x):
            _index, along, residual = row
            selected = (along >= minimum_x) & (along <= maximum_x)
            selected_along = along[selected]
            selected_residual = residual[selected]
            signs = np.signbit(selected_residual)
            crossings = np.count_nonzero(signs[1:] != signs[:-1])
            return (
                amplitude_peak_to_peak(selected_residual),
                crossings,
            )

        light = [region_metrics(row, 2.0, 46.0) for row in rows]
        dark = [region_metrics(row, 98.0, 142.0) for row in rows]
        light_amplitude = float(np.median([item[0] for item in light]))
        dark_amplitude = float(np.median([item[0] for item in dark]))
        light_cycles = float(np.median([item[1] for item in light]))
        dark_cycles = float(np.median([item[1] for item in dark]))
        self.assertGreater(dark_amplitude, light_amplitude * 3.0)
        self.assertGreater(dark_cycles, light_cycles + 4.0)
        self.assertGreaterEqual(
            max(item[1] for item in dark) - min(item[1] for item in dark),
            2.0,
            "vertically varying tone must give different rows different "
            "periods",
        )
        self.assertGreater(
            max(item[0] for item in dark) - min(item[0] for item in dark),
            0.005,
            "vertically varying tone must give different rows different "
            "amplitudes",
        )

        sample_along = rows[0][1]
        sample_values = []
        for _index, along, residual in rows:
            sample_values.append(
                np.interp(sample_along, along, residual)
            )
        self.assertGreater(
            max(
                float(np.max(np.abs(values - sample_values[0])))
                for values in sample_values[1:]
            ),
            1e-3,
            "each equidistant baseline row must have its own tone response",
        )
        baselines = sorted(
            mark.wave_baseline_mm[1]
            for mark in marks
            if getattr(mark, "wave_baseline_mm", None) is not None
        )
        unique_baselines = sorted(set(round(value, 9) for value in baselines))
        self.assertTrue(
            all(
                abs(second - first - 1.43) < 1e-6
                for first, second in zip(
                    unique_baselines,
                    unique_baselines[1:],
                )
            )
        )
        ordered_rows = sorted(
            marks,
            key=lambda mark: mark.wave_baseline_mm[1],
        )
        for first, second in zip(ordered_rows, ordered_rows[1:]):
            self.assertTrue(
                _polyline_pair_is_clear(
                    _polyline_segments(first),
                    _polyline_segments(second),
                    1.20,
                )
            )

    def test_dark_region_draws_more_ink_than_light_region(self):
        size = 80
        tone = np.zeros((size, size), dtype=np.float32)
        tone[:, : size // 2] = 0.15  # light half
        tone[:, size // 2 :] = 0.85  # dark half
        geometry_value = geometry(80.0, 80.0, size)
        marks = screen(tone, geometry_value, spacing_mm=2.2)
        coverage = raster_coverage(marks, geometry_value, 0.9)
        half = coverage.shape[1] // 2
        light = float(coverage[:, :half].mean())
        dark = float(coverage[:, half:].mean())
        self.assertGreater(
            dark,
            light,
            "dark tone must lay down more ink than light tone",
        )
        flat = 0.9 / 2.2
        self.assertGreater(
            dark,
            flat,
            "dark region should exceed the flat-line coverage floor",
        )

    def test_vertical_tone_changes_local_cycle_density_at_live_pitch(self):
        size = 128
        yy, _xx = np.mgrid[0:size, 0:size]
        coverage = np.ones((size, size), dtype=np.float32)
        depth = (0.1 + 0.8 * yy / (size - 1)).astype(np.float32)
        marks = screen(
            coverage,
            geometry(128.0, 128.0, size),
            spacing_mm=2.2,
            pen_mm=0.95,
            period=2.0,
            period_variation=1.0,
            depth_intensity=2.0,
            depth_tone=depth,
        )
        ordered = sorted(marks, key=lambda mark: mark.wave_row_index)
        self.assertTrue(len(ordered) > 20)

        def crossings(row):
            baseline = row.wave_baseline_mm[1]
            signs = [
                1 if y_value >= baseline else -1
                for _x, y_value in row
            ]
            return sum(
                first != second
                for first, second in zip(signs, signs[1:])
            )

        light = ordered[: max(1, len(ordered) // 4)]
        dark = ordered[-max(1, len(ordered) // 4):]
        light_cycles = float(np.median([crossings(row) for row in light]))
        dark_cycles = float(np.median([crossings(row) for row in dark]))
        self.assertGreater(
            dark_cycles,
            light_cycles + 4.0,
            "local row tone must change cycle density, not only amplitude",
        )

    def test_dark_half_deepens_and_tightens_every_cmyk_wave_carrier(self):
        size = 160
        width_mm = 120.0
        height_mm = 120.0
        spacing_mm = 1.43
        yy, xx = np.mgrid[0:size, 0:size]
        x_mm = xx / (size - 1) * width_mm
        y_mm = yy / (size - 1) * height_mm
        coverage = np.ones((size, size), dtype=np.float32)
        geometry_value = geometry(width_mm, height_mm, size)
        centre_x = width_mm / 2.0
        centre_y = height_mm / 2.0

        def region_metrics(
            rows,
            cosine,
            sine,
            minimum_x,
            maximum_x,
        ):
            amplitudes = []
            crossings = []
            for row in rows:
                points = [
                    (
                        (x_value - centre_x) * cosine
                        + (y_value - centre_y) * sine,
                        -(x_value - centre_x) * sine
                        + (y_value - centre_y) * cosine,
                    )
                    for x_value, y_value in row
                ]
                points = [
                    (along, across)
                    for along, across in points
                    if minimum_x <= along <= maximum_x
                ]
                if len(points) < 8:
                    continue
                baseline_x, baseline_y = row.wave_baseline_mm
                baseline = (
                    -(baseline_x - centre_x) * sine
                    + (baseline_y - centre_y) * cosine
                )
                amplitudes.append(
                    max(across for _along, across in points)
                    - min(across for _along, across in points)
                )
                signs = [
                    1 if across >= baseline else -1
                    for _along, across in points
                ]
                crossings.append(
                    sum(
                        first != second
                        for first, second in zip(signs, signs[1:])
                    )
                )
            return (
                float(np.median(amplitudes)),
                float(np.median(crossings)),
            )

        for channel in ("c", "m", "y", "k"):
            with self.subTest(channel=channel):
                angle = math.radians(
                    converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
                )
                cosine = math.cos(angle)
                sine = math.sin(angle)
                local_along = (
                    (x_mm - centre_x) * cosine
                    + (y_mm - centre_y) * sine
                )
                depth = np.where(
                    local_along < -width_mm / 6.0,
                    0.88,
                    np.where(
                        local_along > width_mm / 6.0,
                        0.12,
                        0.5,
                    ),
                ).astype(np.float32)
                rows = screen(
                    coverage,
                    geometry_value,
                    spacing_mm=spacing_mm,
                    pen_mm=0.95,
                    period=4.0,
                    period_variation=1.5,
                    depth_intensity=2.0,
                    depth_tone=depth,
                    angle_deg=math.degrees(angle),
                )
                dark_amplitude, dark_cycles = region_metrics(
                    rows,
                    cosine,
                    sine,
                    -width_mm / 2.0,
                    -width_mm / 6.0,
                )
                light_amplitude, _light_cycles = region_metrics(
                    rows,
                    cosine,
                    sine,
                    width_mm / 6.0,
                    width_mm / 2.0,
                )
                self.assertGreaterEqual(
                    dark_amplitude,
                    spacing_mm * 0.28,
                    "dark tone must use at least 28 percent of the row "
                    "pitch as visible wave travel in every CMYK channel",
                )
                self.assertGreater(
                    dark_amplitude,
                    light_amplitude * 3.0,
                    "dark waves must be materially deeper than light waves",
                )
                self.assertGreater(
                    dark_cycles,
                    16.0,
                    "dark waves must complete at least eight cycles across "
                    "the 40 mm dark field",
                )
                self.assertLess(
                    light_amplitude,
                    dark_amplitude * 0.05,
                    "light fields must flatten instead of carrying the "
                    "dark-region carrier",
                )

    def test_dark_tone_levels_order_amplitude_and_wave_period(self):
        size = 192
        width_mm = 144.0
        height_mm = 40.0
        _yy, xx = np.mgrid[0:size, 0:size]
        x_mm = xx / (size - 1) * width_mm
        depth = np.where(
            x_mm < 48.0,
            0.45,
            np.where(
                x_mm < 96.0,
                0.65,
                0.85,
            ),
        ).astype(np.float32)
        coverage = np.ones((size, size), dtype=np.float32)
        geometry_value = geometry(width_mm, height_mm, size)

        def tone_metrics(rows, minimum_x, maximum_x):
            amplitudes = []
            periods = []
            for row in rows:
                points = [
                    (x_value, y_value)
                    for x_value, y_value in row
                    if minimum_x <= x_value <= maximum_x
                ]
                if len(points) < 8:
                    continue
                baseline = row.wave_baseline_mm[1]
                amplitudes.append(
                    max(y_value for _x, y_value in points)
                    - min(y_value for _x, y_value in points)
                )
                crossings = [
                    (first[0] + second[0]) / 2.0
                    for first, second in zip(points, points[1:])
                    if (
                        (1 if first[1] >= baseline else -1)
                        != (1 if second[1] >= baseline else -1)
                    )
                ]
                periods.extend(
                    second - first
                    for first, second in zip(crossings, crossings[1:])
                )
            return (
                float(np.median(amplitudes)),
                float(np.median(periods)),
            )

        for channel in ("c", "m", "y", "k"):
            with self.subTest(channel=channel):
                rows = screen(
                    coverage,
                    geometry_value,
                    spacing_mm=1.43,
                    pen_mm=0.95,
                    period=4.0,
                    period_variation=1.5,
                    depth_intensity=2.0,
                    depth_tone=depth,
                )
                tone_45 = tone_metrics(rows, 2.0, 46.0)
                tone_65 = tone_metrics(rows, 50.0, 94.0)
                tone_85 = tone_metrics(rows, 98.0, 142.0)
                self.assertLess(
                    tone_45[0],
                    tone_65[0],
                    "higher dark tone must increase amplitude",
                )
                self.assertLess(
                    tone_65[0],
                    tone_85[0],
                    "the darkest field must carry the tallest wave",
                )
                self.assertGreater(
                    tone_45[1],
                    tone_65[1],
                    "higher dark tone must shorten the period",
                )
                self.assertGreater(
                    tone_65[1],
                    tone_85[1],
                    "the darkest field must carry the densest period",
                )


class FidelityDensityTests(unittest.TestCase):
    def test_dark_uniform_tone_keeps_visible_waves(self):
        size = 128
        geometry_value = geometry(80.0, 80.0, size)
        tone = np.full((size, size), 0.80, dtype=np.float32)
        rows = row_residual(
            screen(
                tone,
                geometry_value,
                spacing_mm=2.5,
                pen_mm=0.95,
                period=2.5,
                period_variation=0.65,
                depth_intensity=2.0,
                style="waves_fidelity",
            )
        )
        self.assertTrue(rows, "expected rows across the uniform tone")
        dark = float(
            np.median(
                [
                    amplitude_peak_to_peak(residual)
                    for _index, _along, residual in rows
                ]
            )
        )
        self.assertGreater(
            dark,
            1.0,
            "a uniformly dark region must keep visibly tall waves",
        )

    def test_fidelity_vertical_tone_changes_local_cycle_density(self):
        size = 128
        yy, _xx = np.mgrid[0:size, 0:size]
        coverage = np.ones((size, size), dtype=np.float32)
        depth = (0.10 + 0.80 * yy / (size - 1)).astype(np.float32)
        rows = sorted(
            screen(
                coverage,
                geometry(128.0, 128.0, size),
                spacing_mm=2.5,
                pen_mm=0.95,
                period=2.5,
                period_variation=0.65,
                depth_intensity=2.0,
                depth_tone=depth,
                style="waves_fidelity",
            ),
            key=lambda mark: mark.wave_row_index,
        )
        self.assertGreater(len(rows), 20)

        def crossings(row):
            baseline = row.wave_baseline_mm[1]
            signs = [
                1 if y_value >= baseline else -1
                for _x, y_value in row
            ]
            return sum(
                first != second
                for first, second in zip(signs, signs[1:])
            )

        light = rows[: max(1, len(rows) // 4)]
        dark = rows[-max(1, len(rows) // 4):]
        light_cycles = float(np.median([crossings(row) for row in light]))
        dark_cycles = float(np.median([crossings(row) for row in dark]))
        self.assertGreater(
            dark_cycles,
            light_cycles + 8.0,
            "fidelity rows must tighten their wave period in dark tone",
        )

    def test_tight_fidelity_lattice_keeps_one_millimeter_rows_clear(self):
        size = 96
        tone = np.full((size, size), 0.70, dtype=np.float32)
        marks = screen(
            tone,
            geometry(80.0, 80.0, size),
            spacing_mm=0.99,
            pen_mm=0.95,
            period=4.0,
            period_variation=1.0,
            depth_intensity=2.0,
            density_gain=3.0,
            edge_gap_mm=WAVE_FIDELITY_MIN_EDGE_GAP_MM,
            style="waves_fidelity",
        )
        self.assertTrue(marks)
        baselines = {}
        for mark in marks:
            baselines.setdefault(
                int(mark.wave_row_index),
                float(mark.wave_baseline_mm[1]),
            )
        indexes = sorted(baselines)
        row_marks = {}
        for mark in marks:
            row_marks.setdefault(int(mark.wave_row_index), []).append(mark)
        first_points = row_marks[indexes[0]][0]
        second_points = row_marks[indexes[1]][0]
        first_by_x = {
            round(float(x), 6): float(y)
            for x, y in first_points
        }
        second_by_x = {
            round(float(x), 6): float(y)
            for x, y in second_points
        }
        common_x = sorted(first_by_x.keys() & second_by_x.keys())
        self.assertGreater(len(common_x), 8)
        vertical_distances = np.asarray([
            second_by_x[x] - first_by_x[x]
            for x in common_x
        ])
        self.assertGreaterEqual(
            float(np.median(vertical_distances)),
            0.975,
        )
        self.assertLessEqual(
            float(np.median(vertical_distances)),
            1.025,
            "tight fidelity rows must remain vertically one pitch apart",
        )
        self.assertTrue(
            _polyline_pair_is_clear(
                _interior_run_segments(
                    first_points,
                    WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                ),
                _interior_run_segments(
                    second_points,
                    WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                ),
                WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
            ),
            "tight fidelity centerlines may touch but must not cross",
        )
        amplitudes = [
            amplitude_peak_to_peak(item[2])
            for item in row_residual(marks)
        ]
        self.assertGreater(float(np.median(amplitudes)), 0.10)
        for first, second in zip(indexes, indexes[1:]):
            if second != first + 1:
                continue
            self.assertTrue(
                _polyline_pair_is_clear(
                    _interior_run_segments(
                        row_marks[first][0],
                        WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                    ),
                    _interior_run_segments(
                        row_marks[second][0],
                        WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                    ),
                    WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
                )
            )

    def test_tight_fidelity_rows_vary_period_with_local_tone(self):
        size = 128
        yy, _xx = np.mgrid[0:size, 0:size]
        coverage = np.ones((size, size), dtype=np.float32)
        depth = (0.10 + 0.80 * yy / (size - 1)).astype(np.float32)
        marks = screen(
            coverage,
            geometry(100.0, 100.0, size),
            spacing_mm=0.99,
            pen_mm=0.95,
            period=4.0,
            period_variation=1.0,
            depth_intensity=2.0,
            depth_tone=depth,
            density_gain=3.0,
            edge_gap_mm=WAVE_FIDELITY_MIN_EDGE_GAP_MM,
            style="waves_fidelity",
        )
        rows = {}
        for mark in marks:
            rows.setdefault(int(mark.wave_row_index), []).append(mark)
        indexes = sorted(rows)
        self.assertGreater(len(indexes), 20)

        def crossings(mark):
            baseline = mark.wave_baseline_mm[1]
            signs = [
                1 if y_value >= baseline else -1
                for _x, y_value in mark
            ]
            return sum(
                first != second
                for first, second in zip(signs, signs[1:])
            )

        quarter = max(1, len(indexes) // 4)
        light = [
            crossings(mark)
            for index in indexes[:quarter]
            for mark in rows[index]
        ]
        dark = [
            crossings(mark)
            for index in indexes[-quarter:]
            for mark in rows[index]
        ]
        self.assertGreater(
            float(np.median(dark)),
            float(np.median(light)) + 8.0,
            "tight fidelity periods must follow local scene tone",
        )

    def test_contrast_stripe_adds_height_to_absolute_tone_carrier(self):
        size = 128
        geometry_value = geometry(64.0, 64.0, size)
        tone = np.full((size, size), 0.55, dtype=np.float32)
        tone[:, size // 2 : size // 2 + 2] = 1.0

        rows = row_residual(
            screen(
                tone,
                geometry_value,
                spacing_mm=2.2,
                style="waves_fidelity",
            )
        )
        self.assertTrue(rows, "expected emitted Wave rows across the gray field")

        feature_peaks = []
        background_peaks = []
        for _index, along, residual in rows:
            if along[-1] - along[0] < 0.45 * geometry_value["width_mm"]:
                continue
            center = geometry_value["width_mm"] / 2.0
            feature = np.abs(along - center) <= 2.0
            background = (
                (along <= center - 8.0)
                | (along >= center + 8.0)
            )
            if np.count_nonzero(feature) < 4:
                continue
            if np.count_nonzero(background) < 4:
                continue
            feature_peaks.append(float(np.ptp(residual[feature])))
            background_peaks.append(float(np.ptp(residual[background])))

        self.assertTrue(
            feature_peaks,
            "expected full-width rows crossing the contrast stripe",
        )
        self.assertGreater(
            float(np.median(feature_peaks)),
            0.12,
            "the dark stripe must create a measurable amplitude spike",
        )
        self.assertGreater(
            float(np.median(background_peaks)),
            0.15,
            "the uniform dark background must retain a visible base wave",
        )
        self.assertGreater(
            float(np.median(feature_peaks)),
            float(np.median(background_peaks)) * 1.15,
            "local contrast must add height above the absolute-tone carrier",
        )

    def test_contrast_spike_height_tracks_adjacent_tone_difference(self):
        size = 128
        geometry_value = geometry(64.0, 64.0, size)

        def stripe_peak(stripe_tone):
            tone = np.full((size, size), 0.55, dtype=np.float32)
            tone[:, size // 2 : size // 2 + 2] = stripe_tone
            rows = row_residual(
                screen(
                    tone,
                    geometry_value,
                    spacing_mm=2.2,
                    style="waves_fidelity",
                )
            )
            center = geometry_value["width_mm"] / 2.0
            peaks = []
            for _index, along, residual in rows:
                near = np.abs(along - center) <= 2.0
                if np.count_nonzero(near) >= 4:
                    peaks.append(float(np.ptp(residual[near])))
            return float(np.median(peaks))

        low = stripe_peak(0.60)
        high = stripe_peak(0.95)
        self.assertGreater(
            high,
            low * 1.3,
            "a stronger adjacent light/dark difference must create a "
            "materially taller contrast spike",
        )

    def test_single_pixel_dark_line_is_not_smoothed_away(self):
        size = 256
        geometry_value = geometry(64.0, 64.0, size)
        tone = np.full((size, size), 0.55, dtype=np.float32)
        line_column = 126
        tone[:, line_column] = 1.0
        center = (line_column + 0.5) * (
            geometry_value["width_mm"] / size
        )

        rows = row_residual(
            screen(
                tone,
                geometry_value,
                spacing_mm=2.2,
                style="waves_fidelity",
            )
        )
        peaks = []
        for _index, along, residual in rows:
            near = np.abs(along - center) <= 1.0
            if np.count_nonzero(near) >= 2:
                peaks.append(float(np.ptp(residual[near])))

        self.assertTrue(peaks, "expected rows crossing the one-pixel line")
        self.assertGreater(
            float(np.median(peaks)),
            0.08,
            "a one-source-pixel line must still produce a contrast spike",
        )

    def test_live_recipe_edge_is_visibly_wavy(self):
        size = 128
        geometry_value = geometry(64.0, 64.0, size)
        tone = np.full((size, size), 0.55, dtype=np.float32)
        tone[:, size // 2 : size // 2 + 2] = 1.0

        rows = row_residual(
            screen(
                tone,
                geometry_value,
                spacing_mm=1.265,
                pen_mm=0.9,
                period=8.0,
                period_variation=1.0,
                depth_intensity=1.5,
                angle_deg=15.0,
                style="waves_fidelity",
            )
        )
        peaks = []
        for _index, along, residual in rows:
            if len(along) >= 8:
                peaks.append(float(np.ptp(residual)))

        self.assertTrue(peaks, "expected live-recipe rows crossing the edge")
        self.assertGreater(
            float(np.median(peaks)),
            0.45,
            "the saved live recipe must render a visibly wavy edge rather "
            "than a nearly straight carrier",
        )

    def test_density_tracks_tone_and_skips_light_rows(self):
        size = 80
        tone = np.full((size, size), 0.15, dtype=np.float32)
        tone[:, size // 2 :] = 0.85
        geometry_value = geometry(80.0, 80.0, size)
        marks = screen(
            tone,
            geometry_value,
            style="waves_fidelity",
            spacing_mm=1.265,
            pen_mm=0.9,
            period=4.0,
            period_variation=1.0,
            depth_intensity=1.5,
        )

        left_samples = 0
        right_samples = 0
        left_rows = set()
        right_rows = set()
        for row in marks:
            row_index = int(row.wave_row_index)
            for x_value, _y_value in row:
                if x_value < 40.0:
                    left_samples += 1
                    left_rows.add(row_index)
                elif x_value > 40.0:
                    right_samples += 1
                    right_rows.add(row_index)

        self.assertGreater(right_samples, left_samples * 3)
        self.assertGreaterEqual(
            len(right_rows),
            len(left_rows),
            "the dark half must not use fewer waveform rows",
        )
        self.assertGreater(len([mark for mark in marks if mark]), 0)

    def test_wave_density_setting_retains_more_candidate_rows(self):
        size = 96
        tone = np.full((size, size), 0.65, dtype=np.float32)
        geometry_value = geometry(80.0, 80.0, size)

        def sample_count(density_gain):
            return sum(
                len(mark)
                for mark in screen(
                    tone,
                    geometry_value,
                    spacing_mm=2.5,
                    pen_mm=0.95,
                    period=2.5,
                    period_variation=0.65,
                    depth_intensity=2.0,
                    style="waves_fidelity",
                    density_gain=density_gain,
                )
            )

        sparse = sample_count(0.25)
        dense = sample_count(3.0)
        self.assertGreater(
            dense,
            sparse * 1.5,
            "higher Wave density must retain materially more row samples",
        )

    def test_high_wave_density_preserves_scene_tone_row_contrast(self):
        size = 96
        scene = np.full((size, size), 0.15, dtype=np.float32)
        scene[:, size // 2 :] = 0.85
        coverage = np.full((size, size), 0.80, dtype=np.float32)
        marks = screen(
            coverage,
            geometry(80.0, 80.0, size),
            spacing_mm=2.2,
            pen_mm=0.95,
            period=2.5,
            period_variation=0.65,
            depth_intensity=2.0,
            depth_tone=scene,
            style="waves_fidelity",
            density_gain=3.0,
        )

        light_samples = 0
        dark_samples = 0
        for row in marks:
            for x_value, _y_value in row:
                if x_value < 40.0:
                    light_samples += 1
                elif x_value > 40.0:
                    dark_samples += 1

        self.assertTrue(dark_samples, "the dark half must retain waveform rows")
        self.assertGreater(
            dark_samples,
            light_samples * 2.0,
            "300 % density must keep a clear dark/light sample response",
        )

    def test_fidelity_density_preserves_per_ink_duty_at_shared_scene_tone(self):
        self.assertEqual(
            _fidelity_channel_duty_scale(0.80, 0.80),
            1.0,
            "a strong plate must retain the shared scene gate",
        )
        self.assertLess(
            _fidelity_channel_duty_scale(0.80, 0.10),
            0.45,
            "a weak plate must reduce the scene gate instead of borrowing "
            "the same physical row duty as a full ink channel",
        )
        self.assertGreater(
            _fidelity_channel_duty_scale(0.50, 0.14),
            0.90,
            "a normal mid-tone plate should stay close to the scene gate",
        )

    def test_compressed_scene_tone_still_drives_density(self):
        size = 96
        scene = np.full((size, size), 0.44, dtype=np.float32)
        scene[:, size // 2 :] = 0.56
        coverage = np.full((size, size), 0.80, dtype=np.float32)
        marks = screen(
            coverage,
            geometry(80.0, 80.0, size),
            spacing_mm=2.2,
            pen_mm=0.95,
            period=2.5,
            period_variation=0.65,
            depth_intensity=2.0,
            depth_tone=scene,
            style="waves_fidelity",
            density_gain=2.0,
        )

        light_samples = 0
        dark_samples = 0
        for row in marks:
            for x_value, _y_value in row:
                if x_value < 40.0:
                    light_samples += 1
                elif x_value > 40.0:
                    dark_samples += 1

        self.assertGreater(dark_samples, 0)
        self.assertLess(
            light_samples,
            dark_samples * 0.35,
            "density normalization must preserve response in a compressed scene",
        )

    def test_ordered_thresholds_vary_by_coarse_cell_and_row(self):
        first = _ordered_density_thresholds(7, 3, 96)
        repeated = _ordered_density_thresholds(7, 3, 96)
        second_row = _ordered_density_thresholds(7, 4, 96)
        self.assertEqual(first, repeated)
        self.assertNotEqual(first, second_row)
        self.assertGreater(len(set(first)), 20)
        self.assertGreaterEqual(min(first + second_row), 0.0)
        self.assertLessEqual(max(first + second_row), 1.0)
        self.assertGreaterEqual(WAVE_FIDELITY_CELL_SMOOTHING_CELLS, 2)
        self.assertLessEqual(
            WAVE_FIDELITY_CELL_PITCHES,
            1.0,
            "density cells must remain local enough to preserve facial detail",
        )

    def test_short_density_gaps_close_only_inside_inked_runs(self):
        visible = [True, False, True, False, False, True]
        inked = _fill_short_density_gaps(
            visible,
            [0.7, 0.7, 0.7, 0.7, 0.7, 0.7],
        )
        self.assertEqual(inked, [True, True, True, False, False, True])
        blank_gap = _fill_short_density_gaps(
            visible,
            [0.7, 0.01, 0.7, 0.01, 0.01, 0.7],
        )
        self.assertEqual(blank_gap, visible)

    def test_short_density_fragment_still_gets_clearance_segments(self):
        fragment = [
            (0.0, 0.0),
            (0.5, 0.1),
            (1.0, 0.2),
            (1.5, 0.1),
            (2.0, 0.0),
            (2.5, -0.1),
        ]
        segments = _interior_run_segments(
            fragment,
            WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
        )
        self.assertEqual(
            len(segments),
            len(fragment) - 1,
            "a short emitted run must not disappear from the safety check",
        )

    def test_fidelity_cells_do_not_emit_per_sample_dashes(self):
        size = 96
        yy, xx = np.mgrid[0:size, 0:size]
        tone = (
            0.24
            + 0.06 * np.sin(2.0 * math.pi * xx / 9.0)
            + 0.03 * np.sin(2.0 * math.pi * yy / 7.0)
        ).astype(np.float32)
        marks = screen(
            tone,
            geometry(80.0, 80.0, size),
            spacing_mm=1.265,
            pen_mm=0.9,
            period=4.0,
            period_variation=1.0,
            depth_intensity=1.5,
            angle_deg=15.0,
            style="waves_fidelity",
        )
        self.assertGreater(len(marks), 20)
        spans = [
            math.hypot(mark[-1][0] - mark[0][0], mark[-1][1] - mark[0][1])
            for mark in marks
            if len(mark) >= 2
        ]
        self.assertGreaterEqual(min(spans), 0.8 - 1e-6)
        marks_per_row = {}
        for mark in marks:
            row_index = int(mark.wave_row_index)
            marks_per_row[row_index] = marks_per_row.get(row_index, 0) + 1
        self.assertLessEqual(
            max(marks_per_row.values()),
            24,
            "coarse density cells must not degrade into per-sample dashes",
        )

    def test_rows_remain_on_candidate_pitch_and_do_not_collide(self):
        size = 72
        yy, _xx = np.mgrid[0:size, 0:size]
        tone = (0.15 + 0.75 * yy / max(size - 1, 1)).astype(np.float32)
        pitch = 1.265
        pen = 0.9
        marks = screen(
            tone,
            geometry(70.0, 70.0, size),
            spacing_mm=pitch,
            pen_mm=pen,
            period=4.0,
            period_variation=1.0,
            depth_intensity=1.5,
            angle_deg=15.0,
            style="waves_fidelity",
        )
        rows = {}
        for mark in marks:
            rows.setdefault(int(mark.wave_row_index), []).append(mark)
        indexes = sorted(rows)
        self.assertGreater(len(indexes), 20)

        first_index = indexes[0]
        theta = math.radians(15.0)
        cosine = math.cos(theta)
        sine = math.sin(theta)

        def screen_baseline(mark):
            x_value, y_value = mark.wave_baseline_mm
            return -x_value * sine + y_value * cosine

        first_baseline = np.median(
            [screen_baseline(mark) for mark in rows[first_index]]
        )
        last_index = indexes[-1]
        last_baseline = np.median(
            [screen_baseline(mark) for mark in rows[last_index]]
        )
        fitted_pitch = (last_baseline - first_baseline) / (
            last_index - first_index
        )
        self.assertAlmostEqual(abs(fitted_pitch), pitch, places=6)
        for row_index in indexes:
            for mark in rows[row_index]:
                expected = first_baseline + (
                    row_index - first_index
                ) * fitted_pitch
                self.assertAlmostEqual(
                    screen_baseline(mark),
                    expected,
                    places=6,
                )
        for first, second in zip(indexes, indexes[1:]):
            for left in rows[first]:
                for right in rows[second]:
                    left_segments = _interior_run_segments(
                        left,
                        WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                    )
                    right_segments = _interior_run_segments(
                        right,
                        WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                    )
                    if not left_segments or not right_segments:
                        continue
                    self.assertTrue(
                        _polyline_pair_is_clear(
                            left_segments,
                            right_segments,
                            WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
                        )
                    )

    def test_uniform_tone_keeps_antiphase_and_equal_crossing_count(self):
        size = 72
        tone = np.full((size, size), 0.62, dtype=np.float32)
        marks = screen(
            tone,
            geometry(70.0, 70.0, size),
            spacing_mm=1.265,
            pen_mm=0.9,
            period=4.0,
            period_variation=0.6,
            depth_intensity=1.2,
            angle_deg=0.0,
            style="waves_fidelity",
        )
        rows = row_residual(marks)
        self.assertGreaterEqual(len(rows), 6)
        crossing_density = []
        for _index, along, residual in rows:
            centered = residual - float(np.mean(residual))
            signs = np.sign(centered[np.abs(centered) > 0.01])
            span = float(along[-1] - along[0])
            crossing_density.append(
                int(np.count_nonzero(signs[1:] != signs[:-1]))
                / max(span, 1e-9)
            )
        self.assertLessEqual(
            max(crossing_density) - min(crossing_density),
            0.08,
            "fidelity rows must retain one nested antiphase carrier",
        )

    def test_each_ink_angle_keeps_the_pitch_lattice_and_clearance(self):
        size = 64
        yy, _xx = np.mgrid[0:size, 0:size]
        tone = (0.12 + 0.82 * yy / max(size - 1, 1)).astype(np.float32)
        pitch = 1.265
        pen = 0.9
        for angle_deg in (15.0, 75.0, 0.0, 45.0):
            with self.subTest(angle_deg=angle_deg):
                marks = screen(
                    tone,
                    geometry(64.0, 64.0, size),
                    spacing_mm=pitch,
                    pen_mm=pen,
                    period=4.0,
                    period_variation=1.0,
                    depth_intensity=1.5,
                    angle_deg=angle_deg,
                    style="waves_fidelity",
                )
                rows = {}
                for mark in marks:
                    rows.setdefault(int(mark.wave_row_index), []).append(mark)
                indexes = sorted(rows)
                self.assertGreater(len(indexes), 20)
                theta = math.radians(angle_deg)
                cosine = math.cos(theta)
                sine = math.sin(theta)

                def screen_baseline(mark):
                    x_value, y_value = mark.wave_baseline_mm
                    return -x_value * sine + y_value * cosine

                first = float(
                    np.median(
                        [
                            screen_baseline(mark)
                            for mark in rows[indexes[0]]
                        ]
                    )
                )
                last = float(
                    np.median(
                        [
                            screen_baseline(mark)
                            for mark in rows[indexes[-1]]
                        ]
                    )
                )
                fitted_pitch = (last - first) / (
                    indexes[-1] - indexes[0]
                )
                self.assertAlmostEqual(
                    abs(fitted_pitch),
                    pitch,
                    places=6,
                )
                for row_index in indexes:
                    expected = first + (
                        row_index - indexes[0]
                    ) * fitted_pitch
                    for mark in rows[row_index]:
                        self.assertAlmostEqual(
                            screen_baseline(mark),
                            expected,
                            places=6,
                        )
                for first_index, second_index in zip(
                    indexes,
                    indexes[1:],
                ):
                    for first_mark in rows[first_index]:
                        first_segments = _interior_run_segments(
                            first_mark,
                            WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                        )
                        if not first_segments:
                            continue
                        for second_mark in rows[second_index]:
                            second_segments = _interior_run_segments(
                                second_mark,
                                WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
                            )
                            if not second_segments:
                                continue
                            self.assertTrue(
                                _polyline_pair_is_clear(
                                    first_segments,
                                    second_segments,
                                    WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
                                )
                            )

    def test_depth_intensity_is_monotone_at_live_tight_pitch(self):
        size = 80
        yy, _xx = np.mgrid[0:size, 0:size]
        tone = (0.25 + 0.65 * yy / max(size - 1, 1)).astype(np.float32)
        geometry_value = geometry(70.0, 70.0, size)
        neutral = row_residual(
            screen(
                tone,
                geometry_value,
                spacing_mm=1.265,
                pen_mm=0.9,
                period=4.0,
                period_variation=1.0,
                depth_intensity=1.0,
                angle_deg=15.0,
                style="waves_fidelity",
            )
        )
        high = row_residual(
            screen(
                tone,
                geometry_value,
                spacing_mm=1.265,
                pen_mm=0.9,
                period=4.0,
                period_variation=1.0,
                depth_intensity=1.5,
                angle_deg=15.0,
                style="waves_fidelity",
            )
        )

        def median_rms(rows):
            return float(
                np.median(
                    [
                        np.sqrt(np.mean(residual ** 2))
                        for _index, _along, residual in rows
                    ]
                )
            )

        self.assertGreaterEqual(
            median_rms(high),
            median_rms(neutral) - 1e-9,
            "raising Depth intensity must not flatten fidelity waves",
        )

    def test_zero_depth_intensity_collapses_the_carrier(self):
        size = 48
        tone = np.full((size, size), 0.65, dtype=np.float32)
        rows = screen(
            tone,
            geometry(48.0, 48.0, size),
            spacing_mm=1.9,
            pen_mm=0.9,
            period=4.0,
            period_variation=1.0,
            depth_intensity=0.0,
            angle_deg=0.0,
            style="waves_fidelity",
        )
        self.assertTrue(rows)
        for row in rows:
            baseline_y = row.wave_baseline_mm[1]
            self.assertLess(
                max(abs(y - baseline_y) for _x, y in row),
                1e-6,
            )
