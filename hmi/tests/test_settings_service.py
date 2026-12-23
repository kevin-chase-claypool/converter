"""Focused tests for the Pi settings service network-status contract."""

import json
import importlib.util
import pathlib
import tempfile
import unittest
from unittest import mock


SERVICE_PATH = (
    pathlib.Path(__file__).resolve().parents[1]
    / "pi"
    / "xytheta-settings-service.py"
)
SPEC = importlib.util.spec_from_file_location("xytheta_settings_service", SERVICE_PATH)
SERVICE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(SERVICE)


def nm_result(values, args):
    return values.get(args, "")


class NetworkStatusTests(unittest.TestCase):
    def test_reports_wifi_address_and_disconnected_ethernet(self):
        values = {
            ("-t", "-f", "DEVICE,TYPE", "device"): "wlan0:wifi\neth0:ethernet\n",
            ("-g", "GENERAL.STATE", "device", "show", "wlan0"): "100 (connected)\n",
            ("-g", "GENERAL.CONNECTION", "device", "show", "wlan0"): "Home Wi-Fi\n",
            ("-g", "IP4.ADDRESS", "device", "show", "wlan0"): "192.168.7.188/22\n",
            ("-g", "IP4.GATEWAY", "device", "show", "wlan0"): "192.168.4.1\n",
            (
                "-g",
                "802-11-wireless.mode",
                "connection",
                "show",
                "Home Wi-Fi",
            ): "infrastructure\n",
            ("-g", "GENERAL.STATE", "device", "show", "eth0"): "20 (unavailable)\n",
            ("-g", "GENERAL.CONNECTION", "device", "show", "eth0"): "\n",
            (
                "-g",
                "WIRED-PROPERTIES.CARRIER",
                "device",
                "show",
                "eth0",
            ): "off\n",
        }
        with mock.patch.object(
            SERVICE, "nm", side_effect=lambda *args, timeout=15: nm_result(values, args)
        ):
            status = SERVICE.network_status()

        self.assertEqual(status["wifi"]["interface"], "wlan0")
        self.assertEqual(status["wifi"]["state"], "connected")
        self.assertEqual(status["wifi"]["ipv4"], ["192.168.7.188/22"])
        self.assertEqual(status["wifi"]["gateway"], "192.168.4.1")
        self.assertEqual(status["wifi"]["mode"], "infrastructure")
        self.assertEqual(status["ethernet"]["interface"], "eth0")
        self.assertEqual(status["ethernet"]["state"], "unavailable")
        self.assertEqual(status["ethernet"]["connection"], "Not connected")
        self.assertEqual(status["ethernet"]["ipv4"], [])
        self.assertFalse(status["ethernet"]["carrier"])

    def test_reports_multiple_ipv4_addresses_and_static_ethernet(self):
        values = {
            ("-t", "-f", "DEVICE,TYPE", "device"): "wlan0:wifi\neth0:ethernet\n",
            ("-g", "GENERAL.STATE", "device", "show", "wlan0"): "100 (connected)\n",
            ("-g", "GENERAL.CONNECTION", "device", "show", "wlan0"): "Home\n",
            (
                "-g",
                "IP4.ADDRESS",
                "device",
                "show",
                "wlan0",
            ): "192.168.7.188/22\n192.168.7.189/22\n",
            ("-g", "GENERAL.STATE", "device", "show", "eth0"): "100 (connected)\n",
            ("-g", "GENERAL.CONNECTION", "device", "show", "eth0"): "machine-lan\n",
            ("-g", "IP4.ADDRESS", "device", "show", "eth0"): "10.10.10.10/24\n",
            (
                "-g",
                "WIRED-PROPERTIES.CARRIER",
                "device",
                "show",
                "eth0",
            ): "on\n",
            (
                "-g",
                "ipv4.method",
                "connection",
                "show",
                "machine-lan",
            ): "manual\n",
        }
        with mock.patch.object(
            SERVICE, "nm", side_effect=lambda *args, timeout=15: nm_result(values, args)
        ):
            status = SERVICE.network_status()

        self.assertEqual(
            status["wifi"]["ipv4"],
            ["192.168.7.188/22", "192.168.7.189/22"],
        )
        self.assertEqual(status["ethernet"]["ipv4"], ["10.10.10.10/24"])
        self.assertEqual(status["ethernet"]["mode"], "manual")
        self.assertTrue(status["ethernet"]["carrier"])

    def test_missing_interface_is_reported_without_failing_other_device(self):
        values = {
            ("-t", "-f", "DEVICE,TYPE", "device"): "wlan0:wifi\n",
            ("-g", "GENERAL.STATE", "device", "show", "wlan0"): "100 (connected)\n",
            ("-g", "GENERAL.CONNECTION", "device", "show", "wlan0"): "Home\n",
            ("-g", "IP4.ADDRESS", "device", "show", "wlan0"): "192.168.7.188/22\n",
        }
        with mock.patch.object(
            SERVICE, "nm", side_effect=lambda *args, timeout=15: nm_result(values, args)
        ):
            status = SERVICE.network_status()

        self.assertEqual(status["wifi"]["ipv4"], ["192.168.7.188/22"])
        self.assertEqual(status["ethernet"]["interface"], "—")
        self.assertEqual(status["ethernet"]["state"], "unavailable")


