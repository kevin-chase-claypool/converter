# Project Roadmap

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [V2 directory](../GUIDE.md) · [Lab notes](../BENCH.md) · [Design decisions](../DECISIONS.md)

[Phase gates](#phase-gates) · [Host V2 modernization](#host-v2-modernization) · [Known technical debt](#known-technical-debt) · [Next concrete task](#next-concrete-task)

## Checklist rules

- `[ ]` means not completed or not yet verified.
- `[x]` means completed with evidence.
- Check a phase gate only when its exit condition and every required task are complete.
- Link completed hardware/test tasks to a test ID, lab note, measurement, photo, or commit.
- Partial work stays unchecked; explain partial status in the engineering log.

**2026-11-26 converter rollback:** the owner directed a return to the last
stable converter state before the Reddit-inspired CMYK work. Windows software
is back at commit `2a52202`; later 2026-11-22 through 2026-11-26 converter
status entries below are historical and superseded by `WSW-20261126-005`.
Independent P100, firmware, and physical-calibration records remain current.
Any removed converter feature must be reintroduced as a separately validated
task rather than treated as the active production path.

## Phase gates

- [x] **Phase 0 - Repository organization**
  Exit: getting-started guide, engineering log, interfaces, BOM, wiring table, roadmap,
  tests, firmware placeholders, and report structure exist.
- [ ] **Phase 1 - Electrical characterization**
  Exit: Received components are measured and compatibility gates are resolved.
- [ ] **Phase 2 - RP23CNC/grblHAL baseline**
  Exit: Board flashes, accepts commands, and toggles unpowered axis outputs.
- [ ] **Phase 3 - Single-axis motion**
  Exit: One motor homes and moves repeatably at conservative settings.
- [ ] **Phase 4 - Three-axis motion**
  Exit: X/Y/A are calibrated and coordinated sample G-code runs without a tool.
- [ ] **Phase 5 - Toolhead bench loop**
  Exit: Lift, seek, force hold, and faults work independently.
- [ ] **Phase 6 - System integration**
  Exit: M3/M5 controls the toolhead and a calibration drawing completes.
- [ ] **Phase 7 - Validation and report**
  Exit: Measurements, plots, photos, results, failures, and limitations are documented.

## Phase 0: repository organization

- [x] Create a single contributor guide.
- [x] Define the system architecture and subsystem boundaries.
- [x] Create the hardware BOM.
- [x] Create the authoritative master wiring table.
- [x] Create the integration interface contract.
- [x] Create the test plan and lab-note template.
- [x] Create the chronological engineering log containing successes and struggles.
- [x] Create categorized, indexed change histories for Windows software, RP23CNC software, and hardware.
- [x] Create firmware configuration and toolhead-control placeholders.
- [x] Push the organized project to GitHub.

## Phase 1: electrical characterization

- [ ] Inventory and photograph the RP23CNC Assembly and Ethernet Kits and PCB revision. (`E-16`)
- [ ] Solder and inspect required RP23CNC connectors and Ethernet components. (`E-17`)
- [ ] Identify and photograph exact driver, sensor, and module revisions.
- [ ] Verify MEISHILE S-120-12 terminal labels and protective-earth continuity. (`E-11`)
- [ ] Measure S-120-12 no-load output and adjustment range. (`E-11`)
- [ ] Measure stepper coil pairs and resistance. (`E-01`)
- [ ] Document TB6600 switch tables and input behavior from the received units. (`E-02`, `E-03`)
- [x] Measure N20 motor no-load and current-limited stall current. (`E-05` passed; bounded `E-06` passed at 6.0 V / 0.20 A limit / 0.18 A stall with 10 repeats; thermal characterization remains separate)
- [ ] Replace the failed HX711 force-sensing path with the selected CS1238,
  then calibrate the 300 g load cell with raw data and reproducible
  final-paper figures. (`E-07C`, `E-09C`; existing `E-07` failed)
- [ ] Measure installed CS1238 sample rate and RMS noise. (`E-08C`; existing
  HX711 `E-08` is historical only)
- [ ] Verify TMAG5273 readings with the intended magnet and geometry. (`E-09`)
- [x] Verify Pololu D36V50F6 input/output polarity and fixed 6.0 V output. (`E-14`; 6.05 V constant, 2026-09-08)
- [ ] Reconfirm the completed toolhead perfboard's GP6→`EEP` sleep and `ULT` fault→GP7 behavior after the corrected firmware reflash. (`E-14B`; prior opposite-role interpretation superseded 2026-09-13)
- [ ] Function-check the confirmed DRV8833 labels: GP6→`EEP` sleep and `ULT` fault→GP7, then record J2 state. (`E-14C`; corrected mapping pending re-test)
- [ ] Characterize Pololu D36V50F6 voltage, ripple, current, and temperature with actuator load. (`E-15`)
- [x] Characterize toolhead-mounted Pololu S7V8F5 5.0 V output with RP2350/sensors active and actuator moving. (`E-15A`; owner reported prior TMAG test passed, 2026-09-08.)
- [ ] Complete the measured power budget.
- [ ] Select branch fuses, wire gauges, connectors, and distribution hardware.
- [ ] Update every affected master-wiring-table row with evidence.

## Phase 2: controller baseline

- [x] Confirm RP23CNC soldering/continuity inspection passed before power. (`E-17`; passed 2026-08-14)
- [x] Record the exact RP23CNC board revision. (`RP23U5XBB V1.01`; 2026-06-09 board inspection lab note)
- [ ] Build or obtain current RP23CNC-compatible grblHAL firmware.
- [ ] Archive the exact source commits, board target, plugins, and build options.
- [x] Flash and identify the expected firmware. (`F-01`; passed 2026-08-14)
- [ ] Confirm USB communication.
- [ ] Confirm Ethernet communication if required.
- [x] Confirm converter G-code subset parsing. (`F-02`; passed 2026-08-14)
- [x] Confirm unpowered STEP/DIR output pins and polarity. (`F-03`; passed 2026-08-14)
- [ ] Confirm limit input behavior and polarity. (`F-04`)
- [ ] F-04 temporary-switch harness: verify X/Y roller switches with short leads before permanent drag-chain routing.
- [ ] Measure the drawer-side drag chain's internal envelope and bend radius against every planned moving cable; replace it if the 4C shielded cable plus the remaining required conductors cannot move freely with margin.
- [ ] Design CAD strain-relief features for the X, Y, and A motor wire harnesses. Acceptance: each feature grips the harness cable jacket rather than individual conductors, preserves bend radius and service slack, prevents terminal load under normal motion, and keeps the X PE sheath termination electrically and mechanically undisturbed.
- [x] Confirm M3/M5 tool output behavior. (`F-05`; 2026-09-23: the spindle
  `ENA` output is active-high by default, so the controller sets `$16=1`
  (invert spindle enable). M3 drives the pen down and M5 lifts it, with the
  pen-up fail-safe intact. `F-05A` passed 2026-09-29.)
- [ ] Verify B07WFGTNQC optocoupler channel direction, polarity, input current, output-side 3.3 V compatibility, and safe RP2350 logic levels before wiring `M3/M5` or `HOME_ARM`.
- [ ] Save a complete `$` settings dump and verify persistence. (`F-06`)

## Phase 3: single-axis motion

- [ ] Verify each TB6600's current and microstep configuration. Baseline: X/Y 16 microsteps and A 8 microsteps, all at 1.5 A/phase; the A drive is nominally 12:1 and measures 4331.97 A motor-degrees (19,253 pulses) per bed revolution.
- [ ] Connect one motor without mechanics attached.
- [ ] Complete low-speed jog test. (`M-01`)
- [ ] Measure motor and driver temperature.
- [ ] Ramp rate and acceleration to find a stable operating limit. (`M-02`)
- [ ] Configure a conservative margin below the measured limit.
- [ ] Install and verify that axis's home/limit switch.

## Phase 4: three-axis motion

- [x] Correct the converter's production defaults and self-contained program
  preamble: non-Z M3/M5 mode plus explicit `G21 G90 G94 G17 G54`.
- [ ] Re-run F-02 with a newly generated default file before allowing ioSender
  direct-stream operation.
- [ ] Repeat driver and motor bring-up for X, Y, and A.
- [x] Determine and calibrate X/Y steps per millimeter. (`M-03`; Y: 2026-09-05,
  X: 2026-09-06)
- [x] Implement radius-aware A-axis feed planning in the converter so a target
  tangential writing speed remains bounded as pen radius changes; the software
  handles the 12.03324:1 motor-degree contract, combined XY/A feed, controller caps,
  and the near-center limit. (2026-09-05; M-06 hardware validation remains.)
- [ ] Set A steps per motor-shaft degree. (`M-04`)
- [x] Establish the effective bed ratio. (M-05 coarse check passed 2026-09-05;
  three P112 surveys measured 4331.97 A motor-degrees per bed revolution, now
  used as `theta_drive_ratio = 12.03324`. See `WSW-20260930-001`.)
- [ ] Tune max rate and acceleration one axis at a time.
- [ ] Complete M-07 hard/soft-limit behavior. X/Y physical homing passed on
  2026-09-06 with a repeatable XY-only cycle. The conservative X/Y software
  envelope (`$130=455`, `$131=446`, `$20=$40=1`) was enabled on 2026-09-07;
  controlled boundary rejection/recovery and production G54 registration remain
  open. (`M-07`)
- [ ] Complete M-06 coordinated X/Y/A validation. Initial pen-free symmetric
  repeatability smoke test passed through `F20000` on 2026-09-06, and the
  pen-free converter-generated house-and-sun sample returned exactly to G54
  `X0 Y0 A0` on 2026-09-07. The 2026-09-08 controlled radius sweep also
  reportedly completed perfectly and returned exactly to all G54 reference
  marks. Its actual 1:15.05 motion interval was 2.14× faster than the 2:40.58
  preview; the converter now applies their `0.467368` ratio as a display-only
  motion-time calibration. A like-for-like repeat or per-radius elapsed times
  remain before further estimator refinement. The converter now centers SVG output at G54 zero
  and the replacement sample exercises both A directions. (`M-06`)
  Status 2026-10-25: exact grblHAL `1.1f.20260908` source confirms one shared
  planner block and step-event count for X/Y/A; `$701=0` changes feed
  interpretation, not synchronization. A one-sheet XY-only versus rotating
  compensated/uncompensated discriminator with `F350/700/1200`, normal and
  reverse sweeps, X/Y-dominant paths, inner-radius cases, and pen-up round
  trips is generated at
  `samples/gcode/bed-compensation-motion-test.gcode` and awaits the physical
  run.
- [x] Run a pen-free converter-generated sample G-code. (House-and-sun sample
  passed 2026-09-07; it does not replace the controlled M-06 radius sweep.)
- [ ] **Post-M-06 converter refinement — time-optimal X/Y/A candidate cost.**
  The current theta candidate selector minimizes a weighted combined-distance
  cost across X, Y, and A motor degrees; it does not yet rank alternatives by
  measured per-axis rate/acceleration limits and grblHAL look-ahead behavior.
  After M-06 records those observations, evaluate candidate orientations by
  predicted coordinated block time. Preserve the 12.03324:1 A motor-degree contract,
  output geometry, and existing safe caps. Acceptance: representative
  inner/mid/outer-radius paths show no lost steps or geometry change, and the
  predicted ordering agrees with measured elapsed time within a documented
  tolerance.
- [ ] **Calibrate the residual rotating-bed centre offset.**
  Problem: opposite-quadrant portions of a rotating-bed print can separate
  because G54 X0/Y0 is a small vector `C` away from the true rotation axis;
  the returned-bed displacement is `e(theta) = C - R(-theta)C`, reaching `2C`
  at a half-turn. Benefit: the precision error can be removed at the single P100
  ownership point instead of requiring XY-only printing. The cross-replay
  generator and least-squares fitter are implemented (`WSW-20261023-002`).
  Acceptance: run `rotation-center-calibration.gcode` after `G65 P113`,
  measure the raw X/Y gaps at 90/180/270, subtract the 20 mm pair baseline,
  apply the fitted P100 constants, re-register, and show every gap returns to
  the baseline within the remaining mechanical tolerance; if fit residual
  stays above 0.20 mm, resolve bed plane/runout instead of forcing the centre
  constants. Status 2026-10-23: the first photo-derived run had a control
  within ~0.1 mm but 0.350 mm RMS / 0.412 mm max centre-model residual; P100
  remains unchanged pending bed-plane/runout separation. A 12-station balanced
  layout and companion CSV are now generated (`WSW-20261023-003`) for the
  required spatial-repeat measurement. The first dense run showed a 1.421 mm
  A=0 Y spread across positions and a centre-model maximum residual of
  0.551 mm; a second photo reproduced the spatial spread and a 0.501 mm
  maximum residual. A full-field one-pen sheet now measures A=0 spatial error,
  fixed-position 90/180/270 response, and an A=0 control at 37 stations, with
  four fiducials and isolated lanes. `tools\analyze_bed_error_calibration.py`
  validates complete measurements, correlates them with the bed mesh, performs
  leave-one-station-out validation, and emits an optional
  `theta-bed-compensation-v2` profile for the host planner. The converter
  applies that residual map to saved G-code after theta planning and P100
  registration, supports exact compensated preview, rejects uncovered artwork,
  and caps each correction at 5 mm (`WSW-20261023-004`). Fast interactive
  preview now displays nominal X/Y by default (`WSW-20261023-007`). The first
  full-field photo resolved all 189 markers: A=0 spatial error was 0.292 mm RMS
  / 0.537 mm maximum, leave-one-station-out profile prediction was 0.197 mm RMS
  / 0.552 mm maximum with 66.1 % improvement, and the fitted profile passed the
  software gates at a 1.331 mm worst correction. The bed mesh has mixed correlations
  (A=0 Y `r=-0.548`, 90-degree `r=-0.574`, 270-degree `r=+0.744`), so both
  position and rotation/height coupling remain physically credible. The first
  compensated print then failed and exposed a bed-to-machine frame-rotation
  defect: profile `911d2694c8c9` increased overall RMS from 0.581 to 1.169 mm
  and approximately doubled the 180-degree error while leaving A=0 nearly
  unchanged. The analyzer now rotates every correction by its bed angle; the
  corrected profile is `2cdf3731de4a`. P100 stays unchanged.
  The next attempted verification was invalid because the sheet was retaped to
  address a bubble after printing began; marker extraction could not assign all
  185 stations within a safe local radius. A final stationary verification
  sheet then passed every acceptance gate: overall station RMS fell from
  `0.581` to `0.338 mm`, maximum from `1.309` to `0.752 mm`, and error by
  `41.9 %`; 90/180/270 RMS fell to `0.278/0.389/0.353 mm`. Profile
  `2cdf3731de4a` is accepted for the current machine configuration. P100 and
  its registration remain unchanged. The localized residual at station 09/14,
  A=270 does not justify fitting the verification sheet again; physical bed
  plane/runout work remains optional unless an application requires less than
  the accepted approximately `0.34 mm` RMS residual.
  Status 2026-10-24: the generator and analyzer now produce a one-sheet,
  eight-angle candidate at 0/45/90/135/180/225/270/315 degrees over the same
  37 whole-bed stations. This replaces interpolation across 90-degree gaps
  with measured fields at the angles used by the failing CMYK screens.
  Angular interpolation was also corrected to blend correction vectors in the
  rotating bed frame before rotating them into machine XY. Compensated files
  made before the `angular interpolation bed-frame` header marker must be
  regenerated. The eight-angle sheet measured A0 spatial error at
  `0.306 mm` RMS / `0.540 mm` maximum, but its A0 control
  (`0.684 / 0.901 mm`) and A90 stage (`1.043 / 1.375 mm`) were poor, and
  leave-one-out (`0.297 / 1.032 mm`) failed the maximum gate at `58.0 %`
  improvement. The independent compensated sheet also failed: overall RMS
  changed only from `0.708` to `0.639 mm`, maximum rose from `1.453` to
  `1.574 mm`, and A270/A315 became materially worse. Candidate
  `eda33445701f` is rejected; default `4c8270de8a74` remains active. A
  threshold/blur sensitivity sweep reproduced the failure. The next
  discriminating test is a smaller repeated A0/A270/A315 profile check with a
  fixed-position A0 control, which separates map prediction from run-to-run
  rotary/carriage repeatability before another whole-bed fit. Status
  2026-10-26: after the NE drag-chain pillar repair, a fresh full-field map
  passed at `0.324 / 0.626 mm` A0 spatial error, `0.209 / 0.373 mm` A0
  control, and `0.212 / 0.503 mm` leave-one-station-out error. Its independent
  compensated sheet reduced overall RMS from `1.744` to `0.218 mm`, maximum
  from `2.965` to `0.591 mm`, and every angle stage improved. Default
  `4bad792e35ad` carried this verified field to the prior 13.5-inch coverage
  until the 2026-10-29 owner override.
- [x] **Evaluate a 91-station dense bed-compensation mesh.**
  Problem: the accepted 37-station map leaves roughly 45-65 mm radial gaps and
  22.5-45 degree angular gaps; its independent compensated verification still
  reaches a `0.591 mm` maximum residual, larger than the remaining row-spacing
  margin in dense CMYK work. Benefit: a smaller-station, higher-density field
  can reduce repeatable interpolation error without replacing the accepted
  profile prematurely.
  Status 2026-10-28: `--layout dense-91` generated 91 stations at
  30/60/90/120/148.5 mm radii with 3 mm marks, 7 mm lanes, and 1.8 mm labels.
  Its 819 station marks plus four fiducials fit inside the 13-inch test field,
  and generation, recognition, CSV, analysis, macro, and motion tests pass.
  Status 2026-10-29: the first physical print showed that 13 pass lanes crossed
  their own station-number glyphs. Preserve that issued layout as `dense-91`.
  The corrected `dense-91-v2` uses 5 mm lanes and places labels 14 mm inward,
  with `3.790 mm` minimum label/mark separation. A completed v2 physical sheet
  then failed extraction validation: changing the component threshold moved
  station coordinates by about `1.0 mm` RMS, A0 control reached
  `1.257 mm` RMS / `2.532 mm` maximum, and leave-one-out reached
  `0.639 mm` RMS / `3.089 mm` maximum. V2 is rejected as a profile source.
  Current v3 keeps the same stations and labels but uses 6 mm lanes, increasing
  the closest within-station edge separation from `0.5355` to `1.2426 mm`.
  The photo tool now selects the shared V junction of each fiducial rather than
  a nearby arm tip. Calibration and compensated-verification files use v3.
  A generator option can replace the eight manual `M0` stops with five-second
  `G4` drying dwells for a one-start unattended physical run.
  Status 2026-10-29: the first v3 auto sheet showed faint ink on commanded
  pen-up travel despite preceding `M5`/`P115` commands. Corrected fiducial
  shape scoring and per-mark template refinement make the compact photo's
  station coordinates identical across thresholds, but the resulting field
  still fails at `0.594 / 1.705 mm` A0 spatial error and
  `0.676 / 3.689 mm` leave-one-out error. Resolve T-01H lift clearance, confirm
  the deployed toolhead build after the 2026-11-02 increase to 200 ms, and
  investigate the remaining field error before repeating the sheet.
  Status 2026-10-29 centered retry: after the P100 center adjustment, the next
  v3 sheet was threshold-repeatable and passed fitting gates. A0 spatial was
  `0.518 / 0.890 mm`, A0 control was `0.353 / 0.783 mm`, and leave-one-out was
  `0.274 / 0.760 mm` with `50.2 %` improvement. Candidate `18bfb4ed1c33`
  (`1.142 mm` maximum correction) is ready for independent compensated
  verification. The independent auto verification improved every angle-stage
  RMS and reduced aggregate RMS from `0.550` to `0.486 mm`, but maximum error
  was `1.171 mm` and improvement was only `11.6 %`, which fails the formal
  gates. The project owner explicitly overrode that decision and promoted
  `18bfb4ed1c33`. On 2026-11-01 the owner requested a 0.5-inch larger canvas,
  then corrected the physical stock assumption from 14 to 15 inches. On
  2026-11-26 the owner clarified the full installed geometry: 18-inch rotating
  bed, 15-inch paper stock, 6.35 mm margin on every stock edge, and a requested
  14.5-inch drawing circle. Derived profile `745e3d264cc5` keeps the same
  measured samples and corrections while expanding declared coverage to the
  owner-specified 184.15 mm drawing radius.
  Acceptance: print the dense sheet after `G65 P113`, extract every station,
  repeat it to quantify station noise, require the normal M-12 fit gates, then
  print and compare an independently compensated verification sheet. Promote
  only if the dense field improves the worst residual without adding new
  spatial or per-angle error. Closed by documented owner override despite the
  maximum and improvement-gate miss.
- [ ] **Verify the extrapolated compensation band inside the 14-inch envelope.**
  Problem: derived profile `745e3d264cc5` extends current dense-v3 profile
  `18bfb4ed1c33` from its measured 165.1 mm field to 184.15 mm by local-affine
  extrapolation. Its `1.105 mm` extreme boundary correction is below the
  safety bound, but the portion above 165.1 mm has no compensated verification
  print. V2 now uses the 14-inch drawable radius (`177.8 mm`) and clips at a
  `176.183 mm` planning radius, so only the extrapolated band used inside that
  guard requires production evidence. Benefit: precision work has a measured
  error bound through the active envelope rather than an extrapolation
  assumption. Risk: continuing to treat extrapolated values as verified can
  hide a local edge or rotation/height response.
  Status 2026-11-24: a magenta edge run exposed final compensation points at
  `180.547 mm` after base clipping. `WSW-20261124-003` now reserves the
  profile's maximum correction, clipping at `178.858 mm`, and preflight rejects
  any emitted G54 point beyond the declared reach. The four Ben3 programs were
  regenerated under this guard; the extrapolated outer band remains physically
  unverified. The 2026-11-26 owner geometry update raises the default planning
  radius to 184.15 mm; repeat HOME + REGISTER verification against the live
  +Y soft-limit envelope before treating the full 14.5-inch circle as
  production-safe.
  Status 2026-11-26 restored-baseline hardening: `WSW-20261126-009` restores
  the post-compensation guard and additionally reserves half the physical pen
  width. The final emitted path plus ink envelope is checked before release.
  CMYK planning rejects any set whose G54 center, profile fingerprint,
  compensation reserve, reach, planning radius, or Wave row angle differs
  between inks. The extrapolated outer field still requires physical
  verification; these software guards do not validate its correction quality.
  Status 2026-12-14 14-inch envelope: `ADR-085` / `WSW-20261214-029` set the
  active drawable diameter to `355.6 mm` (`177.8 mm` radius). The 368 mm
  profile still declares `184.15 mm` correction coverage, but preview/export
  reach is `177.8 mm` and the shared compensation-plus-pen planning clip is
  `176.183 mm`.
  Status 2026-11-26 overlay audit: `WSW-20261126-010` reads the saved files
  after writing and produces a common-frame PNG plus JSON report with identity,
  bounds, centers, path radii, and ink envelopes. It remains a software
  diagnostic; physical four-pen registration is still a paper check.
  Status 2026-11-27 registration gate: `WSW-20261127-001` adds four named
  registration crosses, emits their centres and pen offsets into G-code,
  reverses A rotation and bed compensation from final machine points, and
  requires matching IDs plus `0.10 mm` maximum / `0.05 mm` RMS software
  residuals before release. Save audits planned text before writing and the
  written files again afterward. Manifest version 6 records per-ink centroid,
  translation, rotation, scale, RMS, maximum residual, pen-offset error, and
  matched count. A software pass remains separate from the pending four-pen
  physical sheet.
  Status 2026-12-03 shared A: the CMYK save pipeline evaluates all selected
  layer SVGs together, selects one least-demanding coordinate-addressable
  trajectory, and samples it by paper X in all four files. Per-ink screen
  angles still drive ordinary CMYK styles. Fixed-baseline nested Wave is the
  exception: it uses one machine-frame row family, sets one prescribed
  stationary A angle per file, then draws X/Y-only. Its files share one
  `fixed-bed-angle-*` family rather than `shared-a-*`; version-7 manifests and
  the Wave checker verify the per-ink angle map. A fresh four-color physical
  overlay after one registration remains the acceptance gate.
  Acceptance: print a stationary edge-band verification covering 165.1 to
  176.183 mm at the four calibrated angles, measure it with the existing photo
  pipeline, and show at most `0.35 mm` RMS / `0.90 mm` maximum with no angle
  stage more than `0.05 mm` worse than the inner field.
- [ ] **Optimize exact compensation subdivision for dense artwork.**
  Problem: a combined 8,699-contour CMYK preview spends most of its time in
  `compensation_step_count`, which evaluates the local-affine correction 16
  times per segment even when almost every segment needs no extra subdivision.
  The 100-contour sample required only three extra subdivisions across 7,466
  probes but took 4.9 seconds instead of 0.06 seconds. Benefit: exact preview
  and saved G-code become responsive for photo-screen and vector-trace work.
  Risk: skipping or coarsening curvature probes can under-subdivide a move and
  let the compensation field bow beyond the path tolerance. Acceptance: exact
  preview and G-code retain their current points within a documented
  sub-tolerance numerical bound, a dense 8,699-contour benchmark completes
  materially faster, and regression coverage includes both constant and
  sharply varying correction fields.
  Status 2026-10-23: a four-point early-out with the original 16-point
  fallback now preserves every subdivision count across a 15,694-segment
  real-field sample while cutting probe time `8.838 -> 2.673 s` (`3.31x`) and
  a 100-contour exact move build `4.891 -> 2.423 s` (`2.02x`). The remaining
  opportunity is replacing repeated local-affine lookup with a triangulated or
  precomputed table, then measuring a complete dense save.
  Status 2026-11-27 ink preview mesh: simulated CMYK strokes now use six
  triangle vertices per segment so high zoom has continuous miter joins instead
  of wide-line notches. A `142,387`-move mixed preview still built in `3.9 s`;
  combined four-ink VBO memory and build time at the densest supported preview
  have not been profiled and remain part of this dense-preview optimization
  work.

## Phase 5: toolhead

- [x] Finalize toolhead controller placement: use the toolhead-mounted SparkFun
  Pro Micro RP2350 for pressure control and TMAG5273 sensing/output (ADR-002).
- [ ] Verify open-loop actuator direction and safe travel. (`T-01`)
- [x] Implement commissioning-gated BOOT, LIFT, SEEK_CONTACT, HOLD_FORCE, and FAULT states in source. (2026-08-22 compile; bench verification remains.)
- [x] Add source-level core heartbeat, seek-timeout, sensor, driver, and force-limit faults. (2026-08-22 compile; installed verification remains.)
- [ ] Establish the motor/preload physical control envelope, including spring force curve, actuator hold/retract reserve, global pulse bounds, per-tool response checks, LIFT-home repeatability, and safe controller limits. (`T-01A` through `T-01J`)
- [ ] Characterize actuator backlash and response.
- [ ] Hardware-validate the supervised bounded two-touch home-origin seek. Source finds light surface contact using 25 ms pulses while far away then 5 ms pulses, backs off 10 ms, and fine-tunes drawing force using only 5 ms pulses, with force, switch, pulse-count, and time limits. (`T-02`, `T-01J`)
- [ ] Hardware-validate the moving-average, bounded 5 ms pulse force hold through stationary and moving T-03 cases. (`T-03`)
- [ ] Verify missing-paper fault. (`T-04`)
- [ ] Verify overforce fault. (`T-05`)
- [ ] Verify sensor-disconnect fault. (`T-06`)

## Phase 6: system integration

- [x] Implement and hardware-verify the P113 unified physical-home, centroid-raster, and A-registration macro source. (2026-09-11: P113 performs the verified M5/dwell/P111/P100-Q0 sequence. Q0 uses P111/Q5/P112 geometry, defers G54 writes, and parks the pen at center. The P113 run completed without alarm and visually centered the pen. Q3/Q4 remain locked.)
- [x] Implement the dual-core GP28/GP27 readiness and magnetic-state protocol without adding drag-chain wires. (2026-08-22 compile; E-18 remains.)
- [x] Verify P113 end to end on the production integrated toolhead firmware. (2026-09-24: `MAGNETIC_CALIBRATION_VALID = true` build ran the full P100 Q0 to completion and wrote G54 `-232.136,-189.980,0.000,5649.193` from a center centroid at `MPos:-232.138,-219.475`; the operator then confirmed the parked pen tip perfectly centered over the magnet. E-18/M-08/M-09 accepted. See `RPSW-20260924-001`.)
- [ ] **Arm-watchdog headroom.** An earlier P113 attempt faulted at exactly `MAG_MAX_ARM_TIME_MS` (300000 ms) after `SCAN_ACTIVE` armed, because the 21-row 100 mm raster needed about 172 s just to reach the magnet. Acceptance: unattended `G65 P113` completes with the magnet found at the worst-case raster position, either by raising the toolhead watchdog with a stated safety rationale or by shortening the raster (row pitch, scan square, or feed) and re-recording the run.
- [x] **Re-derive the outer A index spacing budget.** Done 2026-09-30: three surveys (`4331.818` on 2026-09-11, `4331.930` on 2026-09-24, `4332.153` on 2026-09-30; total spread 0.335) set the P100/P112/P103 gate to `4332 +/- 10`, and the converter now emits A with the measured `theta_drive_ratio = 12.03324`. Evidence: `WSW-20260930-001` and the 2026-09-30 P112 lab note.
- [ ] Connect grblHAL M3/M5 to toolhead ENGAGE/LIFT.
- [ ] **Fix and re-verify the manual `PEN UP + PARK` macro.** The first press on
  2026-09-30 drove the gantry into the `-Y` end: `G53 G0 Y-436` ran with no
  machine frame, so it travelled the whole commanded distance from an unknown
  position. `P116` now runs `G65 P111` before the park and no longer risks a
  spurious magnetic arm when the pen is already at GP2. Acceptance: from cold
  `IDLE` the button homes X/Y and parks at `G53 X-10 Y-436` with the pen clear,
  no drag, and no alarm; an out-of-envelope target raises `Alarm:2` instead of
  moving; a stuck or faulted toolhead raises `error[39]` before any gantry
  move; and the press is safe while the pen is at contact. See
  `RPSW-20260930-003` and `RPSW-20260930-004`.
- [ ] Verify reset and E-stop leave the toolhead safe.
- [ ] Validate fixed G4 lift and engage dwell timing.
- [ ] Verify toolhead workload does not cause lost steps or unacceptable jitter.
- [ ] Complete a calibration drawing.
- [ ] Complete a theta-heavy drawing.
- [ ] **Isolate and remove center-area CMYK wave-screen striation, then
  re-qualify 700 mm/min drawing.**
  Problem: the compensated CMYK yellow wave screen showed striations at the
  programmed 700 mm/min; a 65 % override (`455 mm/min`) appeared to eliminate
  them. Magenta still shows severe striations at an even lower 60 % override
  (`420 mm/min`), especially on the subject's right face, and black also shows
  striation near bed center. Slow feed is not a general fix. The regenerated
  2026-10-24 Ben1 G-code has a uniform `3.0736 mm` row grid (`0.0082 mm` RMS),
  and accurate compensated decoding puts every emitted block inside the path
  tolerance. The complete print matched its rendered source, while the
  one-sheet rotation matrix remained clean at `$123=6000` and `$123=600`.
  This excludes bed rotation and acceleration as sufficient causes.
  The remaining overlap/wide-gap defect was tone changing each row's wave
  height independently. `WSW-20261024-006` replaced that with one shared
  horizontal amplitude profile. Its first full yellow print removed crossings
  and runaway gaps, but also flattened the tonal depth and left angular wave
  chords. `WSW-20261024-007` now ties sine sample density to paper-space Path
  tolerance. `WSW-20261024-011` added an exact equidistant-row mode, while
  upstream research showed SquiggleDraw-family generators instead anchor each
  row at one zero point and let tone drive amplitude and winding frequency.
  `WSW-20261024-013` adds **Wave screen - zero-anchored depth**, retaining that
  tonal frequency structure. `WSW-20261024-014` expands the black-pen coupon
  into one
  sixteen-patch program on the mounted sheet: all four CMYK screen angles with
  zero-anchored depth above equidistant rows, first with A parked and then with
  production Xtheta/Ytheta planning. One Cycle Start completes the full matrix.
  Status 2026-10-25: the black-pen matrix printed all 16 patches in one run.
  Enlarged inspection showed visible frequency-driven depth and no adjacent-row
  crossings with either motion mode. The subsequent full yellow print at
  effective `2.80 mm` pitch still looked monotonous. Its file and converter
  process predated the independent-row change, while the prior implementation
  supplied every row with one common phase carrier.
  `WSW-20261025-002` gave each row independent scene-tone phase and amplitude,
  kept rows ordered at `75 %` of pitch, and applied a pitch-scaled slope bound
  for the `0.8 mm` pen plus `0.25 mm` gap before exact segment verification.
  Regression coverage spans `2.80/3.36/4.20 mm` at all four screen angles.
  Status 2026-10-25: the restarted converter produced a genuine new Ben1 set
  whose manifest, hash, motion guard, travel bounds, compensation header, and
  `2.218-3.338 mm` source gaps all pass. The preview still failed the visual
  depth criterion: median/maximum row amplitude fell to `0.298/0.333 mm` from
  the prior source's `1.243/1.257 mm`, producing shallow dense ripples.
  `WSW-20261025-003` replaces that global cap with per-row active-segment
  amplitude budgets, excludes depth jumps across blank paper, and tolerates
  floating-point noise at an exact band floor. Real Ben1 yellow now passes its
  first clearance attempt with `1.142 mm` median peak-to-peak wave height; all
  four screen angles pass and all four regenerated files pass strict motion
  checks with compensation `4c8270de8a74` active. One ordinary-paper black
  program,
  `samples/gcode/cmyk-wave-pitch-coupon.gcode`, covers all twelve combinations
  in one run. Status 2026-10-25: decoding the completed yellow G-code back
  through A rotation and compensation reproduced the photograph's large white
  regions and isolated arcs, proving those macro gaps are commanded yellow
  content rather than lost synchronized moves. The decoded path's minimum
  adjacent centerline spacing is `1.649 mm`, above the `1.05 mm` envelope.
  The oblique photo cannot resolve reported sub-millimetre row contact. A
  straight-down close-up of an affected pair and the same path in XY-only mode
  remain required to distinguish ink spread/gantry motion from residual A
  following error. The multi-pitch physical coupon also remains pending.
  Status 2026-10-26: direct comparison with the original wave screen showed
  the independent per-row phase and fixed `75 %` same-column band had cut
  visible depth roughly in half. `WSW-20261026-001` changes `waves_zero` to
  **Wave screen - phase-locked depth**: one common carrier, tone-driven row
  amplitude, and the exact pen-envelope segment check with no fixed band
  fraction. On the same image, the median visible wave range increased from
  about `0.95 mm` to `1.93 mm`; the original version measured about `2.75 mm`.
  A new portrait 8.5 x 11 physical test covers all four screen angles at
  `2.80`, `3.36`, and `4.20 mm`, plus an equidistant control.
  Status 2026-10-29: inverse-decoding the Ben2 yellow G-code separated source
  geometry from bed motion. The printed `waves_zero` program already varied
  adjacent paper-row gaps from `1.791` to `2.049 mm`; an otherwise identical
  `waves_even` program measured a nominal `1.91546 mm`. The UI now exposes only
  exact-pitch wave output, and legacy variable-depth values are promoted unless
  a diagnostic tool explicitly opts out. A physical print of the corrected set
  remains required before deciding whether residual bed-following error
  remains.
  Status 2026-10-29 XY-only check: an XY-only regeneration from the stale GUI
  still contained `waves_zero`, proving that A motion was not required to
  produce the spacing defect. The standard Ben2 files have been replaced with
  exact-pitch XY-only programs; a fresh physical print is the next gate.
  Status 2026-10-30: Wave-screen Auto now preserves a normal photograph's
  exposure and color range instead of applying the generic line-screen search.
  This produces a substantially more faithful live preview, but a physical
  comparison coupon remains required. Continuous-tone fidelity beyond what the
  binary wave mask can express remains an open design question.
  Status 2026-10-30 row-end check (superseded): the red-dot area was first
  decoded back into paper space and appeared to remain on the `1.9155 mm`
  lattice. That inverse transform removed the very compensation displacement
  seen by the machine and was not the correct acceptance plane.
  Status 2026-10-30 final-machine check: active profile `18bfb4ed1c33`
  changed adjacent gaps by up to `0.323 mm` across all four inks. The new
  default Wave spacing guard preserves the profile through a row-locked
  projection: it keeps displacement common to every parallel row and discards
  the row-normal variation that changes pitch. Canonical
  cyan/magenta/yellow/black programs have final-X/Y gap spreads of
  `0.002432/0.002255/0.000115/0.001541 mm`, all below `0.005 mm`, while the
  retained fields measure `0.348/0.384/0.332/0.370 mm` RMS. The converter
  regression and full suite pass. A fresh physical print of the canonical
  row-locked set remains the hardware acceptance step; its comparison must
  show whether the retained correction reduces residual error without
  reintroducing row drift.
  Status 2026-10-31: the fixed-frequency common carrier produces aligned
  crest/trough columns that can mimic striation even when row baselines are
  exact. Production Wave output now applies a shared phase-modulated carrier
  with up to `18 %` frequency variation across the image. The phase and
  vertical displacement remain common to every row, preserving the spacing
  invariant. A physical fixed-versus-variable coupon remains required to
  separate carrier moiré from Xθ/Yθ following error, pen drag, and ink spread.
  Status 2026-11-01: the CMYK tab now exposes the old tone-varying Wave
  geometry as an explicitly labeled diagnostic mode while retaining the
  currently selected bed-compensation profile. It applies profile
  `18bfb4ed1c33` raw rather than reverting to an older mesh or inheriting the
  production row-lock projection. This enables an old-Wave/new-mesh comparison;
  a physical print remains required and the legacy mode is not production
  output.
  Status 2026-11-26 printable-canvas correction: the owner confirmed 18-inch
  bed, 15-inch stock, and 14.5-inch drawing geometry. The default now uses
  derived profile `745e3d264cc5`, retaining profile
  `18bfb4ed1c33`'s measured data and extending its declared coverage to the
  184.15 mm drawing radius. The legacy diagnostic follows the selected profile
  and therefore uses `745e3d264cc5` by default after restart.
  Status 2026-11-01 row-return discriminator: the operator observed that
  striations cluster when the planner returns to an earlier Wave-row band.
  CMYK Wave output now offers planner-optimized, ascending-row, and
  descending-row orders. The row modes carry exact row IDs through SVG parsing,
  finish all fragments in a row, and alternate along-row direction in a
  serpentine sweep while bypassing the generic nearest-endpoint/2-opt contour
  reorder. A controlled grid reproduces the regression
  (`0,6,5,3,1,7,2,4` instead of `0..7` in optimized mode) and verifies the
  serpentine output. The current Jeep recipe's static gap estimate changes the
  four passes by about ten minutes total at `F3000` (one ink is faster), so
  planner-optimized remains the default until a physical row-order print
  confirms the visual benefit.
  Status 2026-11-01 row-angle correction: descending row order materially
  improved the first three CMYK passes, but black still returned among row
  fragments. Black uses a 45° screen; row ordering had projected onto the
  pre-`flip_y` angle, which collapses at 45° after SVG Y is mirrored. ASC and
  DESC now use the final paper-space row axis. The 45° regression and full
  converter suite pass, while a fresh four-pass print and elapsed-time record
  remain required before changing the production default.
  Status 2026-11-01 rotating-row lock: the owner confirmed exact row pitch in
  the XY-only Wave screen and requested the same result with a rotating bed.
  Xθ/Yθ plus explicit asc/desc rows and the spacing guard now shares one
  bed-angle schedule across every parallel row and subdivides A tightly enough
  to bound linear-interpolation pitch loss. A four-angle, two-order regression
  holds the spread below `0.005 mm` while retaining roughly `52-80°` of A
  travel; the controlled move count rises by about `50-65 %`. A physical
  four-pass print and elapsed-time comparison remain open.
  Status 2026-11-22 cross-channel translation: row-lock compensation now
  normalizes cyan/magenta/yellow/black on one common domain and substitutes a
  shared zero translation. The CMYK worker prepares all four projections once,
  so save order cannot select the offset. The red emission regression measured
  `0.059483 mm` cyan-to-yellow before the fix and now holds all four means
  within `0.0002 mm`; both fixed-bed and Xθ/Yθ row-spacing regressions remain
  below `0.005 mm`. Local field differences remain (up to about `0.75 mm`
  software-coordinate delta relative to yellow), so full overlay/warp
  correction is still unchecked. A fresh four-pass physical test after one
  HOME + REGISTER is the remaining acceptance gate.
  Status 2026-11-26 fixed-baseline variable depth: added the separate
  **Variable-depth Wave - fixed baselines** production mode. Every row keeps
  `baseline_i = y0 + i * pitch`; local scene depth drives row amplitude,
  phase, and winding rate, while row-local pairwise damping enforces the
  physical pen envelope. The final scaled path is checked again before
  planning. Row-lock compensation and the explicit-row shared A schedule are
  retained, and manifests now record the final fitted baseline pitch after
  global fit instead of only the pre-fit tab pitch. The final-coordinate
  checker validates fixed baselines and variable wave ranges for this mode and
  continues to reject variable gaps for `waves_even`. Software coverage
  includes zero-depth collapse, all four screen angles at `2.80/3.36/4.20 mm`,
  both row orders, XY-only/Xθ/Yθ G-code, manifest, UI, and the new
  `cmyk-variable-depth-wave-coupon.gcode`. Physical inspection of that coupon
  on one registered sheet remains the acceptance gate.
  Status 2026-11-26 near-clearance correction: the first fixed-baseline build
  flattened a `1.21 mm` pitch / `0.90 mm` pen preview because amplitude was
  capped to half the `0.06 mm` clearance margin, and short wavelengths made
  the exact pair limiter damp whole rows. The mode now exposes **Wave period**
  in row pitches and **Period variation** in percent; local tone changes both
  period and amplitude. Collision handling reduces only the affected column
  offsets, preserving the equal baselines and unaffected waveform. A
  `0.02 mm` internal safety margin covers quantization and rotation. At the
  reported moderate pitch, rows now nest inside one phase carrier instead of
  requiring independent phases for every row. Dark channel areas shorten the
  period and deepen row amplitude; light areas lengthen and flatten it. Each
  ink derives that structure from its own post-GCR channel coverage, so the
  four colors remain independent and combine into the print. Impossible
  sub-clearance geometry is rejected immediately and **Match pen** returns a
  Wave-safe pitch instead of running the expensive damping pass or emitting
  straight rows. A **Depth intensity** control applies a centered tonal
  contrast curve to both amplitude and period. The effective-pitch/status
  diagnostics now wrap without increasing the sidebar's horizontal size.
  Status 2026-11-27 depth contrast: `WSW-20261127-003` smooths depth tone along
  each row by `1.5` row pitches as well as across rows, preventing black image
  texture from creating a nested high-frequency waveform. Depth intensity now
  uses a bounded smooth-step: `100 %` remains neutral, while values through
  `300 %` turn narrow tonal differences into decisive amplitude/period
  changes. A separate ink-presence field is smoothed by `2.5` row pitches along
  each row and across three rows, so dark texture cannot chop a carrier into
  repeated miniature waves. Regressions require the nested ripple below
  `0.10 mm`, continuous carrier coverage through textured dark tone, and a
  narrow `16 %` tonal difference to produce more than `3.5x` neutral amplitude
  contrast at maximum intensity.
  Status 2026-11-27 preview separation: `ADR-014` replaces wide ink-simulation
  OpenGL lines with a multisampled miter-joined triangle ribbon. The live
  Black-only preview at the reported settings retained smooth joins through
  six zoom levels with no repeating saw teeth. This resolves the preview
  defect; physical striation, registration, and ink-spread qualification on
  the coupon remain open.
  Status 2026-11-27 wave amplitude: `WSW-20261127-004` sizes the fixed-baseline
  crest from the wavelength (`min(pitch, 0.25 x wavelength)` x Dot size) rather
  than a fixed half-pitch, so the owner's `4 x pitch` period reads as a wave
  instead of straight lines. That revision retained the then-current shared
  nested phase carrier and fixed baselines, and moved the Wave screening
  machinery from
  `cmyk.py` to `wave_rows.py`. On the source photo at the failure-state
  settings the full-tone crest doubles from `1.61` to `3.22 mm`; cyan/magenta/
  yellow rows now swing about `6.4 mm` peak-to-peak. Black stays flat only
  because the current separation gives `0-0.15` black coverage - the open
  separation workstream, not Wave geometry.
  Status 2026-11-27 fidelity integration: source alpha now composites over
  paper white, CMYK separation and preview share one process-ink response,
  measured profiles reach both, and the live-pitch amplitude envelope keeps
  visible shared-phase waves. The new **Variable-depth Wave - fidelity (tone
  density)** mode skips light candidate rows on the fixed safety lattice to
  widen tonal coverage. The objective live-recipe oracle now passes structure,
  edge, luminance-MAE, RGB-MAE, chroma, coverage-bias, and coverage-correlation
  gates; M/Y/K local coverage MAE, worst-region Delta-E, depth-delta, and one
  regional span/amplitude gate remain open (`WSW-20261127-004` through `-008`,
  ADR-015). Physical ink spread and four-pass registration remain pending.
  Status 2026-11-27 local contrast: `WSW-20261127-009` separates fidelity row
  density from waveform amplitude. Smooth row-local scene depth still controls
  period and absolute-tone density, while unsmoothed adjacent scene-luminance
  contrast controls amplitude. Uniform tone is flat, a narrow line creates a
  narrow spike, and a one-source-pixel line remains representable through a
  one-pixel sampling window. The live-recipe oracle remains red with color and
  coverage gates plus the regional amplitude/depth checks; this change was
  accepted for the explicitly corrected edge-response model, not as a claim
  that all composite-fidelity gates now pass. Physical print evidence remains
  required.
  Status 2026-11-27 visible live-pitch wave: `WSW-20261127-010` fixes the
  owner-observed near-straight saved recipe. At `1.265 mm` final pitch, `8 x`
  period, and `150 %` depth intensity, median row peak-to-peak rises from
  `0.144 mm` to `0.485 mm`. Strong contrast cells retain alternating rows
  locally so the final pen-plus-edge check does not globally flatten the
  waveform. The saved-sidecar worst-region amplitude is `0.576 mm`, clearing
  the `0.50 mm` wave gate. Color/luminance/structure/coverage gates, physical
  ink spread, and registration remain open; the local density tradeoff is
  explicit.
  Status 2026-12-03 nested scene tone: the owner's reference illustrates
  brightness-driven sine rows whose wavelength tightens in dark areas and
  stretches in light areas. `WSW-20261203-002` gives fixed-baseline Wave one
  shared scene-luminance depth field, one shared paper-frame image, one shared
  phase seed, and antiphase adjacent rows. The ink screens use their prescribed
  stationary angles, while each crest nests toward its
  neighbour's trough. Per-ink coverage remains the draw mask, so GCR changes
  where ink appears without changing the wave lattice. A vertical tone
  gradient now produces different cycle counts, not only taller versus
  flatter rows. At tight pitch, each row's crest is capped to half the
  remaining same-column clearance; the exact finite-segment pen-plus-edge
  check remains mandatory. The live `2.20 mm` preview now shows the nested
  horizontal lattice without cross-angle weave; the regenerated physical
  coupon remains the acceptance test.
  Status 2026-12-03 stationary angular spread: `WSW-20261203-003` makes the
  fixed-baseline wave family share one machine-frame X/Y path while A starts
  each file at K `0`, Y `22.5`, C `45`, or M `67.5` bed degrees and remains
  parked. The paper preview rotates each plate back from its A angle, so the
  four colors now cover different angular directions rather than stacking. A
  hard source-white gate suppresses all ink at and above `0.995` source
  luminance after Wave smoothing. Registration crosses remain bed-locked.
  Software evidence passes the saved-set checker and strict motion checks; the
  physical four-pass angular-spread/white-paper coupon remains open.
  Status 2026-12-03 equidistant angular spread: `WSW-20261203-004` gives
  **Wave screen - equidistant rows** the same stationary K `0`, Y `22.5`,
  C `45`, M `67.5` bed-angle contract as fixed-baseline Wave. The four inks
  keep one paper-frame image and phase seed; each file makes one startup A
  move and then draws with X/Y only. The physical angular-spread coupon remains
  the acceptance test.
  Status 2026-12-03 fixed image with variable row density:
  `WSW-20261203-005` corrects the earlier interpretation. A stationary bed
  angle must pre-rotate the X/Y screen into the bed frame so the image mask
  returns to its common paper position; it must not rotate the picture itself.
  The same contract now covers tone-density fidelity, whose dark regions keep
  more rows and light regions skip rows on the fixed safety grid. The owner
  recipe uses `1.50 mm` source pitch (`1.65 mm` effective) and the Qt
  black-layer preview confirms an upright image with tone-varying row count.
  A physical four-pass coupon remains open.
  Status 2026-12-03 absolute dark-tone depth: `WSW-20261203-006` restores
  visible depth inside uniformly dark areas. Fidelity amplitude now uses
  absolute smoothed scene darkness as its base and adds immediate adjacent
  contrast as local spikes. Adjacent rows remain antiphase, and each row's
  local scene tone tightens its cycle in dark areas and stretches it in light
  areas. The earlier `2.50 mm` source pitch
  (`2.75 mm` effective), `2.5 x` Wave period, `65 %` period variation,
  `200 %` Wave density, `200 %` depth intensity, and `100 %` Dot size render
  visibly tall nested waves in the owner's black layer. Wave density controls
  candidate-row retention independently of pitch. A uniform-`0.80` synthetic field measures
  above `1.0 mm` median peak-to-peak after antiphase clearance, and the dark
  quarter of a tone gradient produces `55` median crossings per row versus
  `29` in the light quarter. Source white remains blank. The physical
  four-pass coupon remains the acceptance gate.
  Status 2026-12-03 scene-tone density response:
  `WSW-20261203-007` replaces the saturating per-ink cutoff with shared
  percentile-normalized scene darkness, a bounded density response, and
  near-row-pitch density cells. The detail-oriented saved recipe uses
  `1.50 mm` source pitch, `3.5 x` period, `65 %` variation, `200 %`
  density/depth, and `K 25 %` weight. Structure/edge correlations pass, but
  luminance, color, and physical-detail gates remain open because four
  crossing `0.95 mm` screens cannot resolve fine facial detail. A finer pen,
  larger page, or continuous-tone comparison remains the next product choice.
  Status 2026-12-04 tight nested lattice: `WSW-20261204-001` allows fidelity
  Wave to use a centerline-nonintersection contract, so the saved
  `0.90 mm` source pitch at `110 %` produces `0.99 mm` effective rows with a
  `4 x` carrier. Shared scene density is normalized and uses a stronger
  shadow-biased curve at `300 %`, capped at `72 %` retention. Every fidelity row
  accumulates its own local period from scene tone; adjacent rows start in
  antiphase and may touch, but never cross. The checker compares every visible
  row pair whose bounds interact, including pairs separated by density gaps.
  Physical ink footprints can still overlap because the `0.95 mm` pen consumes
  almost all of the `0.99 mm` centre spacing before wave movement.
  Status 2026-12-04 colour duty: `WSW-20261204-002` keeps shared scene tone as
  the upper fidelity row gate but reduces a plate when its separated duty is
  below `30 %` of that gate. At the saved 1024-pixel benchmark, cyan and black
  mean-coverage bias fall from `0.222/0.313` to `0.182/0.152`, RGB MAE improves
  `0.303 -> 0.300`, and mean hue error improves `77.4 -> 74.1 deg`. Chroma and
  Delta-E remain open and local cyan/magenta/yellow coverage MAE still fails;
  the `0.99 mm` binary row lattice remains an artistic screen rather than a
  photographic colour-fidelity claim. The oracle now uses the production
  parked-bed angle for every ink instead of screening all four at zero degrees.
  Status 2026-10-25: the operator found that the Y drag chain had to climb a
  stepped transition onto the northeast rail pillar. Replacing that pillar
  with a straight version that follows the 3030 extrusion made the XY-only
  version of the same print look flawless. This is the leading mechanical
  explanation for the historical striations. The rotating-bed tracking issue
  still requires `bed-compensation-motion-test.gcode` to separate residual A
  mechanics from compensation-induced path/subdivision dynamics.
  Risk: a stronger motor can mask rather than remove belt, bearing, carriage, or
  pen-drag dynamics; a clean print alone does not establish the limiting cause.
  The owner selected LDO `42STH48-2804AH` 2.8 A/phase motors for both Y and A;
  they are not installed yet. Planned Y/A TB6600 current is 2.8 A, with Y
  retained at 16x and A at 8x. The XY-only test now points away from the Y motor
  as the primary striation cause, while the paired A test remains required
  before accepting a rotating-bed fix. Acceptance: record the
  installed motor identity, direction/current/temperature, A repeatability,
  bed-ratio marker, and first-try M3 contact; then repeat the same yellow,
  magenta, and black layers at 700 mm/min. If any striates, use the M-13
  XY-only and feed ladder before treating the motor as the limit. Evidence:
  `docs/report/lab-notes/2026-10-25-m-13-independent-wave-depth.md` and
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.

## Phase 7: validation and report

- [ ] Compare commanded and measured calibration-pattern dimensions.
- [ ] Compare estimated and actual execution times.
- [ ] Record force error during straight, curved, and bed-rotation moves.
- [ ] Photograph the final wiring and mechanical configuration.
- [ ] Archive final firmware build record, pin map, and settings.
- [x] Summarize successful implementations in the report.
- [x] Summarize struggles, failed tests, and rejected approaches in the report.
- [x] Document limitations and future work in the report.
- [x] Complete and export the Systems Integration in Robotics report.
  Final DOCX and PDF:
  [`System_Integration_Robotics_Paper.docx`](../report/System_Integration_Robotics_Paper.docx)
  and
  [`System_Integration_Robotics_Paper.pdf`](../report/System_Integration_Robotics_Paper.pdf).

## Host V2 modernization

- [x] **Verify the Windows/.NET 10/WPF/OpenGL compatibility foundation.**
  Installed the .NET 10 LTS SDK side by side, created an isolated external WPF
  solution, restored and compiled all selected packages, passed 8 xUnit v3/MTP
  tests, and proved GPU rendering with an offscreen pixel readback on the AMD
  Radeon 880M. Evidence: `WSW-20261211-004`, `ADR-019`, and
  [`../research/2026-12-11-converter-v2-windows-dotnet-foundation.md`](../research/2026-12-11-converter-v2-windows-dotnet-foundation.md).
- [x] **Accept the production C# solution boundary.**
  Define projects for host shell, converter domain, OpenGL preview,
  iOSender-derived operator/connection services, telemetry, and tests before
  moving production code. Preserve the existing Python converter until each
  boundary has parity tests.
  Accepted 2026-12-11 with Domain, Svg, Workflow, Planning, Preview, Host,
  Telemetry, IoSender.Abstractions, and Tests projects under `v2/`. The SVG
  adapter, renderer, WPF host, and tests are separated; no sender
  implementation or motion authority was added. Evidence: `WSW-20261211-005`,
  `WSW-20261211-006`, `ADR-019`, `ADR-020`, and
  [`../../v2/README.md`](../../v2/README.md).
- [x] **Implement the minimal production SVG-to-GPU vertical slice.**
  Load three representative fixture families into typed domain geometry,
  compare their path counts/bounds with the Python parser, upload the scene
  once, render it through GLWpfControl/OpenTK, and verify projection-only pan
  and cursor-centred zoom in the running WPF process. Evidence:
  `WSW-20261211-005`, the xUnit v3/MTP suite, runtime RGBA readback
  JSON, and the interactive screenshot under `docs/research/assets/`.
- [x] **Establish the Converter V2 Prepare/Preview/Device workflow shell.**
  Add an OrcaSlicer-style staged UI, shared GPU preview, explicit motion-action
  gate, lazy WebView2 Device view, and `IPlannerBackend` bridging to the
  authoritative Python planner. Evidence: `WSW-20261211-006`, `ADR-020`,
  [`../architecture/CONVERTER_V2_WORKFLOW.md`](../architecture/CONVERTER_V2_WORKFLOW.md),
  the current suite, and Prepare/Device screenshots under
  `docs/research/assets/`.
- [ ] **Migrate the original converter generator and process surfaces.**
  Inventory the 20 Python generator tabs and the editable geometry, fill,
  motion, machine, theta, pen, compensation, and registration settings. Route
  supported settings through `IPlannerBackend` first and compare output.
  Acceptance: each migrated surface has a typed contract, Python parity
  evidence, persistence rules, and no unexplained G-code digest change; the
  native backend remains optional until the complete corpus passes.
  Progress 2026-12-13: migration scope is accepted in ADR-035 and recorded in
  `v2/migration/scope.json`: core Convert, all 20 generators, Kaleidoscope, and
  Maps are parity-required; Plotterfun and Maps retain their local vendored web
  applications behind the future WebView2 boundary. The initial oracle covers
  five planner profiles, a four-channel shared-A layer set, representative
  images, all generator source identities, and both embedded web asset trees.
  `build_python_parity_baseline.py --check` and .NET tests reject stale source,
  settings, G-code, identity, generator, image, or web-asset evidence. Per-tool
  output fixtures and typed native settings remain open for the next phase.
  Progress 2026-12-13 phase 2: added the grouped C# settings/profile model,
  deterministic validation and persistence, generator recipe envelopes,
  bed-motion-derived registration requirements, and a flat Python settings-file
  adapter. The C# default matches Python's 81-field editable mapping and the
  typed production profile reproduces the existing `sample.svg` G-code digest.
  The shim retains two-argument compatibility and rejects unknown/derived
  fields. Editable process controls, profile selection, per-tool settings, and
  per-generator output fixtures remain open.
  Progress 2026-12-13 phase 3 slice: `ConverterV2.NativePlanning` now handles
  manual source-page, fixed-bed outline conversion with flattened contours,
  greedy travel order, reach validation, ordered motion events, M3/M5/P115,
  end park, progress, cancellation, and G-code. The host capability-routes
  supported profiles to native and explicitly falls back to Python for fill,
  compensation, geometry post-processing, Z, or rotating-bed planning. Native
  fill, rTheta/tangent planning, and compensation remain open.
  Progress 2026-12-13 phase 3A: every successful plan is read back from saved
  G-code into the shared `MotionProgram`. Preview now supports non-authoritative
  Play/Pause/Restart, progress, current X/Y/A, active strategy, completed/pending
  travel and draw geometry, and a position marker for both native and Python
  jobs. OpenGL scene-buffer replacement retains compiled shader state. Richer
  generator/fill layer annotations and later motion refinements remain open.
  Progress 2026-12-13 phase 3B: native geometry post-processing now performs
  duplicate removal, Ramer-Douglas-Peucker simplification at the existing
  tolerance, optional touching-endpoint joining, optional intersection
  split/routing with retracing only over graph edges, and nearest/reversed
  contour ordering. Native artifacts report point/join/route/retrace/reversal
  statistics, and join/route profiles are now supported instead of falling back
  to Python. Stroke-width expansion, fill/hatch, compensation, and rotating-bed
  planning remain open.
  Progress 2026-12-13 phase 3C: native fill now handles closed SVG regions with
  even-odd scanline containment, nested holes, linear and crosshatch patterns,
  configurable angle/spacing, `0.02 mm` minimum spacing, 100k scanline and 250k
  segment caps, and hatch statistics. Advanced patterns, image-tone fill,
  multi-level shading, keep-down bridges, stroke-width expansion, compensation,
  and rotating-bed planning remain open.
  Progress 2026-12-13 phase 3D: native optimized rTheta and tangent motion now
  produce the shared X/Y/A motion event stream, enforce the 15-degree default
  bed-step hold, park reversal-dense stretches, hold the bed inside the center
  diameter, apply radius-aware tangential feed and controller A-rate limits,
  and subdivide in the bed frame so saved G-code stays inside the configured
  tolerance. G-code motion readback preserves per-move feed and rotating-bed
  position for playback. Python and C# parity scenarios cover both motion modes,
  and the saved-G-code motion guard passes. Native compensation, DP/greedy
  resolvers, advanced fill screens, and full theta-aware contour scheduling
  remain open.
  Progress 2026-12-13 phase 3E: native Converter V2 now loads and validates raw
  `theta-bed-compensation-v2` profiles, matches the Python canonical
  fingerprint and interpolation numerically, and applies compensation after
  fixed/rTheta/tangent angle selection. Angular interpolation stays in the
  rotating bed frame; spatial samples use an eight-neighbour local affine fit;
  compensation deviation increases subdivision within the existing tolerance;
  and the reach guard reserves the profile maximum before final machine-point
  validation. The production dense-v3 profile passes the strict saved-G-code
  motion guard. Row-locked Wave projection, shared cross-ink translation,
  DP/greedy resolvers, advanced fill screens, and full theta-aware contour
  scheduling remain open.
  Progress 2026-12-13 phase 3F: native Converter V2 now projects raw profiles
  into the Wave row frame with 129 along-row samples, 33 across-row averages,
  bed-frame angular interpolation, and a deterministic 65 x 65 clipped-disk
  translation domain. The projection fingerprint, maximum, raw translation
  means, and correction match Python, and native fixed output matches the
  Python reference radius within `0.25 mm`. Shared cross-ink projection-set
  preparation, DP/greedy resolvers, advanced fill screens, native Wave row
  generation, and full theta-aware contour scheduling remain open.
  Progress 2026-12-13 phase 3G: native `RowLockedBedCompensationSet` now
  prepares one deterministic projection for every unique CMYK screen angle.
  Angles are normalized modulo 180 degrees, deduplicated and sorted; the set
  records projection identities, zero shared translation, calibration-domain
  metadata, and a Python-compatible combined fingerprint. The deterministic
  four-angle fixture matches Python fingerprint `6fcb5a1e5737`. CMYK layer/set
  orchestration, DP/greedy resolvers, advanced fill screens, native Wave row
  generation, and full theta-aware contour scheduling remain open.
  Progress 2026-12-13 phase 3H: native optimized DP (Viterbi) and greedy theta
  resolvers are implemented. Greedy evaluates axis-lock and tangent candidates
  before configured smoothing; DP uses incoming/outgoing tangent flips,
  axis-lock roots, and smoothness-dependent hold-grid candidates. Both preserve
  the incoming travel pose as the first draw orientation, apply center hold,
  enforce the bed-step cap after smoothing, and pass the strict saved-G-code
  motion guard. Python parity covers both resolver profiles. CMYK layer/set
  orchestration, advanced fill screens, native Wave row generation, and full
  theta-aware contour scheduling remain open.
  Progress 2026-12-13 phase 3I: native uniform Wave fill now supports the
  `waves` pattern on closed shape/auto regions. Rows use alternating phase,
  `wave_size_mm` override or fill spacing, 24 samples per wavelength, and exact
  even-odd clipping through holes. Clipped intervals are chained into continuous
  rows with 100k-row, 2m-sample, and 250k-contour caps. Wave fill combines with
  row-locked compensation and is covered by a Python parity scenario.
  Tone-driven `sine_gradient`, CMYK Wave variants, advanced fill screens, and
  full theta-aware contour scheduling remain open.
  Progress 2026-12-13 phase 3J: native fill now covers the multi-angle line
  families `diagonal` (`+45 deg`), `diagonal_crosshatch` (`+45/+135 deg`), and
  `cubic` (`+30/+90/+150 deg`) through the existing exact even-odd scanline
  clipper. Each family shares density, segment, hole, reach, compensation, and
  playback guards. Python parity covers diagonal crosshatch and cubic.
  Lattice, concentric, gyroid, terrain, tone-driven fill, CMYK orchestration,
  and full theta-aware contour scheduling remain open.
  Progress 2026-12-13 phase 3K: native lattice fill now covers `dots`,
  `circles`, `diamonds`, `hexagonal`, and `triangular`. A shared
  `RegionClipper` supplies exact even-odd segment/polyline clipping and graph
  chaining; shared-edge families deduplicate overlapping lattice edges first.
  Dedicated size fields override spacing, with the existing `6 x` fallback for
  zero-size cell patterns. Limits are 250,000 marks and 250,000 contours.
  Python parity covers all five families. Concentric, gyroid, terrain,
  tone-driven fill, CMYK orchestration, and full theta-aware contour scheduling
  remain open.
  Progress 2026-12-13 phase 3L: native fill now includes concentric and gyroid.
  Concentric progressively insets each polygon and stops on winding inversion,
  area growth/collapse, or leaving the even-odd region. Gyroid evaluates an
  implicit sinusoidal field and clips zero-crossing segments through the shared
  region clipper. Dedicated size overrides, native planner routing, and Python
  parity cover both patterns. Terrain, tone-driven fill, CMYK orchestration, and
  full theta-aware contour scheduling remain open.
  Progress 2026-12-13 phase 3M: native synthetic terrain fill now covers every
  current non-tone shape-fill pattern. The three-octave deterministic gradient
  noise field, calibrated level ladder, marching-squares topology, canonical
  contour stitching, even-odd clipping, and pen-down chaining match the existing
  Python path. Grid and level caps are 262,144 cells and 96 levels. Image-tone
  sine-gradient, CMYK orchestration, and full theta-aware contour scheduling
  remain open.
  Progress 2026-12-13 phase 3N: native rendered-tone `sine_gradient` now covers
  SVG and supported raster sources. `SvgToneSurfaceReader` applies Rec. 709
  luminance and alpha to a 2400-pixel-capped surface; `ToneSineGradientGenerator`
  integrates local tone into both amplitude and phase, stops at the `0.04`
  ink floor, joins rows only across inked midpoints, and caps 100k rows, 2m
  samples, and 250k contours. Native planner tests cover a gradient SVG, a PNG
  tone source, blank-band pen lifts, and capability routing. Other image-tone
  patterns, CMYK screening, and full theta-aware contour scheduling remain
  open.
  Progress 2026-12-13 phase 3O: native CMYK set audit/publication now requires
  exact C/M/Y/K programs with shared G54, frame, reach, compensation, scale, and
  A-schedule identity. It reconstructs registration crosses from final G-code,
  inverts raw or row-locked compensation, enforces configured pen offsets,
  four non-collinear marks, `0.10 mm` maximum/translation and `0.05 mm` RMS
  gates, and writes a manifest plus four programs through a staged
  backup/install/rollback transaction. Tests cover raw and row-locked
  compensation, identity/translation failures, pre-write blocking, successful
  publication, and forced mid-commit rollback. CMYK image-file
  preparation/screening and physical four-pen overlay remain open.
  Progress 2026-12-13 phase 3P: native CMYK composite separation now ports the
  multiply-ink coordinate descent used by CMYK Photo. It supports nominal or
  overridden process-ink transmittances, GCR, per-channel weights, target
  luminance gamma, total-ink limiting, RGB recomposition, bounded allocation,
  and pixel-level cancellation. Native channel arrays match Python
  `separate_cmyk_composite` within `2e-5`, and in-gamut patches recomposite
  within `0.03` mean RGB error. Image-file resampling, auto levels, sharpening,
  k-only cleanup, depth/paper masks, screen marks, per-channel G-code, and the
  physical four-pen overlay remain open.
  Progress 2026-12-13 phase 3Q: native CMYK image preparation now decodes common
  raster files, applies EXIF orientation, clones/composites alpha explicitly
  over paper white, aspect-fits into page millimetres, never upscales beyond the
  source dimensions, and resamples within 4096 pixels / 16.7m prepared pixels.
  Percentile auto levels, saturation, soft contrast, shadow-weighted brightness,
  source-white paper masks, scene-depth samples, and native separation are
  integrated. Exact-size RGB, depth, geometry, and channel arrays match Python
  `prepare_image_tones`; ICC management, sharpening, k-only neutral cleanup,
  screen marks, per-channel G-code, and physical four-pen validation remain
  open.
  Status 2026-12-13 phase 3R: the first native CMYK screen (`rectilinear`) now
  samples one prepared channel in page space, advances row pitch from eased
  inked tone, breaks runs at the `0.06` floor and `0.8 mm` minimum, and joins
  overlapping row runs only when connector samples remain over ink. The screen
  is bounded to 100k rows, 2m samples, and 250k marks. Focused tests cover a
  solid serpentine, interior blank split, light-tone pitch expansion, gradual
  edge adaptation, blank paper, cancellation, and point-for-point Python
  `screen_channel` parity. Other CMYK screens, screen-to-G-code integration,
  and physical four-pen validation remain open.
  Progress 2026-12-13 phase 3S: native fixed-angle CMYK program generation now
  combines all four rectilinear channels, absolute pen offsets, page-frame
  recentering, four shared corner crosses, and default fixed ink angles
  C22.5/M67.5/Y0/K45. Each channel writes audit-compatible G-code with one
  constant A, optional raw compensation, M3/M5, and end park. The generator
  immediately runs native identity/registration audit, rejects row-lock,
  non-manual placement, or `parked_a_rotates_xy=false`, validates all emitted
  points, hands the set to the native publisher, and passes
  `check_gcode_motion.py --strict` on every program. Shared rotating-A CMYK,
  other screen styles, and physical four-pen overlay remain open.
  Progress 2026-12-14 phase 3T: extracted a shared native CMYK line-run engine
  and added `lines` and `crosshatch`. Lines use adaptive light-tone pitch with
  light stretch 2 and no connectors. Crosshatch creates `max(1, levels - 1)`
  evenly spread families, caps row connectors at two pitches, and accepts
  connected families only after at least 15% fewer pen cycles. Rectilinear keeps
  its existing stretch-6 rule through the same engine. All three styles match
  Python `screen_channel` point-for-point, and the fixed-angle generator routes
  four-channel sets through any supported style. Remaining Wave/halftone/stipple/
  TSP/gyroid/contour screens, shared rotating-A CMYK, and physical overlay
  remain open.
  Progress 2026-12-14 phase 3U: native CMYK `halftone` now emits fixed-pitch
  variable-radius dots, max-mark pitch inflation, hollow 8-step circles,
  solid-reading 14-step two-turn spirals, dot scaling, and deterministic
  one-to-three-pass overdraw. Hollow, solid, and two-pass overdraw marks match
  Python `screen_channel` point-for-point, and the fixed-angle G-code generator
  routes halftone with shared registration/audit/publication. Remaining
  stipple, TSP, Wave, gyroid, and contour screens, shared rotating-A CMYK, and
  physical overlay remain open.
  Progress 2026-12-14 phase 3V: native CMYK `gyroid` and `contours` now share
  one calibrated field-contour engine. Gyroid evaluates a tone-modulated
  sinusoidal field; contours use tone elevation with quarter-spacing blur.
  Both derive a mean-gradient level ladder, trace canonical marching-squares
  segments with saddle handling, thin stacked levels at half-spacing
  separation, and stitch exact shared endpoints into continuous marks. Grid
  cells require at least four samples and default-cap at 60,000; sampling is
  cancellable. Native gyroid and contour marks match Python `screen_channel`
  point-for-point at seven-decimal precision, and fixed-angle G-code routes
  both through the shared registration/audit/publication path. GDI-backed
  raster test classes are now serialized to remove a parallel encoder race.
  Remaining Wave/stipple/TSP screens, shared rotating-A CMYK, and physical
  overlay remain open.
  Progress 2026-12-14 phase 3W: native CMYK `stipple` and `tsp` now share one
  Python-compatible seeded Poisson-disc sampler. An internal MT19937 stream
  matches `random.Random(integer)`, including negative and above-32-bit seeds;
  sampling preserves the `0.04` stipple floor, bounded point and attempt
  budgets, spatial-grid spacing rejection, 8-step dot marks, and deterministic
  overdraw. TSP reuses those points and walks a greedy
  nearest-neighbor grid with Python tie order. Native stipple and TSP marks
  match Python `screen_channel` point-for-point for one and two overdraw
  passes, and fixed-angle G-code routes both per ink using `Seed + channel`.
  Remaining Wave screens, shared rotating-A CMYK, and physical overlay remain
  open.
 Progress 2026-12-14 phase 3X: native CMYK `CmykWaveScreen` now covers
 `waves_even` in shared and per-row-tone modes, fixed-baseline `waves_fixed`,
 `waves_fidelity`, and opt-in legacy `waves`/`waves_zero`. It preserves
 Python tone/depth smoothing, frequency integration, fixed-baseline phase
 windows, fidelity cell dithering and duty limiting, contrast spikes,
 source-white gating, local clearance damping, and exact shortest-segment
 checks. Returned `CmykWaveRow` metadata retains row index, baseline, policy,
 clearance scale, and period/depth controls for rotating-A planning. Native
 marks have identical topology and coordinates within `1e-7 mm` of Python
 `screen_channel`, and fixed-angle G-code routes production Wave styles with
 the C45/M67.5/Y22.5/K0 map and one shared seed. Complete .NET suite:
 `255/255`; focused Python Wave oracle: `37/37`. Shared rotating-A CMYK and
 physical overlay remained open at that milestone.
 Progress 2026-12-14 phase 3Y: native ordinary-screen shared rotating-A CMYK
 now shares one coordinate-addressable `theta(paper X)` trajectory across all
 four screened channels. The guide builder matches Python fingerprints for
 rTheta, DP, greedy, tangent, and fixed policies; prescribed-theta motion adds
 polar, compensation-variation, and schedule-step subdivision. Raw and
 per-angle row-locked compensation, shared corner crosses, set identity,
 registration audit, and publisher trajectory evidence are integrated.
 Production Wave screens remain fixed-angle by ADR-016. Complete .NET suite:
 `272/272`. Physical four-pen overlay after one `G65 P113` remains the only
 open acceptance gate for this slice.
 Progress 2026-12-14 phase 3Z: the WPF host now has a dedicated CMYK stage
 between Prepare and Preview. It accepts one image, shows an in-memory source
 preview, exposes eleven production screens, shared rotating-A or fixed-angle
 motion, row-locked compensation gating, core page/screen controls, and
 publishes four audited programs plus the manifest off the UI thread.
 Production Wave styles force fixed parked angles. Complete .NET suite:
 `279/279`; WPF runtime render probe passes. The stage uses production
 defaults for advanced controls not yet exposed, and physical overlay remains
 pending.
 Progress 2026-12-14 phase 3AA: the WPF CMYK workspace now exposes
 context-specific native tuning for crosshatch levels, dot/Wave scale, solid
 halftone dots, overdraw, maximum marks, field cells, Wave carrier/period/
 variation/depth/fidelity density, and Wave path tolerance. The same typed
 `CmykWorkspaceSettings` drives export and a live four-ink OpenGL preview
 built from native `ScreenChannel` geometry plus shared registration crosses;
 operators can toggle inks and switch back to the source raster. Preview work
 is debounced, cancellable, and bounded to 256 pixels, 5,000 screen marks per
 ink, and `0.75 mm` spacing while export keeps the exact configured values.
 Shared fixed/Wave/shared-A angle resolution moved into
 `CmykScreenAngles`.
 Interactive WPF inspection verified four colored plates, all four
 registration crosses, source/screen switching, ink toggles, Wave and
 halftone controls, invalid-input fallback, and complete framebuffer readback;
 Debug and Release suites pass `287/287`. Advanced image
 preparation/separation, per-ink tuning, persisted preset round-trip,
 export-stage progress/cancellation, and physical overlay remain open.
 Progress 2026-12-14 phase 3AB: the WPF CMYK workspace now exposes native
 image tone and separation controls for auto levels, percentile clip,
 saturation, contrast, brightness, GCR, ink gamma, C/M/Y/K weights, total
 ink limit, and solver iterations. Nested typed records keep native defaults
 and validation, and one preparation-option mapper feeds both the bounded
 live preview and exact export. Interactive WPF inspection verified live
 geometry changes from brightness and GCR plus validation fallback; Debug and
 Release suites pass `287/287`. Per-ink registration tuning, persisted preset
 round-trip, long-export progress/cancellation, custom ink profiles,
 sharpening, k-only neutral cleanup, ICC management, and physical overlay
 remain open.
 Progress 2026-12-14 phase 3AC: the WPF CMYK workspace now exposes bounded
 paper-space X/Y pen offsets for all four inks. One typed registration record
 maps offsets into fixed-angle and shared rotating-A export, while the native
 preview translates screened marks and registration crosses by the same
 corrections. `CmykPenOffsets` centralizes finite pair validation and copies.
 Interactive WPF inspection verified a +5 mm cyan X correction moved cyan
 marks and crosses relative to the other inks and +21 mm produced validation
 fallback. Debug and Release suites pass `288/288`. Persisted preset
 round-trip, measured-offset import, long-export progress/cancellation,
 custom ink profiles, sharpening, k-only cleanup, ICC management, and
 physical overlay remain open.
 Progress 2026-12-14 phase 3AD: the CMYK workspace can save and load complete
 recipes as strict versioned `*.cmyk-preset.json` files. The schema captures
 every typed media, motion, image/separation, screen, and registration field,
 rejects unknown members and invalid/legacy values, and replaces the
 destination through a sibling temporary file. Presets can be captured without
 an image; loading validates before mutation, preserves the current image,
 clears stale publication results, and regenerates the preview once.
 Interactive WPF inspection saved and restored a no-image preset after
 deliberately changing page width and spacing. Debug and Release suites pass
 `292/292`.
 Measured-offset import, long-export progress/cancellation, custom ink
 profiles, sharpening, k-only cleanup, ICC management, and physical overlay
 remain open.
 Progress 2026-12-14 phase 3AE: the WPF top bar is back to three lifecycle
 stages: Prepare, Preview, Device. CMYK is now a Prepare-stage tool beside
 Convert in a **Converter feature** selector, with disabled migration entries
 for Picture2Plotter, Plotterfun, and the remaining generator families.
 `WorkflowStage` no longer contains CMYK; `SelectedPreparationTool` owns the
 feature choice, Prepare remains selected for both Convert and CMYK, and
 returning from Preview preserves the chosen tool. Switching tools updates the
 shared viewport through `IsCmykStage`. Interactive WPF inspection verified
 the selector and Preview round-trip; Debug and Release suites pass `294/294`.
 Progress 2026-12-14 phase 3AF: the shared OpenGL viewport now overlays the
 operator-specified 18.1-inch (`459.74 mm`) physical bed boundary in gray and
 the 14.5-inch (`368.3 mm`) draw-area boundary in green, with a lower-left
 legend. Guides are renderer overlay geometry and do not inflate artwork path
 or vertex statistics. Source/CMYK scenes center guides on their content frame,
 playback centers on machine origin, and `ViewBounds` includes the full bed
 for initial fit. Debug and Release suites pass `297/297`.
 Progress 2026-12-14 phase 3AG: the CMYK registration expander can import
 strict versioned `*.cmyk-alignment.json` measurements relative to cyan.
 Validation covers schema, reference channel, finite +/-20 mm displacements,
 cyan `0,0`, unknown members, and malformed files. Magenta/yellow/black
 measured displacement converts to the opposite correction vector; import
 preserves other settings, clears stale results, and refreshes preview once.
 Interactive WPF import verified the fixture corrections. Debug and Release
 suites pass `301/301`.
 Progress 2026-12-14 phase 3AH: native fixed-angle/shared-A generators and the
 transactional publisher report optional named progress checkpoints. The CMYK
 workspace maps validation, image preparation/separation, per-ink
 screening/planning, shared trajectory scheduling, audits, staged writes, and
 commit to a monotonic progress bar and exposes a command-gated **Cancel
 export** action. Cancellation before commit preserves existing output files
 and removes staging artifacts; a commit already underway completes
 atomically. Interactive WPF inspection observed named stages and clicked
 Cancel during TSP export, leaving no new output set. Debug and Release suites
 pass `303/303`. Custom ink profiles, sharpening, k-only cleanup, ICC
 management, and physical overlay remain open.
 Progress 2026-12-14 phase 3AI: the V2 production profile defaults to a
 `0.15 mm` non-CMYK pen with `1000/3000 mm/min` draw/travel rates and
 `1000 mm/min` theta tangential speed, while the Python parity baseline
 remains separate. Convert exposes editable pen width with live profile
 fingerprint propagation; CMYK defaults to an editable `0.95 mm` Tombow
 watercolor pen. The OpenGL preview now supports triangle/list primitives and
 multiply blending: CMYK defaults to physical-width subtractive ink simulation
 over white paper using nominal process transmittances, with opaque channel
 colours available and optional red pen-motion lines off by default.
 Interactive WPF inspection verified the defaults and toggles. Debug and
 Release suites pass `309/309`. Custom ink profiles, sharpening, k-only
 cleanup, ICC management, and physical overlay remain open.
 Progress 2026-12-14 phase 3AJ: the CMYK image-preparation expander imports
 Converter V1 `cmyk-ink-profile` version 1 JSON from `tools/cmyk_calibrate.py`
 and can restore nominal inks. Present C/M/Y/K transmittances are validated,
 clamped to the native range, drive both color separation and subtractive
 preview, embed in strict workspace presets, and appear as normalized
 `inkProfile` evidence in the published manifest. Missing channels retain
 nominal inks. Interactive WPF inspection changed preview marks and colors on
 load and restored baseline geometry after reset. Debug and Release suites
 pass `314/314`. Sharpening, k-only cleanup, ICC management, and physical
 overlay remain open.
 Progress 2026-12-14 phase 3AK: native CMYK image preparation now ports
 luminance unsharp masking before tone-depth/separation and k-only neutral
 shadow cleanup after separation. The blur mirrors Pillow's three-pass
 fixed-point box Gaussian; k-only cleanup uses the active nominal or measured
 transmittances and half the configured pen radius. The workspace exposes
 optional sharpen amount/radius and shadow-start/color-tolerance controls,
 off by default, with dependency gating, typed bounds, preview mapping, and
 preset round-trip. Native tone arrays match Python within `5e-5` and depth
 within `2e-6`. Interactive WPF inspection confirmed disabled defaults and
 live preview changes when each filter is enabled. Debug and Release suites
 pass `317/317`. ICC management and physical overlay remain open.
 Progress 2026-12-14 phase 3AL: native CMYK image preparation now converts
 opaque RGB images with embedded ICC profiles to sRGB before tone work,
 separation, and screening. A bounded RGB/XYZ matrix/TRC parser handles
 `curv` and `para` profiles and matches Python LittleCMS within two 8-bit
 levels for Display P3-style parametric, gamma, and table-curve fixtures;
 other RGB profiles use a WIC `Rgba64` fallback. Invalid profiles fall back
 to raw RGB, alpha-bearing images preserve the legacy unmanaged composite
 branch, and the preview status reports when a profile converted. Debug and
 Release suites pass `322/322`, and the WPF runtime render probe passes on the
 AMD Radeon 880M. Physical four-pen overlay remains open.
 Progress 2026-12-14 phase 3AM: the CMYK GPU preview now maps Y-down page
 coordinates into the Y-up OpenGL scene with `pageHeight - y`, so screened
 Wave/line/dot artwork, registration geometry, and optional pen-motion
 overlays match the source photo orientation. Screening and G-code coordinates
 remain unchanged. The regression test covers opaque and motion paths;
 Debug and Release suites pass `323/323`, and dense Wave/photo inspection
 confirmed upright output. Physical four-pen overlay validation remains open.
 Progress 2026-12-14 phase 3AN: the CMYK workspace now exposes artwork fit
 mode, manual scale, and paper-space X/Y placement. **Fit inside page** remains
 the default, **Fill page** centrally crops to the page-margin aspect, and
 **Manual scale** multiplies fitted screened artwork around page center from
 `10%` to `1000%`. Offsets are bounded to `+/-1000 mm` with positive Y down.
 Preview, fixed-angle export, and shared rotating-A export share one transform
 and page clipper; registration crosses stay fixed and pen offsets remain
 separate. Path tolerance, sharpening/k-only radii, and Wave clearance are
 adjusted for effective scale, while physical pen width is unchanged. Placement
 round-trips through schema-version-1 presets and older presets retain
 Inside/100%/`0,0 mm` defaults. Debug and Release suites pass `332/332`; the
 WPF render probe passes, and interactive inspection with the Golden Sunset
 photo confirmed the upright subtractive preview, fit-mode hint and scale
 enablement, 80% centering, and X/Y placement with fixed registration crosses.
 Physical four-pen overlay validation remains open.
 Progress 2026-12-14 phase 3AO: added native `waves_color` and made
 **Wave - photo color match** the CMYK workspace default. Parallel sinusoidal
 tracks share one displacement so they remain noncrossing, while a seeded 8x8
 ordered dither selects tracks from each channel's own separated coverage. The
 default 3 mm band with a 0.95 mm pen supports three 1 mm tracks; dark regions
 build density while light regions leave paper open. Existing Python-parity
 Wave modes remain unchanged and selectable. On the Golden Sunset photo at
 identical 3 mm spacing and separation, four-pixel block RGB MAE improves
 `0.2320 -> 0.0776`, eight-pixel block RGB MAE `0.1964 -> 0.0420`, and mean
 ink coverage MAE `0.2030 -> 0.0876`. The preview has an 8,000-mark-per-ink
 budget for this style; interactive WPF inspection confirmed the recognizable
 color-matched upright preview, and export published four audited programs.
 Debug suite passes `341/341`. Physical four-pen overlay remains open.
 Progress 2026-12-14 phase 3AP: operator inspection rejected occupancy-dithered
 `waves_color` fragments as chopped/stipple-like and rejected Stipple dots as
 unsuitable for the XY-theta plotter. Color-match now emits one continuous
 sinusoidal row per band across all non-white artwork; tone drives local wave
 frequency instead of breaking rows. Only pure-white source pixels or the
 image boundary interrupt a row. Stipple dots is removed from the workspace
 selector and rejected by workspace presets/export; Single-line TSP and native
 parity tests remain. The Golden Sunset recipe uses `252 x 252 mm`, 6 mm
 margin, 5 mm spacing, 0.95 mm pen, fixed parked angles, C/M/Y/K weights
 `110/110/110/90%`, and ink density gain `98%`. A 260 mm trial was rejected by
 the reach audit (`-129.5, -127.0` outside 180 mm); the 252 mm recipe publishes
 four audited programs with `passed=true`. Debug and Release suites pass
 `346/346`. Physical four-pen overlay remains open.
 Progress 2026-12-14 phase 3AQ: the shared preview box now has bottom-center
 **Preview** and **Cancel preview** controls in both single-pen Convert and
 CMYK contexts. Preview applies the open feature: Convert asynchronously
 rebuilds the current SVG and refuses to publish a cancelled stale scene;
 CMYK requests fresh four-ink geometry and cancels pending debounce/generation
 work. Preview cancellation stays separate from export cancellation and from
 saved outputs. View-model tests cover both features; the WPF render probe
 passes with both action bars present.
 Progress 2026-12-14 phase 3AR: manually scaled CMYK artwork now overflows its
 original PNG/page box and clips to a centered safe planning circle inside the
 14.5-inch (`184.15 mm` radius) drawable guide instead of stopping at the page
 rectangle. The subtractive preview renders a white paper disc at the drawable
 radius. The CMYK workspace resolves the documented 368 mm compensation
 profile and 184.15 mm reach; with its 1.141625 mm maximum reserve and the
 0.95 mm Tombow pen, preview and export share a 182.533 mm artwork clip.
 `ScreenSpacingMm` is divided by effective artwork scale before screening and
 restored by placement scaling, so **Screen pitch (paper mm)** remains
 constant under Manual scale. Doubling scale adds more rows instead of doubling
 sinusoid spacing. Shared bed/draw constants and the planning-envelope formula
 are centralized, and post-compensation reach checks now test final centerline
 plus pen radius against machine reach. Debug and Release suites pass `348/348`;
 circle intersection, paper-disc radius, paper-pitch invariance, and a
 full-bleed 200% four-program export regression pass. The live Release
 Golden Sunset recipe at Manual 200% shows 482 rows at 5 mm pitch, fills the
 safe planning disc, and publishes four programs with a maximum
 emitted ink radius of 183.448 mm. Physical four-pen overlay validation remains
 open.
 Progress 2026-12-14 phase 3AR color pass: replaced the Wave color arc-length
 approximation with measured coverage-curve inversion, tone-dependent
 amplitude, deterministic whole-row gating for low-mean bands, six-sample
 cycles, and paper-space clearance scaling. The default Tombow pitch is now
 8 mm. `OpenGlSceneRenderer` accumulates a 4 x 4 stratified sequence over 16
 frames so thin high-frequency ribbons retain their areal color coverage at fit
 zoom. Golden Sunset at Manual 200% now has blurred RGB mean
 `[0.575, 0.389, 0.283]` versus target `[0.663, 0.391, 0.280]`; mean absolute
 error fell from `0.154` to `0.058`. Four programs (`792` marks / `269,968`
 points) publish and pass configured-reach motion analysis. Complete Debug and
 Release suites pass `351/351`; runtime evidence records `16/16` temporal
 samples. Physical four-pen color/overlay validation remains open.
 Progress 2026-12-14 phase 3AR crispness pass: added mean-preserving `1.8x`
 local detail contrast within each sine row and moved coverage-floor gain
 estimation onto pixels inside the final planning clip. The Tombow default
 pitch is now `6 mm`, increasing the Golden Sunset preview from 301 to 403
 rows. At Manual 200%, blurred RGB error is `0.064` (still far below the
 pre-calibration `0.154`) while 3-pixel detail correlation improves from
 `0.716` to `0.803`. Four programs publish at `896` marks / `352,450` points
 and pass configured-reach motion analysis. Complete Debug and Release suites
 pass `352/352`.
 Progress 2026-12-14 phase 3AR closed-eye/detail pass: each color-sine row now
 probes channel tone and scene luminance at its baseline and both `0.32 * pitch`
 offsets, combining `1.4x` mean-preserving channel detail with `0.55x` signed
 scene detail. This recovers thin features such as the boy's closed eyelids
 that previously fell between baselines and read as open eyes. Preview tone
 preparation defaults to 512 pixels, and the Tombow default pitch is now
 `5 mm` (482 rows). Golden Sunset Manual 200% reaches `0.854` three-pixel
 detail correlation versus `0.716` before calibration and `0.803` in the prior
 pass, with `0.076` blurred RGB error. Four programs publish at `967` marks /
 `414,039` points and pass configured-reach motion analysis. Complete Debug
 and Release suites pass `353/353`.
 Progress 2026-12-14 phase 3AS: the operator changed the drawable area to
 `14.0 in` (`355.6 mm`) and requested a 3 mm color-reproduction optimization.
 The shared geometry and legend now use the 14-inch boundary, the 368 mm
 profile's `184.15 mm` correction field remains intact, and the active
 `177.8 mm` reach clips artwork at `176.183 mm`. `waves_color` now scales
 effective density for dense pen/pitch ratios, uses the measured 98%-to-~80%
 correction at 3 mm, fixes the low-tone gain clamp, de-correlates row phases
 with golden-ratio offsets, keeps low-tone sine excursion visible, and adds a
 bounded per-row phase warp so adjacent sinusoids bend independently without
 breaking or shifting their baselines. The production
 C45/M67.5/Y22.5/K0 Wave angles remain unchanged; staggering them was rejected
 because it only turned horizontal striation into diagonal striation. A 512 px
 Golden Sunset check at 3 mm yields C/M/Y/K coverage
 `0.166 / 0.535 / 0.585 / 0.305` against target
 `0.107 / 0.496 / 0.579 / 0.316`, with RGB correlation/MAE
 `0.814/0.115`, `0.902/0.085`, and `0.933/0.070` at 3/6/12 px blur. The fresh
 Manual 160% set publishes four programs (`777` marks / `538,599` points);
 maximum ink envelopes are K/C/M/Y
 `177.028 / 176.990 / 176.950 / 176.875 mm`, all inside `177.8 mm`, with zero
 configured-reach problems. Complete Debug and Release suites pass `357/357`;
 the WPF/OpenGL probe records `16/16` temporal samples and `NoError`.
 Progress 2026-12-14 phase 3AT: operator preview review rejected the independent
 row phases and row-local phase warp from phase 3AS as still striated. The
 calibrated color sine screen now reuses the proven equidistant-wave shared
 phase-modulated carrier: all rows share one seeded start and one common phase
 delta at each X position, while calibrated tone adds only the per-row
 departure. The baseline lattice remains uniform, angle staggering remains
 rejected, and the UI label is **Wave - equidistant color match**. The static
 OpenGL preview now uses an `8 x 8` rotated grid (`64` samples) instead of
 `4 x 4` (`16`). Golden Sunset at Manual 200% / 3 mm / 512 px keeps effective
 C/M/Y/K coverage `0.166 / 0.536 / 0.586 / 0.306` versus target
 `0.107 / 0.496 / 0.579 / 0.316`, with RGB correlation/MAE
 `0.816/0.114`, `0.903/0.084`, and `0.935/0.070` at 3/6/12 px blur. The
 Manual 160% set publishes four programs (`776` marks / `538,514` points), zero
 configured-reach problems, and maximum ink envelopes K/C/M/Y
 `177.028 / 176.986 / 176.950 / 176.875 mm` inside `177.8 mm`. Debug and
 Release suites pass `357/357`; the runtime probe records `64/64` samples,
 complete framebuffer, and `NoError`.
 Progress 2026-12-14 phase 3AU: operator review identified the remaining
 striation source: row amplitude still followed local tone, so dark regions
 pulled rows farther from their baselines. `waves_color` now uses one fixed
 `0.30 * pitch` excursion on every row (scaled by dot size/depth and capped at
 `0.48`); tone changes only calibrated carrier frequency and deterministic
 whole-row gating. The shared phase-modulated carrier, uniform 3 mm baselines,
 parked angles, dense-pitch gain, and 64-sample preview remain. Golden Sunset
 at Manual 200% / 3 mm / 512 px renders effective C/M/Y/K coverage
 `0.159 / 0.526 / 0.556 / 0.328` against target
 `0.107 / 0.496 / 0.579 / 0.316`; RGB correlation/MAE is
 `0.760/0.133`, `0.874/0.103`, and `0.912/0.089` at 3/6/12 px blur. The
 Manual 160% set publishes four programs (`727` marks / `538,358` points),
 passes the manifest and configured-reach guard, and keeps maximum ink inside
 `177.8 mm`. Debug and Release suites pass `358/358`; the runtime probe
 records `64/64` samples and `NoError`.
Progress 2026-12-15 phase 3AV: operator review rejected phase 3AU because the
fixed `0.30 * pitch` excursion erased facial and background detail and made
color reproduction unacceptable. `waves_color` restores the measured
tone-dependent excursion (`0.06..0.44 * pitch`, capped at `0.48`) and
mean-tone whole-row gating while retaining the shared phase-locked carrier,
uniform baseline lattice, sub-row probes, parked angles, and 64-sample
preview. The extra dense-pitch gain was removed because it suppressed
calibrated cyan. The Tombow workspace default is now `4 mm`; `4 mm` is the
accepted production minimum for the Golden Sunset `0.95 mm` recipe and `3 mm`
remains rejected. Source/ink/motion view toggles now update the cached scene
without leaving a false building status or enabling Cancel preview.
Golden Sunset at Manual 160% / 4 mm / 512 px renders effective C/M/Y/K
coverage `0.169 / 0.556 / 0.613 / 0.452` against target
`0.129 / 0.508 / 0.586 / 0.358`, with channel/global correlation and MAE
`0.700/0.769/0.148`, `0.836/0.883/0.108`, `0.915/0.944/0.088`, and
`0.928/0.956/0.083` at 2/3/6/12 px. The fresh export publishes four audited
programs (`888` marks / `465,783` points), passes the manifest and
configured-reach guard, and keeps maximum ink radii K/C/M/Y
`177.027 / 176.991 / 176.951 / 176.875 mm` inside `177.8 mm`. Debug and
Release suites pass `355/355`; the WPF/OpenGL probe records `64/64` samples,
complete framebuffer, and `NoError`. Evidence: `WSW-20261215-001`, ADR-088.
Progress 2026-12-15 phase 3AW: operator made non-displacement of sine rows a
strict requirement and found cyan still affected. Isolated-layer diagnosis
traced it to tone-driven whole-row gating (mixed 4/8/16 mm gaps), phase
restarting at each clipped entry point, and clearance-exceeding excursion.
`waves_color` now uses fixed per-channel lattices selected once before tone:
cyan every second nominal band (`8 mm` at the `4 mm` default) and M/Y/K every
band (`4 mm`). Every channel gets one constant envelope capped at
`(pitch - clearance) * 0.48` (`1.44 mm` at production settings), with no
tone-driven amplitude or row deletion. Tone changes only frequency. Phase
integrates from one global local-frame origin across all samples; masks/clips
suppress points without resetting or scaling phase. The physical coverage
floor explains the cyan lattice: continuous `0.95 mm` rows every `4 mm` floor
at `23.75%`, far above the portrait's `14.1%` cyan mean, while the fixed
`8 mm` lattice floors at `11.9%`. Golden Sunset Manual 160% / 4 mm / 512 px
renders coverage `0.139 / 0.520 / 0.578 / 0.404` against
`0.129 / 0.508 / 0.586 / 0.358`, with channel/global correlation and MAE
`0.503/0.657/0.170`, `0.685/0.800/0.127`, `0.868/0.900/0.102`, and
`0.890/0.913/0.091` at 2/3/6/12 px. Export publishes four audited programs
(`755` marks / `449,657` points), passes the manifest and configured-reach
guard, and keeps maximum ink K/C/M/Y `177.028 / 176.987 / 176.943 / 176.875 mm`
inside `177.8 mm`. Debug and Release suites pass `358/358`. Evidence:
`WSW-20261215-002`, ADR-089.
Progress 2026-12-15 phase 3AX: operator approved the stationary geometry and
requested suppressing colors unnecessary for subtractive mixing. `waves_color`
now applies the Converter V1 `0.06` ink floor to each channel's raw coverage at
the baseline and both band probes. Points emit only where that channel clears
the floor and lies inside non-white artwork/planning clipping; rows may split
into selective segments while baselines, fixed envelopes, frequency history,
and global phase remain unchanged. Golden Sunset Manual 160% / 4 mm / 512 px
improves 6 px global correlation `.900 -> .926` and RGB MAE `.102 -> .077`;
coverage is `0.075 / 0.520 / 0.578 / 0.382` against
`0.129 / 0.508 / 0.586 / 0.358`, with channel/global correlation and MAE
`0.621/0.744/0.151`, `0.784/0.860/0.105`, `0.899/0.926/0.077`, and
`0.916/0.939/0.066` at 2/3/6/12 px. Export publishes four audited programs
(`1,499` marks / `416,098` points), manifest and configured-reach checks pass
with maximum ink K/C/M/Y `177.028 / 176.974 / 176.943 / 176.875 mm`, and
Debug/Release suites pass `360/360`. Evidence: `WSW-20261215-003`, ADR-090.
Progress 2026-12-15 phase 3AY: the operator requested a common
`X0 Y0 A0` origin for all four files, one channel-specific initial A tilt,
then X/Y-only motion with machine Y carrying row progression and X carrying
sinusoidal amplitude. Every fixed-angle program now emits identical
`G1 X0 Y0 A0 F3000 (travel)`, at most one initial tilt at X0,Y0, and no A words
afterward. `waves_color` initial tilts remain C45/M67.5/Y22.5/K0; paper screen
angles use C45/M22.5/Y67.5/K90 so the combined map is 90 degrees in machine
space. The Golden Sunset Manual 152% / 4 mm export publishes four audited
programs (`1,419` marks / `417,637` points), manifest passes, zero
configured-reach problems, and maximum ink K/C/M/Y
`177.022 / 176.991 / 176.950 / 176.875 mm` inside `177.8 mm`. Saved-file
inspection confirms common A0/X0Y0, initial motor A values
C `541.4958`, M `812.2437`, Y `270.7479`, K `0`, no later A words, and longest
machine rows spanning C `(1.04,174.62)`, M `(3.30,352.37)`,
Y `(3.05,351.78)`, K `(2.41,336.20) mm` in X/Y. Evidence:
`WSW-20261215-004`, ADR-091.
Progress 2026-12-15 phase 3AZ: operator reported that the `#FFFFFF` rule did
not suppress ink, especially after raising brightness. Native preparation
was building `PaperMask` from source luminance before auto levels,
sharpening, saturation, contrast, and brightness. The mask now derives from
final adjusted RGB luminance immediately before separation, retaining the
`0.995` threshold. A regression confirms RGB `(253,253,253)` moves from mask
0 at brightness 100% to mask 1 at brightness 200%. The Golden Sunset 152%
set remains four audited programs (`1,419` marks / `417,637` points), manifest
pass, zero configured-reach problems. Interactive previews at 100%, 150%, and
200% brightness visually confirmed that newly white areas suppress ink.
Debug and Release suites pass `362/362`. Evidence: `WSW-20261215-005`,
ADR-092.
Progress 2026-12-15 phase 3BA: operator clarified that the white-paper rule
should not be strict `#FFFFFF` and requested an adjustable cutoff with a
`0.98` default. `WhitePaperThreshold` is now a persisted native/workspace
setting validated from `0.50` through `1.00`, exposed in the CMYK image
preparation panel, and mapped identically into preview and export. Existing
presets without the field load at `0.98`. The Golden Sunset 152% set
regenerated as four audited programs (`1,433` marks / `417,452` points), with
manifest, shared-origin, and configured-reach checks passing; the 512 px
preview at `0.98` has `1,414` marks and the live field was verified at `0.90`
and restored to `0.98`. Debug and Release suites pass `366/366`. Evidence:
`WSW-20261215-006`, ADR-093.
Progress 2026-12-15 phase 3BB: operator requested rerunning color reproduction
after the `0.98` threshold change. Four sweeps evaluated `118` configurations
while holding the separation target, tone controls, weights, and threshold
fixed. The Golden Sunset 152% preset now uses `FidelityDensityGain 84%` and
`WaveDepthIntensity 112%`. Against the unchanged target, channel/global RGB
correlation and MAE improve from `0.633/0.748/0.150` to `0.669/0.772/0.140`
at 2 px, `0.792/0.863/0.104` to `0.812/0.876/0.097` at 3 px,
`0.903/0.930/0.077` to `0.916/0.941/0.067` at 6 px, and
`0.922/0.942/0.065` to `0.934/0.953/0.056` at 12 px. The set regenerated as
four audited programs (`1,350` marks / `417,452` points), manifest pass, zero
later A words, common `X0 Y0 A0`, and maximum ink `177.024 mm < 177.8 mm`.
Evidence: `WSW-20261215-007`.
Progress 2026-12-15 phase 3BC: operator asked whether the `0.589` yellow share
could be redistributed without losing reproduction. Source blue deficit
(`0.558`) makes yellow dominant for this warm image; a 4,500-candidate
separation search found lower-yellow continuous mixes, but clearance-limited
sine rendering could not deliver the required extra cyan without losing
fidelity. However, a temporary test giving cyan all `4 mm` bands improved
source-image correlation at 2/3/6/12 px while increasing cyan coverage
`0.078 -> 0.146`. The experiment was reverted; no production behavior
changed. Evidence: `elog-20261215-yellow-channel-equity-investigation`.
Progress 2026-12-21 phase 3BD: operator identified that Convert V2 Preview had
been separated from saved planning but almost none of V1 Convert's operator
settings were editable. Prepare now exposes 75 typed controls plus pen width
across geometry, fill, motion, theta kinematics, pen, machine/compensation, and
display-only preview settings. Valid edits rebuild the fingerprint
immediately; invalid numbers and dependency violations block Preview and Plan
G-code; Reset restores the startup production profile. Theta axis remains the
fixed `A` contract. The complete Debug suite passes `438/438`; interactive WPF
inspection changed Tolerance from `0.25` to `0.10`, observed the fingerprint
change, rejected zero with the typed validation message, and restored the
baseline through Reset. Named profile save/load selection, per-artwork
restoration, all 20 generator tabs, native parity for newly editable fallback
settings, and unexplained-digest review remain open. Evidence:
`WSW-20261221-002`.
Progress 2026-12-21: Convert Prepare is now an interactive bed-placement
surface. Fixed bed/drawable guides are centered on the registered bed, black
source artwork is placed with the active Fill bed/Fit inside/Manual scale and
offsets without clipping, and left-drag atomically updates both typed offset
fields/fingerprint. Shift-drag pans and wheel zooms. Preview remains
authoritative and clips overflow; moving `plotropolis-1908.svg` right/up reduced
Preview from `2,192` to `1,844` contours. Debug and Release suites pass
`443/443`; Release has zero warnings/errors. Letter/three-hole paper-frame
placement, richer handles, and profile save/load restoration remain open.
Evidence: `WSW-20261221-004`, ADR-102.
Progress 2026-12-21: ordinary Convert Preview now takes a V1-style fast
nominal native path. Fit is resolved to explicit scale, geometry/motion are
planned in memory, over-range polylines are clipped for display, and G-code
emission/readback plus bed/pen-width compensation are skipped. Exact
compensated preview and unsupported native profiles use the exact temporary
G-code fallback; Plan G-code remains authoritative. Unchanged repeats use an
in-memory cache. `plotropolis-1908.svg` improved from `8.9 s` exact Python to
`1.8-2.1 s` native nominal, with cached repeats reporting `0.00 s`. Debug and
Release suites pass `446/446`. General cross-offset geometry caching and a
persistent Python preview worker remain open. Evidence: `WSW-20261221-005`,
ADR-103.
Progress 2026-12-22: the Convert send workflow no longer treats a computer
save as the prerequisite to printing. **Slice plate** keeps exact
authoritative G-code and readback motion in memory after removing its isolated
temporary backend output, and **Send to printer / Send and print** upload that
text directly through the existing authenticated, hardware-authority, and
fresh-safety gates. A settings/source identity change invalidates the slice;
**Export G-code...** is the optional retained-file path. Debug and isolated
Release suites pass `499/499`; the live WPF slice smoke check showed no save
dialog. An authenticated no-save network send remains for Pi integration
testing. Evidence: `WSW-20261222-007`, ADR-107.
Progress 2026-12-22: Convert now makes that order visible in a five-card
**PRINT ORDER** ribbon with guarded buttons for Slice plate, Check sender,
Home & Register, Pen Up & Park, and Send & print. Completed/current/waiting
states, a Next instruction, commissioning freshness, and structured Preflight
reasons show what is complete and what remains; out-of-order Send & print is
disabled and a blocked combined action is visible. Debug tests pass `501/501`;
Debug and isolated Release builds are clean. A read-only Pi readiness snapshot
would remove the Host's five-minute presentation assumption and show evidence
created outside the current Windows session. Evidence: `WSW-20261222-009`.
Progress 2026-12-22: restored the operator-verified Home & Register-only print
workflow. Successful P113 records home, P100 registration, and pre-start
pen-clear while leaving optional park false; Preflight no longer requires
P116. The checklist is four cards (Slice → Connect sender → Home & Register →
Print), and P113 → P116 or P116 → P113 remain valid. End-of-job completion
still requires confirmed P115 clear and measured park. Release suite passes
**512/512**. Evidence: `RPSW-20261222-002`, ADR-109.
Progress 2026-12-21: dense native Preview no longer uses exhaustive geometry
scans. Endpoint joining uses a tolerance grid, routing uses an X-axis sweep
with AABB broad-phase filtering before the unchanged exact intersection test,
and connected components are gathered through adjacency before edge-index
ordering, T-join, and Euler routing. Native planning runs off the WPF
dispatcher with live progress and working cancellation; the parsed SVG scene is
cached by path/length/last-write identity. On `plotropolis-1908 (2).svg` with
Join + Route and Manual `.63`, the complete 97,348-event traversal digest stayed
identical while live Release Preview improved from `15.66 s` to `1.73 s`.
Debug and Release suites pass `456/456`. Evidence: `WSW-20261221-013`.
Progress 2026-12-21: Motion Review restores V1's calibrated projected print
time. Modeled Draw/Travel duration is scaled by the editable motion-estimate
scale; configured pen dwells are added unscaled. The card shows projected
total, model total, scale, draw, travel, and pen breakdown, while playback
speed remains independent. Debug and Release suites pass `448/448`. Evidence:
`WSW-20261221-006`, ADR-104.
Progress 2026-12-21: native intersection routing was corrected to traverse only
original graph edges. Odd-degree components now retrace existing branches via
a minimum-tree T-join before the Euler walk; the old shortcut had emitted
non-SVG chords across blank paper. A four-branch regression and the routed
`plotropolis` preview verify the invariant. Suites pass `449/449`. Technical
debt: intersection discovery remains quadratic and the valid city route took
about `60 s` in Debug with heavy retracing; spatial indexing/pruning and
operator guidance for dense artwork remain open. Evidence:
`WSW-20261221-007`.
- [x] **Use one fixed nominal-band Wave lattice for every CMYK channel.**
  Problem: cyan previously used every second `4 mm` band, limiting rendered
  cyan coverage and preventing a more balanced separation from matching the
  source. Benefit: all four channels now use the same fixed `4 mm` lattice;
  the Golden Sunset recipe raises rendered cyan `0.078 -> 0.136`, lowers
  yellow `0.589 -> 0.514`, and improves every source-image correlation/MAE
  metric at 2/3/6/12 px. Risk: total preview rows increase `393 -> 458`,
  exported marks `1,350 -> 1,924`, and points `417,452 -> 445,346`; physical
  drying/overprint validation is waived/deferred because the operator stated
  they do not plan to test it, accepting the residual physical risk.
  Completed 2026-12-15 phase 3BD:
  `FidelityDensityGain 82%`, `WaveDepthIntensity 112%`, ink gamma `0.95`, and
  weights `100/100/95/90%` regenerated four audited programs with manifest,
  registration, shared origin, and reach checks passing; Debug/Release pass
  `366/366`. Evidence: `WSW-20261215-008`, ADR-094.
Progress 2026-12-15 phase 3BE: operator established that the common-origin,
single-tilt, cumulative-22.5-degree parked-angle methodology is mandatory for
CMYK. The workspace now exposes only fixed parked angles, disables shared
rotating-A and row-locked compensation, and normalizes legacy shared-A presets
to fixed motion. Every production screen style uses bed tilts
C45/M67.5/Y22.5/K0 with Black as the no-tilt program; screen orientations
remain style-specific. Each program emits one shared `G1 X0 Y0 A0`, at most
one in-place initial tilt, and no later A word. Debug and Release suites pass
`378/378`; Release build has zero warnings/errors. Evidence:
`WSW-20261215-009`, ADR-095.
Progress 2026-12-15 phase 3BF: native CMYK image screens now map top-down
source rows into the registered Y-up page frame through one shared
`CmykImageSampling` accessor. The prior preview-only Y flip had masked a
vertical inversion in exported G-code; preview now passes native Y-up marks
directly to OpenGL, and registration NW/NE lie on the physical high-Y edge.
The fixed-angle Wave regression parses all four exported programs, undoes
each channel's parked A tilt, and confirms that C/M/Y/K remain upright and
congruent. The existing `samples/gcode/fam3` files were left untouched at the
operator's request and remain mutually congruent but vertically inverted
relative to newly generated output. Release build has zero warnings/errors;
Release suite passes `379/379`. Evidence: `WSW-20261215-010`.
Progress 2026-12-15 phase 3BG: implemented the first ioSender controller-session
slice for Converter V2 and the Pi sender. The controller contract now reports
explicit observation, read-only settings, runtime-control, persistent-write,
and motion capability flags. A pure grblHAL settings parser retains unknown
IDs, rejects malformed/duplicate numeric entries, and computes a stable
configuration fingerprint. The mock controller session exposes read-only
settings and nonpersistent feed override while Running or Held. Authenticated
service/client routes and a dedicated Device-stage panel expose read-only
settings plus job-scoped feed override and hold/resume/stop; runtime controls do
not require the desktop owner lease. HMI runtime mutation routes are
allowlisted behind the explicit default-off `--allow-runtime-controls` flag,
and System status shows a small read-only settings subset.

No persistent controller-setting write route, real controller transport, or
motion authority was enabled. The parked requirement before real transport is
to consolidate the separate read-only Telnet probe and live runtime transport
into one physical controller session, implement real `Ov:` feed-override
sequencing, and validate paper-safe pause/resume. Clean-scope verification
passes Release build with zero warnings/errors, .NET `394/394`, HMI Python
proxy `23/23`, and Node HMI smoke. Evidence: `WSW-20261215-011`, ADR-096.
Progress 2026-12-15 phase 3BH: fixed-angle Wave registration now uses
row-locked compensation instead of the raw spatial field. The fixed tilts
remain mandatory so each ink's paper row travel maps to machine Y and sinusoid
amplitude maps to machine X. One projection is built per channel from its
paper screen angle and fixed bed angle; the common XY translation is removed
for P100 center ownership, and the auditor reconstructs the same projection
for registration inversion. The production-profile fam3 replacement in
`samples/gcode/fam3-fixed-rowlocked/` passes set audit and strict motion checks
with row-locked headers and zero shared translation. The complete scoped V2
suite passes `396/396`; physical four-pass confirmation remains required.
Evidence: `WSW-20261215-013`, ADR-098.
Progress 2026-12-15 phase 3BI: the CMYK workspace now includes **Corner
registration fiducials (all inks)**, which starts unchecked. Leaving it
unchecked removes the four corner crosses from live preview and all four
G-code programs while preserving fixed-tilt, row-lock, reach, and motion
audits. Because no cross geometry then exists, the manifest records
registration `evaluated: false`, status `not_evaluated`, and physical
registration unverified. Checking the option includes the crosses and restores
the registration gate. Evidence:
`WSW-20261215-014`, ADR-099.
Progress 2026-12-15 phase 3BJ: corrected row-lock compensation to average the
full bed-frame correction along the declared paper row, restore the correct
screen handedness in V2, and reconstruct interpolated screen components to
bed XY before rotating by the bed angle in both V2 C# and V1 Python. Corrected fixed-angle pen
alignment import now applies `O = -R(-theta)D`; version-1 measurements accept
yellow as the production reference for Yellow -> Cyan -> Magenta -> Black
while retaining legacy cyan-reference files. Photo-to-G-code fitting of the
saved Golden Sunset cyan/yellow set found its rigid transforms correct but a
dominant physical cyan displacement of about `-5 mm` along machine Y relative
to yellow, consistent with unmeasured pen seating/tip offset. V2 suites pass
`404/404`; physical calibration remains required through the A0 five-cross
coupon before regenerating the portrait. Evidence: `WSW-20261215-015`,
ADR-100, and the dated yellow/cyan drift photo audit.
- [ ] **Align standalone motion preflight with the typed V2 reach envelope.**
  Problem: `tools/check_gcode_motion.py --strict` constructs the legacy Python
  `180 mm` default unless passed custom settings, so it falsely rejects valid
  native V2 CMYK programs declaring the 368 mm stock profile's `184.15 mm`
  reach. Benefit: the same saved-file guard can verify Python and V2 output
  without a one-off wrapper. Risk: trusting an unchecked header would weaken
  the guard, so the CLI needs an explicit configured reach/pen input or a
  validated V2 profile identity. Acceptance: the command accepts an explicit
  reach and pen width, verifies identity consistency, and reproduces the
  passing Golden Sunset 200% four-program result.
- [ ] **Complete the native CMYK desktop tuning and overlay-preview surface.**
  Problem: the workspace now has image/separation controls, screen-specific
  controls, measured ink profiles, per-ink registration offsets,
  measured-alignment import, versioned presets, per-stage export
  progress/cancellation, sharpening, k-only neutral cleanup, tool-specific pen
  defaults, embedded ICC color management, fit/crop/manual scale and paper
  offsets, color-matched sine screening, and a bounded subtractive four-ink
  preview; Stipple is removed from the workspace surface. Physical overlay
  validation remains outside the completed desktop workflow.
  Benefit: operators can tune and judge the native CMYK output in the GUI
  without hidden defaults or a separate Python workflow.
  Risk: future preset schema changes need explicit migration and a four-ink
  preview must stay non-authoritative and bounded.
  Acceptance: each exposed control maps to the typed profile and native
  generator, measured ink profiles reach separation/preview/presets/manifests,
  sharpening and k-only cleanup match Python and round-trip through presets,
  embedded RGB ICC profiles convert consistently with the legacy converter,
  artwork fit, manual scale, and placement match between preview and every
  native export path without moving registration crosses,
  every default sine row remains on one fixed per-channel lattice with a
  constant clearance-bounded envelope, no tone-driven row deletion, and
  per-channel `0.06` necessity masking for unnecessary-mix segments, the
  screen uses calibrated
  coverage and reproduces the separated photo closely enough to beat the
  Python-compatible fidelity Wave in software comparison, the preview
  temporally averages subpixel coverage, preserves sub-row facial/clothing/
  background detail through band probes, scene-luminance detail, 512-pixel
  preview preparation, the accepted 4 mm default/minimum pitch, fixed
  cyan `8 mm` and M/Y/K `4 mm` lattices, global mask-independent phase, and
  shared carrier modulation, and export uses the fixed-angle audited set path
  with a shared X0 Y0 A0 origin, one initial A tilt, XY-only subsequent
  motion, and machine-Y wave rows without exposing Stipple in the workspace,
  both single-pen and CMYK previews expose working Preview and Cancel preview
  actions in the shared viewport,
  scaled artwork overflows the page box and clips at the same safe planning
  circle used by export while screen spacing remains a fixed paper-space
  pitch,
  the live four-ink preview supports subtractive rendering, ink visibility,
  and optional motion overlays from the same screen geometry, long exports
  expose progress/cancellation, and focused UI plus generator parity tests
  pass.
- [ ] **Validate live Raspberry Pi4 telemetry.**
  Add a mock SignalR hub integration test first, then test the actual Pi4
  endpoint without enabling machine motion. Do not connect telemetry readiness
  to sender/motion authority until the safety supervisor owns that state.
- [x] **Add planned-motion playback to the Converter V2 Preview stage.**
  Read every successful plan back from saved G-code into the shared
  `MotionProgram` and provide non-authoritative Play/Pause/Restart, progress,
  current X/Y/A, active strategy, and completed/pending motion rendering.
  Evidence: `WSW-20261213-011`, `ADR-038`,
  [`../architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`](../architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md),
  and workflow/readback tests.
- [ ] **Batch dense planned-motion playback scenes.**
  Motion Review currently rebuilds `GpuScene` and uploads paths every 33 ms,
  producing one draw range per motion segment. On dense routed plans this can
  exceed 80,000 paths and make playback choppy even though initial Preview is
  fast. Acceptance: preallocate/batch drawing and path layers into bounded GPU
  draws, preserve exact visibility toggles and playback motion coordinates, and
  compare dense-plan frame cost and rendered output before/after.
- [x] **Show physical bed and draw-area boundaries in the shared preview.**
  Draw a gray 18.1-inch (`459.74 mm`) bed boundary and green 14.0-inch
  (`355.6 mm`) draw-area boundary around source, CMYK, and playback geometry;
  center them on the scene frame; include the full bed in initial fit; and
  report the diameters in a viewport legend without changing planner reach or
  artwork path statistics. Evidence: `WSW-20261214-013`,
  `WSW-20261214-029`, `ADR-069`, `ADR-085`, `PreviewMachineGeometryTests`,
  and interactive WPF/OpenGL inspection.
- [ ] **Port the preview/renderer with golden geometry evidence.**
  Compare the C# path flattening, camera transforms, fit/clip behavior, and
  selected SVG cases against retained Python output. GPU context creation and
  a nonzero readback remain mandatory startup tests.
  Progress 2026-12-11: three fixture path counts and bounds match at `0.05`
  tolerance, camera transforms have focused tests, and runtime shader/readback
  evidence passes. Full fit/clip behavior, the complete retained SVG corpus,
  and selected Python preview geometry remain open.
- [ ] **Close Visual Studio workload policy risk.**
  Visual Studio 18.13 treats .NET 11 as a prerequisite for several .NET desktop
  web/container workloads. A .NET 10-only machine must either use the verified
  CLI/SDK path or install only WPF components in a Visual Studio configuration
  that supports .NET 10 without re-adding SDK 11.
- [ ] **Add third-party notices and dependency policy.**
  Include ioSender BSD notices and staged dependency licenses, OpenTK/GLFW,
  Svg MS-PL, CommunityToolkit, MathNet, SignalR, WebView2/Edge runtime, and test
  framework notices; pin package versions centrally and regenerate lock files
  only in a reviewed dependency update.
- [ ] **Begin the full ioSender migration only after the foundation review.**
  Keep the current operator console and streaming path authoritative until the
  V2 shell proves connection, status, job streaming, preview, stop, fault
  surfacing, and recovery behavior against the existing contracts.
  Progress 2026-12-11: the Device stage can host an operator-served HMI in
  review-only WebView2 mode. Upload and Start Print are deliberately disabled;
  no direct sender, streaming, or motion authority exists yet.
  Progress 2026-12-12: the Device stage now owns a typed Windows sender client
  for authenticated, owner-leased upload/validate/preflight. Disk-only Upload
  is available with a matching plan/profile; Start remains fail-closed behind
  sender hardware authority and fresh safe evidence. See `WSW-20261212-010`
  and `ADR-028`.
  Progress 2026-12-12: stable ioSender `2.0.48` at commit
  `288736578c8deed6301b650b1fcec78d98257dd5` is staged byte-for-byte under
  `v2/forks/ioSender` with the BSD license and dependency inventory. It is not
  active in `ConverterV2.slnx`. Upstream is .NET Framework 4.6.2 and references
  missing sibling binaries; the first local build stops at `MSB3644` because
  the v4.6.2 reference assemblies are absent. Next: map and migrate only the
  selected job/transport/status/streaming slices to .NET 10.
- [ ] **Implement the authenticated single motion-supervisor API.**
  Define and validate stable status/events, job upload with immutable identity,
  Start/Pause/Resume/Stop, stale-state rejection, safe-state acknowledgements,
  profile/job matching, and recovery semantics. Acceptance: no desktop or
  browser action can enable before current plan, Idle, home/registration,
  pen-clear, park, and selected-profile evidence; webview responsiveness alone
  never unlocks control.
  Progress 2026-12-12: `Sender.Core` and the loopback `Sender.Service` stage
  authenticated status/job upload and mock Start/Pause/Resume/Stop with
  idempotency and `hardwareAuthority=false`. The self-contained ARM64 OTA path
  is deployed and verified on the Pi4 with atomic release switching and
  rollback, and the mock service has no serial-device access. A real controller
  transport, durable jobs, status parsing, and safe-state acknowledgements
  remain open.
  Progress 2026-12-12: a disabled-by-default Telnet probe now performs
  read-only banner/status observation, stale/disconnect handling, and reconnect
  while keeping `hasHardwareAuthority=false`. The job transport remains mock.
  Progress 2026-12-21: source now includes a default-off
  `GrblHalControllerTransport` for one-session grblHAL status/settings,
  lockstep line/`ok` streaming, and optional realtime controls, mutually
  exclusive with the probe. It is not deployed or enabled on RPI4-HMI;
  default/deployed production Preflight remains fail-closed.
  Progress 2026-12-21: source adds typed `P113`/`P116` commissioning routes and
  a controller-bound evidence ledger behind explicit default-off flags.
  `ControllerMachineSafetyStateSource` requires unexpired home/registration/
  pen-clear/park evidence from exact macro completion followed by two
  consecutive fresh Idle reports, a configured matching profile, verified
  stored plan bytes, and no active non-probe `Pn:` flags. The operator
  confirmed the carriage has no pen and is clear, so the active probe flag `P`
  is accepted as a normal contact-ready/clear-ready indication; live `Z` and
  `A` still block commissioning before transmission. Fake-controller/process
  tests pass, but live qualification of `Z`/`A`, reconnect, flow-control
  streaming, and trusted completion acknowledgement remain required before
  physical motion.
  Progress 2026-12-21: read-only `$pins` confirmed Z-min=GPIO4 and A-min=GPIO3;
  historical successful homing already carried steady `Pn:ZA`, so the letters
  are a pre-existing board baseline rather than a new switch fault. The
  operator confirmed live `$1=25`, `$37=10`, `$21=1`, and `$121=300` are
  intentional tooth-skip mitigation settings; preserve them and record the
  loaded before/after result. Hard-limit handling of the steady Z/A baseline
  still requires review before commissioning motion. Evidence:
  `RPSW-20261221-004`.
  Progress 2026-12-21: real-transport source now supports an explicit default-
  empty `ExpectedAssertedInputPinFlags` baseline. Configuring `ZA` accepts
  only the bench-verified static Z/A set with dynamic probe `P` excluded;
  added or missing non-probe flags still block. Fake-controller/process tests
  pass **481/481**; subsequent read-only deployment is recorded below, while
  `$21=1` hard-limit interaction still requires review. Evidence:
  `RPSW-20261221-005`.
  Progress 2026-12-21: release `ed3a7601-dirty-20261221214123` is deployed to
  RPI4-HMI with real grblHAL Telnet transport, expected `ZA` baseline, and
  hardware authority/runtime/commissioning disabled. Pi loopback and Windows
  Tailscale HTTPS both report connected fresh Idle, zero position, and no
  error. This qualifies wireless observation only; motion remains disabled.
  Evidence: `RPSW-20261221-006`.
  Progress 2026-12-21: a supervised Windows-tailnet request enabled hardware
  authority/commissioning only for typed `G65 P113`. RP23CNC completed HOME +
  REGISTER and P100 outer-magnet/center registration in 176.6 s (HTTP 200) at
  `MPos X=-229.825 Y=-193.450 A=8662.959`, with no alarm under the selected
  settings and exact `ZA` baseline. Authority/commissioning were cleared and
  read-only observation restored. `P116`, job motion, completion, and loaded
  tooth-skip qualification remain open. Evidence: `RPSW-20261221-007`.
  Progress 2026-12-21: real transport now produces per-job completion
  evidence requiring terminal M2/M30, exact P115 clear after M5, fresh Idle,
  sender drain, and measured G53 park. The supervisor consumes it through the
  existing acknowledgement boundary; fake-controller Debug/Release suites pass
  **483/483** after adding direct and automatic-completion coverage. Live
  drawing validation and reconnect/flow control remain open. Evidence:
  `RPSW-20261221-008`.
  Progress 2026-12-21: completion-aware release
  `57815d7e-dirty-20261221215556` is deployed read-only. A converter-generated
  fixed-A0 2-inch square on Letter portrait paper was uploaded and validated
  as job `58f6082b1daf-f9df97d3`; physical drawing remains gated on pen/paper
  setup and supervised fresh evidence. Evidence: `RPSW-20261221-009`.
  Progress 2026-12-21: first live square reached Running but was faulted at
  about 25 s by the shared 10-second command timeout while P115 `B12` was
  still executing; controller was still Run at the start corner. Source now
  uses `JobCommandTimeoutMs=30000` and `JobCompletionTimeoutMs=600000`, with
  Debug/Release **484/484**. Fixed release
  `e6ad3ff3-dirty-20261221221218` is deployed read-only; the fresh retry later
  passed as recorded below. Evidence: `RPSW-20261221-010`.
  Progress 2026-12-21: operator confirmed the first live square was exact
  2×2 in and M5 lifted the pen, but the GP2 full retract did not occur.
  Generators now emit `G4 P3.0` after `M65 P0` before optional Q0/M64;
  affected Python suites **84/84**, .NET Debug/Release **484/484**, parity
  oracle regenerated. Corrected job `038d3fd03cb5-f9df97d3` later completed
  automatically; operator confirmed perfect print, GP2 full retract, and
  normal park. Evidence: `WSW-20261221-016`.
  Progress 2026-12-21: P113/P116 refreshed evidence and corrected job
  `038d3fd03cb5-f9df97d3` reached automatic **Completed** in 45.6 s, then
  fresh Idle at `X=-10,Y=-436,A=34654.984`; authority returned off. One
  earlier P113 recurrence returned error39. Operator confirmed paper is
  nonmagnetic and does not affect Hall-effect magnet detection, so it is not
  the cause and the recurrence remains open. Operator confirmed the corrected
  print looked perfect, reached GP2 full retract, and parked normally.
  Evidence: `RPSW-20261221-011`.
  Progress 2026-12-22: P113/P116 can expose changing bed A and gantry X/Y
  through SSE while the macro runs. Long commissioning writes release the
  reader gate for exclusive foreground polling; WCO/MPos latch independently
  and a best-effort `$#` query seeds G54 for preview mapping. Both HMI live
  plasma views show the rotating bed and translucent cyan full-gantry cross
  during commissioning using the latest Completed preview. .NET Release passes
  **512/512**, HMI Python **75/75**, and Node/desktop smoke pass. Evidence:
  `WSW-20261222-020`.
  Progress 2026-12-21: Converter V2 Device source now exposes confirmed P113
  and P116 commissioning actions, and Sender REST/SSE plus HMI source carry
  live controller state, positions, freshness, and active operation. The HMI
  source also restores the Pi's two-stage display-power settings and now
  packages its display-power/battery helpers and units into OTA. .NET
  Debug/Release pass **488/488**; HMI and desktop smoke and full HMI Python
  **62/62** pass. HMI release `78468286-dirty-20261221230542` is live and
  natively reviewed with Connected/Idle/fresh `/api/sender/monitor`, visible
  Machine status, and matching X/Y/Z/A DRO. Evidence: `WSW-20261221-017`.
  Progress 2026-12-21: touch HMI source now locks document overflow, hides
  viewport scrollbars, patches DRO/position updates without rebuilding the
  page, and preserves scroll on state rerenders; Converter V2 single-G-code
  uploads now send the Motion Review projected duration. Node/Python HMI checks
  and .NET **488/488** pass. Live installation is held while
  `plotropolis-1908.gcode` is running; that pre-fix job keeps a null stored
  estimate. Evidence: `WSW-20261221-018`.
  Progress 2026-12-21: HMI Run preview source now renders the Sender SVG inline
  with a live red marker mapped through published transform metadata and
  controller WCO/WPos, plus a bounded red trail over controller-observed
  completed motion. Pending draw/rapid geometry remains gold/grey. .NET
  **489/489** and full HMI Python **64/64** pass. Deployment is held for the
  active print; new jobs receive the full trail. Evidence:
  `WSW-20261221-019`. Current dry-run staging at `097e7618` produced HMI
  `097e7618-dirty-20261222004744` and ARM64 Sender
  `097e7618-dirty-20261222004726`; both await operator apply signal.
  Progress 2026-12-21: `/desktop/` Overview was refocused for operators away
  from the plotter: operator summary, print status/job/progress/elapsed/
  remaining metrics, current print with projected finish and live trail,
  optional enabled camera, and no runtime/storage/probe/network/disabled
  control clutter. Desktop smoke passes; HMI must be restaged before apply.
  Evidence: `WSW-20261221-020`.
  Progress 2026-12-21: touch HMI now has a `max-width:600px` phone layout that
  fills the viewport, keeps all five DRO axes and Start/Pause/Stop in bounds,
  clamps long machine badges, and confines scrolling to content. Native
  390×844, 360×800, and 320×700 viewport measurements passed with no document
  horizontal overflow. HMI restaging pending. Evidence: `WSW-20261221-021`.
  Progress 2026-12-21: live preview source now renders a rotating bed-frame
  plasma view from X/Y/A G-code: graphite pending drawing, white glow bands for
  acknowledged commands, white-hot spark head at live work XY, and bed rotation
  from live work A. Sender probe exposes volatile command progress; .NET
  **490/490** and HMI syntax/smoke pass. Sender and HMI await restaging/apply.
  Performance pass removed full-SVG blur and percentage rerenders; transforms
  interpolate between samples with CSS will-change transitions and progress
  patches in place. Evidence: `WSW-20261221-022`.
  Progress 2026-12-21: after `plotropolis-1908.gcode` completed, the operator
  apply signal activated Sender `097e7618-dirty-20261222004726` and HMI
  `097e7618-dirty-20261222004744`; service, hash, and live-route checks passed.
  The idle controller readback then verified `$120=420`, `$121=255`, and
  `$123=4500`, and Converter V2's default A-limit assumption moved to 4500.
  Loaded validation of the reduced Y/A acceleration remains open. Evidence:
  `RPSW-20261221-013`.
  Progress 2026-12-22: phone/touch and laptop `/desktop/` HMIs now share
  Sender-authoritative feed override and Start/Pause/Resume/Stop controls.
  HMI release `529b73ac-dirty-20261222133931` is live with runtime policy
  enabled; Start uses a fixed server-side owner-lease Validate/Preflight/Start
  transaction and persistent settings/jog/recovery remain locked. HMI Python
  **68/68**, phone smoke, laptop smoke, and live authenticated UI review
  passed. First live HMI-originated motion-control exercise remains open.
  Evidence: `WSW-20261222-001`, `ADR-105`.
  Progress 2026-12-22: shared phone/laptop plasma preview now supports
  mouse-wheel/trackpad and two-pointer pinch zoom to 16×, drag pan, reset, and
  fixed overlay controls through a native SVG camera group with non-scaling
  strokes. HMI release `49b8f7f3-dirty-20261222135334` is live; wheel, button,
  drag, sharpness, and layout checks passed. Physical two-finger phone pinch
  remains to be exercised. Evidence: `WSW-20261222-002`.
  Progress 2026-12-22: Converter V2's embedded WebView cache/reload path was
  corrected with WebView2 DiskCache/CacheStorage cleanup, a real
  `CoreWebView2.Reload()` for same-URL refresh, and HMI static no-store
  headers. Live Device-stage roller zoom changed 100% -> 122% without page
  scroll; stale preview assets no longer mask the deployed zoom controls.
  Evidence: `WSW-20261222-003`.
  Progress 2026-12-22: phone HMI now detects coarse-pointer portrait
  viewports wider than 600 CSS pixels and normalizes them to a 480 px logical
  layout scaled to full device width, with kiosk and landscape exclusions.
  First handset output revealed visible-viewport clipping under browser page
  zoom; `visualViewport`-based fit logic and apply-path tests were added.
  Automatic reporting measured layout `980×1783`, screen `412×919`, visual
  scale `0.4199`, and DPR `2.625`. Final CSS `zoom` normalization uses a
  480 logical width at about 2.041× to fill the layout viewport, with compact
  phone rules explicitly selected by `html.phone-fit-active`. HMI release
  `a935f0b1-dirty-20261222151452` is live; the final handset report measured
  all fitted rows within the 979.81 px shell and the 09:20 screenshot confirmed
  five axes, both zoom buttons, and the full transport row on screen. Evidence:
  `WSW-20261222-004`.
  Progress 2026-12-22: completed Past prints entries now expose a confirmed
  Reprint action on phone and desktop HMI. The Sender clones immutable source
  programs into fresh job/package identities, reuses a blocked FIFO-head retry
  without duplicates, then runs the existing Validate/Preflight/safety/Start
  and channel-continuation path. The source history record is never mutated.
  494/494 .NET and 72/72 HMI tests passed; sender and HMI releases are live.
  Evidence: `WSW-20261222-006`, `ADR-106`.
- [x] **Add sequential manual pen changes, Sender-owned boundary pause, and
  phase/package ETA.** Manual CMYK packages park each completed channel,
  preserve registration, enter `AwaitingPenChange`, and prompt only for the
  single next Cyan, Magenta, or Black pen on every HMI. Pause-after-stroke arms
  a Sender gate at the next acknowledged M5/P115 clear boundary without a
  mid-stroke feed hold; Resume releases the same stream. Per-command-kind
  counts and acknowledgement timing feed phase-aware ETA and whole-package
  motion remaining from stored or measured channel timing, excluding manual
  waits. Full Debug/Release .NET **522/522**, Node smoke/ETA/renderer, and HMI
  Python **78/78** pass. Clean Sender release `0a3cb029-20261223180728` is live
  and verified Connected/fresh Idle; Windows Host was rebuilt and relaunched.
  Progress 2026-12-22: operator rejected the
  additional **After stroke** control; phone, desktop, and Device now expose
  one safe Pause backed by the same boundary route, with Stop immediate. HMI
  `0f51ca95-20261223182300` and rebuilt Windows Host PID `38824` are active;
  served assets are `20261222-singlepause` and visual Device inspection showed
  no extra button. Physical paused-job/resume validation remains for a
  supervised print. Progress 2026-12-22: the existing X728 MAX17043 snapshot
  is now exposed read-only and shown as a 30-second-refresh battery pill in
  phone/desktop headers plus a detailed Pi settings card. HMI Python passes
  **83/83**; assets advance to `20261222-battery`. HMI
  `f499fa74-20261223194121` is active (PID `6986`, zero restarts), and the
  embedded Converter Device HMI visibly shows the live rounded percentage and
  charging state. Progress 2026-12-22: approved Device consolidation is
  deployed—HMI `c281917d-20261223204621` and Windows Host PID `34308` show one
  Operator Deck with per-control reasons and a read-only monitor-only embedded
  HMI; conditional Print Packages preserves CMYK queue/pen-change actions.
  Full Debug/Release .NET **525/525** and HMI Python **83/83** pass. Live
  motion-button validation remains pending because an external Pi reboot left
  controller observation disconnected. Evidence: `WSW-20261222-028`,
  `ADR-112`.
  Evidence: `WSW-20261222-025`, `WSW-20261222-026`, `ADR-111`.
- [ ] **Make sender OTA restart resilient to controller-session release.**
  A normal sender restart can SIGKILL the old process after its shutdown timeout
  and start the replacement before RP23CNC releases the previous telnet
  session, causing the new process's startup ConnectAsync to abort and forcing
  an idle-safe manual stop/wait/start recovery. Expected benefit: unattended,
  one-command sender updates without a false rollback. Risk is accepting a
  stale/unsafe controller session; the fix must fail closed and preserve a
  verified rollback. Acceptance: sender shutdown drains/cancels SSE clients
  within its stop window, OTA waits or retries until the old controller
  session is closed, the replacement opens a fresh Connected/Idle probe before
  health success, and repeated idle OTA tests require no manual pause.
  Progress 2026-12-22: initial controller connection failure now keeps Sender
  alive for monitor retry, and an established poll failure detaches/disposes
  the stale client so a later retry can reconnect without auto-resume. After
  the storm power-up and manual Ethernet-profile activation, clean Sender OTA
  `0a3cb029-20261223180728` completed while the controller was connected and
  reached fresh Idle with `NRestarts=0`. Repeated hot OTAs, explicit shutdown-
  timeout drain measurement, and physical link-drop verification remain open.
  Evidence: `WSW-20261222-025`.
- [x] **Stage the headless Pi sender service boundary.**
  Add a Linux-compatible .NET 10 service with a mock controller transport,
  authenticated loopback API, upload limits, immutable job hashes, job
  lifecycle tests, ARM64 publish, and systemd templates. Evidence:
  `WSW-20261212-002`, `ADR-022`,
  [`../integration/SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md),
  and the 27-test suite.
- [x] **Add atomic CMYK package upload, a Y→C→M→K work queue, and last-10 past
  prints.** Converter V2 verifies the four-program manifest and sends one
  package request; the Pi sender persists the ordered package, enforces
  Y→C→M→K start order, and exposes queue/history through the monitor and
  `/api/v1/work-queue`; both HMIs render the queue and history. Evidence:
  `WSW-20261217-001`.
- [x] **Add Orca-style Upload only / Upload and print send modes and guarded
  Y→C→M→K automatic continuation.** Convert and CMYK share one send dropdown;
  single G-code uses the fresh preflight/start path, while the sender
  validates/preflights/starts package Y and advances C/M/K only after
  `AcknowledgeJobCompletionAsync` evidence plus a fresh safety snapshot for
  each next channel. Safety, Start, Stop, Fault, and restart disarm
  continuation. Evidence: `WSW-20261217-003`.
- [x] **Emit CMYK row-based G-code in serpentine order.** Wave styles,
  including the default color-matched screen, and adaptive line runs alternate
  row direction so pen-up travel steps locally instead of returning across the
  artwork. Native and Python marks remain parity-equal; geometry, baselines,
  tone, and registration are unchanged. Evidence: `WSW-20261217-004`.
- [ ] **Measure the physical CMYK serpentine speedup.** Compare matched
  pre-change and serpentine CMYK sets for pen-up travel, total wall-clock job
  time, and visual fidelity. Acceptance: recorded bench evidence confirms the
  predicted time reduction without registration, density, or waveform drift.
- [ ] **Carry projected durations into CMYK package uploads.** The single
  G-code upload path now sends Motion Review time metadata, but the CMYK
  manifest/package plan currently rebuilds programs from paths/hashes without
  per-channel projected seconds. Acceptance: each queued channel retains a
  non-null estimate from planning, and Sender/HMI show it without changing
  package identity or Y→C→M→K ordering. Evidence: `WSW-20261221-018`.
  Progress 2026-12-22: queue program summaries now expose
  `estimatedDurationSeconds` and `lineCount`; live active-channel ETA is
  phase-aware and future channels fall back to measured completed-channel
  timing, while CMYK manifest planning durations remain to be carried through.
  Evidence: `WSW-20261222-025`.
- [ ] **Connect a real controller completion transport to the work-queue
  lifecycle.** The core automatic continuation is implemented and tested, but
  the deployed mock transport has no hardware authority and cannot produce
  M2/drain/Idle/pen-clear/park evidence. Acceptance: on real hardware, Y
  completes through the transport adapter, C/M/K start automatically only
  after fresh safety checks, and the bounded ten-entry history populates;
  Upload and print remains gated on/off correctly at the live UI.
- [x] **Reconcile the deployed HMI with the v2 work-queue HMI before its next
  OTA.** RPI4-HMI currently carries the newer two-stage display-power UI plus
  the queue renderers applied over it; the reconciled OTA now carries the
  display-power changes and the live battery guard as checksummed bundle files.
  Release `78468286-dirty-20261221230542` passed its helper-service and
  screen-off health gates and native HMI review. Evidence:
  `WSW-20261221-017`.
- [x] **Add and verify atomic OTA deployment for the Pi sender stage.**
  Publish a self-contained ARM64 bundle, verify its checksum remotely, install
  versioned releases, preserve a root-only token file, require mock/no-authority
  health after restart, and roll back failed updates. Acceptance: live Pi4
  verification leaves the existing HMI service active, binds the sender only
  to loopback, and grants no serial-device access. Evidence:
  `WSW-20261212-003` and
  [`../../v2/deploy/rpi4/README.md`](../../v2/deploy/rpi4/README.md).
- [x] **Expose Pi Wi-Fi and Ethernet information on the local HMI.**
  Show interface, profile, state, cable state, every IPv4 address, and the
  Wi-Fi SSH target without adding risky network-changing controls. Acceptance:
  the loopback settings API reports both interfaces, mocked parsing tests and
  the HMI smoke suite pass, and a native settings render shows the addresses.
  Evidence: `RPSW-20261212-001`.
- [x] **Remove the obsolete wired SSH Ethernet profile from the Pi.**
  SSH remains on Wi-Fi at `192.168.7.188`; the `direct-ssh` profile duplicated
  the RP23CNC controller address and is no longer required. Acceptance: retain
  a root-only backup, delete the profile through NetworkManager, and verify
  Wi-Fi SSH, HMI services, and the Ethernet no-carrier state remain intact.
  Evidence: `RPSW-20261212-002`.
- [x] **Replace the remaining Pi Ethernet DHCP profile before switch install.**
  Configure one deterministic isolated `eth0` profile with no default route or
  DNS, while retaining Wi-Fi as the management and internet path. Do not apply
  the machine-network profile until its address, gateway behavior, rollback,
  and SSH-safe activation sequence are reviewed.
  Evidence: `converter-machine-eth0` is staged at `10.10.10.10/24`,
  autoconnect false, with no gateway/DNS/default route and IPv6/link-local
  disabled. `eth0` remains inactive; see `RPSW-20261212-005` and `ADR-029`.
  Progress 2026-12-21: the switch was installed and the profile was manually
  activated. Pi `eth0` became `10.10.10.10/24`, RP23CNC at `10.10.10.2`
  answered ping (`0.31-0.68 ms`) and Telnet port `23` returned `GrblHAL 1.1f`
  Idle at zero position. The deployed sender's read-only probe was enabled and
  reported fresh `Connected/Idle` while retaining mock transport and
  `hasHardwareAuthority=false`. With the pen removed and carriage confirmed
  clear, active `P` in raw `Pn:ZAP` is consistent with clear-ready; `Z` and `A`
  and the camera path remain unverified; `autoconnect=false` remains.
  Evidence: `HW-20261221-001`, `RPSW-20261221-003`.

### Focused Pi4 sender sequence

- [x] 1. Add the read-only grblHAL Telnet probe and fake-controller tests.
- [x] 2. Add a reusable fake grblHAL controller for broader integration tests.
- [x] 2a. Establish the stationary ESP32-P4 camera device/API boundary and
  shared loopback TCP test base before persistent job storage.
- [ ] 2b. Implement the Pi loopback MJPEG camera proxy and authenticated
  Tailscale Serve live-view path after ESP32 camera bring-up.
  Progress 2026-12-13: the isolated loopback camera adapter, fixed same-origin
  HMI status/still/stream routes, touch/desktop camera states, fake-device
  tests, and OTA plumbing are implemented. The existing tailnet-only HMI origin
  carries the camera routes, so no separate Serve port is required. A new
  installation defaults `CAMERA_ENABLED=false`; physical ESP32 firmware,
  Ethernet switch install, field-of-view, latency, and Pi-load verification
  remain open.
  Progress 2026-12-12: Tailscale `1.106.5` is installed, authenticated as
  `rpi4-hmi`, and directly reachable from the Windows workstation. Tailnet-only
  Serve now publishes the dual HMI and sender; the Pi camera proxy and a
  camera-specific Serve route remain open.
- [x] 3. Add atomic persistent job storage and crash recovery.
- [x] 4. Complete the job state machine, ownership lease, and safety gate.
- [x] 5. Connect the HMI to the sender in read-only monitoring mode.
  Add authenticated SSE snapshots with reconnect restoration, a token-isolated
  HMI proxy, active/latest job and state display, automatic Run navigation on
  start, bounded G-code path preview, and disabled transport controls. Upload
  parses the converter's `bed motion` header: `XY only` selects center-only
  `P111 + P100 Q3`, while `Xθ/Yθ` selects verified `P113` (`P111 + P100 Q0`).
  Q3 remains locked pending center-only production review. Evidence:
  `WSW-20261212-009`, `ADR-027`, `57/57` .NET tests, Node HMI smoke, and
  `8/8` HMI Python tests.
- [x] 6. Add the Converter V2 sender API client behind the motion gate.
  Add a typed bearer/owner-lease client with exact UTF-8 upload identity,
  Uploaded -> Validated -> Preflight sequencing, structured safety reasons, and
  a combined upload/fresh-preflight/start route. Disk-only upload now requires a
  planned job, authenticated sender, and matching profile; Start additionally
  requires hardware authority and fresh safe evidence. Evidence:
  `WSW-20261212-010`, `ADR-028`, `69/69` .NET tests, and runtime WPF render
  self-test.
- [x] 7. Stage the corrected isolated Pi Ethernet profile without activating it.
  Create one static `eth0` profile for `10.10.10.10/24`, no gateway/DNS/default
  route, IPv6/link-local disabled, and autoconnect false. Remove the DHCP
  profile after Ethernet-only backup, keep Wi-Fi as the only management route,
  and verify persistence through NetworkManager reload and Netplan generation.
  Evidence: `RPSW-20261212-005`, `ADR-029`, and
  `docs/integration/MACHINE_NETWORK.md`.
- [x] 8. Add checksummed, health-gated, rollback-capable HMI OTA deployment.
  Versioned HMI/settings releases, remote SHA-256 verification, atomic symlink
  activation, unit backups, service/API/SSE health gates, automatic rollback,
  kiosk restart, and active-plus-previous retention are verified. Active
  `7c5c8adc-20261213022255`; rollback `33e7b5db-20261213021747`. A controlled
  bad release initially exposed missing Bash `errtrace`; after the fix it
  automatically rolled back and recovered all services. Evidence:
  `RPSW-20261212-006` and `ADR-030`.
- [x] 9. Add diagnostics, token rotation, job-store inspection, and support bundles.
  Authenticated diagnostics, read-only storage/job integrity inspection,
  redacted support ZIPs, Windows Device controls, and rollback-safe root token
  rotation are verified. Sender `4209fb12-20261213023344` is active with
  `5e167de9-20261213023155` retained for rollback. Live rotation rejected the
  old token, accepted the new token, updated Windows user state, and passed all
  service health checks. Evidence: `RPSW-20261212-007` and `ADR-031`.
- [x] 10. Add separate touch/browser UIs and tailnet-only HMI/sender access.
  Keep the fixed 720×1280 touch console at `/`; add a wide browser console at
  `/desktop/`, a bounded same-origin settings proxy, HMI `443` and sender
  `8443` Serve routes, no Funnel/Tailscale SSH/subnet routing, and Windows
  environment defaults. Clean HMI release `0452163d-20261213032455` and Serve
  configuration are live. Windows verified both UIs, live job/runtime/storage/
  network diagnostics, locked transport, settings, sender auth, tailnet-only
  routing, and mock/no-authority state. Evidence:
  `RPSW-20261212-008`, `RPSW-20261212-009`, `ADR-032`, `74/74` .NET tests,
  `17/17` HMI Python tests, and both browser smoke suites.
  Theta Turnstone production theme and XYθ splash/timeout animation followed in
  release `c5019252-dirty-20261213135801`, with all 16 touch and five desktop feature
  sections retained. Evidence: `WSW-20261212-013`,
  `WSW-20261212-014`, `WSW-20261213-001`, `WSW-20261213-002`,
  `WSW-20261213-003`, `WSW-20261213-004`, `WSW-20261213-005`, and
  `WSW-20261213-006`, and `ADR-033`.

### Sender storage maintenance

- [x] Bound sender OTA release retention and reclaim obsolete Pi storage.
  Keep the active release and immediate rollback release; prune older direct
  children only after restart and mock/no-authority health checks pass. Live
  cleanup removed ten obsolete releases and a stale `/tmp` archive, increasing
  root free space from about `214 MiB` to `1.32 GiB`. Evidence:
  `RPSW-20261212-004`.

## Known technical debt

- [x] Add an atomic OTA release path for the browser HMI and settings service.
  Problem: the 2026-12-12 network-information deployment used timestamped SCP
  backups, explicit ownership repair, and a temporary rollback wrapper. This
  works but depends on operator discipline and permits tooling mismatches such
  as running a Windows-only JavaScript check on the Pi.
  Benefit: static UI and root settings-service updates can use one checksummed,
  versioned, health-gated deployment with the same recovery properties as the
  sender service.
  Risk: the root settings service and kiosk restart must remain isolated from
  Wi-Fi, SSH, controller, and motion configuration.
  Acceptance: clean-worktree publish, remote checksum, versioned activation,
  service/API health gate, kiosk reload, automatic rollback, and evidence that
  SSH, Wi-Fi, HMI, and sender services remain available.
- [ ] Split intersection routing from endpoint joining.
  Problem: `software/converter_core/path_join.py` now owns conservative
  endpoint chaining, intersection detection, graph construction, parity
  augmentation, and traversal, growing past 900 lines.
  Benefit: endpoint joining remains a small local transform while the graph
  router can evolve and benchmark independently.
  Risk: a mechanical move can change contour provenance, error reporting, or
  import exports; no motion behavior may change.
  Acceptance: public routing behavior and all current digests remain
  unchanged; focused endpoint-join and router suites pass independently.

- [ ] Split planner orchestration from G-code and preview emission.
  Problem: `plan_program()` now has a typed result, but `gcode.py` still owns
  layout resolution, join/registration preparation, ordered-job planning,
  headers, pen and travel transitions, feed selection, compensation
  subdivision, G-code text, preview move records, and final safety validation.
  `contours_to_gcode()` and `build_preview_moves()` independently reconstruct
  the same traversal and interpolation decisions.
  Benefit: one motion-event implementation prevents G-code/preview drift,
  makes planner changes local, and reduces the 1,700-line orchestration module
  to focused layout, planning, emission, and preview adapters.
  Risk: changing traversal order or command assembly can alter toolhead cycles,
  output text, cancellation points, and physical motion. Mapping compatibility
  can also hide callers that have not migrated.
  Progress 2026-12-10: `WSW-20261210-001` and `ADR-017` add immutable
  `ProgramPlan`/`PlannedJob` records and migrate current production consumers
  to named fields. Representative G-code and preview digests are unchanged.
  Acceptance: G-code and preview consume one shared motion-event sequence;
  internal callers use named plan fields without the mapping adapter; the
  traversal/feed/subdivision logic has one owner; representative byte-for-byte
  G-code/preview digests remain unchanged; complete converter discovery passes.

- [x] Remove the unfinished structure-tensor/CMYK workflow from production.
  The rollback in `WSW-20261126-005` removed
  `software/converter_core/structure_tensor.py` and the dependent
  Edge-flow/coherent renderers, UI, tests, and export paths. Reintroducing any
  part of that work requires a new scoped task, current regression coverage,
  and physical CMYK validation.

- [ ] Plan the four CMYK layer programs in one shared page frame.
  Problem: each per-ink SVG is recentered on its own contour bounding box, so
  unequal ink coverage shifts the four saved passes apart (reproduced at
  132 x 137 mm on an asymmetric test image at the shipped 280 % artwork
  scale). The preview plans one combined SVG, so it looks aligned.
  Benefit: the four files align by construction, independent of ink coverage
  and scale; the corner crosses then measure only real machine registration.
  Risk: a shared frame changes placement of existing CMYK output (relative to
  the page centre instead of each ink's centre); preview and per-ink saves
  must use the same anchor.
  Acceptance: an asymmetric image produces four programs with identical
  page-anchor coordinates, a bench print shows the four corner crosses
  overlapping, and a regression test covers the framing.
  Status 2026-10-20: implementation and regression tests complete
  (`WSW-20261020-001`; asymmetric 280 % reproduction now 0.00 mm anchor
  spread). Open only for the bench print of the four corner crosses.
  Status 2026-11-27: close-up photos of all four corners show the four inks
  within roughly one pen width, with no recurrence of the approximately
  `10 mm` inter-program offset. Colored-centre separations were roughly
  `0.4-0.9 mm` when scaled from the current maximum cross span. The separate
  camera crops and unknown run mode are not sufficient for a calibrated
  four-corner fit; retain the item until one overhead image with a known scale
  records the complete sheet.

- [ ] Bench-verify the CMYK per-pen offsets and set preflight.
  Problem: per-ink X/Y offsets, measured-cross conversion and save preflight
  are implemented (`WSW-20261023-001`), but no four-pen bench measurement
  has validated the workflow yet. Converter V2 now supports yellow as the
  first-pass/P100 reference and rotates A0 machine displacements into each
  parked fixed-angle frame (`WSW-20261215-015`, ADR-100).
  Benefit: separates a constant pen-tip translation from frame/A/bed error
  and records a reproducible set manifest with every save.
  Risk: an offset cannot correct a fan/rotation or a moving sheet; measuring
  the crosses at centre and corners is required before trusting it.
  Acceptance: the four pens' alignment crosses agree within the remaining
  machine tolerance, a CMYK set overlays correctly, and its `-set.json`
  records the measurements and preflight results.

- [x] Publish CMYK programs and set manifests transactionally.
  Problem: the earlier exporter wrote each program directly and wrote the
  manifest last, so a late failure could leave a mixed or incomplete set that
  looked usable.
  Benefit: every successful save is a complete manifest-and-program set, and
  exception rollback preserves the previous valid files.
  Status 2026-11-25: all targets are staged and flushed before atomic
  replacement; backups restore the prior set on commit failure. Guided CMYK
  requires all four channels, and analyzed programs must share one frame,
  placement, scale, theta/feed contract, and compensation identity. Set
  manifests move to version 5 with calibration and canonical set-identity
  hashes; the following stage-workspace milestone advances them to version 6.
  The focused CMYK suite passes `168` tests and the expanded
  CMYK/exporter/generator subset passes `215`. Physical print validation
  remains separate. Evidence: `WSW-20261125-009` and `ADR-010`.

- [x] Expose coherent CMYK density and continuity controls.
  Problem: scene-depth layer thresholds, ink-plane hold and secondary mix,
  keyline color separation, and same-streamline tone-gap bridging were fixed
  constants or coupled to the adjacent contour-chain gap.
  Benefit: operators can compare color continuity, shadow density, Black edge
  separation, and local connector behavior independently without changing the
  base geometry or per-ink separation.
  Status 2026-11-25: the controls are exposed, cached, persisted, forwarded to
  the coherent/shared renderers, and recorded in version-8 manifests. Defaults
  preserve the recommended coherent recipe. Focused tests pass `112`; complete
  discovery passes `738`. Keyline confidence thresholds remain internal and
  paper validation is pending. Evidence: `WSW-20261125-011`.

- [ ] Deliver the stage-owned adaptive CMYK workspace.
  Problem: the guided card and complete Advanced tuner expose the implemented
  renderer, but composition, color preparation, separation, tensor guidance,
  streamline placement, ink assignment, optimization, and motion review still
  share one form and one cache key. There are no per-stage reset/lock controls,
  stage-specific diagnostics, or intermediate previews.
  Benefit: operators can isolate a stage, keep manual fields while automatic
  adjustments update the rest, understand cache invalidation, and review
  geometry or motion evidence before committing a four-pen print.
  Risk: moving controls or splitting the monolithic key can change recipe
  persistence and regenerate previously byte-stable screens.
  Status 2026-11-25: the persistent nine-stage rail is implemented with
  stage-filtered inspectors, descriptions, reset, per-stage automatic-change
  locks, complete recipe presets, sidecar persistence, explicit
  input/output/validation/cache contracts, and an undirected flow-field
  diagnostic. Set manifests record each stage's settings hash and locks;
  `WSW-20261125-012` advances them to version 8 for the precision process
  screen. The
  renderer still builds from one combined cache key, and only Direction/Review
  have dedicated visual diagnostics; per-stage materialized caches and
  intermediate previews for the other stages remain open.
  Acceptance: each stage owns a documented settings/data contract, reset and
  lock behavior, validation, preview/diagnostic entry point, and cache
  dependency; existing recipe sidecars load; one-click guided export still
  works; and stage-focused plus complete CMYK regressions pass.

- [ ] Bench-verify edge-flow CMYK streamlines and select a starting recipe.
  Problem: the new structure-tensor screen is covered by synthetic geometry
  and UI tests (`WSW-20261122-002`). The recommended photo action now uses one
  shared coherent geometry with contiguous local CMYK ink planes
  (`WSW-20261125-004`); the prior four-network and stochastic shared modes
  remain selectable. No printed four-pass portrait has established a useful
  pitch, smoothing radius, layer count, keyline density, or pen order.
  Benefit: one validated recipe turns the visual method into a repeatable
  portrait workflow and records where extra dark-tone layers become too dense.
  Risk: fine streamlines expose pen-up drag, felt-tip spread, four-ink overlay
  error, and long plotting times; a source photo of an existing print also
  feeds wall/paper edges into the structure field as real ink structure.
  Status 2026-11-23: the reference print was re-inspected at native resolution
  and confirmed to use separate per-ink screen directions. The shared RGB
  guide and common streamline network were rejected. Per-ink tone guides were
  then also replaced: they made colours chase conflicting contours. Tensor
  strength and coherence now gate a shared luminance form, so weak tone falls
  back to each plate's screen direction. The current three-layer recipe remains
  software-selected only.
  Status 2026-11-23 reproduction accuracy: the owner confirmed that the
  reference print's four independently screened plates are part of the
  intended workflow. The default Edge-flow now restores it: a shared
  luminance guide drives four separate pen networks with independent seeds,
  fallback angles, tone masks, and dark-tone layers. An explicitly labeled
  experimental shared-network style remains selectable for comparison.
  `WSW-20261123-018` corrected that option's correlated gate from `95.4 %`
  dark ink-union pixels and `13.1 %` four-ink overlap to approximately
  `65.1 %` dark and `0.52 %` four-ink overlap after the adjacent chain.
  A rendered check of the restored independent networks produced `61.9 %`
  dark ink-union pixels and `0.10 %` four-ink overlap, with visibly separate
  per-ink colour paths.
  Status 2026-11-23 colour and time: wide-gamut source profiles are converted
  to sRGB before separation, and open marks can be chained within an
  operator-set adjacent gap. A speed-oriented continuous row style is also
  available. The recipe measured at the start of this work drops from about
  `23,500` marks to `10,596` with the default adjacent bridge. The later
  Fine-detail recipe drops from `120,676` to `13,533` before planner
  compaction; its exact set emits `7,884` M3 sequences and passes the strict
  motion checker. The continuous row screen produces `530` / `482` marks for
  the two recipes. On the current portrait recipe the corrected gate produces
  `18,081` raw M3 sequences; the `5 mm` adjacent chain reduces that to `7,965`.
  Status 2026-11-24: generated screen contours now chain again after the
  Xθ/Yθ planner selects their final order. A connector is drawn only when it
  is faster than lift/travel/lower and remains inside the same operator gap;
  larger gaps still lift. Replaying the Ben3 order predicts M3 reductions from
  `1919/2118/1942/1898` to `620/510/579/524` for K/C/M/Y
  (`WSW-20261124-001`). `WSW-20261124-002` preserves the same tags through
  CMYK ink preview, so displayed M3 counts and time estimates use the saved
  bridge decisions. A physical four-pass comparison must still choose between
  image fidelity, visible connectors, and elapsed time.
  Status 2026-11-23 fit gate: explicit **Fit inside** previously changed the
  global field but generator sources reset it to manual 1:1. Generator fit now
  reaches Preview, Save, and the effective reach warning. The owner confirmed
  that the portrait's `305.46 mm` layout is an intentional circular crop, so
  production keeps manual `1.0 / 260 %`; Fit inside's approximately
  `153.21 %` equivalent scale is only for an uncropped image.
  Status 2026-11-26 restored baseline: the full rollback removed this fit
  handoff. `WSW-20261126-006` reintroduces it narrowly: CMYK follows the
  global Fill bed / Fit inside choice and other generators keep an explicit fit
  only after the operator requests it. The fit remains bounded by the current
  `180 mm` safe reach until the separate 14.5-inch geometry is verified.
  Status 2026-11-26 scale/center follow-up: CMYK bed fit now sizes the stable
  page frame, so Artwork scale remains an effective zoom/crop control instead
  of being cancelled by content-bound fitting. The page-center anchor scales
  with the fit, and new artwork without a saved layout starts centered.
  Status 2026-11-24 ink density: the Golden Sunset comparison exposed
  near-solid overprint from a `1.20 mm` pitch under a `0.90 mm` pen, plus Auto
  selecting brightness 80 %, contrast 220 %, gamma 0.60, GCR 90 %. The
  recommended recipe now targets two pen widths with a `1.2 mm` floor,
  constrains Edge-flow Auto to exposure-preserving color controls, uses 60 %
  sharpening, and limits adjacent chaining to `1.0 mm`. The fixed 14-inch
  software render raised paper coverage in the tested face region from
  `12.3 %` to `42.0 %` and reduced magenta/yellow overlap from `34.3 %` to
  `11.1 %`.
  Status 2026-11-25 coherent geometry: on the open Golden Sunset source at
  identical layout and screen controls, coherent color flow raised the
  mark-length 90th percentile from `16.24` to `29.18 mm`, raised the maximum
  from `142.26` to `378.80 mm`, and reduced the share below `5 mm` from
  `46.6 %` to `40.8 %`. The recommended action now selects this style,
  enables Black keylines, and uses a guided source filter at 65 % of Flow
  smoothing. The same comparison also exposed and fixed transparent black PNG
  pixels being converted into ink; transparent areas now read as paper.
  These measurements are software-only and do not establish final paper
  density or connector behavior.
  Status 2026-11-25 precision process screen: the selectable recipe now uses
  pen-footprint cells, independent deterministic C/M/Y/K coverage diffusion,
  shared tensor orientation with fixed-angle fallback, Black edge keylines,
  page-clipped short marks, and pitch growth to honor each plate's mark cap.
  Synthetic regressions preserve `15/35/55/25 %` requested plate coverage
  within `2` percentage points, keep all four tilted-vane boundary cases inside
  a `40 mm` page, match a three-ink half-coverage multiply mixture within
  `<1.6` RGB levels, and grow a `0.25 mm` pitch to a `94`-mark maximum for a
  `100`-mark cap. This establishes renderer coherence only; fine-cell color,
  density, connector visibility, and registration still require a four-pass
  paper comparison.
  Status 2026-11-25 scene-depth gate: the first coherent renderer used the
  strongest ink channel for dark layers and pitch compression, so bright
  yellow/magenta skin activated all layers and compressed like a shadow. A red
  regression measured `3267.56 mm` of three-layer yellow against
  `1164.94 mm` for one layer at only `0.12` scene depth. Extra layers and
  coherent shade compression now use scene depth, with additional layer
  thresholds spanning `40-90 %`. Bright and middle tones stay on the base
  network; a dark-field test requires more than `1.40x` extra coverage.
  Physical validation remains open.
  Status 2026-11-25 headless precision export: the real CMYK Photo tab and
  transactional set writer produced the four Golden Sunset programs and a
  version-8 manifest twice with identical program bytes. The `0.90 mm` pen
  raised the requested `0.35 mm` process pitch to `0.98765 mm` actual axis
  pitch. The set has `64901` marks total, zero over-tolerance moves at
  `0.05 mm`, a `174.383 mm` maximum G54 radius inside the `180 mm` reach, and
  a strict motion-checker pass on every file. The compressed multiply preview
  re-applies the same recipe and changes only the screen style, so its
  coherent control has identical placement, registration, pen order, image
  controls, and export path. It retains all three faces, eyes, glasses, and
  hair that coherent flow loses, but individual teeth are not yet
  distinguishable at contact-sheet scale. That is the current product
  decision boundary; do not tune density or color weights speculatively.
  Evidence and reusable command:
  `samples/gcode/fam-precision-2026-11-25/`,
  `tools/export_cmyk_headless.py`, and `WSW-20261125-013`. Paper hue,
  density, overprint texture, registration, drag, and elapsed time remain
  open, so this milestone stays unchecked.
  Status 2026-11-26 precision diagnosis: the violet skin was a comparison
  renderer defect, not a plate-registration defect. Transmittances were stored
  in C/M/Y/K order but multiplied onto layers in the Y/M/C/K print order; a
  representative face patch shifted by approximately `-60` Red and `+69` Blue.
  The source panel was also stretched across the full comparison panel instead
  of sharing the generated image's `5 mm` page margin. Correcting both mappings
  restored warm skin and like-for-like source/process geometry.
  The failed candidate additionally inherited auto levels with weak
  `92 % / 118 % / 112 %` saturation/contrast/brightness, GCR `28 %`, and
  `95/90/30 %` M/Y/K weights. The precision recipe now uses explicit auto
  levels off, `100/106/122 %`, GCR `65 %`, gamma `1.00`, a `60 % / 1.50 mm`
  unsharp mask, and all four weights at `100 %`. Marks move within their cells
  toward each ink's local tone centroid; cells with a broad positive highlight
  (`40 %` minimum area, `0.16` local detail, `0.45` luma floor) remain paper.
  Across five representative skin patches, mean modeled RGB error improves
  from about `9.9` levels in the corrected prior controls to `8.4`; mean
  eye/mouth gradient correlation rises from about `0.097` to `0.140`. The
  three-face digital crop keeps eye/glasses structure, smiles, and tooth bands
  visible, but individual sub-pen tooth gaps remain a paper question.
  The regenerated deterministic set contains `26250 / 23293 / 13079 / 12414`
  Y/M/C/K marks (`75036` total), resolves `0.35 mm` to `0.987654 mm` actual
  pitch, and passes strict motion checking on all four files. Manifest and
  verification now record the resolved pitch plus highlight/detail settings.
  Evidence: `WSW-20261126-002`. Physical hue, density, registration, drag,
  elapsed time, and felt-tip tooth separation still require one HOME + REGISTER
  followed by the four numbered passes.
  Acceptance: print a pre-cropped portrait with the README starting recipe
  after one HOME + REGISTER; preserve the intentional `260 %` circular crop
  unless the test explicitly compares the whole-image Fit-inside layout;
  inspect black overlap, line separation, connector ink, drag, registration,
  clipping, and elapsed time; then record the selected recipe in a lab note and
  revise the README preset or defaults if paper changes the choice.

- [ ] Verify the heavy gantry axis under load.
  Problem: the operator reports that the Y motor carries markedly more mass than
  X or A. The converter's pen-up travels are `G0`, and grblHAL ignores the `F`
  word on a rapid, so they run at the controller's `$110`/`$111` maximum rate
  (20000 mm/min = 333 mm/s) while the preview assumes the 3000 mm/min travel
  rate - a 6.7x mismatch, on the axis with the most inertia, in the direction
  where a slip is silent at the time and shifts every row drawn afterwards.
  Benefit: either the axis is proven to hold that rate (and the mismatch is only
  cosmetic), or its limits come down to a value it can hold and the drift class
  closes for X/Y as it did for A.
  Risk: lowering `$110`/`$111` slows every rapid and makes the park move
  noticeably longer; too low and the 30-odd bed re-registration travels in a
  photo fill become the slowest part of the job.
  Acceptance: `samples/gcode/y-repeatability-test.gcode` is run at the 3000 /
  6000 / 12000 / 20000 mm/min ladder and the paired ticks at each rung coincide;
  if a rung shows a gap, `$111`/`$121` are lowered until it does not, and the
  measured ladder is recorded in a lab note and the grblHAL settings document.
  Operator action 2026-10-01: `$111` lowered to 8000 mm/min (the ladder's top
  rung then no longer matches a configured rapid; re-run the ladder to confirm).

- [x] Bring the controller's A-axis limits down to what the converter assumes.
  Problem: `$113` is 80000 motor deg/min (1333 motor deg/s, 111 bed deg/s for
  the 12:1 bed) and `$123` matches it. The converter now caps its own A rates at
  20000 motor deg/min, but controller-side rapids - jogging, homing, and the
  pure-X/Y `G0` travel the converter still emits - run at the configured rate
  and can still stall the bed and lose steps.
  Benefit: the whole system agrees on one A limit, so no path can command a rate
  the bed cannot follow.
  Risk: a lower `$113` slows every rapid that includes A; too low and a
  `theta_wrap` re-registration becomes a visible pause. The value needs a
  settings dump and a plot to confirm.
  Acceptance: `$$` shows `$113`/`$123` at or below 20000 motor deg/min (with a
  matching acceleration), a full-revolution A rapid completes without losing
  steps (a mark drawn before and after lands on itself), and the setting is
  recorded in the grblHAL document.
  Status: the "before" `$$` dump is recorded in
  [`2026-10-01-theta-a-rate-limit-lowering.md`](../report/lab-notes/2026-10-01-theta-a-rate-limit-lowering.md);
  `$113` is now `20000` (the only value that needed changing; `$123` was already
  6000) and it survived a power cycle, per `RPSW-20261001-001`.
  **Verified 2026-10-01:** `samples/gcode/a-repeatability-test.gcode` produced
  perfect circles at both r = 100 mm and r = 160 mm after two revolutions out and
  two back at the new limit, i.e. no lost motion over 104 s of continuous bed
  rotation, and the radial ticks at each station coincide.

- [ ] Sine-gradient fill follow-ups.
  Problem: `sine_gradient` is render-checked but has never been plotted, its
  amplitude curve is linear in tone with a fixed 0.04 ink floor, and its
  wavelength is locked to twice the row spacing. The row-end join that makes a
  gradient one continuous stroke covers up to two row spacings where two
  antiphase rows meet at full amplitude.
  Benefit: an on-paper judgement of the amplitude curve and of the joins, plus a
  wavelength control, turns a plausible-looking pattern into a chosen one.
  Risk: the plotter-art look is subjective; the amplitude curve and the ink
  floor are the two knobs, and changing them changes every existing gradient
  program.
  Acceptance: `samples/svg/gradient-sine-demo.svg` (or an equivalent gradient)
  is plotted at `Fill spacing 3`, the light-end banding and the row joins are
  judged from the paper, and any change to the amplitude curve or ink floor is
  recorded with the plot as evidence.

- [ ] Chain the remaining per-segment fill generators.
  Problem: `wave_region_contours` and `gyroid_region_contours` clip one segment
  at a time, so a vector-path fill arrives as one contour per clipped sample.
  `waves` and `sine_gradient` now pass their rows through
  `chain_segments_to_paths`, but `gyroid` still pays one pen cycle per segment.
  Benefit: a continuous gyroid fill and a much smaller program, with no
  geometric change - the point set is identical.
  Risk: chaining merges only contours that already share endpoints, so the
  drawing cannot change, but a future generator that emits crossing segments
  would chain them differently.
  Acceptance: `gyroid` output has the same points inside a tested square or
  circle, far fewer contours, and the existing fill tests still pass.

- [ ] Add an optional intersection-aware continuous-stroke router.
  Problem: endpoint joining removes only 437 Front and 391 Back pen cycles on
  the ENGR4176 text. E/F crossbars, cursive `t` bars, and other strokes end in
  the middle of another stroke, so conservative endpoint joining cannot merge
  those T-junctions.
  Benefit: splitting contours at true geometric intersections and building one
  continuous traversal per connected glyph component, retracing existing ink
  when necessary, could remove most remaining M3/M5 overhead without drawing
  marks outside the existing artwork.
  Risk: nearest-endpoint connectors would add visible mistakes. The router must
  only traverse existing stroke geometry or exact intersections, preserve ink
  and registration tags, and stay opt-in until a physical text page verifies
  over-ink, joints, and legibility.
  Acceptance: synthetic E/F/t fixtures retain their exact ink envelope; the
  ENGR4176 Front/Back programs report the before/after pen-cycle counts; and a
  paper coupon shows no new marks outside the original strokes.
  Status 2026-12-11: `WSW-20261211-001` and `ADR-018` implement the opt-in
  Geometry transform with T/X routing, minimum-tree parity retracing, ink-group
  preservation, and a dense-crossing guard. Synthetic tests pass. On the live
  `family_3up_15in_600dpi (4).svg`, the endpoint-joined 17,888-cycle program
  becomes about 868 planned pen-down routes, at the cost of about 27% path
  retracing and several minutes of G-code generation. ENGR4176 count capture
  and physical over-ink/legibility validation remain open.

- [ ] `Raster px/unit` is per SVG user unit, but its label says per mm.
  Problem: the 2026-10-01 fill-spacing fix converted `Fill spacing mm` and the
  pattern sizes into user units, but `raster_px_per_unit` still multiplies the
  viewBox directly. On a 1000-unit artwork the tone raster is rendered about
  five times finer than "2 px/mm" asks for, so it costs more to draw, sample
  and hold in memory, and the tooltip describes a value the field does not hold.
  Benefit: the setting means what it says, and tone rasters stop being sized by
  the exporter's choice of user units.
  Risk: lowering the sampling resolution makes dark/light edges of the rendered
  tone coarser, which changes which wave rows carry ink at a boundary. The
  on-paper result has to be checked on a gradient before it ships.
  Acceptance: `raster_px_per_unit` is documented and implemented as pixels per
  paper millimetre (or renamed and documented as pixels per user unit), and a
  render check shows the same gradient fill before and after at a scale of 1.0.

- [ ] Kaleidoscope converter follow-ups.
  Problem: the new app traces rasters by threshold (no photo-tone shading), the
  preview has no playback, and a dragged image can leave the wedge empty with
  only the preview and log to show it.
  Benefit: photos and placement-heavy designs need fewer workarounds, and the
  main app's image-tone renderer stops being a capability only one window has.
  Risk: tone shading depends on the Qt renderer path, which currently lives in
  the main app window instead of the core.
  Acceptance: a photo imports and plots with tonal shading, an emptied wedge is
  reported as an explicit warning, and everything stays inside the typed bounds.

- [ ] **Park targets are literals pinned to the edge of the soft-limit
  envelope.**
  Problem: the converter's `park_x_machine`/`park_y_machine` defaults (`-10`,
  `-436`) and the matching `P116` target sit 5 mm inside the enforced Y end and
  exactly on the X pull-off edge. They are derived from `$130`, `$131`, `$27`,
  and the registered bed centre, so drift in any of them turns the program-end
  park into `Alarm:2`.
  Benefit: a park target that stays valid across setting drift and registration
  movement, and that never needs a hand edit in two places at once.
  Risk: the off-bed room is genuinely small - the bed edge is roughly 17 mm
  from the Y limit - so a "safer" target trades clearance for margin, and the
  choice has to be made with the bed geometry in hand.
  Acceptance: the target is derived from a fresh `$$` readout and the
  registered bed centre, its margin to each envelope edge is stated in
  `software/README.md` and `firmware/grblhal/macros/README.md`, and the
  converter and `P116` both use the stated value.

- [ ] Re-enable keep-down bridging by default once a print verifies the
  fill-trail tag.
  Problem: bridging only joins `FillTrail` contours now and ships off
  (`keep_down_bridges`), because the 2026-09-30 mandala defect showed the old
  open/closed guard could stitch artwork strokes across blank paper; no printed
  job has verified the tagged path.
  Benefit: dense fills return to one continuous zigzag, about 48 minutes saved
  on the 2026-09-30 mandala job.
  Risk: a transform that drops the tag costs pen cycles only (safe), but one
  that ever adds the tag to artwork contours would reintroduce the defect.
  Acceptance: a fill-heavy print with the option on shows no connector outside
  a filled region, and the emitted bridge count matches the preview.

- [ ] Give shape-pattern fills a boundary margin again.
  Problem: the 2026-09-27 pull-back change moved the fill bleed margin into the
  line-family clip. `dots`, `circles`, `diamonds`, `triangular`, `hexagonal`,
  `waves`, `gyroid`, and `concentric` test the region rather than clipping a
  pass, so a mark placed near the boundary can touch the outline.
  Benefit: those patterns keep the same clearance from the linework that the
  line families now have.
  Risk: testing a mark's extremities instead of its centre is a behaviour change
  for those patterns and drops marks near boundaries, thinning the tone.
  Acceptance: a placed mark's full extent lies inside the region minus the
  margin, each pattern has an identity test, and line-family output is
  unchanged.

- [ ] Index fill geometry at edge level for regions made of a few very large
  polygons.
  Problem: the 2026-09-27 polygon grid narrowed fill work by subpath count, but a
  region built from few, enormous contours still walks every edge. The spirit
  logo sample is 105 polygons totalling 83,233 points (largest 14,685) and its
  geometry stage still takes 45 s; the F15 cutaway, with 4,875 tiny polygons,
  dropped from 134 s to 1.8 s.
  Benefit: the remaining large-polygon cases become tractable, and dense solid
  fills stop being dominated by ray-casts over thousands of edges.
  Risk: two new indexes (y-band buckets for the ray-cast, an edge bounding-box
  grid for segment clipping) must stay exactly equivalent to the unindexed
  predicates; an error would shift geometry rather than crash.
  Acceptance: the same contour-identity check used on 2026-09-27 still reports
  identical output for every `samples/svg/*.svg` plus the F15 cutaway, both new
  indexes have identity tests, and the spirit logo geometry stage drops well
  below its current 45 s.

- [ ] Bring the engineering log back inside its own size and index rules.
  Problem: `docs/project/ENGINEERING_LOG.md` is 6,421 lines as of 2026-09-29
  against the roughly 1,000-line archive threshold, and its 88
  newest entries sit above the log's `---` separator, so the generated topic
  index does not contain them. `python tools\docs_index.py --check` still passes
  because it only compares the regenerated index against the entries below the
  separator.
  Benefit: recent entries become reachable through the topic index and the log
  matches the documented structure.
  Risk: relocating entries is a large mechanical edit, and a mistake orphans
  anchors that other documents link to.
  Acceptance: every `###` entry appears exactly once below the separator, the
  topic index links all of them, completed calendar years are archived under
  `docs/project/engineering-log/`, and `--check` passes.

- [ ] Integrate permissively licensed r/plotterart generators into the existing
  converter UI.
  Problem: the 2026-10-06 survey found 35 SVG-generating projects that are
  safe to reuse (MIT/Unlicense/CC0) plus 14 copyleft projects, but the app has
  no in-port for their features, so every one of them is a manual
  export/import job. The current UI is a three-pane layout with collapsible,
  data-driven settings groups and the Kaleidoscope app already has a tabbed
  Maps page for a vendored web tool, so the gap is features, not window
  structure.
  Benefit: squiggle, linedraw, flow-field, 3D-to-SVG, monoline-text, and path
  cleanup features become available in the app that already owns the preview
  and G-code pipeline, without a second GUI.
  Risk: license contamination (only Table A licenses may be copied; GPL tools
  stay external), vendored web bundles add size and a QtWebEngine dependency,
  and adding controls can clutter the sidebar. A new app would duplicate the
  GUI and split maintenance.
  Acceptance: one Table A generator is integrated end-to-end first
  (recommended: `linedraw` as a new Fill pattern, or SquiggleCam as a vendored
  Generators tab following the Maps-tab pattern), its license notice is
  preserved, tests cover the new path, `software/README.md` documents the
  control, and no `converter2.bat` or duplicated GUI is created. The full
  shortlist and mention evidence are in
  [`docs/research/2026-10-06-r-plotterart-svg-generators.md`](../research/2026-10-06-r-plotterart-svg-generators.md).
  Status 2026-10-06: the first batch is implemented and unit-tested as three
  tabs - Flow Field (`WSW-20261006-002`), Line Draw (`WSW-20261006-003`), and
  3D Wireframe (`WSW-20261006-004`) - with the shell from
  `WSW-20261006-001`. Owner review on the running converter is the next gate;
  the next batch of Table A tabs waits for that review.
  Status 2026-11-25 Plotterfun Extended: the MIT-licensed
  `msurguy/plotterfun-extended` production build is available as a local
  embedded tool (`WSW-20261125-006`). It provides 40 algorithms, CMYK/RGB/
  custom channel workflows, optional luminance-depth and face masks,
  current-artwork loading, and SVG capture back into Convert. The 4.9 MB bundle
  uses a loopback-only server and QtWebEngine; depth is local, while optional
  face landmarks may require a first-use network download. Plotterfun's
  independently traced CMYK channels remain available for comparison, but they
  do not meet the color target (`WSW-20261125-007` is superseded by
  `WSW-20261125-008`). **CMYK Photo** is now the guided production path: it
  uses the native coherent shared-geometry color renderer, GCR-aware automatic
  color analysis, a 250 mm page inside the 14-inch circle, and writes numbered
  Y/M/C/K G-code programs. The full CMYK tuner remains behind **Advanced
  settings**. A live colorful-photo run kept every output within `174.817 mm`
  of bed center and all four programs passed strict Xθ/Yθ motion preflight. A
  physical four-pass color/registration comparison remains open. This extends
  the in-port strategy but does not complete the full generator shortlist.

- [ ] Close the remaining upstream option gaps recorded in
  [`docs/research/2026-10-06-generator-tab-fidelity-audit.md`](../research/2026-10-06-generator-tab-fidelity-audit.md).
  Problem: the generator tabs are simplified ports. Restored already: Line
  Draw simplify/resolution, Postcard message, Flow Field formulas, the
  harmonograph physical pendulum model, 3D perspective/primitives, and the
  linedraw patch hatch. Still missing: Line Draw's upstream contour pipeline
  and Perlin sketch style; 3D CSG, surface texturing, and eye/center/up
  camera; the snowflake lattice simulation; Text custom fonts and kerning;
  Substitution/Postcard/Pixel Art per-colour layers.
  Benefit: the tabs can honestly claim the upstream feature set, or the audit
  note states exactly what is not ported.
  Risk: 3D CSG, the lattice model, and colour layers are each large features,
  and multi-pen options need a layer workflow the converter does not have yet.
  Acceptance: each gap is either implemented with tests and README/docs
  updates, or explicitly closed as out of scope in the audit note. Prioritize
  the Flow Field formula input and the 3D perspective/primitive set first.

## Next concrete task

After `G65 P113`, run the one-sheet
`samples/gcode/bed-compensation-motion-test.gcode` baseline. Use its result to
separate residual A-axis mechanics from compensation-induced motion dynamics.
Then complete the converter-generated M-06 inner/mid/outer-radius timing and
geometry check on installed grblHAL, and re-run F-02 with a newly generated
default converter file. Do not enable direct P100-to-print operation until its
commissioning and toolhead gates also pass.
