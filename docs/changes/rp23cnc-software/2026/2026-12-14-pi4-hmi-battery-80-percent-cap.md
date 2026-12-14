---
id: RPSW-20261214-001
date: 2026-12-14
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - hmi/pi/xytheta-battery-guard.py
  - hmi/deploy/xytheta-battery-guard.service
  - hmi/deploy/xytheta-battery.modules-load.conf
  - hmi/tests/test_battery_guard.py
  - RPI4-HMI
  - Geekworm X728 V2.5
tags:
  - raspberry-pi
  - hmi
  - ups
  - battery
  - charge-control
  - x728
  - max17043
  - i2c
  - gpio16
  - systemd
  - battery-longevity
related:
  - camera-inspection/hardware-inventory.md
  - camera-inspection/touchscreen.md
  - docs/hardware/POWER_DISTRIBUTION.md
  - docs/hardware/WIRING_TABLE.md
  - docs/integration/INTERFACES.md
  - docs/report/lab-notes/2026-12-14-rpi4-hmi-x728-charge-control.md
---

# Cap the RPI4-HMI X728 battery at 80%

## Summary

RPI4-HMI now stops charging its Geekworm X728 V2.5 battery at **80%** and
resumes at **75%** instead of charging indefinitely toward 100%. A root-owned
systemd service reads the MAX17043 fuel gauge over I²C and controls X728 GPIO16
with fail-closed startup and a 5-percentage-point hysteresis band.

## Reason

Holding two-cell Li-ion batteries at their full-charge voltage accelerates
capacity loss. The X728 V2.5 is the first revision with battery charge control
on GPIO16, but the Pi had neither I²C enabled nor any software driving that
input. The owner identified the V2.5 board and removed the `CHG Ctrl` jumper
on the south pair SW(3)–SE(4), leaving the north-pair `Auto ON` jumper intact.

## Implementation

- Added [`hmi/pi/xytheta-battery-guard.py`](../../../../hmi/pi/xytheta-battery-guard.py).
  It reads MAX17043 registers `0x02` (VCELL) and `0x04` (SOC) from `/dev/i2c-1`
  at address `0x36`, validates the decoded voltage and percentage, and polls
  every 30 seconds.
- The policy disables charging at `>=80%`, enables it at `<=75%`, and holds the
  last valid decision between those values. A missing or corrupt persisted
  state inside the dead band fails closed with charging disabled.
- GPIO16 is driven with `lgpio`: **high = charging enabled**, **low = charging
  disabled**. Invalid I²C reads leave the last GPIO output unchanged and retry.
  Service exit releases the line, which returns the open-jumper X728 to its
  charging-disabled default.
- Added [`xytheta-battery-guard.service`](../../../../hmi/deploy/xytheta-battery-guard.service)
  with state/runtime directories, restart-on-failure, and filesystem/network
  hardening. `WorkingDirectory=/run/xytheta-battery` is required because the
  Python `lgpio` module creates its notification FIFO in the current working
  directory.
- Enables the Pi I²C1 bus with `dtparam=i2c_arm=on` and ships
  [`xytheta-battery.modules-load.conf`](../../../../hmi/deploy/xytheta-battery.modules-load.conf)
  for `/etc/modules-load.d/xytheta-battery.conf`.
- Publishes read-only live status at `/run/xytheta-battery/status.json` and
  persists the last valid decision at `/var/lib/xytheta-battery/state.json`.
  No browser control or direct GPIO override was added.

## Verification

- Running `hmi/tests/test_battery_guard.py` with Python 3.13 passed all 8 tests:
  observed-register decoding, implausible-value rejection, high-battery startup,
  75/80 hysteresis and transition edges, persisted-state restore, corrupt-state
  fail-closed behavior, invalid-threshold rejection, and I²C-error state
  preservation.
- After enabling I²C1, the bus returned only `0x36` (MAX17043) and `0x68`
  (DS1307 RTC). The fuel gauge returned VERSION `0x0002`, CONFIG `0x9700`, and
  an initial `96.23%` / `4.155 V`.
- A controlled polarity test with the guard stopped measured `4.1538 V` at
  GPIO16 low, `4.2275–4.2287 V` with GPIO16 high, and `4.1575 V` after returning
  low. This resolves the conflicting polarity statements in third-party
  X120x/X728 notes in favor of the official X728 V2.5 behavior.
