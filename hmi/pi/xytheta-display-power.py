#!/usr/bin/env python3
"""Power off the RPI4-HMI Touch Display 2 after inactivity and wake on input."""

from __future__ import annotations

import argparse
import json
import os
import pathlib
import select
import signal
import struct
import subprocess
import sys
import threading
import time
from dataclasses import dataclass
from typing import Callable, Iterable

SCREEN_OFF_FILE = pathlib.Path(
    "/var/lib/xytheta-settings/screen-off-minutes.json"
)
ALLOWED_SCREEN_OFF_MINUTES = (0, 1, 5, 15, 30, 60)
DEFAULT_SCREEN_OFF_MINUTES = 30
DEFAULT_WLOPM = "/usr/bin/wlopm"
DEFAULT_WLRCTL = "/usr/bin/wlrctl"
DEFAULT_KIOSK_APP_ID = "chrome-127.0.0.1__-Default"
DEFAULT_OUTPUT = "DSI-1"
DEFAULT_RUNTIME_DIR = "/run/user/1000"
DEFAULT_WAYLAND_DISPLAY = "wayland-0"

EV_SYN = 0x00
EV_KEY = 0x01
EV_REL = 0x02
EV_ABS = 0x03
INPUT_EVENT = struct.Struct("<qqHHi")


class ScreenPowerError(RuntimeError):
    """Raised when the Wayland output cannot be queried or changed."""


@dataclass(frozen=True)
class InputActivity:
    kind: int
    code: int
    value: int


def read_screen_off_minutes(
    path: pathlib.Path = SCREEN_OFF_FILE,
) -> int:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
        value = data.get("minutes")
        if type(value) is int and value in ALLOWED_SCREEN_OFF_MINUTES:
            return value
    except (OSError, ValueError, TypeError, AttributeError):
        pass
    return DEFAULT_SCREEN_OFF_MINUTES


def iter_input_events(raw: bytes) -> Iterable[InputActivity]:
    size = INPUT_EVENT.size
    for offset in range(0, len(raw) - size + 1, size):
        _seconds, _microseconds, kind, code, value = INPUT_EVENT.unpack_from(
            raw, offset
        )
        yield InputActivity(kind=kind, code=code, value=value)


def is_activity_event(event: InputActivity) -> bool:
    if event.kind == EV_REL:
        return event.value != 0
    if event.kind in (EV_KEY, EV_ABS):
        return event.value != 0
    return False


def parse_wlopm_power_state(raw_json: str, output_name: str) -> bool:
    try:
        data = json.loads(raw_json)
    except ValueError as error:
        raise ScreenPowerError(f"Invalid wlopm JSON: {error}") from error
    if not isinstance(data, list):
        raise ScreenPowerError("wlopm returned an unexpected output table")
    for item in data:
        if not isinstance(item, dict) or item.get("output") != output_name:
            continue
        mode = item.get("power-mode")
        if mode == "on":
            return True
        if mode == "off":
            return False
        raise ScreenPowerError(
            f"Unknown wlopm power mode for {output_name}: {mode!r}"
        )
    raise ScreenPowerError(f"Wayland output {output_name!r} was not found")


