# Integration Interfaces

Logical contracts live here. Exact terminals, conductors, wire colors, voltage
domains, and verification status live in the authoritative
[`../hardware/WIRING_TABLE.md`](../hardware/WIRING_TABLE.md).

## Seam ownership

Every contract in this document joins two level-1 systems defined in
[`../architecture/SYSTEM_ARCHITECTURE.md`](../architecture/SYSTEM_ARCHITECTURE.md).
Changing one side of a seam means updating both documents in the same commit.

| Section | Systems joined |
|---|---|
| Host to grblHAL | 1 Host planning and operator to 2 Motion control |
| HMI to Pi-local settings | 1 Host operator interface to the Raspberry Pi OS host |
| PI4 to ESP32-P4 endpoint | 1 Host/local operator services to the camera-network endpoint |
| Axis and unit convention | 1 to 2, binding on 3 through the measured 12.0332:1 drive ratio |
| RP23CNC to stepper drivers | 2 to 3 |
| Homing and magnetic bed calibration | 2 and 5, with the registered G54 frame handed to 1 |
| grblHAL to toolhead | 2 to 4, with completion status sourced from 5 |
| Toolhead internal interfaces | inside 4, with sensor elements owned by 5 |
| Safety invariants | 7, binding on 1-6 and 8 |

## PI4 to ESP32-P4 endpoint

The ESP32-P4 is an independent headless endpoint on the closed plotter
Ethernet switch. It is not a G-code sender and has no motion-control authority.
The PI4 wired interface is deployed at `10.10.10.1/24`, the RP23CNC remains at
`10.10.10.2/24`, and the ESP32 uses static `10.10.10.3/24`. The ESP32 boots and
serves from internal flash without a microSD card.

The commissioning HTTP interface is:

| Request | Contract |
|---|---|
| `GET /` or `GET /health` | Read-only schema-1 JSON containing firmware version, uptime, Ethernet link/speed/duplex/MAC, static IPv4 configuration, camera state, and OTA status |
| `GET /ota/status` | Read-only OTA state, detail, running partition, available version, and byte progress |
| `POST /ota/check` | Queue one update check; `202` accepts, `409` means an update is already active. Request body is unused |
| `GET /camera/status` | Read-only camera state, detail, image dimensions/quality, encoded-frame count, and last JPEG byte count |
| `GET /camera/frame.jpg` | When the supported sensor is ready, waits for a completed MIPI-CSI frame and returns one hardware-encoded JPEG; returns 503 when camera initialization failed or the camera is busy |

The trigger accepts no URL, command, binary, or configuration. The application
fetches its fixed manifest URL from the enabled PI4 release service at
`10.10.10.1:8080/xytheta-esp32p4/manifest.json`. It accepts only a
schema-1 ECDSA P-256 signed manifest for a numerically newer firmware version,
understands only a validated `.bin` basename within that fixed directory, and
checks the signed byte count and SHA-256 while writing the inactive OTA slot.
The PI4 never streams bytes directly into a running ESP32 partition.

The signature authenticates firmware but plain HTTP provides no confidentiality
or denial-of-service protection on the isolated plotter LAN. The trigger is
therefore intentionally capability-limited rather than a general remote-update
or motion API. See
[`ADR-019`](../decisions/ADR-019-esp32p4-signed-pi-ota.md) and the executable
contract in [`firmware/esp32p4_eth/README.md`](../../firmware/esp32p4_eth/README.md).

The production switch/PoE path is hardware-verified with laptop USB absent:
the PI4 reaches the ESP32 at 100 Mbps full duplex. The PI4 published signed
0.2.x diagnostics repeatedly; the ESP32 verified and downloaded them through
the switch, booted the alternating slot, and restored Ethernet/OTA service.
The camera route belongs only to the vision node and conveys no motion or
RP23CNC control authority. Current 0.2.19 auto-detects OV5647 at SCCB `0x36`
(chip ID `0x5647`) or the replacement IMX477 at `0x1a` (chip ID `0x0477`).
The fitted OV5647 is verified ready at 800x1280 after the 0.2.19 reboot; the
compiled IMX477 primary mode is 1920x1520 RAW10 2x2-binned through the P4 ISP.
`/camera/frame.jpg` returns a clean hardware JPEG after boot warm-up, with the
sensor's automatic exposure/gain/white-balance response and a capture-boundary
low-luma frame guard for the mounted bed view.
`/camera/status` additionally reports integer exposure lines, maximum exposure
lines, raw analog gain/maximum gain codes, `aec_agc_control`,
`last_frame_mean_luma`, `good_luma_threshold` and
`skipped_low_luma_frames`, plus `sensor`, `sensor_chip_id` and
`low_luma_guard_enabled`. A frame request on OV5647 discards low-luma buffers
below the larger of72/255 or82 % of the recent high-luma reference before
hardware JPEG encoding, retrying up to12 buffers; delivered frame rate
therefore describes valid frames rather than the sensor's internal50 fps.
The guard is disabled for IMX477 until its measured behavior justifies it.

Post-0.2.19 OV5647 verification: 30 steady frames measured neutral luma
97.79-98.58, R/G range0.00227, B/G range0.00222 and JPEG245.6-247.3KB with
zero skipped buffers; the absolute-brightness and temporal gates passed. The
IMX477 driver/IPA profiles are present in the ELF but hardware bring-up,
1920x1520 PSRAM/JPEG allocation and optical calibration remain pending.
Version 0.2.6 used 800x800. The sensor mode is fixed at boot; clients must use
the dimensions reported by `/camera/status` rather than assuming square
images.

## Offline post-print analysis records

This is an internal Windows analysis interface, not a camera or motion
endpoint. The first implementation is
`software/converter_core/post_print/`; nothing on the Pi or ESP32 calls it yet.

| Record | Contract |
|---|---|
| `xytheta-post-print-job-v1` | Pins SVG/G-code SHA-256, converter/settings version, approved profile schema, 12-hex fingerprint and full canonical SHA-256, planned paper-to-bed transform, and executed paper/bed/angle samples with optional controller A |
| `xytheta-post-print-inspection-v1` | Pins job ID, job-manifest SHA-256 and approved profile; requires `capture_started_after_confirmed_park`; records separate bed registration, optional paper registration and observed paper centerlines with scalar uncertainty/tile IDs and optional paper-frame 2x2 covariance |
| Residual analysis | Matches geometry only; preserves ambiguous candidate IDs/scores, missing strokes, extra observations and lengths; retains paper/bed residual vectors, optional bed-frame residual covariance and excludes ambiguous observations from fitting |
| Candidate proposal | Unapproved `theta-bed-compensation-v2` profile formed by adding required residual correction to the approved baseline at supported angle/spatial stations; uses full covariance information when present, reports covariance-weighted sample count, and leaves coverage/5 mm bounds unchanged |
| Validation report | Baseline versus candidate predicted RMS/maximum, improvement, missing/extra strokes and lengths, independent pattern/job IDs and repeated-pattern scatter; passing means eligible for explicit review only |
| Review record | Explicit approved/rejected decision; approval assigns the next caller-supplied generation and `future_prints_only`, with `activation_performed: false` and no completed-job mutation |
| Installation bundle | `xytheta-camera-ring-installation-v1`: six pass/fail/pending bring-up gates, evidence hashes, relative orbit summary, rule/config versions and explicit no-motion/no-mesh authority |

### Covariance and vector frames

`converter_core.geometry_tensors.Covariance2D` is a symmetric
positive-definite 2x2 tensor stored as `xx`, `xy`, `yy` in millimetres
squared. JSON accepts `{"xx":...,"xy":...,"yy":...}` or `[xx,xy,yy]`.
`covariance_mm2` is optional on `ObservedStroke` (paper XY) and
`FiducialObservation` (calibrated observation plane); legacy records omit it
and keep scalar isotropic weighting.

Physical vector frames are explicit:

- `bed_vector_to_machine(v, theta) = R(theta) * v`;
- `machine_vector_to_bed(v, theta) = R(-theta) * v`;
- `required_machine_correction(residual_bed, theta) = R(theta) * (-residual_bed)`;
- `predicted_bed_residual(machine_delta, theta) = R(-theta) * machine_delta`.

A covariance transforms as `R * C * R^T`. Paper residual covariance is
rotated by `paper_to_bed.rotation_deg`; ring weighting operates directly in
the declared observation-plane axes. Ring and candidate fitting invert a
supplied covariance for its 2x2 information matrix. Mixed records use full
information where supplied and the legacy scalar fallback elsewhere.

`camera_model.propagate_pixel_covariance_to_plane` maps a pixel-corner/centre
covariance through undistortion and the planar homography by a deterministic
central-difference Jacobian. Extracting pixel covariance from real tag
corners remains a camera-adapter follow-up.

