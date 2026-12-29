# Camera Inspection Architecture

Current as of 2026-12-28. For end-to-end project state, hardware arrivals,
rolling-calibration decisions and next work, start with
[`CAMERA_CALIBRATION_HANDOFF.md`](../CAMERA_CALIBRATION_HANDOFF.md). This page
describes the current architecture rather than the retired CoreZB concept.

## Hardware and deployed state

- **Plotter:** XY pen gantry plus a rotating circular bed (approximately
  18-inch print area), RP23CNC/grblHAL controller, and a Raspberry Pi 4
  (2 GB) as machine-side sender/HMI host.
- **Camera position:** one fixed camera on an upside-down 3030-extrusion L at
  the **west side** of the bed. CoreZB/CoreXY camera motion has been removed
  entirely. The bed rotates artwork and fiducials through the fixed camera
  view.
- **Vision node:** ESP32-P4-PoE-ETH at `10.10.10.3/24`, with the camera on
  MIPI-CSI, hardware-JPEG still capture, `/camera/status`,
  `/camera/frame.jpg`, and signed OTA through the Pi.
- **Sensor state:** firmware `0.2.29` uses `esp_video 2.4.1` and
  `esp_cam_sensor 2.4.0` for the installed Arducam B0271 IMX477 (`0x1a`,
  chip ID `0x0477`). `/camera/status` is `ready` at `1920x1520`; ten
  consecutive direct stills, the unchanged Pi full-resolution still and an
  eight-frame Pi-loopback preview sample are hardware-verified. OV5647 support
  remains compiled but was not re-tested after the swap. Sensor mirror/flip
  are disabled and the camera module was physically rolled 90°
  counter-clockwise, so raw pixels and the desktop HMI are both upright
  unmirrored landscape with no software rotation. The mount is at the closest
  safe height that clears the moving pen, and the manual lens was refocused
  there until headline and small body text were readable. Exposure/white
  balance, exact working distance, coverage and metrology cadence remain open.
- **Fiducial ring:** the earlier `18.000 in` OD 20-tag `tag36h11` B00–B19
  prototype is printed and temporarily taped, including east index-magnet
  clearance. A full 36°-step sweep decoded all 20 IDs at the final mounted
  optics. Repository geometry is now `18.196236 in` OD / `16 in` ID, matching
  the owner-reported actual print-bed diameter while retaining the 215.9 mm
  tag orbit and adding outside-rim material around the magnet clearance; that
  revision is not yet printed or requalified. Permanent
  retention, orbit geometry/covariance and commissioning remain pending.
- **Integrated bed deliverable:** the approved fiducials, 15-inch paper circle
  and centered portrait/landscape paper boxes are cut as a flush `0.20 mm`
  two-color inlay into the linked Onshape bed. The pre-flipped 3MF preserves
  the original `15.27 mm` thickness and magnet/underside geometry. The current
  mesh Boolean-unions the structured black core and smooth rim geometry into
  one connected shell and uses a separate fine white-guide mesh; it is
  structurally verified and completes a two-color headless slice, but is not
  yet printed or optically commissioned.
- **Display/network:** Raspberry Pi Touch Display 2 is attached to the Pi;
  Ethernet connects Pi 4, RP23CNC and ESP32-P4. Phone/HMI access is through
  Tailscale.

## Authority and data flow

1. One Pi-local sender process owns machine control through RP23CNC/grblHAL.
   No second sender or post-print analysis is allowed to command motion.
2. ESP32-P4 acquires the full-resolution still. The deployed Pi adapter
   proxies that unmodified still with capture metadata. A future post-print
   capture/package layer will orchestrate stationary capture, record the
   controller pose at each exposure and archive checksummed frames plus
   metadata; the deployed preview adapter is not that archive layer.
3. `/api/v1/still` (backed by upstream `/camera/frame.jpg`) is the metrology
   source. `/api/v1/stream` is a downscaled phone/HMI preview only; preview
   frames never enter calibration records.
4. Windows owns authoritative post-print computation: camera/ring geometry,
   residual analysis, covariance-weighted fitting, candidate generation and
   validation. Pi receives an ordinary evaluated
   `theta-bed-compensation-v2` profile, not a solver runtime.
5. The live Pi capture/package/transfer adapter is not implemented yet. The
   Python foundation under `software/converter_core/post_print/` is offline
   and synthetic-first until real hardware evidence is connected.

## Coordinates and physical vectors

Use distinct frames: stationary machine M, rotating bed B, paper P, camera C
and the calibrated image/observation plane. Bed registration and paper
registration are separate; a sheet shift is not a permanent rotary error.

The compensated machine point is:

