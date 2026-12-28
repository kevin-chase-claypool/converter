# Lab Note: 2026-12-28 - IMX477 CCW90 roll, safe height and final focus

## Objective

Capture the true stationary frame at the closest safe final height after the
CCW90 roll, then refocus the manual lens there without further lowering.

## Configuration

- Camera: Arducam B0271 IMX477, firmware `0.2.29`, HMIRROR/VFLIP disabled.
- Physical mount: camera rolled CCW90 and lowered until the next step could
  let the moving pen strike it.
- Output: `1920x1520` upright unmirrored landscape JPEG quality 80.

## Procedure and commands

```bash
sudo -n systemctl restart xytheta-camera.service
curl -fsS --max-time 20 -H 'Cache-Control: no-cache, no-store, max-age=0' \
  -o /tmp/imx477-focus-after-back.jpg \
  "http://10.10.10.3/camera/frame.jpg?nocache=$(date +%s%N)-$RANDOM"
wc -c /tmp/imx477-focus-after-back.jpg
sha256sum /tmp/imx477-focus-after-back.jpg
```

1. Restart the Pi adapter to clear stale imagery; move gantry and camera/ring
   until stationary.
2. Inspect cache-busted direct ESP32 frames.
3. Pull focus fully back as a diagnostic extreme.
4. Turn the lens toward close focus in larger steps, then capture stationary.

## Results

The final-height defocused baseline was `254,641` bytes, SHA-256
`4ad43e4781706eb02e2e8337048951a21b61dcb17bfe1237825fd6030c73e1da`.
Pulling focus fully back made the sheet an almost featureless smear.

Turning toward close focus produced a sharp stationary frame: `368,831`
bytes, SHA-256
`ab99d468b1acdbd2d9492367e58fe339ae7f9780f7d9a473c7675a9cfb6d6a0c`.
The headline and small body text were clearly readable, and the center magnet
was cleanly resolved.

Fixed ROI comparison at the frozen height:

```text
metric                     defocused   focused
headline normalized score  0.150       0.624
headline gradient p99      8.0         72.01
body gradient p99          6.0         64.66
body Laplacian variance    3.77        612.8
```

The white sheet remained bright under bed-dominated auto-exposure, but focus
was no longer limiting. HMI live checks earlier in the sequence reported
preview `960x760`, identity rotation/no reflection, transform
`matrix(1,0,0,1,-643,-441.75)`.

## Difficulties and corrective actions

- Stale Pi-adapter frames made the pre-final height appear current. Restarting
  the adapter, using unique no-store requests and moving the gantry clear
  exposed the real final frame.
- The far-focus extreme worsened blur. Opposite-direction travel toward close
  focus restored sharpness.
- The installed lens is manual; no software focus exists.

## Interpretation

The orientation, pen-safe minimum height and focus at that height are settled.
No further lowering is safe or necessary.

## Decisions and next action

Freeze the height, mark/lock the focus ring and record perpendicular
lens-to-bed distance. Use medium-gray or dimmer targets for lower-contrast
optical calibration, then proceed to checkerboard intrinsics.
