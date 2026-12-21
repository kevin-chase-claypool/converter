"""Unit tests for the RPI4-HMI display inactivity power service."""

from __future__ import annotations

import importlib.util
import json
import pathlib
import sys
import tempfile
import unittest
from unittest import mock

ROOT = pathlib.Path(__file__).resolve().parents[2]
MODULE_PATH = ROOT / "hmi" / "pi" / "xytheta-display-power.py"
SPEC = importlib.util.spec_from_file_location("xytheta_display_power", MODULE_PATH)
assert SPEC is not None and SPEC.loader is not None
screen_power = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = screen_power
SPEC.loader.exec_module(screen_power)


class FakeClock:
    def __init__(self, value=0.0):
        self.value = value

    def __call__(self):
        return self.value

    def advance(self, seconds):
        self.value += seconds


class FakeOutput:
    def __init__(self, state=True):
        self.state_value = state
        self.calls = []
        self.layout_restores = 0
        self.error = None

    def state(self):
        if self.error:
            raise self.error
        return self.state_value

    def set_power(self, enabled):
        if self.error:
            raise self.error
        self.calls.append(enabled)
        self.state_value = enabled

    def restore_layout(self):
        if self.error:
            raise self.error
        self.layout_restores += 1


class SettingTests(unittest.TestCase):
    def test_setting_uses_valid_value_and_defaults_on_bad_data(self):
        with tempfile.TemporaryDirectory() as directory:
            path = pathlib.Path(directory) / "screen-off.json"
            self.assertEqual(screen_power.read_screen_off_minutes(path), 30)
            path.write_text(json.dumps({"minutes": 0}), encoding="utf-8")
            self.assertEqual(screen_power.read_screen_off_minutes(path), 0)
            path.write_text(json.dumps({"minutes": 60}), encoding="utf-8")
            self.assertEqual(screen_power.read_screen_off_minutes(path), 60)
            path.write_text(json.dumps({"minutes": 7}), encoding="utf-8")
            self.assertEqual(screen_power.read_screen_off_minutes(path), 30)
            path.write_text("not json", encoding="utf-8")
            self.assertEqual(screen_power.read_screen_off_minutes(path), 30)


class InputDecodeTests(unittest.TestCase):
    def test_touch_press_is_activity_but_syn_release_is_not(self):
        raw = b"".join(
            [
                screen_power.INPUT_EVENT.pack(0, 0, screen_power.EV_KEY, 0x14A, 1),
                screen_power.INPUT_EVENT.pack(0, 0, screen_power.EV_SYN, 0, 0),
            ]
        )
        events = list(screen_power.iter_input_events(raw))
        self.assertEqual(len(events), 2)
        self.assertTrue(screen_power.is_activity_event(events[0]))
        self.assertFalse(screen_power.is_activity_event(events[1]))
        release = screen_power.InputActivity(screen_power.EV_KEY, 0x14A, 0)
        self.assertFalse(screen_power.is_activity_event(release))

    def test_wlopm_json_state_is_parsed_for_requested_output(self):
        raw = json.dumps(
            [{"output": "DSI-1", "power-mode": "off"}, {"output": "HDMI-A-1", "power-mode": "on"}]
        )
        self.assertFalse(screen_power.parse_wlopm_power_state(raw, "DSI-1"))
        raw = json.dumps([{"output": "DSI-1", "power-mode": "on"}])
        self.assertTrue(screen_power.parse_wlopm_power_state(raw, "DSI-1"))
        with self.assertRaises(screen_power.ScreenPowerError):
            screen_power.parse_wlopm_power_state(raw, "HDMI-A-1")


