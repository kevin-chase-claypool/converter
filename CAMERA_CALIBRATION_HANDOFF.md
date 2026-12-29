# Camera Calibration and Rolling Mesh Handoff

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](docs/GUIDE.md) · [Lab notes](docs/BENCH.md)

This guide covers the fixed camera, the fiducial ring and the steps for
checking bed calibration. See the [project index](README.md#project-index)
for the rest of the machine.

**Snapshot:** 2026-12-28, after live IMX477 bring-up and orientation correction
on firmware `0.2.29`.
Re-run `git log`/`git status` and inspect current source before assuming this
snapshot is still the latest state.

## North-star goal

Use a stationary camera on the west side of the plotter and the rotating bed
to measure how the actual drawing differs from the expected toolpath, then
roll a better compensation mesh into **future** prints without forcing the
operator to run a separate calibration print.

The intended loop is:

```text
Job runs with pinned approved mesh c_old
    -> normal M2 completion + sender drained + controller Idle
    -> confirmed end-print pen park/clearance
    -> operator is offered: Keep current mesh (default) | Analyze for new mesh
    -> camera collects bed ring, optional paper registration and artwork views
    -> Windows verifies job/profile/capture provenance
    -> Windows computes c_candidate = c_old + delta_camera
    -> independent/held-out validation checks geometry and repeatability
    -> operator sees mesh change magnitude and validation benefit
    -> explicit Apply new mesh atomically activates generation N+1
    -> c_new is used only by newly generated, not-yet-started jobs
```

The completed job remains pinned to `c_old`. Analysis is not activation.
Failed, ambiguous or insufficient evidence keeps `c_old`. Generations are
retained for rollback and unresolved jobs. See
[ADR-020](docs/decisions/ADR-020-offline-post-print-calibration-analysis.md)
and [ADR-021](docs/decisions/ADR-021-optional-post-print-recalibration-workflow.md).

## Current physical and software state

| Area | Evidence-backed current state |
|---|---|
| Camera motion | The earlier moving CoreZB/CoreXY camera gantry was removed. Current arrangement is a fixed camera at the west side on an upside-down 3030 L, looking at the rotating bed. Do not add gantry homing/pose assumptions. |
| Camera endpoint | ESP32-P4-POE-ETH is on the closed plotter LAN at `10.10.10.3/24`; the Pi4 is `10.10.10.1`, RP23CNC `10.10.10.2`. The endpoint serves `/health`, `/camera/status`, `/camera/frame.jpg` and signed OTA routes. |
| Deployed camera/firmware | Signed firmware `0.2.29` runs on the ESP32-P4 at `10.10.10.3`, uses `esp_video 2.4.1` and `esp_cam_sensor 2.4.0`, and reports the installed IMX477 at SCCB `0x1a`, chip ID `0x0477`, `ready`, `1920x1520`, JPEG quality `80`. Sensor HMIRROR/VFLIP are off. The camera module was physically rolled 90° counter-clockwise and lowered to the closest safe height above the moving pen, so raw frames are unmirrored upright landscape and the desktop HMI displays them directly without rotation. The manual lens was refocused at that final height; headline and small body text are readable. OV5647 support remains compiled but was not re-tested after the swap. |
| Installed camera | Arducam B0271 IMX477 is installed and hardware-verified for detection, ISP RGB565 output, PSRAM/JPEG capture and direct/Pi still delivery. Its listed lens is 3.9 mm M12, 75° horizontal FOV, F2.8 manual focus; primary sensor mode is `1920x1520` RAW10 2x2-binned. Focus, distortion/intrinsics, exposure and white balance, coverage at the mounted height, metrology cadence and sustained thermal/bandwidth margin remain qualification gates. |
| Fiducial ring / integrated bed | The earlier `18.000 in` OD printed standalone prototype (20 tag36h11 IDs B00-B19, original 1-inch radial band, 18° pitch, +9° tilt, east magnet between B19/B00) was temporarily taped to the bed. A ten-orientation 36° sweep at the final camera height decoded all 20 IDs (complete sides about 67-71 px). Repository standalone geometry is now `18.196236 in` OD / `16 in` ID. The approved design is also integrated directly into the linked Onshape bed: a pre-flipped, manifold two-material 3MF places the 20 tags, 15-inch circle and centered portrait/landscape paper guides in a 0.20 mm top-face inlay. It preserves the original `15.27 mm` thickness, leaves magnet and underside geometry intact and adds no knockout. Current mesh: lightweight structured black core plus two smooth circular rim-band overlays wholly contained in the source body; 252-segment outer rim with 0.018 mm max chord sag; 126-vertex white guide circles; 88,328 facets/63 parts in Orca; owner-preset headless slice completes in 33.7 seconds. Source comparison retains 720 teeth and measures tooth-profile error 0.0085 mm RMS/0.073 mm max. Neither deliverable is yet physically printed or requalified. This remains readability evidence only: permanent retention, orbit/covariance and optical commissioning remain open. |
| A-D tape | Useful pre-ring/session-local markers and later independent checkpoints. They are not part of ring fitting and are not required for ring registration. |
| Converter/HMI integration | Core post-print and bring-up calculations live in the main Python converter tree. The deployed Turnstone camera service and Converter V2/phone UI live on the separate `v2/csharp-desktop` worktree/branch. The guided bring-up is currently an offline CLI, not a Converter or HMI page. |

Authoritative details:
[firmware README](firmware/README.md),
[ESP32-P4 endpoint](firmware/esp32p4_eth/README.md),
[IMX477 pre-arrival map](docs/research/2026-12-25-imx477-b0271-prearrival-integration.md),
[fiducial-ring notes](camera-inspection/fiducial-ring/README.md), and
[camera roadmap](camera-inspection/roadmap.md).

## Guided camera/ring bring-up now implemented

Run the checklist without changing hardware or files:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  tools\camera_ring_bringup.py --plan
```

The six ordered gates are:

1. **Camera detection** — direct `/camera/status` must name OV5647 or IMX477,
   agree with chip ID, report ready and supply positive dimensions. A
   normalized Pi-adapter status can show Ready but keeps sensor identity
   pending because it strips those fields.
2. **Preview/framing** — a fresh checksummed full-resolution `CameraStillRecord`
   must match its JPEG hash, size and dimensions. Preview-stream images are
   rejected as metrology evidence. Four framing answers are operator
   attestations: bed center visible, outer ring region visible, orientation
   confirmed, lens unobstructed. Optional working distance is recorded.
3. **Brightness/color stability** — consumes the existing
   `xytheta-camera-color-stability-v1` report and recomputes the shared luma
   and neutral R/G/B range gates. Thresholds are bring-up values, not approved
   production tolerances. OV's low-luma guard is not required for IMX477.
4. **Focus/lens/intrinsics** — checkerboard calibration accepts enough views
   and bounded RMS reprojection error, checks image size against camera status
   and retains optional ruler pixels-per-mm evidence.
5. **Fiducial ring** — optional full-image B00-B19 decode plus multi-angle
   `FiducialObservation` audit/orbit fit. Acceptance reports center, orbit
   radius, radial/angular residuals and rotation/center uncertainty. The fit
   is relative in the calibrated observation plane and keeps
   `absolute_angular_truth: false`.
6. **Independent A-D check** — expected/observed calibrated-plane positions
   are compared after the ring fit. The record must declare
   `independent_of_ring_fit: true`; the software records but cannot prove that
   physical independence.

The tool writes a canonical-SHA-256-protected
`xytheta-camera-ring-installation-v1` bundle containing evidence hashes,
versions, gate reasons and authority flags. CLI exit codes are `0` accepted,
`1` blocked, `2` pending/incomplete. Every bundle sets motion, G-code,
bed-mesh and profile-activation authority to false.

States:

- `incomplete` — evidence is missing;
- `provisional_no_ring` — camera checks pass without a commissioned ring;
  recognition only;
- `ring_calibrated` — ring fit passes; independent A-D may still be pending;
- `accepted` — camera/ring gates and independent A-D all pass;
- `blocked` — supplied evidence failed.

**Open policy decision:** conceptually A-D is optional after ring
commissioning, but the current code still requires it for `accepted`.
`ring_calibrated` is the sufficient ring-reference state when A-D is absent.
Do not silently claim this policy is settled; decide whether `accepted`
should become ring-only and whether an advisory check state is needed.

**Current operator limitation:** the tool evaluates saved evidence but does
not yet collect everything or run inside Converter/HMI. Framing answers,
ring `FiducialObservation` generation and A-D checkpoint JSON still require
engineering scripts/manual assembly. Checkerboard calibration and optional
ring-image decoding can be invoked by the CLI.

Implementation and usage:
[software README](software/README.md),
[commissioning module](software/converter_core/post_print/commissioning.py),
[CLI](tools/camera_ring_bringup.py), and
[bring-up change note](docs/changes/windows-software/2026/2026-12-25-guided-camera-ring-bringup.md).

## Geometry, covariance and frame math

The implemented math is deliberately small planar geometry, not a general
tensor framework.

- `Covariance2D` stores symmetric positive-definite `xx`, `xy`, `yy` in mm².
  It rotates as `R * C * R^T`, exposes its inverse information matrix, and is
  optional on `FiducialObservation` and `ObservedStroke`; legacy scalar-only
  records keep their old serialized shape and isotropic weights.
- Paper-frame residual covariance rotates into bed XY with the measured
  `paper_to_bed` transform. Pixel covariance can be propagated through
  undistortion and homography with
  `camera_model.propagate_pixel_covariance_to_plane`.
- Ring registration and candidate station aggregation use the full 2x2
  information matrix when covariance is supplied. Candidate provenance
  reports `covariance_weighted_sample_count`. Validation thresholds and mesh
  authority do not change.
- Named physical-vector operations own the signs:
  `bed_vector_to_machine = R(theta) * v`,
  `machine_vector_to_bed = R(-theta) * v`,
  required machine correction from bed residual
  `R(theta) * (-residual_bed)`, and predicted bed residual from a machine
  correction delta `R(-theta) * delta_machine`.
- The implemented covariance/frame code uses standard-library arithmetic and
  adds no NumPy/SciPy dependency to Pi camera/HMI services. Standalone
  diagnostic tools may use optional NumPy/OpenCV packages according to their
  own documentation; do not load them into long-running Pi services without a
  measured resource need.

**Real-data limits:** no measured IMX477/ring pixel covariance exists yet.
Fiducial observation covariance should be derived from repeated corner/center
scatter or detector uncertainty and checked against observed repeatability.
`ObservedStroke.covariance_mm2` is one covariance per stroke until ink
extraction demonstrates useful per-vertex covariance.

### Spline work is staged, not implemented

A tensor-product spline over `(theta, x, y)` may smooth a finer correction
field, but it is not justified without real residual density. [ADR-023](docs/decisions/ADR-023-covariance-aware-post-print-geometry.md)
permits an experiment only after:

- real accepted camera/ring data gives repeatable covariance-weighted
  residuals over enough distinct angles and spatial cells;
- training coverage includes full covariance plus independent jobs/patterns
  held out for validation;
- measured residual structure exceeds what existing binned/v2 stations can
  represent acceptably.

If attempted, use optional SciPy only in the offline Windows path. Fit an
additive delta on top of `c_old`, evaluate back onto the existing
`theta-bed-compensation-v2` stations, and pass unchanged validation/review/
Apply gates. Record basis size, conditioning, Windows CPU/RAM and held-out
benefit. Do not add SciPy or a spline runtime to Pi, ESP32 or Sender.

## Capture and compute boundary

The intended operational split is:

| System | Responsibility |
|---|---|
| ESP32-P4 camera endpoint | Sensor capture and hardware JPEG. It is not a G-code sender and has no motion authority. |
| Raspberry Pi 4 (2 GB) | Orchestrate post-print capture, save checksummed full-resolution stills and evidence, retain controller pose metadata, and durably package/transfer when closed. It should not load heavy numerical libraries into long-running camera/HMI services. |
| Windows converter/analysis | Authoritative camera/ring math, covariance-weighted fitting, residual matching, validation, candidate generation and future optional spline work. |
| Pi calibration store/Sender | Receives an already evaluated ordinary v2 profile after explicit Apply and pins it to future jobs only. |

The continuous HMI/phone preview is **monitoring only**. Current deployed
preview downscales polling JPEGs to 960-pixel longest edge at quality 75
(roughly 2.65 fps measured on mounted OV5647), while `/api/v1/still` preserves
the full upstream JPEG. Preview frames are never written to metrology capture
records. On the installed IMX477, a four-second Pi-loopback sample returned
eight `960x760` preview frames (`627,791` bytes, about `157 KB/s`, roughly
2 fps). End-to-end phone/Tailscale throughput, long-run CPU/thermal behavior
and metrology cadence remain unmeasured.

## One 360° capture: completeness and timing

A full rotation can cover the whole drawing even though each frame sees only
the camera's FOV. It is a complete package only after:

- confirmed safe print completion and pen park before capture;
- coverage/overlap prove every artwork region and required fiducial/paper
  region is visible sharply and without obstruction;
- each metrology frame is a full-resolution source JPEG with hash, dimensions,
  timestamp and trusted controller bed-angle/pose provenance at exposure or
  stationary stop;
- camera intrinsics, exposure/focus settings, ring/paper registration identity
  and pinned job/profile identities are included;
- the final frame and checksummed manifest are durably closed.

The current `post_print/capture_session.py` saves sequential frame
records/checksums and a closed manifest, but it does **not** record or
synchronize controller A pose. A live pose-synchronized 360° capture adapter,
coverage validation, packaging/transfer and Windows receiver remain open.

### Panorama is optional

No full raster panorama is required for calibration. Register/undistort each
source frame into the common bed/paper frame and accumulate fiducial and ink
observations there. Ring tags are observed across angles.

A mosaic is useful for operator review, but do not blend overlapping pixels
before ink extraction: blending lowers contrast and can move centerlines.
Extract from source frames or retain source-pixel provenance. Strokes crossing
view boundaries may need geometric joining in bed coordinates.

### Rotation-time estimate

Current controller settings documented in
[`machine-settings.md`](firmware/grblhal/config/machine-settings.md):

- `$113 = 30000 motor deg/min = 500 motor deg/s`;
- `$123 = 6000 motor deg/s²`;
- one bed revolution = `4331.9664` A motor degrees (12.03324:1).

For one continuous start-to-stop revolution, acceleration consumes
`0.0833 s` and about `20.83 motor deg` at each end. Theoretical motion time is
about **8.75 s**, with no settle/capture overhead. At 200 mm radius the rim is
moving about 145 mm/s; sub-0.2 mm motion blur would need roughly a 1.4 ms
exposure or strobe. IMX477 exposure and cadence during rotational capture are
unmeasured, so do not assume full-speed continuous capture is
metrology-quality.

A safer first integration is stationary stop-and-capture. Motion-only times
below assume equal segments, rest at every stop, and the stated limits:

| Stops/revolution | Motion only | Plus 0.25 s per stop | Plus 0.50 s per stop |
|---:|---:|---:|---:|
| 24 | 10.7 s | 16.7 s | 22.7 s |
| 48 | 12.7 s | 24.7 s | 36.7 s |
| 72 | 14.7 s | 32.7 s | 50.7 s |

Planning range for an initial stopped capture is roughly **20–40 s**, plus
startup/final validation/transfer. These are calculated estimates, not a
measured IMX477 benchmark. Stop count must be chosen from measured horizontal
and vertical FOV with overlap margin.

Raw stills dominate package size. The OV5647 full still measured about 247 KB;
the installed IMX477 full-resolution quality-80 JPEGs measured
`364,853-366,758` bytes in a ten-frame sample. A 48-frame package is therefore
roughly 12 MB from the OV measurement or about 17.5 MB from the current IMX477
sample; transfer happens only after manifest close.

## Implemented foundation and commits

| Commit | Contribution |
|---|---|
| `e5a82ac5` | Separated downscaled monitoring preview from full-resolution metrology stills; deployed Pi preview adapter and measurements. |
| `59a3b8e2` | Added compiled OV5647/IMX477 dual-sensor ESP32-P4 firmware `0.2.19`; OV recovered, IMX hardware pending. |
| `ef3ecb67` | Added six-gate guided camera/ring bring-up, bundle hashing and explicit no-motion/no-mesh authority. |
| `4d71032d` | Added covariance tensors, pixel-to-plane propagation, information-weighted ring/candidate math, named vector frames and staged spline ADR. |

Related earlier work established the offline job manifest, camera model,
checksummed still/session capture, fiducial layout/fit, residual/candidate
validation, ADR-021 workflow/store synthetic layer, provisional A-D sessions
and controller execution-trace alignment. All post-print camera-derived mesh
work remains offline/synthetic until live adapters and hardware evidence are
connected.

## Verification status at this handoff point

- Full Python 3.13 software suite at `4d71032d`: **953 passed**, 3 expected
  optional/OpenGL skips.
- Python 3.12 optional OpenCV commissioning/fiducial decode cases: **2/2
  passed**.
- Focused post-print + bed-compensation suite: **110 passed**, 2 optional
  OpenCV skips.
- Documentation index check: passed for 652 change notes after this handoff
  documentation update.
- Physical IMX477 capture is verified on firmware `0.2.29`: detection at chip
  ID `0x0477`, `ready` at `1920x1520`, ten consecutive valid RGB JPEGs, one
  unchanged Pi still, and eight decodable transcoded preview frames in a
  four-second Pi-loopback sample. Raw pixels are unmirrored landscape; the
  camera was physically rolled 90° counter-clockwise; raw pixels and the
  desktop HMI are upright unmirrored landscape with no software rotation.
  The final height is limited by pen clearance, not optics: the pen could
  strike a lower camera. The true stationary final-height frame initially
  exposed severe defocus after stale-frame cleanup; turning from the wrong
  far-focus extreme toward close focus restored readable text (headline
  normalized sharpness `0.150 -> 0.624`, body gradient p99 `6.0 -> 64.7`).
  The white sheet remains bright. These are direct/Pi-adapter checks, not a
  phone/Tailscale or long-run benchmark.
- The software/synthetic checks above do not claim an installed ring, real
  covariance, live rolling-calibration activation, optical qualification or a
  physical rotational speed benchmark.

## Next actions, in priority order

1. **Resolve A-D acceptance policy:** either make `accepted` ring-only with
   A-D advisory, or explicitly retain the stricter full-acceptance label.
   Preserve `ring_calibrated` without A-D.
2. **Build pose-synchronized capture/package adapter:** stationary capture at
   known bed angles is the recommended first slice; close manifest with
   per-frame pose, camera/profile/calibration identities and coverage checks.
   Send only closed packages to Windows; preview remains non-metrology.
3. **Complete IMX477 guided hardware gates:** sensor/chip, PSRAM/JPEG and the
   `1920x1520` still/preview path now pass. Measure focus and
   distortion/intrinsics, exposure/color stability, real FOV from bed center
   to outer print west/east, working distance and tag decode margin, then
   record the accepted bring-up bundle.
4. **Print/measure/install ring:** first-article dimensional/contrast checks,
   repeatable fastening, multi-angle B00-B19 capture in calibrated plane,
   orbit fit and acceptance bundle.
5. **Measure real covariance:** repeated tag centres/corners and ink points;
   propagate into plan units and tune/validate weights against repeatability.
   Keep scalar fallback if covariance is unreliable.
6. **Connect live Windows/Pi adapters and operator UI:** embed guided setup in
   Converter/HMI, automate evidence assembly, show optional post-print choice
   after safe completion, transfer/retry/durably store inspection packages.
7. **Implement real paper/ink capture and reconciliation:** paper registration,
   per-frame undistortion/homography, ink centerline extraction in common
   coordinates and existing residual/candidate/held-out validation.
8. **Only then evaluate spline fitting:** use ADR-023 gates and Windows-only
   experiment; reject if held-out benefit or resource bounds fail.

## Related documentation

Always read first:

1. [Getting started](docs/START_HERE.md).
2. [`README.md`](README.md) and [`docs/README.md`](docs/README.md).
3. [ADR-020](docs/decisions/ADR-020-offline-post-print-calibration-analysis.md),
   [ADR-021](docs/decisions/ADR-021-optional-post-print-recalibration-workflow.md),
   [ADR-023](docs/decisions/ADR-023-covariance-aware-post-print-geometry.md).

Current-state and evidence:

- [`software/README.md`](software/README.md) — post-print modules, CLI, tests.
- [`docs/integration/INTERFACES.md`](docs/integration/INTERFACES.md) — camera,
  bring-up bundle, covariance/frame and post-print record contracts.
- [`camera-inspection/roadmap.md`](camera-inspection/roadmap.md) and
  [`camera-inspection/architecture.md`](camera-inspection/architecture.md) —
  camera pipeline and staged work.
- [`docs/changes/windows-software/2026/2026-12-25-guided-camera-ring-bringup.md`](docs/changes/windows-software/2026/2026-12-25-guided-camera-ring-bringup.md)
  and
  [`2026-12-26-covariance-vector-frames-spline-staging.md`](docs/changes/windows-software/2026/2026-12-26-covariance-vector-frames-spline-staging.md).
- [`docs/research/2026-12-25-imx477-b0271-prearrival-integration.md`](docs/research/2026-12-25-imx477-b0271-prearrival-integration.md)
  and [`docs/research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md`](docs/research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md).
- [`firmware/esp32p4_eth/README.md`](firmware/esp32p4_eth/README.md),
  [`firmware/grblhal/config/machine-settings.md`](firmware/grblhal/config/machine-settings.md),
  and the chronological [`docs/project/ENGINEERING_LOG.md`](docs/project/ENGINEERING_LOG.md).

For implementation evidence, inspect `software/converter_core/post_print/`,
`software/converter_core/geometry_tensors.py`, `tools/camera_ring_bringup.py`,
`tools/camera_color_stability.py`, `software/tests/test_post_print_*`, and
`camera-inspection/fiducial-ring/fiducial-ring-layout.json`. The code and its
tests override stale prose if a historical document disagrees.
