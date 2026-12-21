"""Unit tests for the RPI4-HMI battery charge guard."""

from __future__ import annotations

import importlib.util
import json
import pathlib
import sys
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
MODULE_PATH = ROOT / "hmi" / "pi" / "xytheta-battery-guard.py"
SPEC = importlib.util.spec_from_file_location("xytheta_battery_guard", MODULE_PATH)
assert SPEC is not None and SPEC.loader is not None
guard = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = guard
SPEC.loader.exec_module(guard)


class FakeGauge:
    def __init__(self, *values):
        self.values = list(values)
        self.calls = 0

    def read(self):
        self.calls += 1
        value = self.values.pop(0)
        if isinstance(value, Exception):
            raise value
        return value


class FakeCharger:
    def __init__(self):
        self.enabled = None
        self.writes = []

    def set_enabled(self, enabled):
        self.enabled = enabled
        self.writes.append(enabled)


class DecodeTests(unittest.TestCase):
    def test_decodes_observed_max17043_registers(self):
        reading = guard.decode_max17043(0xCFC0, 0x603C)
        self.assertAlmostEqual(reading.voltage_volts, 4.155, places=3)
        self.assertAlmostEqual(reading.percent, 96.234375, places=6)

    def test_rejects_implausible_readings(self):
        with self.assertRaises(guard.BatteryError):
            guard.decode_max17043(0xFFFF, 0x6400)
        with self.assertRaises(guard.BatteryError):
            guard.decode_max17043(0xCFC0, 0xFF00)


class GuardTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        root = pathlib.Path(self.temporary.name)
        self.state = root / "state.json"
        self.status = root / "status.json"

    def tearDown(self):
        self.temporary.cleanup()

    def runner(self, *values, state=True, status=True):
        gauge = FakeGauge(*values)
        charger = FakeCharger()
        runner = guard.BatteryGuardRunner(
            gauge,
            charger,
            state_file=self.state if state else None,
            status_file=self.status if status else None,
            now=lambda: 1234.0,
        )
        return runner, charger

    def test_high_battery_starts_disabled_and_records_status(self):
        runner, charger = self.runner(guard.Reading(96.0, 4.15))
        outcome = runner.poll()
        self.assertTrue(outcome.ok)
        self.assertEqual(outcome.event, "initial")
        self.assertFalse(outcome.charging_enabled)
        self.assertEqual(charger.writes, [False])
        status = json.loads(self.status.read_text(encoding="utf-8"))
        self.assertTrue(status["ok"])
        self.assertFalse(status["charging_enabled"])
        self.assertEqual(status["percent"], 96.0)
        saved = json.loads(self.state.read_text(encoding="utf-8"))
        self.assertFalse(saved["charging_enabled"])

    def test_hysteresis_holds_then_resumes_and_stops(self):
        readings = [
            guard.Reading(96.0, 4.15),
            guard.Reading(79.0, 4.08),
            guard.Reading(75.0, 4.02),
            guard.Reading(79.0, 4.10),
            guard.Reading(80.0, 4.16),
        ]
        runner, charger = self.runner(*readings)
        events = [runner.poll() for _ in readings]
        self.assertEqual(
            [event.charging_enabled for event in events],
            [False, False, True, True, False],
        )
        self.assertEqual([event.event for event in events], [
            "initial", "hold", "transition", "hold", "transition"
        ])
        self.assertEqual(charger.writes, [False, True, False])

    def test_restores_enabled_state_inside_hysteresis_band(self):
        self.state.write_text(
            json.dumps({"charging_enabled": True}), encoding="utf-8"
        )
        runner, charger = self.runner(guard.Reading(78.0, 4.08))
        outcome = runner.poll()
        self.assertTrue(outcome.charging_enabled)
        self.assertEqual(charger.writes, [True])

    def test_missing_or_corrupt_state_in_band_fails_closed(self):
        self.state.write_text("not json", encoding="utf-8")
        runner, charger = self.runner(guard.Reading(78.0, 4.08))
        outcome = runner.poll()
        self.assertFalse(outcome.charging_enabled)
        self.assertEqual(outcome.reason, "unknown-state-in-hysteresis-band")
        self.assertEqual(charger.writes, [False])

    def test_read_error_preserves_charger_output_and_reports_failure(self):
        readings = [
            guard.Reading(82.0, 4.12),
            guard.BatteryError("I2C unavailable"),
            guard.Reading(74.0, 4.00),
        ]
        runner, charger = self.runner(*readings)
        first = runner.poll()
        failed = runner.poll()
        self.assertFalse(first.charging_enabled)
        self.assertFalse(failed.ok)
        self.assertIn("I2C unavailable", failed.error)
        self.assertFalse(charger.enabled)
        self.assertEqual(charger.writes, [False])
        status = json.loads(self.status.read_text(encoding="utf-8"))
        self.assertFalse(status["ok"])
        self.assertIn("I2C unavailable", status["error"])
        resumed = runner.poll()
        self.assertTrue(resumed.charging_enabled)
        self.assertEqual(charger.writes, [False, True])

    def test_invalid_threshold_order_is_rejected(self):
        with self.assertRaises(ValueError):
            guard.BatteryGuardPolicy(stop_percent=75.0, resume_percent=80.0)


if __name__ == "__main__":
    unittest.main()
