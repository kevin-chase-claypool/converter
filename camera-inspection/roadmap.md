# Implementation roadmap and unresolved engineering questions

> **Current-camera override (2026-12-28):** Early CoreZB phases and open
> questions below are retained as history; the camera gantry was removed.
> Active architecture is the fixed west-side camera with rotating bed.
> Current end-to-end state and next priorities are in
> [`../CAMERA_CALIBRATION_HANDOFF.md`](../CAMERA_CALIBRATION_HANDOFF.md) and
> [`architecture.md`](architecture.md).

## Phase 0 — Inventory and verification
- [ ] Inspect current converter repository and ioSender fork structure before coding.
- [ ] Confirm RP23CNC/grblHAL axes, free axis allocation, controller limits and CoreZB motion-controller architecture.
- [x] Identify the owned vision board and headless network identity: UeeKKoo `ESP32-P4-POE-ETH`, ESP32-P4 rev v3.2, 32 MB flash, firmware MAC `e8:f6:0a:e8:00:6a`.
- [x] Verify the exact ESP32-P4-ETH, Waveshare OV5647/ribbon and driver path
  through real 800×800 and 800×1280 hardware-JPEG captures. PSRAM headroom,
  sustained thermal margin and video transports remain uncharacterized.
- [x] Bring the installed Arducam B0271 IMX477 live on the ESP32-P4: firmware
  `0.2.28` with `esp_video 2.4.1` detects chip `0x0477`, reports ready at
  `1920x1520`, and returned ten consecutive valid direct JPEGs plus a
  full-resolution Pi still and eight `960x760` preview frames. Focus,
  exposure/white balance, coverage and metrology cadence remain open.
- [ ] Verify network switch ports, 12 V input and PoE module compatibility.
- [ ] Establish mechanical drawings, bed dimensions, camera field of view, working distance and lighting.

## Phase 1 — CoreZB motion and networking
- [ ] Build/harden camera gantry; home repeatedly; measure positional repeatability.
- [x] Establish the internal-flash headless Ethernet foundation: static `10.10.10.3/24`, `/health`, safe OTA trigger failure, signed dual-slot staging, and automatic rollback configuration. The PI4 release service at `10.10.10.1:8080` delivered signed 0.2.0 through the production PoE/switch path; the ESP32 booted `ota_1` and returned healthy. A deliberately failing rollback test remains open.
- [x] Obtain the first OV5647 image. After both ribbon ends were inspected/reseated and PoE cycled, version 0.2.6 reported camera ready and returned a clean 800x800, quality-80 hardware JPEG through `/camera/frame.jpg` via the PI4; it shows the expected ceiling and woven fixture.
- [x] With the camera still unmounted and ceiling-facing after its lens cap was
  removed, re-confirm version 0.2.6, camera ready and a fresh 800×800 RGB JPEG
  through the Pi wired/Tailscale route. This proves only live electrical image
  delivery; focusing, exposure, intrinsics, pixels/module and orientation
  remain mounted qualification work.
- [x] Verify the compiled OV5647 800×1280 RAW8 mode as an unmounted,
  ceiling-facing still path: signed firmware 0.2.7 booted on `ota_0`, reported
  800×1280 quality 80, passed 60/60 paced captures, 157/157 unpaced requests
  at 15.61 effective frames/s and returned valid hardware JPEGs. The sensor's
  50 fps internal mode and video-stream transport were not established.
- [ ] Fully characterize and harden camera acquisition: lens/focus/exposure
  controls, orientation, PSRAM, device-temperature margin and
  metrology-quality repeatability. The unmounted check exposed no temperature
  telemetry and therefore does not close the thermal item.
- [ ] Mounted-camera qualification is prepared but pending hardware: temporary
  9×6-corner checkerboard, 200 mm ruler and B00-B19 tag sheet are generated;
  read-only checksummed still capture and pure-Python distortion/homography
  math pass synthetic tests. Measure real intrinsics, pixel scale, native mode
  and decode margin with the camera facing the bed.
- [x] Implement the offline operator-guided camera/ring bring-up and
  acceptance bundle (`xytheta-camera-ring-installation-v1`): six explicit
  pass/fail/pending gates cover sensor identity, checksummed still/framing,
  stability, checkerboard intrinsics, ring decode/orbit fit with radius and
  angular residuals, and independent A-D checkpoints. Synthetic tests cover
  all gate outcomes, tamper-evident hashing and zero motion/mesh authority;
  provisional, ring-calibrated and fully accepted states are distinct.
- [ ] Supply real focused IMX477 framing/stability/intrinsics evidence and
  installed-ring evidence to the bring-up command; tune the provisional
  checkerboard/stability/tape gates from measured data and replace the
  synthetic bundle with the accepted physical installation record.