class WaylandOutput:
    def __init__(
        self,
        output: str = DEFAULT_OUTPUT,
        wlopm: str = DEFAULT_WLOPM,
        wlrctl: str = DEFAULT_WLRCTL,
        kiosk_app_id: str = DEFAULT_KIOSK_APP_ID,
        runtime_dir: str = DEFAULT_RUNTIME_DIR,
        wayland_display: str = DEFAULT_WAYLAND_DISPLAY,
    ) -> None:
        self.output = output
        self.wlopm = wlopm
        self.wlrctl = wlrctl
        self.kiosk_app_id = kiosk_app_id
        self.environment = os.environ.copy()
        self.environment["XDG_RUNTIME_DIR"] = runtime_dir
        self.environment["WAYLAND_DISPLAY"] = wayland_display

    def _run(self, *arguments: str) -> str:
        try:
            result = subprocess.run(
                [self.wlopm, *arguments],
                env=self.environment,
                capture_output=True,
                text=True,
                timeout=5,
                check=False,
            )
        except (OSError, subprocess.TimeoutExpired) as error:
            raise ScreenPowerError(f"wlopm execution failed: {error}") from error
        if result.returncode != 0:
            detail = (result.stderr or result.stdout).strip()[:240]
            raise ScreenPowerError(
                f"wlopm {' '.join(arguments)} failed ({result.returncode}): "
                f"{detail}"
            )
        return result.stdout

    def _run_wlrctl(self, *arguments: str) -> str:
        try:
            result = subprocess.run(
                [self.wlrctl, *arguments],
                env=self.environment,
                capture_output=True,
                text=True,
                timeout=5,
                check=False,
            )
        except (OSError, subprocess.TimeoutExpired) as error:
            raise ScreenPowerError(
                f"wlrctl execution failed: {error}"
            ) from error
        if result.returncode not in (0, 1):
            detail = (result.stderr or result.stdout).strip()[:240]
            raise ScreenPowerError(
                f"wlrctl {' '.join(arguments)} failed ({result.returncode}): "
                f"{detail}"
            )
        return result.stdout

    def state(self) -> bool:
        return parse_wlopm_power_state(self._run("--json"), self.output)

    def set_power(self, enabled: bool) -> None:
        self._run("--on" if enabled else "--off", self.output)

    def restore_layout(self) -> None:
        """Re-fullscreen the kiosk only if wake left it non-fullscreen."""
        self._run_wlrctl(
            "toplevel",
            "fullscreen",
            f"app_id:{self.kiosk_app_id}",
            "state:-fullscreen",
        )


class ScreenPowerController:
    """Track input activity and apply the configured screen-off timeout."""

    def __init__(
        self,
        output,
        screen_off_minutes: int = DEFAULT_SCREEN_OFF_MINUTES,
        now: Callable[[], float] = time.monotonic,
    ) -> None:
        if screen_off_minutes not in ALLOWED_SCREEN_OFF_MINUTES:
            raise ValueError("Unsupported screen-off timeout")
        self.output = output
        self.screen_off_minutes = screen_off_minutes
        self.now = now
        self.screen_on: bool | None = None
        self.wake_requested = False
        self.last_activity = self.now()

    def note_activity(self) -> None:
        self.last_activity = self.now()
        if self.screen_on is False:
            self.wake_requested = True

    def apply_setting(self, minutes: int) -> bool:
        if minutes not in ALLOWED_SCREEN_OFF_MINUTES:
            raise ValueError("Unsupported screen-off timeout")
        changed = minutes != self.screen_off_minutes
        if changed:
            self.screen_off_minutes = minutes
            self.last_activity = self.now()
            if self.screen_on is False:
                self.wake_requested = True
        return changed

    def tick(self, minutes: int | None = None) -> str:
        changed_config = (
            self.apply_setting(minutes) if minutes is not None else False
        )

        if self.screen_on is None:
            self.screen_on = self.output.state()
            if self.screen_on:
                self.last_activity = self.now()
            return "synced-on" if self.screen_on else "synced-off"

        if self.wake_requested or (
            self.screen_on is False and self.screen_off_minutes == 0
        ):
            self.output.set_power(True)
            self.output.restore_layout()
            self.screen_on = True
            self.wake_requested = False
            self.last_activity = self.now()
            return "wake"

        if self.screen_on and self.screen_off_minutes > 0:
            elapsed = self.now() - self.last_activity
            if elapsed >= self.screen_off_minutes * 60:
                self.output.set_power(False)
                self.screen_on = False
                return "sleep"

        if changed_config:
            return "config"
        return "on" if self.screen_on else "off"