Covariance does not relax validation, review or Apply authority. ADR-023 also
stages tensor-product spline fitting behind real-data coverage/held-out gates;
any future solver stays in the offline Windows path and must evaluate back to
the existing `theta-bed-compensation-v2` representation. Pi receives no new
numerical dependency or runtime profile schema from this contract.

### Controller execution trace seam

The v2 Sender records one bounded telemetry artifact while a job executes and
serves it read-only through the existing bearer-authenticated API at
`GET /api/v1/jobs/{jobId}/execution-trace`. The response is
`{ artifact, sha256 }`; an unknown job/trace is 404, an unfinalized trace is
409, and corrupt/hash-mismatched storage is 507. The artifact is
`converter-v2-job-execution-trace-v1`, bound to job ID, immutable G-code
SHA-256, profile ID and revision. It captures host-receipt/controller-status
UTC, controller state/freshness, machine/work/work-offset XYZAB,
stream/tool/pause state and acknowledged command count/index/total plus
recorder and controller-probe poll intervals, truncation and dropped counts.
The recorder opens no controller connection and sends no command.

“Acknowledged” means the controller accepted a G-code command into its planner;
it is an upper bound, not proof that the associated motion completed. The trace
is finalized atomically with an explicit terminal-state probe sample. Sender
does not know the Windows job-manifest hash: offline binding is by job ID,
revision and G-code SHA-256; if a manifest hash is later attached it must
match.

The Windows-side normalized record is
`xytheta-controller-execution-trace-v1`. `align_execution_trace` joins it to
one `JobManifest` by ordered circular-angle monotonic sequence alignment. Its
`xytheta-controller-executed-trajectory-v1` output assigns each planned sample
a controller-reported motor-A/bed-angle estimate, trace sequences/times,
interpolation flag/fraction, alignment error/confidence/ambiguity and summary
coverage. Any interpolated, ambiguous or downsampled alignment sets
`usable_for_angle_attribution=false`. Fixed authority is controller-reported
only: physical angular truth, independent measurement, mesh-update authority
and G-code change authority are all false. Camera-observed ink remains the
actual-drawing source of truth; this record only supplies the expected
trajectory's controller-reported angle provenance.

The full canonical profile SHA-256 supplements the existing 12-hex
fingerprint. Either profile identity mismatch, a job/manifest mismatch or a
capture that started before confirmed pen end-print park is rejected with
`PostPrintContractError`. The measured paper transform is compared with the
planned transform; a change is paper-movement evidence and blocks a permanent
candidate rather than becoming a bed correction.

`converter_core.job_manifest` derives the schema from the actual typed
`ProgramPlan`. `gcode.convert_file` writes the canonical JSON atomically as
`<gcode-stem>.job.json` beside the emitted program; the G-code bytes are
unchanged. The interactive single-file background save worker and supported
CMYK/batch exporters now emit the same sidecar from their actual plan
provenance. Direct `contours_to_gcode` callers can call
`build_conversion_sidecar`/`emit_manifest_sidecar` without replanning or
rewriting G-code.

The local `post_print.workflow`/`WorkflowStore` synthetic layer implements the
ADR-021 optional choice and atomic generation transaction. It accepts only
injected adapters and stores SQLite/WAL records; it does not itself provide a
cross-host transport or live Pi activation API.

Read-only camera qualification captures use `capture_camera_still(url, ...)`:
one GET request with a bounded timeout/byte limit, `image/jpeg` validation,
pixel dimensions, capture timestamp and SHA-256 written atomically to
`<capture-id>.jpg` plus `<capture-id>.json`. It sends no camera configuration
or motion. `camera_model.CameraIntrinsics` records pinhole/distortion values
with a canonical SHA-256; synthetic projection, undistortion and homography
round-trips are tested, while the mounted checkerboard values remain pending.

`capture_camera_session(url, output_dir, session_id=..., count=...,
interval_seconds=...)` performs at most 1,000 of those GETs sequentially into
`<output_dir>/<session_id>/` and atomically writes `session.json`. The manifest
records requested/completed counts, every image checksum and dimension, and
`motion_commanded:false`. If a GET fails, completed images remain intact and a
`failed` manifest records the failed index before `CaptureSessionError` is
raised. The session refuses a non-empty directory and never configures the
camera or commands motion.

### Camera and fiducial-ring bring-up bundle

`converter_core.post_print.commissioning` and
`tools/camera_ring_bringup.py` evaluate saved camera evidence without a
network or machine-control dependency. The tool's exit status is `0` for
accepted, `1` for blocked by failed evidence and `2` for incomplete/pending.
Its plain-language report always names the next action.

The six ordered gates are:

1. **Camera detection** accepts direct `/camera/status` evidence only when a
   supported `OV5647`/`0x5647` or `IMX477`/`0x0477` identity agrees with the
   chip ID, readiness and positive frame dimensions. A normalized Pi-adapter
   status can prove readiness but remains pending until direct sensor identity
   is supplied. Sensor-specific OV low-luma-guard status is recorded without
   making that guard an IMX477 requirement.
2. **Preview and framing** requires a fresh `CameraStillRecord` whose JPEG
   file SHA-256, byte count, decode dimensions and camera status agree. A
   stream/preview URL is rejected as metrology evidence. The operator asserts
   four framing booleans (`bed_center_visible`,
   `outer_ring_region_visible`, `image_orientation_confirmed`,
   `lens_unobstructed`) and may record `working_distance_mm`; the bundle marks
   this basis as operator attestation rather than machine vision.
3. **Brightness/color stability** consumes the existing
   `xytheta-camera-color-stability-v1` JSON and recomputes the shared
   luma/R-G/B-G range gates. A supplied `verdict.passed` that disagrees with
   the configured gates is a failed, inconsistent report.
4. **Focus, lens and camera model** accepts `CameraCalibrationResult` data
   from the existing checkerboard adapter, including intrinsics schema,
   dimensions, at least eight views and RMS reprojection error. Optional
   ruler `pixels_per_mm` observations are retained. Thresholds are explicit
   bring-up values in `CommissioningPolicy`, not production tolerances.
5. **Fiducial ring registration** optionally decodes B00-B19 from one image
   with OpenCV tag36h11 and separately audits/fits multi-angle
   `FiducialObservation` records. Acceptance requires all 20 IDs with no
   duplicate/unexpected detection, the complete observation policy,
   residual/uncertainty gates and a consistent image decode if both are
   supplied. The bundle records fitted center, mean/min/max orbit radius,
   radial RMS from nominal 215.9 mm, angular RMS/maximum and rotation sigma.
   Even an accepted fit has `absolute_angular_truth: false`: it commissions
   the ring/camera installation relative to its calibrated observation plane,
   not external truth.
6. **Independent A-D tape check** consumes
   `xytheta-ring-tape-checkpoints-v1` with
   `independent_of_ring_fit: true`, one entry each for A-D and calibrated-plane
   expected/observed coordinates. It computes residual RMS/maximum and may
   preserve an optional `pre_ring_session_sha256`. The record asserts that
   A-D did not participate in the ring fit; the software records but cannot
   prove physical independence. The checkpoint never feeds back into the ring
   fit.

The bundle records `incomplete`, `provisional_no_ring`, `ring_calibrated`,
`accepted` or `blocked`. `ring_calibrated` means the camera gates and ring fit
pass while the independent tape check is pending; `accepted` requires that
check too. Every outcome fixes `motion_commands_issued`, `gcode_changed`,
`bed_mesh_changed`, `mesh_update_authority` and
`profile_activation_authority` to false. It also carries the plain ADR-021
post-print path: safe-park-gated optional Analyze, `c_candidate = c_old +
delta`, validation, then only explicit Apply for future prints. Evidence is
canonicalized and SHA-256 protected; loading recomputes the hash and rejects
tampering.

`--checkerboard-image` may run the existing OpenCV checkerboard adapter
before evaluation and `--ring-image` may use its optional tag decoder when
OpenCV contrib is installed. All other inputs are JSON/image files; the CLI
issues no GET, sends no motion command and writes only the explicitly named
calibration/bundle output files.

The repository HMI may issue a browser `GET` to
`http://10.10.10.3/camera/frame.jpg` once per second while a non-demo operator
is on the Camera page in Preview mode. The image is explicitly labelled
read-only and uncalibrated. Receipt changes only local display text; it does
not establish mounting, focus, pose, a measurement or a calibration profile,
and image failure changes no machine state.

