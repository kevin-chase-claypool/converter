# Lab Note: 2026-12-28 - Desktop Machine camera 10× digital zoom

## Objective

Verify the added 10× centered monitoring zoom on the deployed embedded
Machine camera MJPEG card.

## Configuration

- Page: `http://127.0.0.1:8766/desktop/?embed=monitor&verify=digital-zoom-10x`.
- Headless Chromium `156.0.8078.79`, viewport `1424x1005`.
- Natural MJPEG preview: `960x760`.
- Installed hashes: CSS
  `3d4d496729b1b4b0c1695fa4d013daa5db6cfda15cce6231d4e6c89a65fd5dd4`,
  JS `f5a326db05e77b51f094107c0d27ac1f20f28227f2f6f82781a07318279a3ab7`,
  index `ebb3c5442ba0017b94f8ecc44f4397165c05823f704911462388b7990bb2c9ad`.

## Procedure and results

After atomic static deployment and smoke test, Chromium CDP found buttons:

```text
["1×","2×","4×","10×"]
```

Clicking `[data-camera-zoom="10"]` produced:

```json
{
  "class": "camera-feed camera-zoom-10",
  "transform": "matrix(10, 0, 0, 10, -643, -441.75)",
  "naturalWidth": 960,
  "naturalHeight": 760,
  "pressed": "true"
}
```

## Interpretation and limits

10× is live and presentation-only. It adds no upstream request, Pi compute or
bandwidth and does not affect metrology frames. The 960×760 preview becomes
very pixelated at this scale and supports only coarse focus/framing, not fine
text or measurement. Zoom is centered without pan.

## Decision and next action

Keep 10× available as the maximum monitoring preset. Add pan only if an
off-center diagnostic target needs enlargement.
