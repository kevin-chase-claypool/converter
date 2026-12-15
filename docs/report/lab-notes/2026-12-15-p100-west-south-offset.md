# Lab Note: 2026-12-15 - P100 west/south follow-up offset

## Objective

Encode the operator-requested follow-up P100 adjustment: move the registered
center 0.200 mm west and 0.200 mm south from the `2.30 / 1.21` source frame.

## Configuration

- Hardware revisions: installed RP23CNC / `RP23U5XBB` V1.01 and production
  integrated toolhead.
- Wiring/pin map: unchanged from the verified P100/P113 path.
- Firmware commit/build: repository baseline `0249e852` plus this local P100
  source revision.
- grblHAL settings: unchanged.
- Converter settings/sample: unchanged; no artwork or bed-compensation offset
  was modified.
- Instruments: operator-requested P100 centerpoint delta; no DRO values were
  supplied.
- Controller endpoint: `10.10.10.2`, FTP port 21 and Telnet port 23.
- Host adapter: ASIX AX88178 `Ethernet 3`, reported `Disconnected` with
  `10.10.10.100/24` in `Deprecated` state.

## Code, commands, and configuration used

```text
#<sensor_to_pen_x> = 0.0
#<sensor_to_pen_y> = -29.4892
#<axis_center_correction_x> = 2.10
#<axis_center_correction_y> = 1.01
G10 L20 P1 X[[#<sensor_to_pen_x> - #<axis_center_correction_x>]] Y[[#<sensor_to_pen_y> - #<axis_center_correction_y>]]
```

The resulting registration write is:

```text
G10 L20 P1 X-2.10 Y-30.4992
```

Validation commands:

```powershell
python tools\validate_homing_macro.py
python tools\check_macros.py
```

Reachability and upload commands:

```powershell
Get-NetAdapter -Name 'Ethernet 3' | Select-Object Name,Status,LinkSpeed
Get-NetIPAddress -InterfaceAlias 'Ethernet 3' -AddressFamily IPv4
ping.exe -n 2 -w 1500 10.10.10.2
Test-NetConnection 10.10.10.2 -Port 21 -InformationLevel Quiet
Test-NetConnection 10.10.10.2 -Port 23 -InformationLevel Quiet
```

```python
import ftplib

ftp = ftplib.FTP(timeout=15)
ftp.connect("10.10.10.2", 21, timeout=15)
```

## Procedure

1. Apply 0.200 mm west and 0.200 mm south to the active `2.30 / 1.21` source.
2. Keep `sensor_to_pen` unchanged.
3. Validate macro syntax, the pinned P100 safety contract, and all repository
   macros.
4. Check the direct Ethernet link and controller before attempting FTP upload.

## Results

- Required movement: 0.200 mm west and 0.200 mm south.
- Previous correction: X `2.30`, Y `1.21`.
- New values: X `2.10`, Y `1.01`.
- P100 file size: 16,281 bytes.
- P100 SHA-256:
  `3f173a876dbb9f544eb43f573273344a15f30b32024c3283ceaf2b20c6c8f9d0`.
- `validate_homing_macro.py` passed.
- All 17 repository macros passed `check_macros.py`.
- `Ethernet 3` reported `Disconnected`; `10.10.10.100/24` was `Deprecated`;
  ping to `10.10.10.2` lost both packets; FTP port 21 and Telnet port 23 both
  failed.
- The FTP connect timed out. The operator then copied the validated
  16,281-byte `2.10 / 1.01` macro to the controller microSD card, making it
  the active controller revision. The operator subsequently ran `G65 P113`
  and reported that registration completed fine.

## Difficulties and corrective actions

The preceding 16,051-byte `2.30 / 1.21` revision was uploaded successfully
earlier on 2026-12-15. The subsequent FTP connection for this revision timed
out because the direct Ethernet adapter was physically disconnected at the
Windows host. The host retained its prior address in `Deprecated` state, so
the failure was the link state rather than a recoverable route. The operator
deployed the validated macro to the controller manually through its microSD
card and then ran the registration macro.

No host address or controller-network setting was changed while the media was
disconnected. The corrective action is to restore the physical controller link
and confirm the adapter is up before uploading.

## Interpretation

The repository source encodes the requested 0.2 mm west and 0.2 mm south
adjustment and passes the established P100 safety checks. The operator copied
the validated 16,281-byte `P100.macro` to the controller microSD card, so
`2.10 / 1.01` is the active controller revision. The operator then ran the
registration macro and reported that it completed fine. A quantitative
rotation-center sheet or full four-color print remains the next overlap
acceptance check.

## Decisions and next action

1. Keep P100 `2.10 / 1.01` fixed while checking the row-locked four-color set.
2. If any residual remains, measure it with a short rotation-center coupon
   before changing P100 or the compensation profile.

Evidence links:

- [M-08 registration test](../../testing/TEST_PLAN.md)
- [Change note](../../changes/rp23cnc-software/2026/2026-12-15-p100-west-0-2-south-0-2.md)
- [Engineering-log event](../../project/ENGINEERING_LOG.md#elog-20261215-p100-west-south-offset)
- [Current P100 source](../../../firmware/grblhal/macros/P100.macro)