class ControllerTests(unittest.TestCase):
    def setUp(self):
        self.clock = FakeClock(100.0)
        self.output = FakeOutput(True)
        self.controller = screen_power.ScreenPowerController(
            self.output, screen_off_minutes=5, now=self.clock
        )

    def test_initial_sync_and_timeout_sleep(self):
        self.assertEqual(self.controller.tick(), "synced-on")
        self.clock.advance(299)
        self.assertEqual(self.controller.tick(), "on")
        self.assertEqual(self.output.calls, [])
        self.clock.advance(1)
        self.assertEqual(self.controller.tick(), "sleep")
        self.assertEqual(self.output.calls, [False])
        self.assertFalse(self.controller.screen_on)

    def test_activity_resets_idle_and_wakes_sleeping_screen(self):
        self.controller.tick()
        self.clock.advance(240)
        self.controller.note_activity()
        self.clock.advance(61)
        self.assertEqual(self.controller.tick(), "on")
        self.clock.advance(238)
        self.assertEqual(self.controller.tick(), "on")
        self.clock.advance(1)
        self.assertEqual(self.controller.tick(), "sleep")
        self.clock.advance(10)
        self.controller.note_activity()
        self.assertEqual(self.controller.tick(), "wake")
        self.assertTrue(self.controller.screen_on)
        self.assertEqual(self.output.calls, [False, True])
        self.assertEqual(self.output.layout_restores, 1)

    def test_zero_disables_timeout_and_wakes_existing_off_output(self):
        self.controller.tick()
        self.clock.advance(3600)
        self.assertEqual(self.controller.tick(0), "config")
        self.assertEqual(self.output.calls, [])
        other = screen_power.ScreenPowerController(
            FakeOutput(False), screen_off_minutes=0, now=self.clock
        )
        self.assertEqual(other.tick(), "synced-off")
        self.assertEqual(other.tick(), "wake")
        self.assertTrue(other.screen_on)
        self.assertEqual(other.output.layout_restores, 1)

    def test_setting_change_restarts_timeout(self):
        self.controller.tick()
        self.clock.advance(240)
        self.assertEqual(self.controller.tick(15), "config")
        self.clock.advance(5 * 60)
        self.assertEqual(self.controller.tick(15), "on")
        self.clock.advance(10 * 60)
        self.assertEqual(self.controller.tick(15), "sleep")

    def test_backend_failure_preserves_state_and_propagates(self):
        self.controller.tick()
        self.clock.advance(300)
        self.output.error = screen_power.ScreenPowerError("Wayland unavailable")
        with self.assertRaises(screen_power.ScreenPowerError):
            self.controller.tick()
        self.assertTrue(self.controller.screen_on)


class WaylandOutputTests(unittest.TestCase):
    def test_restore_layout_only_targets_nonfullscreen_kiosk(self):
        result = screen_power.subprocess.CompletedProcess(
            args=[],
            returncode=1,
            stdout="",
            stderr="",
        )
        output = screen_power.WaylandOutput(
            wlrctl="/usr/bin/wlrctl",
            kiosk_app_id="chrome-127.0.0.1__-Default",
            runtime_dir="/run/user/1000",
            wayland_display="wayland-0",
        )
        with mock.patch.object(
            screen_power.subprocess,
            "run",
            return_value=result,
        ) as run:
            output.restore_layout()

        command = run.call_args.args[0]
        self.assertEqual(
            command,
            [
                "/usr/bin/wlrctl",
                "toplevel",
                "fullscreen",
                "app_id:chrome-127.0.0.1__-Default",
                "state:-fullscreen",
            ],
        )
        self.assertEqual(
            run.call_args.kwargs["env"]["WAYLAND_DISPLAY"],
            "wayland-0",
        )
        self.assertEqual(
            run.call_args.kwargs["env"]["XDG_RUNTIME_DIR"],
            "/run/user/1000",
        )

    def test_restore_layout_reports_real_wlrctl_failure(self):
        result = screen_power.subprocess.CompletedProcess(
            args=[],
            returncode=2,
            stdout="",
            stderr="Wayland connection unavailable",
        )
        output = screen_power.WaylandOutput()
        with mock.patch.object(
            screen_power.subprocess,
            "run",
            return_value=result,
        ):
            with self.assertRaises(screen_power.ScreenPowerError):
                output.restore_layout()


if __name__ == "__main__":
    unittest.main()
