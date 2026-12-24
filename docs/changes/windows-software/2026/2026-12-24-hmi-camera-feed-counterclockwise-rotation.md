---
id: WSW-20261224-001
date: 2026-12-24
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/desktop/desktop.css
  - hmi/desktop/index.html
  - hmi/tests/desktop_smoke.cjs
tags:
  - hmi
  - desktop
  - camera
  - mjpeg
  - orientation
  - rotation
  - css
  - converter-v2
  - embedded-hmi
related:
  - WSW-20261222-028
  - WSW-20261222-013
---

# Rotate the desktop machine camera feed counter-clockwise

## Summary

The `/desktop/` **Machine camera** card now presents the stationary camera's
portrait 800×1280 image rotated 90° counter-clockwise, so the bed appears
landscape to the operator. This covers the live MJPEG preview and the last
still in the laptop console and in Converter V2's embedded read-only Device
monitor. The full camera frame is preserved and sized to fill the stage height;
the remaining horizontal space is narrow black side bars.

## Reason

The mounted sensor delivers portrait frames while the operator's Device
machine-camera card is a wide landscape stage. The sideways image was awkward
to monitor, and the operator requested a 90° counter-clockwise turn for this
view. A plain rotation of the existing full-width/full-height image left the
landscape picture at only about 56% of the stage width, so the sizing had to
change with the orientation.

## Implementation

- `hmi/desktop/desktop.css` makes `.camera-stage` a size query container and
  gives its `.camera-feed` the transform
  `translate(-50%, -50%) rotate(-90deg)`. A negative CSS angle is
  counter-clockwise.
- The feed is centered absolutely with `width: 100cqh`, `height: auto`, and
  `max-width: none`. The 800×1280 portrait box therefore has the stage's
  content height as its width; after rotation it fills the stage height and
  keeps the whole field of view. The desktop selector is
  `.camera-stage .camera-feed` so it outranks the later-loaded shared theme's
  `.camera-feed` width/height rule.
- Both camera modes in `hmi/desktop/desktop.js` use the same `.camera-feed`
  class, so live MJPEG and last still rotate together. The rule is scoped to
  the desktop stage; the separate touch HMI camera presentation is unchanged.
- `hmi/desktop/index.html` advances the desktop stylesheet cache key to
  `20261224-camera-rotation-landscape` so an embedded WebView cannot keep the
  previous unrotated or undersized rule.
- This is presentation only. `/api/camera/stream`, `/api/camera/still`, the
  ESP32-P4 source, and saved frames retain their native portrait geometry for
  any future registration or metrology work.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed. The smoke test now asserts the
  stage query container, the `100cqh` feed sizing, and the counter-clockwise
  transform.
- Static files were installed to `/home/rpi/xytheta-hmi/desktop/` as
  `root:root 0644`; no service restart was required. Installed SHA-256:
  `desktop.css`
  `e241048747feb63dad350e294c557fa80d812fff630d15932f9e7e2ec04ba13f`,
  `index.html`
  `463c6044ce6e2b2d7eea44e3caec8119a2b7de05d8a383e2af66e5a8bff8b3a5`.
  These match the committed worktree files.
- A live headless-Chromium render of
  `https://rpi4-hmi.tail9c7564.ts.net/desktop/?embed=monitor&verify=landscape`
  requested the new stylesheet key, reported `Live MJPEG · Streaming` with
  natural size 800×1280, and showed computed transform
  `matrix(0, -1, 1, 0, ...)`, i.e. −90° counter-clockwise.
- At a 1424×1005 browser viewport the stage measured 1288×724.5 px and the
  rotated feed measured 1156×722.5 px, centered with zero horizontal or
  vertical offset: 89.8% of the stage width and 99.7% of its height. Visual
  inspection confirmed an upright landscape feed with full framing and one
  narrow black bar on each side.
- Deployment backups: the original untransformed desktop files remain in
  `/var/backups/xytheta-hmi-camera-rotation-20261224T211548Z/`; the final
  pre-install files are in
  `/var/backups/xytheta-hmi-camera-rotation-landscape-20261224T212019Z/`.
  No motion or camera setting was changed.

## Struggles and rejected approaches

- Rotating the original `width: 100%; height: 100%` image in place produced a
  correctly turned but small 731.5×458.4 px picture inside the 1304×733.5 px
  stage. Centering and sizing with stage-relative query units removed that
  shrink.
- The first sizing attempt used a one-class desktop `.camera-feed` rule. The
  later-loaded shared theme rule of equal specificity overrode its width and
  height, which the live computed-style probe and screenshot exposed. Raising
  the desktop selector specificity fixed it and was re-verified live.
- Cropping or zooming the landscape frame to fill the 16:9 stage was rejected.
  The camera view is used to watch the bed and artwork; preserving the entire
  frame matters more than removing the narrow side bars.

## Risks and follow-up

- The rotation is a UI presentation and is not encoded in the camera service
  or image files. Any future fiducial detection, overlay, or calibration that
  displays camera pixels must apply this same orientation explicitly or map
  through the documented portrait frame coordinates.
- An already-open embedded monitor keeps its previously loaded stylesheet
  until the Device monitor is reloaded or reopened. The new cache key ensures
  that reload fetches the final rule.
- The camera-specific aspect ratio is the current 800×1280 portrait stream. If
  the sensor resolution or mounting orientation changes, the rotation angle
  and sizing rule should be revisited together.

## Files

- `hmi/desktop/desktop.css`: stage query container, rotated feed transform, and
  specific sizing override.
- `hmi/desktop/index.html`: desktop stylesheet cache key for the orientation
  change.
- `hmi/tests/desktop_smoke.cjs`: source regression checks for rotation and
  stage-relative sizing.
- `hmi/README.md`: current-state desktop camera behavior.
- `docs/project/ENGINEERING_LOG.md`: deployment and live-layout evidence.