The installed Turnstone HMI used by the operator's phone is reached through
Tailscale Serve at `https://rpi4-hmi.tail9c7564.ts.net/`. Its existing
`/api/camera/status`, `/api/camera/still` and `/api/camera/stream` paths proxy
to loopback `xytheta-camera.service`. That adapter now accepts either native
upstream MJPEG or an upstream `image/jpeg` polling source. For the ESP32-P4,
it GETs `/camera/frame.jpg` per stream client (two clients maximum), sleeps
the configured `CAMERA_STREAM_POLL_INTERVAL_MS` between frames, verifies
bounded complete JPEG boundaries, and emits
`multipart/x-mixed-replace; boundary=xytheta-frame` to the existing browser
camera card. Status normalization accepts the ESP32's top-level width/height.

Polling preview is explicitly non-metrology and now transpiles JPEG through
Pillow: defaults are longest edge960 px, JPEG quality75 and preview interval
250 ms (`CAMERA_STREAM_PREVIEW_ENABLED`, `_MAX_EDGE`, `_JPEG_QUALITY`,
`_INTERVAL_MS`). Each preview part has `X-Camera-Preview-Transcoded:1`;
disabling preview streams the original JPEG with value0. Native upstream
MJPEG remains an unchanged proxy labelled0. `/api/v1/still` is unaffected and
continues to return the complete upstream JPEG plus capture metadata for
metrology. Preview frames never enter capture-session storage.

Measured on the deployed800x1280 OV5647 path: still246,754 bytes versus
preview average92,194 bytes at600x960 and2.65 fps including upstream fetch,
about244 KB/s phone payload. The1920x1520 IMX477 source targets960x760
preview. This monitoring path stays loopback/Tailscale-HMI only, read-only,
two clients maximum and exposes no camera configuration or motion authority.

Residual sign follows the existing compensation convention:

```text
candidate_correction = approved_correction - R(theta) * residual_bed
```

The module has no planner, G-code emitter, serial/network transport, file-store
or activation path. Pi persistence, durable capture packaging, schema/hash
negotiation, three-generation retention and converter use of an approved
future generation remain unimplemented. See
[`ADR-020`](../decisions/ADR-020-offline-post-print-calibration-analysis.md).

## Host to grblHAL

Transport is not yet fixed. Candidate transports are USB serial, Ethernet, and
SD card.

The converter emits:

| Command | Contract |
|---|---|
| `G21` | Millimeters |
| `G90` | Absolute positioning |
| `G94` | Units-per-minute feed mode |
| `G17` | XY plane selection |
| `G54` | P100-registered pen-at-bed-center work-coordinate frame |
| `G0 X Y A F` | Pen-up travel |
| `G1 X Y A F` | Pen-down coordinated move |
| `M3` | Toolhead ENGAGE: seek paper, then hold target force |
| `M5` | Toolhead PEN_CLEAR: release paper by load-cell threshold, then add a calibrated clearance pulse |
| `G4 P...` | Fixed toolhead settling delay |
| `G65 P115 Q0/Q1` | RP23CNC-local GP27/`PRB` completion wait, emitted by converter default since 2026-10-04; `Q0` is the opening clear check and `Q1` requires a new M3/M5 completion edge |
| `M65 P0` / `M64 P0` | Assert/release Aux0/GP28; at end of print this requests the toolhead full retract to GP2 |
| `G53 G0 X Y` | End-of-print machine-coordinate park; clears the pen off the bed. Requires a machine frame: it is only meaningful after homing (`G65 P113`/`P111`), and an unhomed controller does not build the X/Y soft-limit envelope that guards it |
| `G65 P116` | Manual PEN UP + PARK: normal M5 clear, `P115` clear proof, GP2 full-retract request, physical X/Y home, then the off-bed `G53` park |
| `M2` | Program end |

Unknown or unsupported commands must cause an explicit error during test, not
silent motion.

### Fixed-angle multi-file SVG output

The Convert page may export four separate external SVG layers as one set. The
Photo-based CMYK save path also exports its four screened inks as one set.
The files remain independent programs, but they share:

- one SVG page size from the first selected file;
- one `frame_center_mm` and scale;
- one stationary paper-space image; and
- fixed bed angles `K 0`, `Y 22.5`, `C 45`, `M 67.5` degrees.

Each layer is pre-rotated against its parked bed angle. The emitted machine X/Y
therefore cancels that rotation on paper: the picture remains stationary while
the sinusoidal direction changes. The set manifest uses
`kind: fixed-angle-layer-set`, version 2, and records the frame, reach, angle
map, per-layer A identities, and per-program bounds. Every emitted file must
pass the normal bed-step, A-rate, reach, pen-envelope, and path-tolerance
guards. This is software-coordinate evidence, not a physical registration
result.

CMYK writes `kind: cmyk-print-set`, version 7. Ordinary styles record one
`a_schedule_identity`, shared trajectory fingerprint, peak, travel, and maximum
interpolation step; every G-code header uses the `shared A trajectory` label.
All three production Wave styles instead record one
`fixed-bed-angle-*` family,
`xy_geometry_mode: shared_paper_frame_bed_rotated_xy`,
`parked_a_rotates_xy: true`, and the K/Y/C/M bed-angle map. Each file contains
exactly one startup A command (`K 0`, `Y 22.5`, `C 45`, `M 67.5` bed
degrees), then X/Y-only travel and drawing moves. The paper-frame image is
pre-rotated into the parked bed frame, so the bed restores the image position
while keeping only the sinusoid direction rotated.

## HMI to Pi-local settings

The Raspberry Pi settings API is a separate allowlisted interface from the
machine-control path. It listens only on `127.0.0.1:8765`; it must not be bound
to the LAN or exposed through Tailscale Funnel. The browser HMI at
`http://127.0.0.1:8766` may mutate it only from an allowed local origin.

| Endpoint | Contract |
|---|---|
| `GET /status` | Read the active Wi-Fi connection, interface, mode, and display brightness |
| `GET /timeout` | Read the stored touch-resume splash timeout: 0, 1, 5, 10, or 30 minutes |
| `GET /screen-off` | Read the stored display power-off timeout: 0, 1, 5, 15, 30, or 60 minutes; default 30 |
| `POST /brightness` | Set raw panel brightness from 1 through 31 |
| `POST /timeout` | Set the splash timeout; when both stages are nonzero it must not exceed the screen-off timeout |
| `POST /screen-off` | Set the display power-off timeout; when both stages are nonzero it must be at least the splash timeout |
| `POST /reboot` | Request a host reboot only with body `{"confirm":"RESTART"}` |
| `POST /poweroff` | Request host power-off only with body `{"confirm":"POWER OFF"}` |

Mutating requests with a browser `Origin` header must originate from
`http://127.0.0.1:8766` or `http://localhost:8766`. The UI asks for operator
confirmation before restart or power-off, and the backend independently repeats
the explicit confirmation check. A second system action while one is pending is
rejected.

These settings affect only the Raspberry Pi host. A reboot or power-off request
does not prove grblHAL Idle, pen clearance, park completion, or safe loss of
motion power. During real machine integration, the controls must additionally
consult the single sender/motion supervisor before becoming enabled. Do not
proxy this root settings API as a convenience alongside the HMI; remote settings
require a separately authenticated same-origin adapter.

### Two-stage display inactivity

The splash timeout and screen power-off timeout are independent persisted
settings, stored in `/var/lib/xytheta-settings/timeout-minutes.json` and
`/var/lib/xytheta-settings/screen-off-minutes.json`. The splash is drawn by the
HMI over the current page and is dismissed by the next touch or key press. The
screen-off stage is owned by `xytheta-display-power.service`, which reads the
second file, passively watches non-HDMI `/dev/input/event*` devices without
grabbing them, and applies `wlopm --off DSI-1` or `wlopm --on DSI-1` after the
configured idle interval or next input event. `DSI-1` DPMS off also sets the
panel backlight `bl_power=4` while preserving the saved brightness; the GT911
touch controller remains powered so the same touch reaches Chromium and
dismisses any active splash.

The HTTP settings surface exposes only the two allowlisted timeout values. It
does not expose a raw display on/off command or bypass GPIO/EVDEV inputs.
Backend validation retains `screen_off_minutes >= timeout_minutes` when both
are nonzero; single-stage operation is allowed by setting either value to 0.

### X728 battery-guard status

`xytheta-battery-guard.service` is a local background host policy, not an HMI
settings endpoint and not part of the machine-control path. It reads the X728
V2.5 MAX17043 fuel gauge on `/dev/i2c-1` at address `0x36`, controls GPIO16,
and writes a world-readable snapshot atomically to
`/run/xytheta-battery/status.json`. The last valid decision is persisted in
`/var/lib/xytheta-battery/state.json`.