```text
machine = R(theta) * bed_point + correction(theta, bed_point)
```

P100 owns normal homing and magnetic G54 registration. A physical bed residual
`r_bed` requires additive machine correction
`R(theta) * (-r_bed)`. Named helpers in
`software/converter_core/geometry_tensors.py` own bed↔machine vector rotation,
required-correction sign and predicted residual. A covariance transforms as
`R * C * R^T`, not by rotating only its scalar uncertainty.

The camera is stationary, but its image model still requires calibrated
intrinsics/distortion, planar homography, mounting geometry, lens/focus state
and the bed angle at each exposure. Controller A is motor degrees; the measured
ratio is 4,331.97 motor degrees per bed revolution. Controller pose is
controller-reported provenance, not physical angular truth until the installed
ring and camera are commissioned.

## Post-print capture strategy

Capture begins only after normal program end, sender drain, controller Idle and
confirmed pen end-print park. One 360° rotation can bring all artwork regions
and outer-ring tags through the fixed camera view when the mounted FOV covers
the full radial extent and successive views overlap.

For metrology, use stationary stops with settled full-resolution stills or
proven short-exposure stops. Every accepted frame must be sharp, inside its
valid camera/ring registration, stored with frame SHA-256 and dimensions, and
associated with the bed angle/pose at exposure. A complete package also pins
intrinsics, ring fit, job/profile identity and a closed capture manifest. The
current simple `capture_session` record does not contain per-frame controller
pose; the live adapter must add that synchronization.

A photographic panorama is not required for computation. Register each source
frame into the bed/paper observation frame and accumulate fiducial observations
or ink centerlines there. If a review mosaic is generated, do not blend
overlapping pixels before ink extraction; preserve source provenance or
extract vectors per frame first.

## Operator-controlled rolling calibration

[ADR-021](../docs/decisions/ADR-021-optional-post-print-recalibration-workflow.md)
controls the flow: each job pins `c_old`; safe completion offers **Keep
current mesh** (default) or **Analyze**. Analyze lets Pi gather evidence and
Windows compute/validate `c_candidate = c_old + delta_camera`, then displays
prediction metrics and mesh-change magnitude. Failure keeps `c_old`; only
explicit **Apply new mesh** activates `N+1` for future unstarted jobs. The
completed job stays on `c_old`. Offline workflow/store tests exist; live
adapters and UI activation remain open.

## Fiducials and optical reference

Bed fiducials are the stable physical reference. Paper fiducials or an
identifiable paper frame provide separate sheet registration when needed;
paper movement is reported separately and blocks promotion of a permanent
candidate rather than becoming a bed correction.

The selected ring has 20 unique `tag36h11` tags B00–B19 at 18° pitch and 215.9
mm center radius, tilted 9° so B00/B19 straddle the east placement magnet at
0°. Its through-hole clears that magnet; the ring has no magnet. The bed
rotates tags through the fixed west camera. Multi-angle observations establish
relative center/radius/phase in the calibrated plane. No Hall center/Theta
sensor is assumed; `absolute_angular_truth` remains false and ring
commissioning cannot promote a mesh.

## Covariance, fitting and staged spline boundary

[ADR-023](../docs/decisions/ADR-023-covariance-aware-post-print-geometry.md)
records optional `covariance_mm2` on fiducial/ink observations, pixel-to-plane
propagation, information-matrix weighting and legacy scalar compatibility.
Real mounted-corner covariance extraction remains pending.

A tensor-product spline solver is staged, not implemented. It may run on
Windows only after real accepted data shows sufficient coverage/covariance and
held-out benefit; output must evaluate back to existing v2 stations and pass
unchanged validation/Apply gates. No SciPy/spline runtime goes to Pi/ESP32.

## Safety and ownership boundaries

- Physical emergency stop remains independent of browser/HMI software.
- The pen-pressure controller is separate; post-print analysis never invents
  a force reading or commands the toolhead.
- Camera/network/diagnostics never command motion. Capture is read-only after
  confirmed safe park; calibration failure changes no machine state.
- grblHAL owns motion planning and limits. Converter compensation is applied
  once to future G-code; Pi verifies the pinned profile at submission.

## Known live-integration gaps

- IMX477 PSRAM/JPEG and direct/Pi delivery are verified. Mounted FOV/focus,
  exposure/white balance, metrology cadence, sustained thermal/bandwidth
  margin and real covariance remain unmeasured; ring first article, decode,
  retention and coordinates are pending.
- Pose-synchronized capture packaging, retry/resume transfer, live post-print
  ink analysis and Pi activation/rollback adapters are not connected.
- Guided bring-up is an offline CLI, not an embedded Converter/HMI page.