- [ ] Bring up camera and Ethernet streaming.
- [ ] Implement timestamped camera gantry pose reporting.
- [ ] Test power, EMI, cable chain and Ethernet reliability.

## Phase 2 — Host integration
- [ ] Fork ioSender V2 and inspect code paths for grblHAL status, feed override, jog and streaming.
- [ ] Add a safe authenticated browser-facing service; keep one motion-control authority.
- [x] Deliver the 720×1280 portrait UI with persistent DRO and
  Home/Run/Jog/Tools/Inspect navigation, then deploy it to the RPI4-HMI
  Chromium kiosk (`RPSW-20261113-001`). Camera and machine values remain
  demo/placeholder data.
- [x] Deploy the RPI4-HMI X728 V2.5 75–80% charge guard
  (`RPSW-20261214-001`). Board identity, GPIO16 polarity, fail-closed policy,
  service restart, and reboot persistence passed.
- [x] Complete a physical battery cycle through the 75% resume and 80% cutoff
  and record the GPIO16 transitions in the 2026-12-14 charge-control lab note:
  charging enabled at `74.88%` and disabled at `80.26%`.
- [ ] Characterize MAX17043 state-of-charge settling after cutoff. The estimate
  rose from `80.26%` to `81.73%` while GPIO16 remained low and cell voltage
  fell; decide whether the control target needs additional margin or a
  documented calibration cycle.
- [x] Add adjustable two-stage HMI inactivity: the existing touch-resume splash
  timeout plus a separate display power-off timeout defaulting to 30 minutes
  (`RPSW-20261214-002`). `DSI-1` DPMS/backlight off and wake-to-operating-page
  passed with injected touch input.
- [ ] Confirm one physical GT911 finger touch wakes the panel and dismisses the
  splash after the real 30-minute screen-off timeout.
- [ ] Connect the deployed HMI to a safe authenticated status/command service,
  live camera preview, and real progress/fault state.
  The repository now has a read-only retrying JPEG preview and no motion
  command path; deployment and authenticated production framing remain open.
- [ ] Define a post-print scan command and scan-tile pose capture; no live pen-exposure synchronization required for the initial design.

## Phase 3 — Metrology and inspection
- **Partial implementation (2026-12-23):** Windows
  `converter_core.post_print` now verifies pinned job/profile/registration
  records, matches unambiguous synthetic strokes, reports ambiguity plus
  missing/extra ink, computes residuals and fits a baseline-plus-delta
  `theta-bed-compensation-v2` candidate. Eight synthetic tests pass. Camera
  calibration, real fiducial/ink detection, image stitching and overlays
  remain open, so the phase stays unchecked.
- [x] **Covariance/frame foundation (2026-12-26):** Optional
  `covariance_mm2` on ring observations and observed strokes propagates
  through `R*C*R^T`, pixel covariance propagates through distortion and the
  planar homography, ring/candidate fits use full 2x2 information when
  supplied, and named bed/machine vector operations own the correction sign.
  Legacy scalar records retain their previous weighting and serialization.
- [ ] Measure real IMX477/ring pixel-corner covariance and verify that
  covariance weights match repeatability rather than merely changing the fit.
  Real observed-stroke covariance remains per-stroke until extraction proves
  that per-vertex covariance adds value.
- [ ] Calibrate optics and paper-plane projection.
- [ ] Implement center/index optical target detection.
- [ ] Fit multi-angle perimeter target orbit and quantify repeatability.
- [ ] Detect ink and compare to executed reference geometry.
- [ ] Benchmark ESP32-P4 vs host CV processing.
- [ ] Display expected/actual/deviation layers and quantitative error metrics.

## Phase 4 — Compensation and validation
- **Partial implementation (2026-12-23):** Candidate fitting and held-out
  validation against baseline/candidate RMS, maximum, missing/extra ink and
  repeated-pattern scatter exist offline with explicit future-print review.
  No real print, camera-derived station density, profile-store activation,
  rollback or physical before/after gate has run, so the phase stays
  unchecked.
- **Spline experiment staged (not implemented):** after real accepted camera
  and ring evidence supplies covariance-weighted residuals over sufficient
  distinct angles/spatial cells plus held-out patterns, test a regularized
  tensor-product spline in the Windows offline path only. It must fit an
  additive delta on `c_old`, evaluate back onto existing
  `theta-bed-compensation-v2` stations, and pass the unchanged independent
  validation and explicit Apply gates. Record basis size, conditioning,
  Windows CPU/RAM and held-out benefit. Reject it if coverage is insufficient
  or it does not beat the existing station profile; do not add SciPy/spline
  runtime to Pi.
