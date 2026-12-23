#!/usr/bin/env python3
"""Local-only, allowlisted settings API for the XY-Theta HMI."""

import json
import math
import pathlib
import re
import subprocess
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

BACKLIGHT = pathlib.Path(
    "/sys/class/backlight/panel_backlight@1/brightness"
)
TIMEOUT_FILE = pathlib.Path(
    "/var/lib/xytheta-settings/timeout-minutes.json"
)
SCREEN_OFF_FILE = pathlib.Path(
    "/var/lib/xytheta-settings/screen-off-minutes.json"
)
BATTERY_STATUS_FILE = pathlib.Path("/run/xytheta-battery/status.json")
BATTERY_STALE_SECONDS = 90.0
ALLOWED_TIMEOUTS = (0, 1, 5, 10, 30)
ALLOWED_SCREEN_OFFS = (0, 1, 5, 15, 30, 60)
DEFAULT_SCREEN_OFF_MINUTES = 30
ALLOWED_ORIGINS = {
    "http://127.0.0.1:8766",
    "http://localhost:8766",
}
SYSTEM_ACTIONS = {
    "/reboot": ("reboot", "RESTART"),
    "/poweroff": ("poweroff", "POWER OFF"),
}
SYSTEM_ACTION_LOCK = threading.Lock()
DEVICE_TYPES = ("wifi", "ethernet")
DEVICE_STATE_NAMES = {
    10: "unmanaged",
    20: "unavailable",
    30: "disconnected",
    40: "connecting",
    50: "configuring",
    60: "authentication required",
    70: "obtaining address",
    80: "checking address",
    90: "connected",
    100: "connected",
    110: "disconnecting",
    120: "failed",
}


def read_timeout():
    try:
        value = json.loads(TIMEOUT_FILE.read_text())["minutes"]
        return value if type(value) is int and value in ALLOWED_TIMEOUTS else 1
    except (OSError, ValueError, KeyError, TypeError):
        return 1


def read_screen_off():
    try:
        value = json.loads(SCREEN_OFF_FILE.read_text())["minutes"]
        return (
            value
            if type(value) is int and value in ALLOWED_SCREEN_OFFS
            else DEFAULT_SCREEN_OFF_MINUTES
        )
    except (OSError, ValueError, KeyError, TypeError):
        return DEFAULT_SCREEN_OFF_MINUTES


def battery_status(now=None):
    """Return the latest read-only MAX17043 fuel-gauge snapshot."""
    current = time.time() if now is None else float(now)
    unavailable = dict(
        available=False,
        ok=False,
        percent=None,
        voltage_volts=None,
        charging=None,
        stale=True,
        age_seconds=None,
        updated_at=None,
        error="Battery status is unavailable.",
    )
    try:
        raw = json.loads(BATTERY_STATUS_FILE.read_text(encoding="utf-8"))
    except (OSError, ValueError) as error:
        unavailable["error"] = f"Battery status unavailable: {error}"
        return unavailable
    if not isinstance(raw, dict):
        unavailable["error"] = "Battery status is invalid."
        return unavailable

    updated = raw.get("updated_at")
    updated_at = (
        float(updated)
        if isinstance(updated, (int, float))
        and not isinstance(updated, bool)
        and math.isfinite(float(updated))
        else None
    )
    age = (
        max(0.0, current - updated_at)
        if updated_at is not None
        else None
    )
    stale = age is None or age > BATTERY_STALE_SECONDS
    ok = raw.get("ok") is True
    if not ok:
        unavailable.update(
            updated_at=updated_at,
            age_seconds=round(age, 1) if age is not None else None,
            stale=stale,
            error=str(raw.get("error") or "Battery read failed.")[:200],
        )
        return unavailable
    percent = raw.get("percent")
    voltage = raw.get("voltage_volts")
    charging = raw.get("charging_enabled")
    if (
        isinstance(percent, bool)
        or not isinstance(percent, (int, float))
        or not math.isfinite(float(percent))
        or not 0.0 <= float(percent) <= 101.0
        or isinstance(voltage, bool)
        or not isinstance(voltage, (int, float))
        or not math.isfinite(float(voltage))
        or not 2.4 <= float(voltage) <= 4.5
        or not isinstance(charging, bool)
    ):
        unavailable.update(
            updated_at=updated_at,
            age_seconds=round(age, 1) if age is not None else None,
            stale=stale,
            error=str(raw.get("error") or "Battery reading is invalid or unavailable.")[:200],
        )
        return unavailable

    return dict(
        available=ok,
        ok=ok,
        percent=round(max(0.0, min(100.0, float(percent))), 1),
        voltage_volts=round(float(voltage), 3),
        charging=charging,
        stale=stale,
        age_seconds=round(age, 1) if age is not None else None,
        updated_at=updated_at,
        error=None if ok else str(raw.get("error") or "Battery read failed.")[:200],
    )


