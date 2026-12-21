#!/usr/bin/env python3
"""Keep the RPI4-HMI X728 V2.5 battery between 75% and 80% while Linux runs."""

from __future__ import annotations

import argparse
import importlib
import json
import os
import pathlib
import signal
import tempfile
import threading
import time
from dataclasses import dataclass
from typing import Callable

I2C_SLAVE = 0x0703
MAX17043_ADDRESS = 0x36
MAX17043_VCELL = 0x02
MAX17043_SOC = 0x04
DEFAULT_STOP_PERCENT = 80.0
DEFAULT_RESUME_PERCENT = 75.0
DEFAULT_POLL_SECONDS = 30.0
DEFAULT_STATE_FILE = pathlib.Path("/var/lib/xytheta-battery/state.json")
DEFAULT_STATUS_FILE = pathlib.Path("/run/xytheta-battery/status.json")


class BatteryError(RuntimeError):
    """Raised when a dependable battery reading cannot be obtained."""


@dataclass(frozen=True)
class Reading:
    percent: float
    voltage_volts: float


@dataclass(frozen=True)
class PollOutcome:
    ok: bool
    event: str
    reading: Reading | None = None
    charging_enabled: bool | None = None
    reason: str = ""
    error: str = ""


def decode_max17043(vcell_raw: int, soc_raw: int) -> Reading:
    """Decode MAX17043 VCELL and SOC registers and reject implausible values."""
    if not 0 <= vcell_raw <= 0xFFFF or not 0 <= soc_raw <= 0xFFFF:
        raise BatteryError("Battery register value outside 16-bit range")

    # The MAX17043 reports VCELL at 78.125 uV/LSB and SOC as an 8.8 fixed-point
    # percentage. The observed register addresses match the X728 fuel gauge.
    voltage_volts = vcell_raw * 78.125e-6
    percent = (soc_raw >> 8) + (soc_raw & 0xFF) / 256.0
    if not 2.4 <= voltage_volts <= 4.5:
        raise BatteryError(f"Implausible cell voltage: {voltage_volts:.3f} V")
    if not 0.0 <= percent <= 101.0:
        raise BatteryError(f"Implausible state of charge: {percent:.2f}%")
    return Reading(percent=percent, voltage_volts=voltage_volts)


class Max17043FuelGauge:
    """Minimal MAX17043 reader using Linux I2C ioctls and no extra packages."""

    def __init__(
        self,
        device: str = "/dev/i2c-1",
        address: int = MAX17043_ADDRESS,
    ) -> None:
        self.device = device
        self.address = address

    def _read_word(self, fd: int, register: int) -> int:
        os.write(fd, bytes((register,)))
        raw = os.read(fd, 2)
        if len(raw) != 2:
            raise BatteryError(
                f"Short I2C read for register 0x{register:02x}: {raw!r}"
            )
        return (raw[0] << 8) | raw[1]

    def read(self) -> Reading:
        try:
            fcntl = importlib.import_module("fcntl")
            fd = os.open(self.device, os.O_RDWR | os.O_CLOEXEC)
            try:
                fcntl.ioctl(fd, I2C_SLAVE, self.address)
                vcell_raw = self._read_word(fd, MAX17043_VCELL)
                soc_raw = self._read_word(fd, MAX17043_SOC)
            finally:
                os.close(fd)
        except (ImportError, OSError) as error:
            raise BatteryError(
                f"I2C read from {self.device} failed: {error}"
            ) from error
        return decode_max17043(vcell_raw, soc_raw)