class InactivitySettingsTests(unittest.TestCase):
    def test_screen_off_uses_valid_value_and_defaults_on_bad_data(self):
        with tempfile.TemporaryDirectory() as directory:
            path = pathlib.Path(directory) / "screen-off.json"
            with mock.patch.object(SERVICE, "SCREEN_OFF_FILE", path):
                self.assertEqual(SERVICE.read_screen_off(), 30)
                path.write_text('{"minutes":0}', encoding="utf-8")
                self.assertEqual(SERVICE.read_screen_off(), 0)
                path.write_text('{"minutes":60}', encoding="utf-8")
                self.assertEqual(SERVICE.read_screen_off(), 60)
                path.write_text('{"minutes":7}', encoding="utf-8")
                self.assertEqual(SERVICE.read_screen_off(), 30)
                path.write_text("not json", encoding="utf-8")
                self.assertEqual(SERVICE.read_screen_off(), 30)

    def test_screen_off_must_not_precede_enabled_splash(self):
        SERVICE.validate_inactivity(5, 30)
        SERVICE.validate_inactivity(5, 0)
        SERVICE.validate_inactivity(0, 1)
        with self.assertRaisesRegex(ValueError, "at least the splash timeout"):
            SERVICE.validate_inactivity(5, 1)

    def test_write_minutes_persists_integer_setting(self):
        with tempfile.TemporaryDirectory() as directory:
            path = pathlib.Path(directory) / "settings" / "minutes.json"
            SERVICE.write_minutes(path, 15)
            self.assertEqual(path.read_text(encoding="utf-8"), '{"minutes": 15}')


class BatteryStatusTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.status_path = pathlib.Path(self.temporary.name) / "battery.json"
        self.patch = mock.patch.object(
            SERVICE, "BATTERY_STATUS_FILE", self.status_path
        )
        self.patch.start()

    def tearDown(self):
        self.patch.stop()
        self.temporary.cleanup()

    def write_status(self, **overrides):
        document = {
            "ok": True,
            "percent": 17.5,
            "voltage_volts": 3.865,
            "charging_enabled": True,
            "updated_at": 970.0,
            "error": None,
        }
        document.update(overrides)
        self.status_path.write_text(json.dumps(document), encoding="utf-8")

    def test_reports_fresh_charge_percent_and_charging_state(self):
        self.write_status()
        status = SERVICE.battery_status(now=1000.0)

        self.assertTrue(status["available"])
        self.assertTrue(status["ok"])
        self.assertEqual(status["percent"], 17.5)
        self.assertEqual(status["voltage_volts"], 3.865)
        self.assertTrue(status["charging"])
        self.assertFalse(status["stale"])
        self.assertEqual(status["age_seconds"], 30.0)
        self.assertIsNone(status["error"])

    def test_marks_old_reading_stale_but_keeps_last_percent(self):
        self.write_status(updated_at=800.0)
        status = SERVICE.battery_status(now=1000.0)

        self.assertTrue(status["available"])
        self.assertEqual(status["percent"], 17.5)
        self.assertTrue(status["stale"])
        self.assertEqual(status["age_seconds"], 200.0)

    def test_missing_or_corrupt_status_is_unavailable(self):
        status = SERVICE.battery_status(now=1000.0)
        self.assertFalse(status["available"])
        self.assertIsNone(status["percent"])
        self.assertTrue(status["stale"])

        self.status_path.write_text("not json", encoding="utf-8")
        status = SERVICE.battery_status(now=1000.0)
        self.assertFalse(status["available"])
        self.assertIn("Battery status unavailable", status["error"])

    def test_failed_gauge_read_does_not_expose_old_percent(self):
        self.write_status(ok=False, error="I2C unavailable")
        status = SERVICE.battery_status(now=1000.0)

        self.assertFalse(status["available"])
        self.assertFalse(status["ok"])
        self.assertIsNone(status["percent"])
        self.assertEqual(status["error"], "I2C unavailable")


if __name__ == "__main__":
    unittest.main()
