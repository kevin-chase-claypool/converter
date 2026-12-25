# Provisional A-D tape fine rotation sweep

- Date: 2026-12-25
- Test: provisional marker rotation/direction reconnaissance (not a formal
  E-series test)
- Result: passed data capture; recognition accepted 20/31 views with zero
  accepted label conflicts; ring and repeatability gates remain open
- Change: `WSW-20261225-001`
- Research:
  [`../../research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md`](../../research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md)

## Configuration

- Fixed west-side OV5647 camera, ESP32-P4 camera firmware 0.2.10, current
  lighting restored, rotating bed, pen clear.
- Four handwritten blue-painter's-tape labels A-D from the coarse
  reconnaissance; **no fiducial ring installed**.
- Controller started homed/registered at the P100-established G54 frame.
  XY stayed micro-parked at machine `X=-230.150 Y=-193.488`.
- Motor conversion used `360.998 / 30.0` motor degrees per physical bed degree;
  absolute work-A target was `-0.111 + physical_bed_deg * ratio`.
- All rotation jobs used the authenticated Sender normal-job path. Each job
  used absolute G54 `G1 A...`, `M5`, the P115 clear checks, `M65/M64 P0`,
  current-XY `G53 G1` micro-park and `M2`; no relative G91 motion was used.

## Sweep

The forward pass visited:

- D: physical 370, 380, 390, 400 degrees;
- C: 460, 470, 480, 490;
- B: 550, 560, 570, 580;
- A: 640, 650, 660, 670.

The reverse pass visited A 660, 650, 640; B 580, 570, 560, 550; C 490, 480,
470, 460; and D 400, 390, 380, 370. Each measurement job captured eight stills
after the controller reported `Completed` and returned `Idle`.

All 31 measurement jobs completed, with 248 distinct frame SHA-256 values and
`homed/registered/penClear/parked` true after every step. The script then ran
the return job; it ended at work-A `4331.8189999999995` motor degrees (physical
360 equivalent), controller `Idle`, with all four evidence flags still true.
The Sender owner lease released with HTTP 204.

The complete measurement manifest, including controller positions, evidence
timestamps and every raw frame hash, is
[`../../research/assets/2026-12-25-bed-tape-fine-observations.json`](../../research/assets/2026-12-25-bed-tape-fine-observations.json)
(SHA-256
`512719bdb92f8c0862d6204e11a5331c3de36cb9c5e26e97adae91e4a3563360`).
Raw JPEGs and the four coarse averaged exemplars remain in the operator's
temporary reconnaissance directories; the committed session retains hashes
and derived geometry.

## Recognition result

Each burst was rotated 90 degrees CCW, averaged, LAB-CLAHE enhanced (clip 4,
8x8 grid), segmented by blue-tape chroma, rectified and classified against the
four coarse averaged A-D exemplars. Transform search covered 5-degree steps,
`-180..175`, and scales 0.65 through 1.35. Acceptance required confidence at
least 0.45 and margin at least 0.12.

- Accepted: **20/31** — ten forward and ten reverse views.
- Accepted confidence range: 0.569-0.928; minimum margin 0.121.
- Accepted label conflicts with the operator-provisioned symbol: **0**.
- Rejected: 11 views at visibility extremes; no label was forced.
- Matched label/nominal-angle forward-reverse pairs: **10**.

The visual evidence is
[`../../research/assets/2026-12-25-bed-tape-fine-contact-sheet.png`](../../research/assets/2026-12-25-bed-tape-fine-contact-sheet.png).
The guarded observation records are
[`../../research/assets/2026-12-25-bed-tape-fine-session.json`](../../research/assets/2026-12-25-bed-tape-fine-session.json)
and the full metrics are
[`../../research/assets/2026-12-25-bed-tape-fine-report.json`](../../research/assets/2026-12-25-bed-tape-fine-report.json).

## Measurements

For the 20 accepted observations, controller work-A converted to bed degrees
against the nominal target gave:

- mean residual `-0.007467` degree;
- RMS residual `0.008942` degree;
- maximum absolute residual `0.016621` degree.

These are open-loop controller coordinates at the nominal mechanical ratio;
they are not independent optical angular accuracy.

At the ten matched poses, reverse minus forward image observation gave:

- mean tape-centre distance `3.001` px;
- maximum centre distance `5.760` px (D at nominal 10 degrees);
- mean absolute apparent tape-orientation change `0.256` degree;
- maximum absolute orientation change `0.731` degree;
- positive X and positive Y reverse-minus-forward displacement in all ten
  pairs (X `+0.617..+5.416` px, Y `+0.260..+3.262` px).

Controller work-A was equal in both directions at every matched pose, so its
reverse-minus-forward difference was zero. That coordinate-equality result
does not measure mechanical backlash. The consistent image-space direction
difference is a useful provisional signal, but one pair cannot separate
mechanical play, bed pose, centroid/rectification bias, illumination drift or
frame noise.

There was one visit per direction at each accepted pose. No same-direction
repeat count exists, so true repeatability is unmeasured. The accepted views
cover only 10-20 degree nominal arcs per label; algebraic circle centres and
radii in the rotation report are poorly constrained short-arc diagnostics,
not physical orbit calibration.

## Analysis commands

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" `
  tools\provisional_tape_session.py `
  --observations "$env:TEMP\xytheta-marker-fine\observations.json" `
  --frames-dir "$env:TEMP\xytheta-marker-fine" `
  --exemplar-dir "$env:TEMP\xytheta-marker-recon" `
  --session-json docs\research\assets\2026-12-25-bed-tape-fine-session.json `
  --report-json docs\research\assets\2026-12-25-bed-tape-fine-report.json `
  --contact-sheet docs\research\assets\2026-12-25-bed-tape-fine-contact-sheet.png

& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest `
  software.tests.test_provisional_markers `
  software.tests.test_provisional_rotation -v

& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" -m unittest `
  tools.tests.test_provisional_tape_vision `
  tools.tests.test_provisional_tape_session -v
```

## Outcome and limits

This completes the provisional recognition/session/rotation slice and supplies
real bench evidence for the roadmap toward G-code-versus-drawing
reconciliation. It does **not** establish angle to the absent B00-B19
fiducial ring, paper registration, an absolute Theta-zero, `c_old + delta`,
mesh eligibility or G-code changes. The next evidence needed is repeated
same-direction visits at a smaller accepted pose set plus the ring handoff.