class LgpioCharger:
    """Drive X728 V2.5 GPIO16: high enables charging, low disables it."""

    def __init__(self, chip: int = 0, gpio: int = 16) -> None:
        self.chip = chip
        self.gpio = gpio
        self._lgpio = None
        self._handle: int | None = None
        self._level: int | None = None

    @property
    def enabled(self) -> bool | None:
        if self._level is None:
            return None
        return self._level == 1

    def set_enabled(self, enabled: bool) -> None:
        level = 1 if enabled else 0
        if self._lgpio is None:
            self._lgpio = importlib.import_module("lgpio")
        if self._handle is None:
            handle = self._lgpio.gpiochip_open(self.chip)
            try:
                self._lgpio.gpio_claim_output(handle, self.gpio, level, 0)
            except Exception:
                self._lgpio.gpiochip_close(handle)
                raise
            self._handle = handle
        else:
            self._lgpio.gpio_write(self._handle, self.gpio, level)
        self._level = level

    def close(self) -> None:
        if self._lgpio is None or self._handle is None:
            return
        try:
            self._lgpio.gpio_free(self._handle, self.gpio)
        except Exception:
            pass
        try:
            self._lgpio.gpiochip_close(self._handle)
        except Exception:
            pass
        self._handle = None
        self._level = None


class BatteryGuardPolicy:
    """Apply 75-80% hysteresis, preserving the last valid state inside the band."""

    def __init__(
        self,
        stop_percent: float = DEFAULT_STOP_PERCENT,
        resume_percent: float = DEFAULT_RESUME_PERCENT,
        last_enabled: bool | None = None,
    ) -> None:
        if not 0.0 <= resume_percent < stop_percent <= 100.0:
            raise ValueError(
                "Thresholds must satisfy 0 <= resume < stop <= 100"
            )
        self.stop_percent = stop_percent
        self.resume_percent = resume_percent
        self.last_enabled = last_enabled

    def decide(self, percent: float) -> tuple[bool, str]:
        if percent >= self.stop_percent:
            enabled = False
            reason = "at-or-above-stop-threshold"
        elif percent <= self.resume_percent:
            enabled = True
            reason = "at-or-below-resume-threshold"
        elif self.last_enabled is None:
            # A first reading inside the dead band fails closed: do not charge
            # toward the cap until a previous state or a lower threshold exists.
            enabled = False
            reason = "unknown-state-in-hysteresis-band"
        else:
            enabled = self.last_enabled
            reason = "inside-hysteresis-band"
        self.last_enabled = enabled
        return enabled, reason


def load_last_enabled(path: pathlib.Path) -> bool | None:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
        value = data.get("charging_enabled")
        return value if type(value) is bool else None
    except (OSError, ValueError, TypeError, AttributeError):
        return None


