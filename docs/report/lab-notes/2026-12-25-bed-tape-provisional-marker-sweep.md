# Provisional bed tape A–D marker sweep

- Date: 2026-12-25
- Test ID: CAM-TAPE-A-D-01
- Setup: fixed west-side OV5647, ESP32-P4 firmware 0.2.10, RPI4 Sender
  `846d121f-dirty-20261225002742`, P100/P113 registered frame, bed clear,
  four handwritten tape symbols A–D, fiducial ring not installed
- Authority: operator confirmed bed clear/homed and authorized bed rotation;
  recognition/registration evidence only, no G-code or mesh change

## Procedure and outcome

The Sender's authenticated normal-job path was used for bounded rotary-only
reconnaissance. Relative `G91` movement succeeded physically but was rejected
as registration-preserving and invalidated evidence; it was not used for the
final sweep. After a full supervised `G65 P113` restored the registered frame,
all sweep steps used absolute work-A targets, allowed G54/G1 commands, the
pen-clear/P115 footer, a G53 micro-park at current XY and M2. Every final job
reported `Completed`; the controller returned Idle after each step and
`homed`, `registered`, `penClear` and `parked` evidence stayed true.

Twelve absolute steps at nominal 30° increments covered 0–360° bed
orientation. Initial single stills located tape geometry but were too noisy
for dependable handwriting classification. Four positions were revisited and
sixteen stopped frames were captured at each. Averaging reduced sensor noise;
denoise plus local contrast enhancement made labels legible:

| View | Label | Observed work-A motor deg | Observed machine-A motor deg |
|---:|---|---:|---:|
| 30° | D | 360.790 | 22185.248 |
| 120° | C | 1443.940 | 23268.398 |
| 210° | B | 2526.866 | 24351.324 |
| 300° | A | 3609.793 | 25434.251 |

Nominal target motor degrees were 360.887, 1443.881, 2526.875 and 3609.869.
Controller-reported differences were −0.097, +0.059, −0.009 and −0.076
motor-degrees. These are telemetry comparisons only; no camera-metrology
angular accuracy is claimed.

The bed was returned with an absolute G1 move at F7200 to work A4331.819
(360°≡0° physical orientation). Final controller state was Idle at machine
`X-230.150 Y-193.488 A26156.277`; all four evidence flags were true after the
return job. No pen was installed and XY stayed at the registered center.

## Evidence and limits

- Averaged recognized composite:
  `docs/research/assets/2026-12-25-bed-tape-symbol-sweep.png`.
- Raw 30° sweep, sixteen-frame revisit bursts, averaged frames and per-step
  metadata were captured under the operator's temporary marker-recon folder;
  raw files are not committed.
- The tape symbols are a provisional session-local frame only. No relationship
  to the absent permanent B00–B19 ring, no absolute Theta accuracy, no paper
  registration and no compensation-candidate eligibility is established.
- The single-frame camera is too noisy for reliable handwritten OCR; temporal
  averaging at settled poses is required. Printed coded fiducials remain the
  production direction.

See [provisional reconciliation design](../../research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md).
