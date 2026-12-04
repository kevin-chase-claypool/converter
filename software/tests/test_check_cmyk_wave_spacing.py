"""Regression checks for the final CMYK Wave row-spacing verifier."""

import contextlib
import importlib.util
import io
import json
import math
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]


def load_checker():
    path = ROOT / "tools" / "check_cmyk_wave_spacing.py"
    spec = importlib.util.spec_from_file_location(
        "check_cmyk_wave_spacing", path
    )
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class CheckCmykWaveSpacingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.checker = load_checker()

    def test_audit_reads_final_machine_coordinates(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-audit-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "rows.gcode"
        path.write_text(
            "\n".join(
                (
                    "M5",
                    "M3",
                    "G1 X0 Y0 F700",
                    "G1 X10 Y0 F700",
                    "M5",
                    "G1 X0 Y2 F700",
                    "M3",
                    "G1 X10 Y2 F700",
                    "M5",
                )
            ),
            encoding="utf-8",
        )

        result = self.checker.audit_program(path, 0.0, 2.0)

        self.assertEqual(result["samples"], 199)
        self.assertEqual(result["measurements"], 199)
        self.assertAlmostEqual(result["minimum_mm"], 2.0)
        self.assertAlmostEqual(result["maximum_mm"], 2.0)
        self.assertAlmostEqual(result["spread_mm"], 0.0)

    def test_manifest_requires_the_wave_spacing_guard(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "",
            "screen": {
                "style": "waves_even",
                "preserve_exact_row_pitch": False,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        with self.assertRaisesRegex(ValueError, "row-spacing guard"):
            self.checker.load_manifest(path)

    def test_manifest_accepts_a_row_locked_profile(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "bed.json",
            "bed_compensation": {
                "mode": "row_locked_projection",
                "profile_fingerprint": "18bfb4ed1c33",
                "per_channel_max_correction_mm": {
                    "c": 0.5,
                    "m": 0.5,
                    "y": 0.5,
                    "k": 0.5,
                },
            },
            "screen": {
                "style": "waves_even",
                "preserve_exact_row_pitch": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        loaded = self.checker.load_manifest(path)

        self.assertEqual(
            loaded["bed_compensation"]["mode"],
            "row_locked_projection",
        )

    def test_manifest_rejects_raw_bed_compensation(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "bed.json",
            "bed_compensation": {
                "mode": "raw_unconstrained",
                "profile_fingerprint": "18bfb4ed1c33",
            },
            "screen": {
                "style": "waves_even",
                "preserve_exact_row_pitch": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        with self.assertRaisesRegex(ValueError, "raw bed compensation"):
            self.checker.load_manifest(path)

    def test_manifest_requires_zero_shared_translation_for_version_4(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "version": 4,
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "bed.json",
            "bed_compensation": {
                "mode": "row_locked_projection",
                "profile_fingerprint": "f85ec410dbac",
                "translation_normalization": {
                    "mode": "shared_zero_mean",
                    "common_mean_mm": [0.0, 0.0],
                },
                "per_channel_raw_translation_means_mm": {
                    channel: [[0.1, -0.2]] for channel in ("c", "m", "y", "k")
                },
                "per_channel_max_correction_mm": {
                    channel: 0.5 for channel in ("c", "m", "y", "k")
                },
            },
            "screen": {
                "style": "waves_even",
                "preserve_exact_row_pitch": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        self.assertEqual(
            self.checker.load_manifest(path)["version"], 4
        )

        data["bed_compensation"]["translation_normalization"][
            "common_mean_mm"
        ] = [0.1, 0.0]
        path.write_text(json.dumps(data), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "zero common mean"):
            self.checker.load_manifest(path)

    def test_manifest_requires_rotating_rows_to_share_the_angle_lock(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "bed_motion": "Xθ/Yθ (rotating bed, fast)",
            "row_theta_lock": True,
            "bed_compensation_path": "",
            "screen": {
                "style": "waves_even",
                "preserve_exact_row_pitch": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        self.assertTrue(self.checker.load_manifest(path)["row_theta_lock"])

        data["row_theta_lock"] = False
        path.write_text(json.dumps(data), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "shared row-angle lock"):
            self.checker.load_manifest(path)

    def test_manifest_accepts_fixed_baselines_with_variable_gaps(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "version": 5,
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "",
            "wave_baseline_grid": {
                "mode": "fixed_baselines",
                "pitch_mm": 2.129,
                "instantaneous_gap_semantics": "varies_by_design",
            },
            "screen": {
                "style": "waves_fixed",
                "preserve_fixed_row_baselines": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        loaded = self.checker.load_manifest(path)

        self.assertEqual(
            loaded["wave_baseline_grid"]["mode"],
            "fixed_baselines",
        )

        data["wave_baseline_grid"]["instantaneous_gap_semantics"] = (
            "constant"
        )
        path.write_text(json.dumps(data), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "variable instantaneous gaps"):
            self.checker.load_manifest(path)

    def test_manifest_accepts_per_row_even_tone_baselines(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "version": 5,
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "",
            "wave_baseline_grid": {
                "mode": "fixed_baselines",
                "pitch_mm": 1.43,
                "instantaneous_gap_semantics": "varies_by_design",
            },
            "screen": {
                "style": "waves_even",
                "wave_period_variation_pct": 125.0,
                "preserve_exact_row_pitch": False,
                "preserve_fixed_row_baselines": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        loaded = self.checker.load_manifest(path)

        self.assertEqual(loaded["screen"]["style"], "waves_even")
        self.assertEqual(
            loaded["wave_baseline_grid"]["mode"],
            "fixed_baselines",
        )

        data["screen"]["preserve_fixed_row_baselines"] = False
        path.write_text(json.dumps(data), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "fixed-baseline guard"):
            self.checker.load_manifest(path)

    def test_fixed_bed_manifest_requires_the_prescribed_ink_angles(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "version": 7,
            "bed_motion": (
                "XY only with fixed starting bed angles "
                "K 0 / Y 22.5 / C 45 / M 67.5"
            ),
            "bed_compensation_path": "",
            "a_schedule_identity": "fixed-bed-angle-0123456789ab",
            "a_trajectory_mode": "fixed_per_ink_bed_angles",
            "xy_geometry_mode": "shared_paper_frame_bed_rotated_xy",
            "parked_a_rotates_xy": True,
            "fixed_bed_angles_deg": {
                "c": 45.0,
                "m": 67.5,
                "y": 22.5,
                "k": 0.0,
            },
            "wave_baseline_grid": {
                "mode": "fixed_baselines",
                "pitch_mm": 2.0,
                "instantaneous_gap_semantics": "varies_by_design",
            },
            "screen": {
                "style": "waves_fixed",
                "preserve_fixed_row_baselines": True,
            },
        }
        path.write_text(json.dumps(data), encoding="utf-8")

        self.assertEqual(
            self.checker.load_manifest(path)["fixed_bed_angles_deg"]["c"],
            45.0,
        )

        data["fixed_bed_angles_deg"]["y"] = 30.0
        path.write_text(json.dumps(data), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "expected 22.500 deg"):
            self.checker.load_manifest(path)

    def test_fixed_baseline_audit_uses_emitted_row_baselines(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-fixed-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "rows.gcode"
        path.write_text(
            "\n".join(
                (
                    "(Wave fixed baselines: pitch 4.0000 mm, origin 0.0000 "
                    "mm, rows 2, screen angle 0.000 deg, row-local depth, "
                    "visible gaps vary by design)",
                    "M5",
                    "(wave row 0 baseline 0.0000 mm)",
                    "M3",
                    "G1 X0 Y0 F700",
                    "G1 X10 Y0.4 F700",
                    "M5",
                    "G1 X0 Y4 F700",
                    "(wave row 1 baseline 4.0000 mm)",
                    "M3",
                    "G1 X0 Y4 F700",
                    "G1 X10 Y3.6 F700",
                    "M5",
                )
            )
            + "\n",
            encoding="utf-8",
        )

        result = self.checker.audit_fixed_baseline_program(
            path,
            0.0,
            4.0,
            sample_columns=9,
            minimum_clearance_mm=1.05,
        )

        self.assertEqual(result["rows"], 2)
        self.assertAlmostEqual(result["pitch_mm"], 4.0)
        self.assertLessEqual(result["baseline_residual_mm"], 0.005)

    def test_tight_fidelity_audit_allows_tangent_but_rejects_crossing(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-touch-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "rows.gcode"

        def write_rows(lower_peak_y):
            path.write_text(
                "\n".join(
                    (
                        "(Wave fixed baselines: pitch 1.0000 mm, origin "
                        "0.0000 mm, rows 2, screen angle 0.000 deg, "
                        "row-local depth, visible gaps vary by design)",
                        "M5",
                        "(wave row 0 baseline 0.0000 mm)",
                        "M3",
                        "G1 X0 Y0 F700",
                        "G1 X5 Y0.5 F700",
                        "G1 X10 Y0 F700",
                        "M5",
                        "(wave row 1 baseline 1.0000 mm)",
                        "M3",
                        "G1 X0 Y1 F700",
                        f"G1 X5 Y{lower_peak_y:.3f} F700",
                        "G1 X10 Y1 F700",
                        "M5",
                    )
                )
                + "\n",
                encoding="utf-8",
            )

        write_rows(0.5)
        result = self.checker.audit_fixed_baseline_program(
            path,
            0.0,
            1.0,
            sample_columns=9,
            minimum_clearance_mm=0.0,
            clearance_mode="centerline_nonintersection",
        )
        self.assertEqual(result["rows"], 2)

        write_rows(0.3)
        with self.assertRaisesRegex(ValueError, "rows cross"):
            self.checker.audit_fixed_baseline_program(
                path,
                0.0,
                1.0,
                sample_columns=9,
                minimum_clearance_mm=0.0,
                clearance_mode="centerline_nonintersection",
            )

    def test_audit_decodes_a_shared_rotating_bed_schedule(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-rotating-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = folder / "rows.gcode"
        angle = math.radians(1.0)
        end_x = 10.0 * math.cos(angle)
        end_y = 10.0 * math.sin(angle)
        row_offset_x = -2.0 * math.sin(angle)
        row_offset_y = 2.0 * math.cos(angle)
        path.write_text(
            "\n".join(
                (
                    "(theta ratio 10.00000 motor deg per bed deg, offset 0.000)",
                    f"G1 X-10 Y0 A0",
                    "M3",
                    f"G1 X{end_x:.8f} Y{end_y:.8f} A10",
                    "M5",
                    f"G1 X-10 Y2 A0",
                    "M3",
                    (
                        f"G1 X{end_x + row_offset_x:.8f} "
                        f"Y{end_y + row_offset_y:.8f} A10"
                    ),
                    "M5",
                )
            )
            + "\n",
            encoding="utf-8",
        )

        result = self.checker.audit_program(
            path,
            0.0,
            2.0,
            rotating_bed=True,
            ratio=10.0,
        )

        self.assertLessEqual(result["spread_mm"], 0.005)

    def test_audit_requires_the_row_locked_header_for_an_active_profile(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-manifest-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        gcode = "\n".join(
            (
                "(bed compensation 18bfb4ed1c33, row-locked projection)",
                "M5",
                "M3",
                "G1 X0 Y0 F700",
                "G1 X10 Y0 F700",
                "M5",
                "M3",
                "G1 X0 Y2 F700",
                "G1 X10 Y2 F700",
                "M5",
            )
        ) + "\n"
        files = {}
        hashes = {}
        for channel in ("c", "m", "y", "k"):
            path = folder / f"{channel}.gcode"
            path.write_text(gcode, encoding="utf-8")
            files[channel] = path.name
            hashes[channel] = self.checker.sha256_file(path)
        manifest = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "bed.json",
            "bed_compensation": {
                "mode": "row_locked_projection",
                "profile_fingerprint": "18bfb4ed1c33",
                "per_channel_max_correction_mm": {
                    "c": 0.5,
                    "m": 0.5,
                    "y": 0.5,
                    "k": 0.5,
                },
            },
            "screen": {
                "style": "waves_even",
                "preserve_exact_row_pitch": True,
                "effective_pitch_mm": 2.0,
                "screen_angles_deg": {
                    "c": 0.0,
                    "m": 0.0,
                    "y": 0.0,
                    "k": 0.0,
                },
            },
            "files": files,
            "file_sha256": hashes,
        }
        manifest.write_text(json.dumps(data), encoding="utf-8")

        with contextlib.redirect_stdout(io.StringIO()):
            result = self.checker.main(
                [str(manifest), "--sample-columns", "3"]
            )

        self.assertEqual(result, 0)
        cyan = folder / files["c"]
        cyan.write_text(
            cyan.read_text(encoding="utf-8").replace(
                "(bed compensation 18bfb4ed1c33, row-locked projection)\n",
                "",
            ),
            encoding="utf-8",
        )
        data["file_sha256"]["c"] = self.checker.sha256_file(cyan)
        manifest.write_text(json.dumps(data), encoding="utf-8")

        with contextlib.redirect_stdout(io.StringIO()):
            result = self.checker.main(
                [str(manifest), "--sample-columns", "3"]
            )

        self.assertEqual(result, 2)

    def test_main_accepts_fixed_baselines_with_variable_visible_gaps(self):
        folder = Path(tempfile.mkdtemp(prefix="cmyk-wave-fixed-main-"))
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        gcode = "\n".join(
            (
                "(Wave fixed baselines: pitch 4.0000 mm, origin 0.0000 mm, "
                "rows 2, screen angle 0.000 deg, row-local depth, "
                "visible gaps vary by design)",
                "M5",
                "(wave row 0 baseline 0.0000 mm)",
                "M3",
                "G1 X0 Y0 F700",
                "G1 X10 Y0.4 F700",
                "M5",
                "G1 X0 Y4 F700",
                "(wave row 1 baseline 4.0000 mm)",
                "M3",
                "G1 X0 Y4 F700",
                "G1 X10 Y3.6 F700",
                "M5",
            )
        ) + "\n"
        files = {}
        hashes = {}
        for channel in ("c", "m", "y", "k"):
            path = folder / f"{channel}.gcode"
            path.write_text(gcode, encoding="utf-8")
            files[channel] = path.name
            hashes[channel] = self.checker.sha256_file(path)
        manifest = folder / "set.json"
        data = {
            "kind": "cmyk-print-set",
            "version": 5,
            "bed_motion": "XY only (bed parked, precise)",
            "bed_compensation_path": "",
            "files": files,
            "file_sha256": hashes,
            "wave_baseline_grid": {
                "mode": "fixed_baselines",
                "pitch_mm": 4.0,
                "instantaneous_gap_semantics": "varies_by_design",
                "per_channel": {
                    "c": {"pitch_mm": 4.0, "origin_mm": 0.0},
                    "m": {"pitch_mm": 4.0, "origin_mm": 0.0},
                    "y": {"pitch_mm": 4.0, "origin_mm": 0.0},
                    "k": {"pitch_mm": 4.0, "origin_mm": 0.0},
                },
            },
            "screen": {
                "style": "waves_fixed",
                "preserve_fixed_row_baselines": True,
                "final_baseline_pitch_mm": 4.0,
                "minimum_centerline_clearance_mm": 1.05,
                "screen_angles_deg": {
                    "c": 0.0,
                    "m": 0.0,
                    "y": 0.0,
                    "k": 0.0,
                },
            },
        }
        manifest.write_text(json.dumps(data), encoding="utf-8")

        with contextlib.redirect_stdout(io.StringIO()) as output:
            result = self.checker.main(
                [str(manifest), "--sample-columns", "3"]
            )

        self.assertEqual(result, 0)
        self.assertIn("fixed uniform baselines", output.getvalue())


if __name__ == "__main__":
    unittest.main()