- [ ] Independently validate actual angular accuracy and XY center estimates.
- [ ] Diagnose and mechanically fix nonrepeatable errors.
- [ ] Build correction table(s) for verified repeatable errors.
- [ ] Apply compensation in one chosen layer only.
- [ ] Run blind held-out test patterns and document before/after performance.

## Open questions
- Does CoreZB use the same grblHAL controller or a second synchronized controller?
- How are θ and camera pose timestamped at exposure?
- Is the paper attached rigidly to the rotating bed, and are calibration circles permanent on bed or removable calibration sheet?
- What target inspection tolerance (mm), field of view, and throughput are required?
- Can ESP32-P4 process selected ROIs at the needed rate, or is host processing required?
- What machine-specific feed, homing, pause, pen-change and ETA actions are actually exposed by ioSender?
- How will errors be distinguished from pen stroke width, paper slip and bed tilt?

## Design principles
- Measure before compensating.
- Preserve raw data and uncertainty.
- Keep sample UI values separate from real telemetry.
- Validate on measurements not used for fitting.
- Treat all performance figures as hypotheses until tested.

## Post-print correction cycle (preferred)
- [x] **Synthetic orchestration slice:** implemented the ADR-021 per-job
  state machine and SQLite/WAL durable store; pin `c_old`; ask only after
  confirmed safe completion; decline skips scan; acceptance drives
  scan/sync/analyze/validate then pauses with mesh-delta and predicted
  improvement metrics. Only explicit Apply activates passing `N+1`
  atomically for future unstarted jobs; Keep Current declines it.
  Failure/retry/cancel/restart and old-job pinning are tested. Converter
  sidecar, synthetic fiducial fit, synthetic ink centerlines,
  end-to-end promotion and HMI demo also pass. Real Pi/Windows adapters remain
  open.
- [ ] Print a known calibration pattern without camera interruptions.
- [ ] Scan the completed sheet in overlapping stationary tiles with the bed at a known angle.
- [ ] Register/stitch imagery into paper coordinates; compare measured ink centerlines with expected toolpath.
- [ ] Separate repeatable machine errors from pen/paper/random errors using repeated test prints.
- [ ] Fit and version a correction profile for the SVG-to-G-code converter; do not automatically compensate every observed discrepancy.
- [ ] Test corrected G-code on new patterns and compare before/after errors independently.
- [ ] Keep continuous inspection as a later optional research milestone.

## Fiducial-ring enabling deliverable

- **Prototype generated and outer rim revised (2026-12-23; resized files
  2026-12-28):** The owner directed the original outer 1-inch band and a
  single black-to-white filament swap, then corrected the outer diameter to
  `18.196236 in` (`462.1843944 mm`) to match the actual print-bed diameter
  while retaining the `16 in` inner diameter. Generated colored STEP assembly
  and one-mesh manifold 3MF with 20
  real `tag36h11` IDs, 12 mm coded squares, 1.5 mm quiet zone and the unchanged
  215.9 mm center radius at 18° spacing, with the complete 20-tag pattern
  tilted 9°.
  An east 6.127 mm
  through-hole at the P112-documented 223.675804 mm radius clears over the
  embedded placement magnet with `0.005 in` diametral allowance; B00/B19 sit
  at ±9° around it and the revised rim leaves about `4.353 mm` outside the
  hole. OpenCV
  self-decode resolves all IDs in the generated top
  view. The earlier `18.000 in` OD prototype decoded all 20 IDs with the
  mounted IMX477. Still unchecked for the revised rim: printed
  dimensional/contrast first article, actual tape/rim fit and repeatable
  mechanical retention. A second pre-flipped
  two-material 3MF makes white and black co-planar complements on layer 1 for
  a manual mid-layer white-to-black change with no AMS; the sliced toolpath
  must group white paths first and physical first-article checks remain.
  See
  [`fiducial-ring/README.md`](fiducial-ring/README.md).
- **Integrated bed inlay generated (2026-12-29):** The approved 20 AprilTags,
  15-inch circle and centered portrait/landscape paper boxes are integrated
  directly into the linked Onshape bed. The pre-flipped two-color 3MF
  [`plotter-bed-apriltag-two-color.3mf`](fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf)
  preserves the `15.27 mm` original thickness, adds no magnet knockout and is
  manifold in Orca (61 grouped parts / 89,490 facets). The current mesh keeps
  a structured lightweight black core, Boolean-unions it with smooth rim
  geometry into one connected shell and retains the separate fine white-guide
  mesh: maximum rim angular gap is 1.4286° with 0.018 mm chord sag and guide
  circles have 126 vertices. The owner-preset two-color headless slice completes
  in 34.0 seconds; source comparison retains 720 teeth with 0.0085 mm RMS
  tooth-profile error. Physical print, drive fit/rotation, flushness/color order and
  mounted-camera decode remain open.