def write_json_atomic(path: pathlib.Path, data: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fd, temporary = tempfile.mkstemp(
        prefix=f".{path.name}.", suffix=".tmp", dir=path.parent
    )
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as stream:
            json.dump(data, stream, sort_keys=True, indent=2)
            stream.write("\n")
            stream.flush()
            os.fsync(stream.fileno())
        os.chmod(temporary, 0o644)
        os.replace(temporary, path)
    except Exception:
        try:
            os.unlink(temporary)
        except OSError:
            pass
        raise


class BatteryGuardRunner:
    def __init__(
        self,
        gauge,
        charger,
        stop_percent: float = DEFAULT_STOP_PERCENT,
        resume_percent: float = DEFAULT_RESUME_PERCENT,
        state_file: pathlib.Path | None = DEFAULT_STATE_FILE,
        status_file: pathlib.Path | None = DEFAULT_STATUS_FILE,
        now: Callable[[], float] = time.time,
    ) -> None:
        self.gauge = gauge
        self.charger = charger
        self.stop_percent = stop_percent
        self.resume_percent = resume_percent
        self.state_file = state_file
        self.status_file = status_file
        self.now = now
        previous = (
            load_last_enabled(state_file) if state_file is not None else None
        )
        self.policy = BatteryGuardPolicy(
            stop_percent=stop_percent,
            resume_percent=resume_percent,
            last_enabled=previous,
        )
        self._seeded = previous is not None

    def _status_base(self, ok: bool) -> dict:
        return {
            "ok": ok,
            "updated_at": self.now(),
            "stop_percent": self.stop_percent,
            "resume_percent": self.resume_percent,
            "jumper_requirement": "X728 V2.5 CHG Ctrl open (pins 3-4)",
        }

    def _write_status(self, status: dict) -> None:
        if self.status_file is not None:
            write_json_atomic(self.status_file, status)

    def poll(self) -> PollOutcome:
        try:
            reading = self.gauge.read()
        except Exception as error:
            status = self._status_base(False)
            status.update(
                {
                    "charging_enabled": self.charger.enabled,
                    "error": str(error),
                }
            )
            self._write_status(status)
            return PollOutcome(ok=False, event="error", error=str(error))

        desired, reason = self.policy.decide(reading.percent)
        previous = self.charger.enabled
        first_drive = previous is None
        changed = previous != desired
        if changed:
            self.charger.set_enabled(desired)

        if changed or first_drive:
            event = "initial" if first_drive else "transition"
        else:
            event = "hold"

        status = self._status_base(True)
        status.update(
            {
                "percent": round(reading.percent, 2),
                "voltage_volts": round(reading.voltage_volts, 3),
                "charging_enabled": desired,
                "reason": reason,
            }
        )
        self._write_status(status)

        if self.state_file is not None and (changed or not self._seeded):
            write_json_atomic(
                self.state_file,
                {
                    "charged_at": self.now(),
                    "percent": round(reading.percent, 2),
                    "voltage_volts": round(reading.voltage_volts, 3),
                    "charging_enabled": desired,
                    "stop_percent": self.stop_percent,
                    "resume_percent": self.resume_percent,
                },
            )
            self._seeded = True

        return PollOutcome(
            ok=True,
            event=event,
            reading=reading,
            charging_enabled=desired,
            reason=reason,
        )


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--i2c-device", default="/dev/i2c-1")
    parser.add_argument("--i2c-address", type=lambda value: int(value, 0), default=MAX17043_ADDRESS)
    parser.add_argument("--gpiochip", type=int, default=0)
    parser.add_argument("--gpio", type=int, default=16)
    parser.add_argument("--stop-percent", type=float, default=DEFAULT_STOP_PERCENT)
    parser.add_argument("--resume-percent", type=float, default=DEFAULT_RESUME_PERCENT)
    parser.add_argument("--poll-seconds", type=float, default=DEFAULT_POLL_SECONDS)
    parser.add_argument("--state-file", type=pathlib.Path, default=DEFAULT_STATE_FILE)
    parser.add_argument("--status-file", type=pathlib.Path, default=DEFAULT_STATUS_FILE)
    return parser.parse_args(argv)


def describe(outcome: PollOutcome) -> str:
    if not outcome.ok:
        return f"battery read failed: {outcome.error}; charger output preserved"
    assert outcome.reading is not None and outcome.charging_enabled is not None
    state = "enabled" if outcome.charging_enabled else "disabled"
    return (
        f"SoC={outcome.reading.percent:.2f}% "
        f"cell={outcome.reading.voltage_volts:.3f} V "
        f"charging={state} reason={outcome.reason}"
    )


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    if args.poll_seconds <= 0:
        raise SystemExit("--poll-seconds must be greater than zero")

    gauge = Max17043FuelGauge(args.i2c_device, args.i2c_address)
    charger = LgpioCharger(args.gpiochip, args.gpio)
    runner = BatteryGuardRunner(
        gauge=gauge,
        charger=charger,
        stop_percent=args.stop_percent,
        resume_percent=args.resume_percent,
        state_file=args.state_file,
        status_file=args.status_file,
    )
    stop = threading.Event()

    def request_stop(_signum, _frame) -> None:
        stop.set()

    signal.signal(signal.SIGTERM, request_stop)
    signal.signal(signal.SIGINT, request_stop)

    last_message = ""
    try:
        while not stop.is_set():
            try:
                outcome = runner.poll()
                message = describe(outcome)
                if outcome.ok and outcome.event == "hold":
                    message = ""
                elif message != last_message:
                    print(f"battery-guard: {message}", flush=True)
                last_message = message
            except Exception as error:
                message = f"battery-guard update failed: {error}; retrying"
                if message != last_message:
                    print(message, flush=True)
                last_message = message
            stop.wait(args.poll_seconds)
    finally:
        # Releasing an open-jumper GPIO16 returns the X728 to its charging-off
        # default. systemd restarts this guard automatically after a failure.
        charger.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
