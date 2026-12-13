from __future__ import annotations

import dataclasses
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
SOFTWARE = ROOT / "software"
if str(SOFTWARE) not in sys.path:
    sys.path.insert(0, str(SOFTWARE))

import converter_core as converter  # noqa: E402


class SettingsJsonBridgeTests(unittest.TestCase):
    def test_default_profile_round_trips_through_flat_mapping(self):
        expected = converter.default_settings()
        payload = converter.settings_to_profile_mapping(expected)
        actual = converter.settings_from_mapping(payload, base=converter.Settings())

        self.assertEqual(
            converter.settings_to_profile_mapping(expected),
            converter.settings_to_profile_mapping(actual),
        )
        self.assertEqual(
            expected.theta_controller_limits,
            actual.theta_controller_limits,
        )

    def test_mapping_merges_typed_overrides_over_supplied_base(self):
        base = dataclasses.replace(
            converter.default_settings(),
            bed_compensation_path="",
        )
        settings = converter.settings_from_mapping(
            {
                "theta_mode": "fixed",
                "theta_offset": 22.5,
                "hatch_spacing_mm": 4.0,
                "theta_controller_limits": {
                    "max_rate_deg_min": 20000,
                    "max_acceleration_deg_s2": 5000,
                },
            },
            base=base,
        )

        self.assertEqual("fixed", settings.theta_mode)
        self.assertEqual(22.5, settings.theta_offset)
        self.assertEqual(4.0, settings.hatch_spacing_mm)
        self.assertEqual(20000.0, settings.theta_controller_limits.max_rate_deg_min)
        self.assertEqual(5000.0, settings.theta_controller_limits.max_acceleration_deg_s2)

    def test_derived_and_unknown_fields_are_rejected(self):
        for payload in (
            {"row_lock_projection": {"private": True}},
            {"not_a_converter_setting": 1},
        ):
            with self.subTest(payload=payload):
                with self.assertRaises(ValueError):
                    converter.settings_from_mapping(payload)

    def test_cli_accepts_settings_file_and_preserves_legacy_invocation(self):
        fixture = (
            ROOT
            / "v2"
            / "tests"
            / "ConverterV2.Tests"
            / "Fixtures"
            / "sample.svg"
        )
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            payload = converter.settings_to_profile_mapping(
                dataclasses.replace(
                    converter.default_settings(),
                    bed_compensation_path="",
                    theta_mode="fixed",
                    theta_offset=22.5,
                )
            )
            settings_path = root / "settings.json"
            settings_path.write_text(json.dumps(payload), encoding="utf-8")
            configured_output = root / "configured.gcode"
            legacy_output = root / "legacy.gcode"

            configured = subprocess.run(
                [
                    sys.executable,
                    str(SOFTWARE / "svg_to_gcode.pyw"),
                    str(fixture),
                    str(configured_output),
                    "--settings-file",
                    str(settings_path),
                ],
                cwd=ROOT,
                check=False,
                capture_output=True,
                text=True,
                encoding="utf-8",
            )
            legacy = subprocess.run(
                [
                    sys.executable,
                    str(SOFTWARE / "svg_to_gcode.pyw"),
                    str(fixture),
                    str(legacy_output),
                ],
                cwd=ROOT,
                check=False,
                capture_output=True,
                text=True,
                encoding="utf-8",
            )

            self.assertEqual(0, configured.returncode, configured.stderr)
            self.assertEqual(0, legacy.returncode, legacy.stderr)
            configured_text = configured_output.read_text(encoding="utf-8")
            legacy_text = legacy_output.read_text(encoding="utf-8")
            self.assertIn("bed motion XY only", configured_text)
            self.assertIn("offset 22.500", configured_text)
            self.assertIn(" (fixed)", configured_text)
            self.assertNotEqual(configured_text, legacy_text)


if __name__ == "__main__":
    unittest.main()