The runtime snapshot contains `ok`, `updated_at`, `percent`,
`voltage_volts`, `charging_enabled`, `stop_percent`, `resume_percent`,
`reason`, and `jumper_requirement`. Healthy values are `ok:true`,
`stop_percent:80.0`, and `resume_percent:75.0`. If an I²C read fails, `ok`
becomes false, `error` records the failure, and `charging_enabled` reports the
last commanded GPIO state; the guard retries without toggling the charger.

The interface is read-only for local HMI or monitoring consumers. It does not
accept GPIO commands and must not be replaced by an HMI toggle: X728 V2.5
GPIO16 high enables charging and low disables it only while `CHG Ctrl` jumper
position B (SW(3)–SE(4)) is open, and the guard must retain the 75–80%
hysteresis, fail-closed startup inside the dead band, and 30-second polling.

The desktop converter preselects the owner-promoted expanded centered dense-v3
host-side bed-compensation profile `f85ec410dbac` and may transform the planned
work coordinates before emission. It retains the measured `165.100 mm` field
from profile `18bfb4ed1c33` and extends its local-affine correction by
`14.900 mm` to the `180.000 mm` gantry-reach radius. The Machine-tab path
remains editable, and an empty path selects the uncompensated path. The CMYK
tab also offers an ordinary-screen **XY only + 22.5-degree ink offsets**
choice. It parks Yellow/Cyan/Black/Magenta at `0/22.5/45/67.5` bed degrees,
pre-rotates each paper-frame plate into its parked machine frame, and then
emits only X/Y drawing motion. Each file has one startup A command; the image
remains registered while the parked angles create the additive screen
orientation. The three production Wave styles (**Wave screen - equidistant
rows**,
**Variable-depth Wave - fixed baselines**, and **Variable-depth Wave -
fidelity (tone density)**) keep this profile by default through their spacing
guard, but evaluate it as a **row-locked projection**. For each
screen-frame along-row coordinate, the complete measured field is averaged
across the perpendicular coordinate; that one displacement is applied to
every parallel row. The raw row-normal variation is incompatible with a fixed
row lattice and is not applied. Equidistant rows also require constant
instantaneous spacing. Fixed-baseline variable depth preserves only the equal
baseline pitch, so visible row gaps may vary while rows remain ordered and
clear of the pen envelope. Unchecking the guard applies the raw field and
accepts non-uniform baselines. Other screen styles continue to inherit the raw
selected profile:

```text
G54 machine X/Y = R(theta) * bed X/Y + correction(theta, bed X/Y)
```

This is an internal host mapping, not a new controller command or unit. The
existing planner still chooses `theta`; compensation is added after that
selection and after P100 registration. P100 remains the sole owner of the
physical centre and A index. The profile declares XY coverage and a 5 mm
correction bound, and planning stops beyond either guard. Of that declared
coverage, `0-165.100 mm` comes from the dense-v3 measurements; the outer
`14.900 mm` annulus is local-affine extrapolation pending an edge-band print.

Planning converts the configured machine reach into a smaller tool-centreline
radius by reserving the active profile's maximum correction and half the
physical pen width. Every emitted `G0/G1` point is then re-read from the final
program text and rejected if the path or physical ink envelope exceeds the
configured reach. This is a host-side guard; grblHAL soft limits remain the
final controller enforcement.

Compensated G-code uses the transformed and subdivided points;
row-locked Wave G-code additionally identifies the full profile fingerprint,
projection maximum, and per-ink row angle in its header. Its set manifest
records `row_locked_projection` rather than claiming the raw field was applied.
Production Wave G-code also records the final fitted baseline pitch, origin,
row count, effective screen angle, and a per-contour row/baseline annotation.
Manifest version 7 records the pre-fit tab pitch separately from the measured
final pitch and per-ink baseline grids, plus the common A schedule identity and
trajectory evidence. This makes the scale evidence survive global bed fit and
the final `X/Y/A` transform instead of advertising the pre-fit recipe value.
For the three production Wave styles, the same block records the fixed
bed-angle family and paper-frame image contract instead of a dynamic trajectory
fingerprint. All wrappers keep one shared paper-frame image and phase seed.
Each ink's channel coverage remains its draw mask and its screen angle is the
prescribed K/Y/C/M angle. Equidistant mode translates the same carrier to every
row. Fixed-baseline mode starts adjacent rows in antiphase so
their crests and troughs nest, while **Wave period** supplies the common base
frequency and **Period variation** tightens or stretches the local cycle with
scene tone. Fidelity instead gives every row its own tone-driven local period
and antiphase start, then gates whole tone-density cells, so bright areas use
fewer visible rows while dark areas retain a dense field. Fixed-baseline mode
reserves half the available same-column clearance per row because adjacent
local phases may differ. Both modes then apply an exact finite-segment check.
The manifest records
`wave_phase_mode: identical_translated_rows` with
`wave_row_lattice_mode: paper_frame_equidistant_rows_rotated_by_parked_a` for
equidistant mode, `paper_frame_scene_tone_rows_rotated_by_parked_a` for
fixed-baseline mode, or
`paper_frame_tone_density_rows_rotated_by_parked_a` and
`wave_phase_mode: per_row_scene_tone_variable_period_noncrossing_density` for
tone-density fidelity.
The manifest records the per-ink paper-screen angles, the fixed bed-angle map,
and the fixed-phase amplitude fraction. Registration crosses stay in the
rotated bed frame; the image mask also returns to its fixed paper position.
Source luminance is captured before Auto levels. When **Leave white areas
empty** is enabled (the default), source pixels at or above `0.995` luminance
are zeroed in every channel and remain excluded after Wave coverage smoothing.
The fidelity mode skips light candidate rows rather than moving or removing
their lattice coordinates. Shared scene darkness, normalized between its
visible 5th and 95th percentiles, controls row retention; per-ink coverage
only masks where that pen may draw. Density cells are approximately `0.75 x`
the row pitch, clamped to `0.8-1.6 mm`. Tight fidelity records a
`centerline_nonintersection` contract with a `0.0 mm` reserve and
`centerline_contact_policy: tangent_allowed_crossing_forbidden`; other Wave
modes retain the full pen-plus-edge envelope. The checker validates every
visible row pair whose bounds can interact, not only consecutive emitted row
indices, because density gaps can remove the row between two paths that still
overlap in X.
High-gain shadow retention is capped at `72 %` so alternating gaps remain for
row-local nested waveforms.
Its manifest marks
`instantaneous_gap_semantics: varies_by_design_with_tone_density`; emitted row
indices may have gaps but must still lie on the uniform final baseline grid.
Its waveform amplitude has two parts: absolute smoothed scene luminance
supplies broad depth, and unsmoothed immediate scene-luminance contrast adds
narrow spikes. Uniform dark areas therefore keep visible waves; light areas
flatten; source white remains zero. The manifest records
`wave_amplitude_mode: absolute_scene_tone_with_local_contrast_spikes`,
`wave_density_mode: shared_scene_tone_with_channel_duty_guard`, the
`wave_channel_duty_full_ratio`, the contrast spike gain, zero amplitude at
source white, the fidelity carrier scale, the local strong-contrast row stride,
and `wave_row_density_pct`.
Wave density scales row retention without moving the pitch baselines. Scene
tone remains the upper retention gate, but a separated ink whose requested duty
falls below `30 %` of that gate receives a proportional duty reduction. This
keeps weak cyan/black requests from producing the same row duty as strong
magenta/yellow requests. Fidelity can retain alternating rows in
strong-contrast cells at wider non-tight pitches so the waveform has more
compatible height.
`check_cmyk_wave_spacing.py` verifies the lattice, proves every potentially
interacting pair of visible centerlines touches at most and never crosses, and
treats the skipped rows as intentional coverage control rather than a spacing
defect.
The tight starting recipe is `0.90 mm` source pitch at `110 %` (`0.99 mm`
effective), Wave period `4 x pitch`, Period variation `100 %`, Wave density
`300 %`, Depth intensity `200 %`, Dot size `100 %`, **Rows ascending**, fixed
baselines, and source-white gating. Manifests record
`wave_lattice_min_edge_gap_mm: 0.0`, `wave_tight_lattice: true`,
`centerline_contact_policy: tangent_allowed_crossing_forbidden`, and
`wave_clearance_mode: centerline_nonintersection`.
See [`ADR-015`](../decisions/ADR-015-cmyk-fidelity-wave-density.md).
Every current G-code file also records its G54 frame center, compensation
fingerprint, compensation reserve, pen-radius reserve, planning radius, final
fitted scale, and an A-planning identity digest. CMYK planning rejects the
complete set if any of those identities differ between inks, or if a Wave
row-locked channel does not match its configured screen angle. The set manifest
stores the parsed identity per ink with the file hashes.
`tools/check_cmyk_wave_spacing.py` accepts both production styles. For
equidistant rows it measures final adjacent-gap spread. For fixed baselines it
reads the emitted row metadata, verifies the final uniform baseline grid,
checks that the row waveforms remain clear, and treats varying instantaneous
gaps as the intended depth representation rather than a failure. In
fixed-bed-angle mode it additionally requires exactly one startup A word,
checks it against the manifest map and theta ratio, proves that X/Y motion
begins afterward, and rejects every later A word.