def validate_inactivity(timeout_minutes, screen_off_minutes):
    if (
        timeout_minutes
        and screen_off_minutes
        and screen_off_minutes < timeout_minutes
    ):
        raise ValueError("Screen-off time must be at least the splash timeout")


def write_minutes(path, minutes):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({"minutes": minutes}))


def nm(*args, timeout=15):
    result = subprocess.run(
        ["/usr/bin/nmcli", *args],
        capture_output=True,
        text=True,
        timeout=timeout,
    )
    if result.returncode:
        raise ValueError((result.stderr or result.stdout).strip()[:300])
    return result.stdout


def clean_nm_value(value):
    value = value.strip()
    if value in ("", "--"):
        return ""
    return value.replace("\\:", ":").replace("\\\\", "\\")


def nm_value(*args):
    try:
        return clean_nm_value(nm("-g", *args))
    except Exception:
        return ""


def device_for_type(device_type):
    for line in nm("-t", "-f", "DEVICE,TYPE", "device").splitlines():
        fields = re.split(r"(?<!\\):", line)
        if len(fields) < 2:
            continue
        if clean_nm_value(fields[1]) == device_type:
            return clean_nm_value(fields[0])
    return ""


def wifi_device():
    device = device_for_type("wifi")
    if not device:
        raise ValueError("No Wi-Fi device managed by NetworkManager")
    return device


def interface_status(device_type):
    device = device_for_type(device_type)
    if not device:
        return dict(
            interface="—",
            state="unavailable",
            stateCode=None,
            connection="Not connected",
            mode="unavailable",
            ipv4=[],
            gateway="",
            carrier=None,
        )

    state_raw = nm_value("GENERAL.STATE", "device", "show", device)
    state_match = re.match(r"(\d+)", state_raw)
    state_code = int(state_match.group(1)) if state_match else None
    connection = nm_value("GENERAL.CONNECTION", "device", "show", device)
    ipv4 = [
        clean_nm_value(line)
        for line in nm_value("IP4.ADDRESS", "device", "show", device).splitlines()
        if clean_nm_value(line)
    ]

    if device_type == "wifi":
        mode = (
            nm_value(
                "802-11-wireless.mode",
                "connection",
                "show",
                connection,
            )
            if connection
            else ""
        )
        carrier = state_code == 100
    else:
        carrier_raw = nm_value(
            "WIRED-PROPERTIES.CARRIER", "device", "show", device
        )
        carrier = (
            True
            if carrier_raw == "on"
            else False
            if carrier_raw == "off"
            else None
        )
        mode = (
            nm_value("ipv4.method", "connection", "show", connection)
            if connection
            else ""
        )

    return dict(
        interface=device,
        state=DEVICE_STATE_NAMES.get(state_code, "unknown"),
        stateCode=state_code,
        connection=connection or "Not connected",
        mode=mode or "unavailable",
        ipv4=ipv4,
        gateway=nm_value("IP4.GATEWAY", "device", "show", device),
        carrier=carrier,
    )


def network_status():
    status = {}
    for device_type in DEVICE_TYPES:
        try:
            status[device_type] = interface_status(device_type)
        except Exception as error:
            status[device_type] = dict(
                interface="—",
                state="failed",
                stateCode=None,
                connection="Unavailable",
                mode="unknown",
                ipv4=[],
                gateway="",
                carrier=None,
                error=str(error)[:160],
            )
    return status


