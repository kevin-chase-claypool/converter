# ioSender-to-Converter Compatibility Review

**Review date:** 2026-09-05
**Scope:** SVG converter output, ioSender 2.0.47 streaming, installed RP23CNC
grblHAL baseline, and the intended `G65 P100 Q0` startup path.

## Result

The intended workflow is compatible in principle, but it is **not ready for
unconditional “convert, run P100, then print” operation**. ioSender is an
appropriate sender for grblHAL and does not need a translation layer; the
converter defaults and program-header discrepancies have been corrected in
software. Uncommissioned P100 prerequisites and unverified machine/toolhead
behavior still block direct printing.

On 2026-12-12, stable ioSender `2.0.48` was staged as a source-only fork under
[`../../v2/forks/ioSender`](../../v2/forks/ioSender/FORK.md). It is not buildable
on the current machine as-is and is not part of the active Converter V2
solution. This staging does not change the streaming readiness result above.

## Confirmed compatible subset

The converter's intended non-Z output uses `G21`, `G90`, `G0`/`G1` with `X`,
`Y`, `A`, and `F`, `M3`, `M5`, `G4 P<seconds>`, and `M2`. This is within the
grblHAL G-code subset recorded in the repository's F-02 parser dry run. The
official [ioSender repository](https://github.com/terjeio/ioSender) describes
ioSender as a G-code sender for grblHAL/Grbl with program-running, settings,
and macro support. grblHAL declares `G94` as the default units-per-minute feed
mode and supports `G21`, `G90`, `G54`, `M3`/`M5`, and `M2` in its official
[G-code definitions](https://github.com/grblHAL/core/blob/master/gcode.h).

## Discrepancies and blockers

| Priority | Finding | Evidence | Required resolution |
|---|---|---|---|
| Resolved in software | **The converter defaulted to Z mode.** The default now uses the required M5/M3 pen contract and emits no Z words. This machine has no wired Z motor. | `Settings.include_z = False`; regression coverage inspects default generated output. | Re-run F-02 with a newly generated default file on the installed controller before direct streaming. Keep **Use Z axis** disabled. |
| Resolved in software | **The generated header omitted `G94` and `G54`.** The header now explicitly establishes `G21`, `G90`, `G94`, `G17`, and `G54` before any motion. | Regression coverage inspects the generated preamble. | Re-run F-02 with a newly generated default file; retain self-contained modal setup in future output changes. |
| Stop | **P100 Q0 cannot currently be the automatic startup step.** | `P100.macro` sets `#<commissioned> = 0` and aborts Q0. The installed baseline build configuration has `PROBE_ENABLE=0`, while the macro requires probe input, NGC expressions, filesystem macros, Aux0, and PRB. | Build/install the stated candidate features, commission constants and sensor-to-pen offset, then pass F-08, E-18, M-08, M-09, and M-10 before enabling Q0. |
| Stop | **M3/M5 pen behavior is not yet authorized for production strokes.** | Firmware documentation leaves F-05/E-18 mapping and normal M5 clearance validation open; T-01H/T-01J remain required. | Verify actual spindle-enable polarity, M3 contact, M5 clearance, dwell values, and repeated no-drag cycles. |
| Hold | **Radius-aware combined X/Y/A timing remains a host-side estimate.** | The converter computes a coordinated feed from mixed X/Y/A motion. Exact grblHAL `1.1f.20260908` source shows `$701=0`, so G94 uses the legacy mixed-unit vector the converter currently models. `$701` changes feed interpretation, not shared block synchronization. The repository keeps M-06 open for physical timing and tracking. | Run M-06 after X rate and M-03 calibration. Compare commanded blocks, actual elapsed time, and position repeatability at inner/mid/outer radii, including the paired compensated/uncompensated tracking test. Do not rely on preview runtime for production scheduling before this pass. |
| Hold | **X-axis limits, scaling, homing, and complete plot envelope are unfinished.** | X rate and X M-03 dimensional calibration are open; homing/limits and coordinated motion remain open in the roadmap. | Finish X M-02/M-03 and homing/limit validation before allowing an unattended file run. |

## Required self-contained program contract

Every default saved drawing file now begins with this self-contained
modal/safety preamble:

```gcode
G21
G90
G94
G17
G54
M5
G4 P<configured pen-up dwell in seconds>
```

It should then use only `G0/G1 X/Y/A F`, `M3`, `M5`, `G4 P...`, and final `M2`.
`A` remains motor-shaft degrees. The file must not contain Z words for the
force-controlled configuration.

## Safe operator sequence after all gates pass

1. Connect ioSender to the confirmed RP23CNC grblHAL build and verify `Idle`.
2. Run `G65 P100 Q0`; require its explicit successful completion message and
   `G54 X0 Y0 A0` ready state. Do not stream a drawing after an abort.
3. Load the converted file, inspect the first lines for the self-contained
   preamble and absence of Z words, then use ioSender's preview/3D view as a
   path sanity check.
4. Stream the program with the pen in its tested profile. `M3` engages contact;
   `M5` confirms clear before travel.

## Configuration recovery set

ioSender and grblHAL store independent configuration layers:

- ioSender `App.config`: network address, window/viewer settings, jog presets,
  and host macro buttons.
- grblHAL `$$`: steps/mm, rates, acceleration, homing, network, I/O, and other
  controller settings.
- grblHAL offsets: G54 through G59 work-coordinate data.

The committed ioSender recovery snapshot is
[`config/iosender/ioSender-App.config`](../../config/iosender/ioSender-App.config).
It preserves the direct Ethernet target `10.10.10.2:23` and the
`HOME + REGISTER` / `PEN UP + PARK` macros. Use
`backup-iosender-config.bat` after changing sender settings and
`restore-iosender-config.bat` to preserve and replace a broken config.

The complete 2026-10-25 controller settings and offsets are
[`settings-2026-10-25.txt`](../../firmware/grblhal/config/settings-2026-10-25.txt)
and
[`offsets-2026-10-25.nc`](../../firmware/grblhal/config/offsets-2026-10-25.nc).
Never restore all three by copying one file: restore ioSender from
`App.config`, restore `$$` settings through the sender/controller settings
workflow, and review the guarded `offsets.nc` program before execution.

## External-source note

ioSender does not compensate for missing program modes or disabled controller
features; it streams the program to grblHAL. The official grblHAL source marks
`G94` as the default feed mode, while its
[changelog](https://github.com/grblHAL/core/blob/master/changelog.md) records
rotary-feed handling as a build/configuration concern. Therefore the generated
file must explicitly establish its modes, and M-06 remains the authoritative
machine-side verification for this mixed linear/rotary plotter.