class InputWatcher:
    """Passively read activity from non-HDMI evdev devices without grabbing them."""

    def __init__(
        self,
        input_dir: pathlib.Path = pathlib.Path("/dev/input"),
        sysfs_dir: pathlib.Path = pathlib.Path("/sys/class/input"),
    ) -> None:
        self.input_dir = input_dir
        self.sysfs_dir = sysfs_dir
        self._descriptors: dict[pathlib.Path, int] = {}

    def _device_name(self, event_path: pathlib.Path) -> str:
        name_path = self.sysfs_dir / event_path.name / "device" / "name"
        try:
            return name_path.read_text(encoding="utf-8").strip()
        except OSError:
            return ""

    def refresh(self) -> None:
        present = set(self.input_dir.glob("event*"))
        for path in list(self._descriptors):
            if path not in present:
                self._close(path)
        for path in sorted(present):
            if path in self._descriptors:
                continue
            name = self._device_name(path)
            if "hdmi" in name.casefold():
                continue
            try:
                self._descriptors[path] = os.open(
                    path, os.O_RDONLY | os.O_NONBLOCK | os.O_CLOEXEC
                )
            except OSError:
                continue

    def _close(self, path: pathlib.Path) -> None:
        descriptor = self._descriptors.pop(path, None)
        if descriptor is not None:
            try:
                os.close(descriptor)
            except OSError:
                pass

    def wait(self, timeout: float) -> list[int]:
        if not self._descriptors:
            time.sleep(timeout)
            return []
        readable, _, _ = select.select(
            list(self._descriptors.values()), [], [], timeout
        )
        return readable

    def read_activity(self, readable: list[int]) -> bool:
        by_descriptor = {
            descriptor: path for path, descriptor in self._descriptors.items()
        }
        active = False
        for descriptor in readable:
            try:
                raw = os.read(descriptor, INPUT_EVENT.size * 64)
            except BlockingIOError:
                continue
            except OSError:
                path = by_descriptor.get(descriptor)
                if path is not None:
                    self._close(path)
                continue
            if any(is_activity_event(event) for event in iter_input_events(raw)):
                active = True
        return active

    def close(self) -> None:
        for path in list(self._descriptors):
            self._close(path)


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--settings-file", type=pathlib.Path, default=SCREEN_OFF_FILE)
    parser.add_argument("--output", default=DEFAULT_OUTPUT)
    parser.add_argument("--wlopm", default=DEFAULT_WLOPM)
    parser.add_argument("--wlrctl", default=DEFAULT_WLRCTL)
    parser.add_argument("--kiosk-app-id", default=DEFAULT_KIOSK_APP_ID)
    parser.add_argument("--runtime-dir", default=DEFAULT_RUNTIME_DIR)
    parser.add_argument("--wayland-display", default=DEFAULT_WAYLAND_DISPLAY)
    return parser.parse_args(argv)


def describe_result(result: str, controller: ScreenPowerController) -> str:
    minutes = controller.screen_off_minutes
    if result == "synced-on":
        return f"display power guard active; screen on; timeout={minutes} min"
    if result == "synced-off":
        return f"display was off; waiting for input; timeout={minutes} min"
    if result == "sleep":
        return f"inactivity timeout reached; screen off; timeout={minutes} min"
    if result == "wake":
        return "input detected; screen on"
    if result == "config":
        return f"screen-off timeout updated to {minutes} min"
    return ""


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    stop = threading.Event()

    def request_stop(_signum, _frame) -> None:
        stop.set()

    signal.signal(signal.SIGTERM, request_stop)
    signal.signal(signal.SIGINT, request_stop)

    output = WaylandOutput(
        output=args.output,
        wlopm=args.wlopm,
        wlrctl=args.wlrctl,
        kiosk_app_id=args.kiosk_app_id,
        runtime_dir=args.runtime_dir,
        wayland_display=args.wayland_display,
    )
    controller = ScreenPowerController(
        output=output,
        screen_off_minutes=read_screen_off_minutes(args.settings_file),
    )
    watcher = InputWatcher()
    last_error = ""
    next_refresh = 0.0
    next_attempt = 0.0

    try:
        while not stop.is_set():
            now = time.monotonic()
            if now >= next_refresh:
                watcher.refresh()
                next_refresh = now + 2.0
            readable = watcher.wait(1.0)
            if readable and watcher.read_activity(readable):
                controller.note_activity()

            if time.monotonic() < next_attempt:
                continue
            minutes = read_screen_off_minutes(args.settings_file)
            try:
                result = controller.tick(minutes)
                last_error = ""
            except ScreenPowerError as error:
                message = f"display power update failed: {error}"
                if message != last_error:
                    print(f"display-power: {message}", flush=True)
                last_error = message
                next_attempt = time.monotonic() + 5.0
                continue
            message = describe_result(result, controller)
            if message:
                print(f"display-power: {message}", flush=True)
    finally:
        watcher.close()
        if controller.screen_on is False:
            try:
                output.set_power(True)
                output.restore_layout()
            except ScreenPowerError:
                pass
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