def request_system_action(action):
    if not SYSTEM_ACTION_LOCK.acquire(blocking=False):
        return False

    def worker():
        time.sleep(0.35)
        try:
            subprocess.run(
                ["/usr/bin/systemctl", "--no-block", action],
                check=True,
                capture_output=True,
                text=True,
                timeout=10,
            )
        except Exception as error:
            print(
                f"XYTheta system action {action!r} failed: {error}",
                file=sys.stderr,
                flush=True,
            )

    threading.Thread(target=worker, daemon=True).start()
    return True


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def respond(self, code, data):
        raw = json.dumps(data).encode()
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        origin = self.headers.get("Origin")
        if origin in ALLOWED_ORIGINS:
            self.send_header("Access-Control-Allow-Origin", origin)
            self.send_header("Vary", "Origin")
        self.send_header("Access-Control-Allow-Headers", "Content-Type")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
        self.send_header("Content-Length", str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def do_OPTIONS(self):
        origin = self.headers.get("Origin")
        if origin is not None and origin not in ALLOWED_ORIGINS:
            return self.respond(403, dict(error="Origin not allowed"))
        self.respond(200, {})

    def do_GET(self):
        try:
            if self.path == "/timeout":
                return self.respond(200, dict(minutes=read_timeout()))
            if self.path == "/screen-off":
                return self.respond(200, dict(minutes=read_screen_off()))
            if self.path == "/battery":
                return self.respond(200, battery_status())
            if self.path == "/status":
                brightness = (
                    int(BACKLIGHT.read_text()) if BACKLIGHT.exists() else 15
                )
                network = network_status()
                wifi = network["wifi"]
                return self.respond(
                    200,
                    dict(
                        active=wifi["connection"],
                        interface=wifi["interface"],
                        mode=wifi["mode"],
                        brightness=brightness,
                        wifi=wifi,
                        ethernet=network["ethernet"],
                    ),
                )
            if self.path == "/scan":
                device = wifi_device()
                current = nm(
                    "-g", "GENERAL.CONNECTION", "device", "show", device
                ).strip()
                if current and current != "--":
                    mode = nm(
                        "-g",
                        "802-11-wireless.mode",
                        "connection",
                        "show",
                        current,
                    ).strip()
                    if mode == "ap":
                        raise ValueError(
                            "Wi-Fi AP is active; scanning disabled to avoid "
                            "disrupting clients"
                        )
                output = nm(
                    "-t",
                    "-f",
                    "SSID,SIGNAL,SECURITY",
                    "device",
                    "wifi",
                    "list",
                    "ifname",
                    device,
                    "--rescan",
                    "yes",
                    timeout=25,
                )
                seen = set()
                networks = []
                for line in output.splitlines():
                    fields = re.split(r"(?<!\\):", line)
                    if len(fields) < 3:
                        continue
                    ssid = fields[0].replace("\\:", ":").strip()
                    if not ssid or ssid in seen:
                        continue
                    seen.add(ssid)
                    networks.append(
                        dict(
                            ssid=ssid,
                            label=(
                                f"{ssid}   ·   {fields[1]}%   ·   "
                                f"{fields[2]}"
                            ),
                        )
                    )
                return self.respond(200, dict(networks=networks))
            return self.respond(404, dict(error="Unknown endpoint"))
        except Exception as error:
            return self.respond(400, dict(error=str(error)))

    def do_POST(self):
        origin = self.headers.get("Origin")
        if origin is not None and origin not in ALLOWED_ORIGINS:
            return self.respond(403, dict(error="Origin not allowed"))
        try:
            length = int(self.headers.get("Content-Length", "0"))
            if length > 4096:
                raise ValueError("Request too large")
            body = json.loads(self.rfile.read(length))
            if self.path == "/timeout":
                value = body.get("minutes")
                if type(value) is not int or value not in ALLOWED_TIMEOUTS:
                    raise ValueError("Invalid timeout")
                validate_inactivity(value, read_screen_off())
                write_minutes(TIMEOUT_FILE, value)
                return self.respond(200, dict(minutes=value))
            if self.path == "/screen-off":
                value = body.get("minutes")
                if (
                    type(value) is not int
                    or value not in ALLOWED_SCREEN_OFFS
                ):
                    raise ValueError("Invalid screen-off timeout")
                validate_inactivity(read_timeout(), value)
                write_minutes(SCREEN_OFF_FILE, value)
                return self.respond(200, dict(minutes=value))
            if self.path == "/brightness":
                value = body.get("value")
                if type(value) is not int or not 1 <= value <= 31:
                    raise ValueError("Brightness must be 1-31")
                BACKLIGHT.write_text(str(value))
                return self.respond(200, dict(message="Brightness updated"))
            if self.path == "/connect":
                device = wifi_device()
                ssid = body.get("ssid", "")
                password = body.get("password", "")
                if (
                    not isinstance(ssid, str)
                    or not 1 <= len(ssid.encode()) <= 32
                    or "\x00" in ssid
                ):
                    raise ValueError("Invalid SSID")
                if not isinstance(password, str) or len(password) > 128:
                    raise ValueError("Invalid password")
                current = nm(
                    "-g", "GENERAL.CONNECTION", "device", "show", device
                ).strip()
                if current and current != "--":
                    mode = nm(
                        "-g",
                        "802-11-wireless.mode",
                        "connection",
                        "show",
                        current,
                    ).strip()
                    if mode == "ap":
                        raise ValueError(
                            "Wi-Fi is serving the plotter access point. "
                            "Switching this radio would disconnect clients."
                        )
                command = [
                    "device",
                    "wifi",
                    "connect",
                    ssid,
                    "ifname",
                    device,
                ]
                if password:
                    command += ["password", password]
                nm(*command, timeout=40)
                return self.respond(
                    200, dict(message="Connected to " + ssid)
                )
            action = SYSTEM_ACTIONS.get(self.path)
            if action:
                systemctl_action, required_confirmation = action
                if body.get("confirm") != required_confirmation:
                    raise ValueError("Explicit confirmation required")
                scheduled = request_system_action(systemctl_action)
                if not scheduled:
                    return self.respond(
                        409, dict(error="Another system action is pending")
                    )
                return self.respond(
                    202,
                    dict(message=f"{systemctl_action.title()} requested"),
                )
            return self.respond(404, dict(error="Unknown endpoint"))
        except Exception as error:
            return self.respond(400, dict(error=str(error)))


def main():
    ThreadingHTTPServer(("127.0.0.1", 8765), Handler).serve_forever()


if __name__ == "__main__":
    main()