### CMYK software-registration release gate

CMYK artwork files include four named corner crosses. Each horizontal/vertical
arm emits a stable G-code comment with its ID, pre-offset bed-frame centre, and
declared pen offset:

```text
(registration mark id=CORNER-NW arm=horizontal
 center=x,y offset=dx,dy mm)
```

This is host-side evidence carried inside the program; it adds no controller
command or machine-side parser. Before Save releases any file, the host reads
the final planned `G1` text, divides motor-shaft `A` by the emitted theta ratio,
reverses the active compensation transform, and recovers each arm centre. It
requires identical mark ID sets and at least four non-collinear marks in every
selected ink. It then removes the declared pen offset and compares the recovered
bed-frame points against the selected reference ink.

The release limit is `0.10 mm` maximum residual and `0.05 mm` RMS. The same
`0.10 mm` is converted at the measured mark radius into a rotation limit and a
scale limit. These are software-command tolerances, chosen tighter than the
machine's approximately `0.218 mm` RMS / `0.591 mm` maximum measured physical
residual so they cannot be confused with a paper-overlay guarantee. A whole
program translated by `10 mm` must fail.

The audit also proves that each configured pen offset appears in emitted
geometry exactly once and matches its declared value. G54, compensation profile,
compensation reserve, pen-radius reserve, planning radius, final fitted scale,
A-planning identity, and applicable per-ink Wave row angle must agree.

After transactional publication, the host re-reads all four files from disk and
repeats the audit. The set manifest's `registration_audit` records each ink's
matched count, centroid, translation, rotation, scale, RMS, maximum residual,
pen-offset error, and pass/fail state. `<name>-overlay.png` draws the recovered
mark centres and residual vectors. `software_registration_passed` reports the
software contract separately from `physical_overlay`, which remains pending a
four-pen print after one P100 registration. See
[`ADR-013`](../decisions/ADR-013-gcode-registration-gate.md).

Interactive preview uses nominal X/Y by default and may select the same exact
path when **Exact compensated preview (slow)** is enabled. The analyzer
converts a measured bed-frame error into a machine-frame correction with
`-R(theta) * error_bed`; it must never store the unrotated bed error as machine
X/Y. Between measured angles, the converter rotates neighboring corrections
back into the bed frame, interpolates there, and rotates the result into
machine XY. Newly saved compensated G-code marks this as
`angular interpolation bed-frame`. See
[`ADR-009`](../decisions/ADR-009-post-registration-bed-compensation.md).

### X/Y/A synchronization with compensation

Compensation remaps only machine X/Y and may subdivide a move. Ordinary
rotating/shared-A output does not change the planned A schedule or emit a
separate A-only timing segment; every emitted subdivision remains one
`G1 X Y A F` block. Stationary-angle Wave is the exception: one startup
`G1 A F` sets the parked bed, and every later travel/draw subdivision is
`G0/G1 X Y F` with no repeated A word. grblHAL's modal A position remains
unchanged.

The installed grblHAL `1.1f.20260908` configuration has `$376=1` (A is rotary)
and `$701=0` (combined linear/rotary feed uses the legacy mixed-unit vector).
The converter's feed calculation currently matches that mode. Do not enable
`$701=1` as a synchronization fix without changing and revalidating the
converter feed calculation; it changes G94 feed semantics rather than axis
coordination. Compensation can still alter junction timing and torque demand
through its X/Y remapping and subdivision. The paired physical discriminator
and source evidence are in
[`2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md`](../research/2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md).

The converter treats the geometric center of the clipped SVG as the bed-local
origin and emits it as `G54 X0 Y0`. SVG document coordinates are never passed
through as absolute controller coordinates. This requires the controller's
G54 frame to be registered so X/Y zero is the physical pen-at-bed-center point;
P100 is the production authority, while the documented manual reference is
pen-free commissioning only. After the final pen-up the program ends with a
full-retract request (`M65 P0`, `G65 P115 Q0`, `M64 P0`) that drives the pen up
to the GP2 lift-home switch, then a `G53 G0` machine-coordinate park (defaults
to the homed rest position) so the pen clears the rotating bed for paper removal.
The same clear, full-retract, and park sequence is available on demand from the
ioSender `PEN UP + PARK` button, which issues the controller macro `G65 P116`.
That macro homes X/Y through `G65 P111` before it parks, because the `G53` park
is meaningless - and unguarded by soft limits - until the machine frame exists.

## Axis and unit convention

| Axis | Physical meaning | G-code unit |
|---|---|---|
| X | Gantry X | mm |
| Y | Gantry Y | mm |
| A | Rotating-bed motor shaft | degrees |

The grblHAL build may expose a Z axis slot because the Web Builder uses a
four-axis configuration to enable A alongside X/Y. Z is unused for this machine:
do not wire a Z motor, do not home Z, and do not treat the TMAG5273 as a Z-axis
sensor. The converter defaults to the M3/M5 pen contract and emits no Z words;
the optional **Use Z axis** setting is not a production configuration for this
machine.

The converter applies the measured 12.0332:1 bed ratio (4331.97 A motor-degrees
per bed revolution). Therefore:

```text
A steps/degree = motor full-steps/rev * microsteps / 360
```

Do not multiply by 12 again in grblHAL. If this convention changes, update the
converter, firmware configuration, sample files, and this document together.

For drawing motion, the converter accounts for bed radius when choosing A
feed. A target tangential speed `v` at radius `r` requires
`A_feed = 4331.97 × v / (2πr)` motor-deg/min. The converter uses a separate
theta tangential-speed setting, retains `Feed rate` as the maximum X/Y
component speed, and derives one coordinated `F` from the longer component
duration. It caps the requested A rate with the installed `$113 = 80000`
motor-deg/min and `$123 = 6000` motor-deg/s² profile. At the exact center,
the angular plan remains capped and the achieved tangential speed is zero.
Exact preview uses the same per-segment correction and feed calculation as
emitted G-code; fast nominal preview intentionally omits the bed correction.

Updated 2026-10-01: `$113` is now `20000` motor-deg/min (27.7 bed deg/s), and
the converter assumes the same. At 80000 the converter was asking the bed for
110.8 bed deg/s - about 21 m/min of pen surface speed at the rim - which the
12:1 drive cannot hold; see `RPSW-20261001-001` and, for the planner side of
the fix, `WSW-20261001-010`. Because the planner now parks the bed instead of
sweeping more than 15 deg in one segment (or at all near the bed centre), the
exact-centre case no longer relies on the cap alone.

The acceleration bound is conservative because it treats an individual block
as rest-to-rest. grblHAL look-ahead can carry velocity across blocks. The
initial M-06 pen-free repeatability smoke test passed through `F20000`; the
converter-generated inner/mid/outer-radius timing test remains required to
validate combined X/Y/A feed behavior.

### A-axis TB6600 baseline

The nominal drive is a 60T to 720T pair, but three P112 outer-index surveys
measure the installed effective ratio at 4331.97 A motor-degrees per bed
revolution (12.0332:1), not 4320. With the 1.8 degree, 200-full-step NEMA 17
and the received TB6600's **8-microstep** setting (`SW1 OFF`, `SW2 ON`,
`SW3 OFF`), the configuration is:

| Quantity | Value |
|---|---:|
| Motor pulses/revolution | 1,600 |
| Motor steps per commanded A motor-degree | 4.444444 |
| Motor degrees per bed revolution (measured) | 4,331.97 |
| Pulses per bed revolution (measured ratio) | 19,253 |
| Bed angle per pulse (measured ratio) | 0.018698 degrees |

Set the grblHAL A-axis steps-per-unit (`$103`, subject to the controller's
reported setting-number map) to **4.444444** because A commands use
motor-shaft degrees. Do not set it to 53.333333 steps per *bed* degree: that
would silently change the established host/controller contract. Eight
microsteps is the recommended starting point because the 12.0332:1 reduction already
provides fine bed resolution; 16 or 32 microsteps would increase pulse demand
and reduce incremental torque without a demonstrated plotting benefit. M-04
and M-05 passed their unloaded one-motor-revolution and full-bed-revolution
checks on 2026-09-05.

