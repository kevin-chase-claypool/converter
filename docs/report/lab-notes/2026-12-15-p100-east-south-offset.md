# Lab Note: 2026-12-15 - P100 east/south registration offset

## Objective

Encode the operator-reported correction from another P100 centerpoint
calibration: move the registered center 1.000 mm east and 0.300 mm south.

## Configuration

- Hardware revisions: installed RP23CNC / `RP23U5XBB` V1.01 and production
  integrated toolhead.
- Wiring/pin map: unchanged from the verified P100/P113 path.
- Firmware commit/build: repository baseline `3c806eba` plus this local P100
  source revision.
- grblHAL settings: unchanged.
- Converter settings/sample: unchanged; no artwork or bed-compensation offset
  was modified.
- Instruments: operator P100 centerpoint calibration observation; no DRO delta
  was supplied.
- Controller endpoint: `10.10.10.2`, FTP port 21 and Telnet port 23.

## Code, commands, and configuration used

```text
#<sensor_to_pen_x> = 0.0
#<sensor_to_pen_y> = -29.4892
#<axis_center_correction_x> = 2.30
#<axis_center_correction_y> = 1.21
G10 L20 P1 X[[#<sensor_to_pen_x> - #<axis_center_correction_x>]] Y[[#<sensor_to_pen_y> - #<axis_center_correction_y>]]
```

The resulting registration write is:

```text
G10 L20 P1 X-2.30 Y-30.6992
```

Validation commands:

```powershell
python tools\validate_homing_macro.py
python tools\check_macros.py
```

Reachability and upload commands:

```powershell
Test-NetConnection 10.10.10.2 -Port 21 -InformationLevel Quiet
Test-NetConnection 10.10.10.2 -Port 23 -InformationLevel Quiet
```

```python
import ftplib
from pathlib import Path

local = Path(r"firmware\grblhal\macros\P100.macro")
listing = []
ftp = ftplib.FTP(timeout=15)
ftp.connect("10.10.10.2", 21, timeout=15)
ftp.login()
ftp.retrlines("LIST", listing.append)
with local.open("rb") as source_file:
    ftp.storbinary("STOR P100.macro", source_file)
ftp.retrlines("LIST", listing.append)
ftp.quit()
```

## Procedure

1. Read the controller listing before editing to identify the active P100 base.
2. Apply 1.000 mm east and 0.300 mm south to the verified `1.30 / 1.51`
   correction.
3. Keep `sensor_to_pen` unchanged.
4. Validate macro syntax, the pinned P100 safety contract, and all repository
   macros.
5. Upload the validated `P100.macro` over binary FTP and list the remote file
   again.

## Results

- Required movement: 1.000 mm east and 0.300 mm south.
- Pre-upload remote file: 15,819 bytes, dated November 24 2026, matching the
  prior `1.30 / 1.51` tracked source.
- New values: X `2.30`, Y `1.21`.
- P100 file size: 16,051 bytes.
- P100 SHA-256:
  `b8e2ca8051d2ff670e8d50692d3c4ff1e8062c6f17daa7b21d97224e30c08bfa`.
- `validate_homing_macro.py` passed.
- All 17 repository macros passed `check_macros.py`.
- Binary FTP upload returned `226 Closing data connection`.
- Post-upload listing reported 16,051 bytes, matching the local source.

## Difficulties and corrective actions

The FTP service listed the remote file reliably, but a binary `RETR` of the
pre-edit file timed out. The 15,819-byte size and November 24 listing date
matched the tracked source exactly, so the active base was established from
that listing rather than from an older deployment-pending note. The FTP
listing after upload uses the controller's default date and is not reliable
for chronology; the matching byte count establishes the transferred size.

No physical post-upload registration or rotation check was performed in this
session.

## Interpretation

The source and controller now carry the requested translation in the
registration correction while preserving the measured TMAG-to-pen geometry and
P100's single ownership of the registered frame. This does not establish the
physical residual until the updated registration is exercised.

## Decisions and next action

1. Run `G65 P113`.
2. Confirm the parked pen center relative to the prior calibration.
3. Rotate the bed under the lifted pen and record A0/A180 vectors if a residual
   remains.

Evidence links:

- [M-08 registration test](../../testing/TEST_PLAN.md)
- [Change note](../../changes/rp23cnc-software/2026/2026-12-15-p100-east-1-south-0-3.md)
- [Engineering-log event](../../project/ENGINEERING_LOG.md#elog-20261215-p100-east-south-offset)
- [Current P100 source](../../../firmware/grblhal/macros/P100.macro)