- The service started with GPIO16 output low and reported `95.92%` /
  `4.154 V`, charging disabled. After a reboot, `dtparam=i2c_arm=on` produced
  `/dev/i2c-1`, the service was enabled and active, GPIO16 remained output low,
  and status reported `96.08%` / `4.155 V`, charging disabled.
- Killing the main process with `SIGKILL` caused systemd to restart it after
  five seconds; GPIO16 stayed output low and the new process again reported
  charging disabled at `96.08%`.
- The physical hysteresis cycle passed. After external power was removed,
  `GPIO6` reported power loss and the guarded pack discharged from `96.08%`.
  At `79.93%` it correctly held charging disabled inside the dead band; at
  `74.88%` / `3.922 V` on 13:55:01 it logged **charging enabled**. External
  power was restored, and at `80.26%` / `4.144 V` on 14:50:02 it logged
  **charging disabled**. At 15:08:34, GPIO16 was still output low, cell voltage
  had fallen to `4.050 V`, and the MAX17043 estimate had settled to `81.73%`
  with no further charging transition.

## Struggles and rejected approaches

- The first service run failed because importing `lgpio` creates `.lgd-nfy*` in
  the current directory, while the unit's hardened filesystem made `/`
  read-only. Setting the writable `WorkingDirectory=/run/xytheta-battery`
  corrected it; both an explicit restart and a full system reboot then passed.
- The community X120x driver marks X728 support as experimental and describes
  the charge-control polarity opposite to Geekworm's X728 V2.5 documentation.
  Installing that DKMS module was rejected in favor of a small local service
  using the official pin mapping; the live voltage step confirmed the chosen
  polarity.
- A manual diagnostic import initially omitted the module's `sys.modules`
  registration and hit Python 3.13 dataclass processing. Registering the module
  fixed the test harness; product behavior did not change.

## Risks and follow-up

- MAX17043 state-of-charge settling can read above the commanded stop point:
  after the `80.26%` cutoff the estimate reached `81.73%` while GPIO16 remained
  low and cell voltage fell. The charger stayed off and the control state
  remains latched disabled until the reading falls to 75%. Characterize this
  gauge drift and decide whether the control target needs additional margin or
  a documented calibration cycle.
- With `CHG Ctrl` open, the X728 does not charge while the Pi is powered off.
  Refitting that jumper restores unconditional charging but defeats the cap.
- The battery guard is not yet shown in the HMI Pi settings screen. A future
  read-only indicator may consume the status snapshot without adding an
  override.
- Exact 18650 cell model/capacity, loaded runtime, enclosure thermal margin,
  and low-battery shutdown integration remain uncharacterized.
- Polling is userspace policy with a 30-second period; there is no hardware
  comparator that can stop charging if Linux hangs while GPIO16 remains high.
  The project should treat the X728 protection circuitry as the hardware
  backstop; the one-time physical cycle passed, but this remains a userspace
  rather than hardware-enforced 80% policy.

## Files

- `hmi/pi/xytheta-battery-guard.py`: MAX17043 reader, GPIO16 driver, hysteresis
  policy, status/state persistence, and systemd main loop.
- `hmi/deploy/xytheta-battery-guard.service`: installed service definition.
- `hmi/deploy/xytheta-battery.modules-load.conf`: `/etc/modules-load.d` entry
  for `i2c-dev`.
- `hmi/tests/test_battery_guard.py`: dependency-free policy and decoding tests.
- `docs/report/lab-notes/2026-12-14-rpi4-hmi-x728-charge-control.md`: raw
  bench measurements and procedure.
- `docs/hardware/WIRING_TABLE.md`: X728 pin/jumper rows and revision 5.6.
- `docs/hardware/POWER_DISTRIBUTION.md` and `docs/hardware/BOM.md`: current HMI
  power state and hardware record.
- `docs/integration/INTERFACES.md`: battery-guard status snapshot contract.
- `hmi/README.md`, `camera-inspection/hardware-inventory.md`,
  `camera-inspection/touchscreen.md`, and `camera-inspection/roadmap.md`:
  current RPI4-HMI operating state, completed physical-cycle result, and
  post-cutoff gauge-settling follow-up.