The initial ioSender screenshot from the 2026-09-05 rate-ramp session showed
`$103 = 250.000 step/deg`, but the operator corrected the setting to
`$103 = 4.44444`; the later `$$` report confirms the corrected value. M-04
then passed the one-motor-revolution check with `A360 F300` in both directions.
M-05's `A4320` check passed as a coarse unloaded reference, but the three P112
surveys later established 4331.97 A motor-degrees per bed revolution; planning
uses that measured ratio, and `A4320` is about 0.997 of a bed revolution.
Short A-axis moves are dominated by acceleration and deceleration rather than
steady speed at any of these limits (the commissioning snapshot used
`$113=5000` / `$123=10`; the installed values are now `$113=20000` /
`$123=6000` motor-deg/s²).

The continuous bed has no finite A travel, so `$133=0.000` degrees. This does
not disable A; it prevents a fictional travel envelope from being used by
ordinary finite-travel homing or soft-limit workflows. Magnetic P100
registration remains the separate A-axis reference procedure.

The angular increment is uniform across the bed; tangential increment is
`radius × 0.00032725` in the same linear unit as the radius. At 9 in from the
center, one A pulse is about 0.00295 in (0.0748 mm). A planned two-bed-
revolution index search takes `120 / bed_RPM` seconds at constant speed: 24 s
at 5 RPM, 12 s at 10 RPM, or 6 s at 20 RPM, plus ramps and detection dwell.
Commission the actual scan rate through loaded A-axis M-01/M-02 testing.

Do not use ioSender's guided Stepper calibration page as the primary A-axis
calibration method unless its target and measured values are explicitly angular
motor degrees. The current A procedure is the mechanical calculation above,
followed by M-04 (`A360` for one motor revolution) and M-05 (`A4320`, a coarse
bed-revolution reference superseded by the P112 ratio). The guided page is
appropriate for measured linear X/Y/Z
steps-per-unit calibration; it does not tune `$113` maximum rate or `$123`
acceleration.

### X/Y TB6600 baseline

Both X and Y use GT2 belts (2 mm pitch) with confirmed 20-tooth motor pulleys.
The opposite 20-tooth belt pulley is an idler and does not change this ratio.
The initial settings are 16 microsteps (`SW1 OFF`, `SW2 OFF`, `SW3 ON`) and the
motor-rated 1.5 A/phase current row (`SW4 ON`, `SW5 OFF`, `SW6 ON`). With the
200-full-step motors, the initial grblHAL values are:

```text
X steps/mm ($100) = (200 * 16) / (2 mm * 20 teeth) = 80.000000
Y steps/mm ($101) = (200 * 16) / (2 mm * 20 teeth) = 80.000000
```

M-03 remains the physical travel calibration: use measured motion to correct
either value if belt compliance, pulley geometry, or actual travel differs.
The Y-axis unloaded rate check passed its stepped `F60` through `F500` moves;
the operator selected `$111=1500` mm/min and `$121=500` mm/sec^2 as preliminary
commissioning values. The X-axis repeated-rate check likewise passed at
`$110=1500` mm/min and `$120=500` mm/sec^2. These values do not establish a
final pen-loaded plotting rate. The Y M-03 check measured exactly 100 mm for
`G1 Y100 F120` and returned to its mark with `G1 Y-100 F120`; `$101=80.000000`
is retained. X M-03 initially measured 100.36 mm at `$100=80.000000`, then a
calculated `$100=79.71303` correction was recorded. A later owner caliper
recheck selected `$100=80.000000` as the active accurate value; the earlier
correction is superseded.

## RP23CNC to stepper drivers

Each axis uses `STEP`, `DIR`, and common `ENABLE`. The final wiring table must be
copied from the exact RP23CNC revision and received driver labels.

Record the result in `docs/hardware/WIRING_TABLE.md` and mirror the final
controller pin assignments in `firmware/grblhal/config/pin-map.md`.

## Homing and magnetic bed calibration

Normal startup home and registration is a grblHAL/RP23CNC responsibility. The
verified ioSender routine sends the unified `G65 P113` command. P113 performs
M5 and a fixed dwell, physical X/Y home, then calls `G65 P100 Q0`. `$H` is a
grblHAL system command and must not appear in P100, where it executes even in
a false O-word branch. After its physical-home stage, P100 performs a
serpentine center-magnet raster, calculates an area centroid, registers G54
X0/Y0, then scans the outer magnet twice and registers G54 A0. Every startup
uses the full sequence; the physical switches define machine bounds, not the
actual bed center.

During pen-free commissioning only, a manually aligned **temporary** G54
reference may be used after X/Y physical homing. On 2026-09-06 the installed
TMAG-to-pen vector was measured as `(0.000, -30.100)` mm (`pen - TMAG`) by
aligning each point to the same center magnet. With the pen axis over that
magnet, `G10 L20 P1 X0 Y0` set temporary XY zero. After `$131` changed the
homed Y frame, the same visual center was re-established at
`MPos:-232.900,-191.200` on 2026-09-07. A manually chosen temporary `A0` was
also used for one pen-free converter run. That temporary A reference has now
been replaced: after P112's verified physical index stop, `G10 L20 P1 A0`
stored G54 A offset `17281.142` with no motion. A subsequent Q5 returned TMAG
to the center at `MPos:-232.125,-218.325,A17281.142`. At that stationary point,
`G10 L20 P1 X0 Y-29.4892` produced
`G54:-232.126,-188.835,0.000,17281.142`; `G54 G0 X0 Y0` was visually verified
with the pen tip exactly over the center magnet. Therefore G54 presently means
pen-at-center at X0/Y0 and magnetic index at A0. The temporary manual XY
reference is no longer needed: on 2026-09-24 the **production** integrated
toolhead firmware ran `G65 P113` to completion and the automated P100 Q0 path
produced the same contract, writing G54
`-232.136,-189.980,0.000,5649.193` from a center centroid at
`MPos:-232.138,-219.475` and outer A footprints spaced `4331.930` A motor
degrees against the then-current `4320 +/- 15` gate (now the measured
`4332 +/- 10`). Q3/Q4 remain locked as separate
diagnostic modes, and the operator confirmed the parked pen tip perfectly
centered over the center magnet. Evidence:
`docs/report/lab-notes/2026-09-24-e-18-m-08-p113-integrated-registration.md`;
change note `RPSW-20260924-001`.

The TMAG and pen tip have a fixed CAD/measured XY separation. P100 owns that
transformation: it records `pen - TMAG` as a commissioning-gated offset and
sets G54 so `X0 Y0` means **pen at bed center**. The converter must not add the
same offset to plot coordinates.

The Pro Micro RP2350 reads the TMAG5273 and uses the existing GP28/GP27 pair for
a two-phase protocol. The first Aux0 assertion requests a GP27 readiness ACK;
Aux0 is released and the ACK must clear; the second assertion arms GP27 as the
thresholded magnetic probe state. Therefore one GP27 edge never means
"center." grblHAL records entry and exit coordinates and computes the result.

| Interface | Contract |
|---|---|
| X/Y limit switches -> RP23CNC | Physical home/limit references for grblHAL homing |
| TMAG5273 -> Pro Micro RP2350 | Qwiic/I2C 3D Hall readings at the fixed installed sensor height |
| Pro Micro RP2350 -> host PC | Service diagnostics only; host is not in the real-time centroid loop |
| RP23CNC Aux 0 -> PC817C U2 -> Pro Micro RP2350 `GP28` | Active-low two-phase readiness/scan arm |
| Pro Micro RP2350 `GP27` -> PC817C U3 -> candidate RP23CNC `PRB` | During GP28/P100: first-phase readiness ACK, then second-phase thresholded magnetic state. Outside P100: reserved, disabled-by-default candidate for contact/clear completion status. |

The center bed magnet locates the geometric bed center after X/Y homing. The
outer bed magnet, nominally 8.9 in from center, provides the theta/A angular
index. The calibration routine should locate the geometric center of each
saturated or thresholded magnetic footprint from opposing edges; it should not
depend on an unsaturated peak.

Normal A registration records two entry/exit pairs separated by one bed
revolution, validates spacing against the measured `4332 +/- 10` A
motor-degree gate, and averages the
equivalent centers before setting G54 A0. Any inconsistent edge, sensor fault, motion alarm, or unknown
toolhead-lift state exits through the abort/fault handling path instead of
retrying automatically.

During staged M-09 commissioning, `G65 P112` is the non-registering outer-index
survey. It requires P111 then Q5 with no intervening axis motion, travels the
TMAG along +X to G53 X `-10.5` mm (about 2.2 mm inboard of the measured
`223.675804` mm radius to clear the X home pull-off), captures two A footprints,
and stops at the second-pass center. It does not issue `G10` or alter G54.

