# Mounted OV5647 qualification targets

These are temporary printable targets for mounting/calibrating the camera
before the permanent fiducial ring is available. They are optical test targets,
not approved machine calibration profiles.

Build files:

- `temporary-checkerboard-10x7-20mm.svg` — 10 × 7 squares, 20 mm square size,
  giving 9 × 6 inner corners for camera intrinsics/distortion calibration.
- `temporary-scale-ruler-200mm.svg` — 200 mm line with 10 mm ticks and
  labelled 20 mm intervals for direct pixels-per-millimetre measurement.
- `temporary-tags-B00-B19-1p5mm-modules.svg` — all 20 released `tag36h11`
  patterns at the exact 1.5 mm module/12 mm coded size with one-module quiet
  zones, for decode-margin testing only.
- `targets.json` — physical dimensions and SHA-256 hashes.
- `print-ready/` — US Letter PDF/HTML print package plus its own manifest and
  operator instructions. Physical printing and ruler verification remain
  operator steps; the package itself is not measurement evidence.

Regenerate with:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  tools\cad\generate_camera_targets.py
```

## Print instructions

Print on matte white paper at **100% / Actual Size**. Disable fit-to-page,
shrink-to-fit and borderless scaling. After printing, measure the checkerboard
square pitch and ruler length with calipers/a steel rule; record actual values.
The tag sheet is temporary and must not be glued down or entered as the
permanent commissioned ring map.

## Mounted-camera sequence

1. Mount the OV5647 rigidly facing the bed at its intended working height.
2. Focus on the paper plane, then lock the lens adjustment. Lock exposure and
   white balance under the intended lighting after checking brightness.
3. Capture checksummed raw stills through
   `converter_core.post_print.capture_camera_still`, or collect a bounded
   sequence with `capture_camera_session`. Both perform GET only and record
   timestamp, byte count, pixel dimensions and SHA-256; a session additionally
   writes an atomic manifest and preserves any completed prefix on failure.
4. Capture at least eight checkerboard views covering centre/corners and a
   range of tilts. Keep all images at the same native camera resolution.
   Firmware 0.2.7 reports 800×1280; 0.2.6 reported 800×800.
5. Run `calibrate_camera_from_checkerboards(... pattern_columns=9,
   pattern_rows=6, square_size_mm=<measured pitch>)`. Save the resulting
   `CameraIntrinsics` JSON and inspect RMS reprojection error.
6. Place the ruler in the bed plane at the centre and near the outer fiducial
   radius. Measure pixels between known millimetre marks and record horizontal,
   vertical and corner scale. A 1.5 mm fiducial module must occupy enough real
   pixels for reliable detection under the final lighting/tilt.
7. Place the temporary tag sheet flat in the bed plane at representative inner
   and outer positions. Capture centred and edge views. Decode with the
   optional OpenCV `tag36h11` adapter and record all IDs, corner quality,
   missed detections and repeatability.
8. Test the HMI “Analyze for new mesh” path with a retained still. With the
   permanent ring absent, it must finish as insufficient/invalid registration
   and leave the current compensation profile unchanged.

Do not promote a compensation profile from temporary paper tags. They can
qualify camera focus, decode margin, intrinsics and software plumbing; relative
center/zero repeatability and production candidate learning wait for the ring
secured to the rotating bed.

## Software models

`converter_core.post_print.camera_model` provides:

- versioned `CameraIntrinsics` (`fx`, `fy`, `cx`, `cy`, Brown-Conrady
  `k1/k2/p1/p2/k3`) with canonical SHA-256;
- ideal-to-distorted projection and iterative undistortion;
- planar homography fitting/application and pixel → calibrated-plane mapping;
- optional OpenCV multi-view checkerboard intrinsic calibration.

The numeric model has synthetic round-trip tests. Real values remain TBD until
the mounted checkerboard capture.