The current installed endpoint remains GP27/U3 -> RP23CNC `LIMA`. The
implemented candidate terminates that same routed return at `PRB` so
controller-resident G38 moves can capture entry and release coordinates.
That retermination is not yet authorized: F-08 must first prove direct `PRB`
polarity, X transition capture, coordinate reporting, and the installed XYZA
build's A-axis G38 behavior without motors connected, followed by an actual
GP27/U3 isolated-path test. Until then, do not reterminate the conductor or
change the normal `$H` contract.

Do not connect the Pro Micro output directly to an RP23CNC input until the
RP23CNC input polarity, voltage/current requirement, output driver, and
isolation behavior are verified in `docs/hardware/WIRING_TABLE.md`.

## grblHAL to toolhead

Minimum interface:

| Signal | Meaning | Fail-safe state |
|---|---|---|
| ENGAGE/PEN_CLEAR | grblHAL spindle/tool output pin state: M3 = engage, M5 = normal fast pen clear | PEN_CLEAR |
| TOOL_FAULT | Toolhead cannot safely draw | Active/fault |
| CONTACT_READY, optional | Contact force is stable; once asserted in `HOLD_FORCE` the level is held through the hold loop's bounded corrections and releases only after a sustained excursion beyond the 20 g relief bound; later the same GP27/U3 path may also report proven M5 clear outside P100 | Not ready |

The RP23CNC spindle `ENA` output is active-high by default, which is inverted
from the toolhead's active-low optocoupler input (M3 lights U1, whose collector
pulls GP29 low). The controller sets `$16=1` (invert spindle enable) so `M3`
pulls `ENA` low and `M5` leaves it high, which keeps the PEN_CLEAR fail-safe —
loss of controller power or optocoupler current leaves GP29 high. Verified
2026-09-23 (F-05); `F-05A` (`P115`/`PRB`) passed 2026-09-29.

Version 1 defaults to ENGAGE/PEN_CLEAR with the controller-resident
`P115.macro` acknowledgement on every ordinary M3/M5 transition (converter
default since 2026-10-04, `WSW-20261004-001`). It is not a host-PC wait: it
reads the already installed GP27/U3-to-`PRB` input, requires a fresh
low-to-high completion edge, and raises error 39 on its bounded timeout before
later motion. The fixed `G4` dwells remain one unchecked box away
(**Wait for GP27 toolhead ready**) for a controller without `P115.macro` or a
toolhead without `GP27_NORMAL_STATUS_ENABLED`. The preconditions were verified
before the default changed: the specified force, clear, and GP27 tests pass,
and F-05A passed on 2026-09-29.

The 2026-09-29 F-05A work first showed GP27/`PRB` toggling in the contact state
while the clear state stayed steady: the ready flag asserted after three
filtered conversions (about 4.7 ms) but released on a single out-of-band one
while the hold loop corrects on a 250 ms cadence. The toolhead now holds the
published level through any excursion inside the 20 g relief bound and releases
it only after 500 ms beyond it (`RPSW-20260929-001`). On that build F-05A then
passed: `Q0` accepted a verified initial clear, `Q1` observed a fresh
inactive-then-active edge after both an `M3` and an `M5` on the real toolhead,
the level held steady through `HOLD_FORCE`, and both a held-high and a
never-asserting level raised `error[39]`.

The 2026-09-25 default-on flip of the converter's **Wait for GP27 toolhead
ready** checkbox was reverted on 2026-09-27 because `F-05A` was still open and
a single handshake timeout aborted a running print mid-job. F-05A passed on
2026-09-29 and the project owner, who runs every job with both GP27 options
checked, restored the on-by-default behaviour on 2026-10-04
(`WSW-20261004-001`). The roughly hourly `error[39]` seen in real printing is
still unexplained; the recover option turns it into a lifted pen plus a console
warning, and the fixed-dwell fallback remains one unchecked box away.

`P115` now takes optional arguments so the guard's bounds can match the
installed machine instead of aborting a healthy one: `B<seconds>` completion
bound (default 5.00), `C<seconds>` release bound (default 0.50), `D<seconds>`
poll interval (default 0.02), `A<seconds>` fallback dwell, `W1` warn-only, and
`W2` recover.
The converter passes a `B` bound derived from `pen_down_first_ms` on the
program's first `M3`, whose GP2 retract seek is measured at about 7 s and
otherwise exceeds the default completion bound. `Q7` reports each phase
without erroring so the installed hardware can be measured. `W1` prints
`P115 WARNING ...`, dwells `A` seconds, and returns without `error[39]`; it is
the end-of-print full-retract fallback. `W2` prints `P115 WARNING ...`, issues
`M5` to lift the pen to the fail-safe state, dwells `A` seconds (the pen-up
clearance), and returns without `error[39]`; the converter emits it around each
normal M3/M5 transition by default since 2026-10-04. Both `W1` and `W2` mask a
stuck signal: unchecking **Lift pen and continue if the GP27 handshake times
out** restores the strict `Q0`/`Q1` behaviour that stops the program before the
next motion block.

`M5` is not the toolhead's absolute position-reference command. The planned
local `GP2` switch establishes `LIFT_HOME` only at boot, recovery, or an
explicit service action. Normal M5 uses the same load cell as M3, but detects
the no-contact release band and then applies a verified clearance pulse.

For the current bench setup, `MECHANICAL_PRELOAD_MODE` is enabled only in the
supervised firmware build. At M3, GP2 pressed means a cold/full-retract start:
the Pro Micro first closes the 12 mm gap with 10 ms full-drive DOWN pulses,
sleeping between pulses and checking the CS1238 moving average after a short
settle while far from the band, then the full 300 ms settle once force is
within about 10 g of it. Once GP2 releases it takes a clear-of-paper tare and
continues down, switching to 5 ms pulses once the normalized force rises above
about 1 g. When the settled force crosses the lower edge of the 40 g
target band (25 g) the
controller enters `HOLD_FORCE`. GP2 released means normal post-M5 clearance: it
starts from the fresh clear-state tare. The first warm M3 after boot is
fine-only and measures the clearance; later warm M3s traverse most of the
learned distance with 10 ms coarse pulses, then finish with 5 ms pulses. One
coarse pulse is credited as 2 fine pulses and the coarse budget is rounded to
the nearest pulse, leaving a 4-fine-pulse reserve for the final approach; the
pre-swap 13:1 ratio was stiction-dominated and the pulse widths must be re-measured after the
carriage/bearing swap. The coarse phase also stops if force rises above about
3 g, clear of the roughly 1 g M5 clear residual. It never enters hold from a
fixed travel time. The
approach is bounded at 100
pulses / 60 seconds and 30 pulses while GP2 remains pressed. The 75 g
hard-force ceiling remains absolute. Bound, sensor, and hard-force faults stop
the motor. M5 uses a 200 ms UP clearance move, stopping immediately if GP2 is
pressed; if GP2 stays released, the sleeping controller waits 300 ms and
captures a fresh 64-sample clear-state tare before the next normal M3. Use `p`
to read the one-shot status including `home_seek_pulses` and the `warm_ema`
learned travel, plus the `urgent_relief_count` and `urgent_relief_ms`
over-force relief totals, the `cs1238_rejects` count of dropped conversions,
and `cs1238_last_reject` (the last dropped raw). Every `SNAPSHOT`,
`FAULT_EVENT`, and `STATE_EVENT` line carries `t_ms=<millis>` so the
pen-up-to-band wall-clock latency can be read directly from the log; periodic
scrolling remains
opt-in with `v`.

The 75 g hard-force guard stops DOWN/hold operation. After inspecting a fault
and the physical pen position, `c` starts only the existing bounded UP
recovery toward GP2 and latches manual M5. A held GP29 M3 or stale serial `e`
cannot restart the seek after homing; a fresh `e` or deliberate `a` restores
engage control. The GP2/retract timeout still faults if the switch is not
reached.

GP2 full retract changes the installed load-cell preload, so it is not the
live force zero. At boot and after `c`, the controller leaves `tare_valid=0`
at GP2. M3 ignores force until a DOWN pulse first releases GP2; it then stops
for one second and takes a 64-sample CS1238 tare before evaluating paper touch.
This released, clear-of-paper baseline prevents the switch-preload force from
being interpreted as surface contact. Normal M5 clearance uses a separate
 300 ms settled, 64-sample tare because clearance itself shifts that baseline.

After initial contact, the moving-average force hold is pulse-bounded: it
sleeps the DRV8833 in the 25–55 g calibrated band. Outside that band, it
requires three same-direction filtered observations, 25 ms apart, before one
5 ms correction; either direction is then limited to once per 250 ms. It never
leaves a PWM command energized between corrections, except for an over-force
relief: above `HOLD_URGENT_RELIEF_RAW` (20 g) of excess it drives UP
continuously for at most `HOLD_URGENT_RELIEF_MAX_MS` (200 ms), stopping as soon
as the force is back inside the band. The trigger sits 5 g beyond the band edge
and relief stops at the band edge. That path is retract-only. The 75 g
hard-force guard remains independent and active.

The cold-start pulse/travel limits are provisional values revised after the
first 160 x 5 ms attempt moved only about 7.5 mm and stopped 4.5 mm above
paper; a subsequent 25 ms-only attempt made contact but tripped the then-60 g
guard by approximately 0.7 g. They
must be verified by the supervised T-01J bench test for each pen before
plotting; they are not production-qualified settings.

The planned P100 toolhead preflight is a separate commissioning-gated contract
for an installed pen, marker, or pencil: home; capture a no-contact baseline;
seek paper at limited force; perform normal M5 clear; and require a stable
clear result. Current `P100.macro` does not yet implement or wait for that
sequence, so it must not claim that tool changes are automatically validated.
No-contact force proves release, not an exact air gap; the per-tool clearance
pulse and target force require T-01J evidence.

## Toolhead internal interfaces

### Integrated Pro Micro service console

The integrated toolhead accepts one-character commands through native USB
`Serial` or service UART1 `Serial2` at 115200 baud (GP20 TX, GP21 RX): `?`
prints help; `p` emits one status snapshot; `v` toggles one-second live status
snapshots; `t` requests a CS1238 tare; `e` requests engage/M3; `l` requests
lift/M5; `a` restores automatic GP29 command input; and `c` requests fault
clear. The `p` and `v` commands do not move the actuator.

Periodic telemetry is disabled by default. The console prints startup and
pressure-state changes once; entering `FAULT` prints one detailed event record
including `cs1238_raw`, `cs1238_filtered`, `cs1238_tare`, `tare_valid`, signed
`cs1238_delta`, normalized `force_norm_raw`, configured `hard_limit_raw`, and
`lift_home`. Use `p` for
a single current reading or `v` to enable/disable the
one-second stream. `mag_samples` is the TMAG sample counter, not the CS1238
sample count. A displayed `cmd=M3` while `pressure=FAULT` is only the requested
command; the pressure fault state stops and disables the motor driver.

### CS1238 known-mass calibration

The Pro Micro is the only ADC owner: `GP0` receives CS1238 `DT`/`DRDY` and
`GP1` drives `SCK`. The sensor-only E-07D sketch exposes native USB commands
`STATUS`, `TARE`, and `CAPTURE <ms>`, and emits unfiltered
`SAMPLE,<time_us>,<cs1238_raw>` records. A PC may save/plot those records, but
its receive time is not a measurement timestamp. Pico 2, INA101KU, and the
instructor reference sensor have no role in this methodology.

The optional operator interface is the separate Windows application launched
by `e07d_cs1238_known_mass_calibration/pc_logger/run_known_mass_calibration.bat`.
It opens only the Pro Micro native-USB COM port. For each `CAPTURE`, it stores
the complete raw trace in `raw/point_*.csv`, then records a final-half raw mean
in `calibration_points.csv` for the proposed `grams = slope * raw + offset`
fit. The fit and PNG graphs are PC-side analysis artifacts, not firmware
constants or an authorization to energize the actuator.

### E-09E installed-pen scale pulse check

E-09E is a separate supervised bench sketch, not an extension of production
M3/M5 control. Because the Pro Micro's 5 V input is hardwired to its external
toolhead rail, E-09E runtime communication uses the existing 3.3 V UART1
service adapter rather than USB-C: adapter `RXD` ← `GP20`, adapter `TXD` →
`GP21`, `GND` → `TOOL_GND`, and adapter `VCC` remains disconnected. USB-C is
used only to flash the sketch with the external rail disconnected. For the
manual kitchen-scale check, Arduino IDE Serial Monitor owns the adapter COM
port at 115200 baud. E-09E accepts immediate one-character `t` (tare), `a`
(arm), `d`/`u` (one selected-duration down/up pulse), `r` (raw reading), `x`
(stop), `s` (one 5 ms down pulse then a 2.5 s settle trace), `[`/`]` (5 ms duration steps within 5–100 ms), and `?` (help/status).
The Windows application is optional and must be closed while Serial Monitor
owns the port. This avoids a second 5 V source while the N20's 6 V rail is
energized.

### E-09F guarded force-hold qualification

E-09F uses the same flash/runtime power boundary as E-09E but is a distinct,
temporary supervised automatic test. Arduino IDE Serial Monitor commands
`t`, `d`, `a`, `s`, `c`, `r`, and `x` tare, one manual 5 ms down setup pulse,
arm, seek/hold, clear, read, and abort.
Its only automatic motion is a maximum of 30 5 ms pulses per direction with a
500 ms settle, a 30 s timeout, and a raw hard-force limit. `s` seeks/holds the
E-09C precision-weight raw band for 40–60 g. `c` explicitly tests the staged
100 ms air-gap candidate after a measured clear band, then waits 500 ms for a
telemetry-only CS1238 reading before reporting completion. E-09F has no GP29/M3/M5,
GP27, or magnetic behavior and must never be used for drawing.

The `d` pulse is specifically for an approximate mechanical pen-install
procedure on actual paper. It does not infer paper contact from CS1238 data;
the latest installed trace showed that lead-screw/preload strain can enter the
raw band while the tip is still air-gapped. The observed provisional pen-clear
move is twenty guarded `u` pulses (100 ms total), about 1.75 mm after the pen
was set at its desired drawing preload.

Power boundary:

| Rail | Owner | Contract |
|---|---|---|
| 6 V toolhead rail | DIN-mounted Pololu D36V50F6 | Feeds the drag-chain toolhead power pair and DRV8833 motor supply after E-14/E-15 verification |
| 5 V toolhead logic | Toolhead-mounted Pololu S7V8F5 | Generated locally from the 6 V rail for the SparkFun Pro Micro RP2350 logic input |
| 3.3 V sensor rail | SparkFun Pro Micro RP2350 | Powers CS1238 and TMAG5273/Qwiic so signal levels remain RP2350-safe |

| Connection | Purpose |
|---|---|
| CS1238 `DT`/`DRDY` and `SCK` | Load-cell sample acquisition (channel A, 3.3 V logic) |
| DRV8833 `IN1/IN2` or phase/enable | Bidirectional DC motor command |
| DRV8833 `EEP`/sleep enable | Explicit motor-driver enable under toolhead firmware control |
| DRV8833 `ULT`/fault | Optional driver fault input to the toolhead controller |
| TMAG5273 Qwiic `SDA/SCL` | Position/reference magnetic sensor readings |

The SparkFun Pro Micro RP2350 firmware assigns `GP0/GP1` to CS1238,
`GP4/GP5/GP6/GP7` to DRV8833 control/fault, Qwiic `GPIO17/GPIO16` to TMAG5273,
`GP29` to the active-low M3/M5 input through PC817C U1, `GP27` to the
conditioned `A_HOME` output through PC817C U3's bench-verified direct/0 Ω
link, and
`GP28` to the active-low RP23CNC `Aux 0` `HOME_ARM` input through PC817C U2.
The module's local 10 kΩ pullups make an idle GP29/GP28 read HIGH and an
asserted optocoupler read LOW. The RP23CNC ENA/Aux0 state mapping remains
provisional until F-05/E-18 bench tests are complete. Core 0 owns pressure and
safety; Core 1 owns TMAG sampling and GP28/GP27 magnetic protocol. CS1238
acquisition is suspended only while a verified-lifted magnetic scan is active.
When `GP28` is inactive, Core 1 may later use GP27 to publish Core 0's stable
M3 force or verified M5-clear completion. Any GP28 assertion first forces GP27
inactive for an initial conservative 20 ms, then restores exclusive P100
readiness/magnetic ownership; F-08 must validate that interval at the selected
controller input. Faults, reset, invalid calibration, and uncommissioned
configuration all keep the normal-print status inactive.

This Pro Micro RP2350 is also the installed TMAG5273 reader and magnetic-output
owner. It is not paired with a separate RP2040 magnetic adapter.

## Safety invariants

- SW1 NC-A asserts the RP23CNC E-stop/Halt input. NC-B is individually
  insulated and unused. E-stop does not remove motor/tool 12 V; the main power
  switch is the deliberate full-power shutdown. SW1 release does not authorize
  motion.
- Reset, watchdog expiry, or invalid state commands LIFT/OFF.
- No contact found before the seek timeout causes FAULT.
- Force above the hard limit causes immediate retract or motor disable.
- Toolhead processing may never block step generation or real-time stop handling.
- Homing and E-stop behavior must be tested without a pen installed first.
