# Lab Note: 2026-12-23 - Protected P116 command and first mounted-camera check

## Objective

With the operator confirming the bed was clear, use the Pi HMI's protected
`Pen Up & Park (G65 P116)` action to remove the toolhead from the camera view,
then inspect whether the newly mounted camera could see the bed-center magnet.

## Configuration

- RPI4-HMI proxy: commissioning macros enabled, runtime controls enabled,
  hardware authority true. No motion supervisor lease was active before the
  command.
- Controller before command: `Connected`, fresh `Idle`, no active job,
  machine position `X=0, Y=0, Z=0`.
- Camera: ESP32-P4 firmware 0.2.7, `ready`, 800×1280 hardware JPEG.
- Operator statement before motion: the bed was clear and the command was
  authorized.

## Procedure and observed motion

The Pi issued one same-origin `POST
/api/sender/controller/commissioning/pen-up-park`. The HTTP client's 10-second
read timeout elapsed, but the sender continued the operation. The command was
not resent.

Subsequent read-only `/api/sender/controller` observations showed the
controller transition through `Home`, transient telemetry loss during motion,
and a return to a fresh `Connected / Idle` state with no active job.

Final reported machine position was:

```text
X = -10 mm
Y = -441 mm
Z = 0
A = 0
```

The work position changed from `(229.838, 193.469)` to
`(219.838, -247.531)` after the homed offset was restored. The coordinates
remained stable on follow-up reads.

## Evidence limits

- The controller's motion and return to Idle are directly observed. The
  toolhead's physical full-retract position was not independently measured
  in this session and awaits operator visual confirmation.
- Sender `commissioningEvidence` stayed all false: `homed`, `registered`,
  `penClear` and `parked` did not latch with timestamps.
- Repository `P116.macro` currently commands `G53 G0 X-10 Y-436`, whereas the
  controller reported `Y=-441`. That five-millimetre difference may reflect
  a newer deployed macro or a controller envelope difference, but it has not
  been reconciled. Therefore this session does not promote the repository
  P116 full-sequence acceptance to verified solely from coordinates.
- The HTTP response text was lost when the client's short read timeout
  expired; the command was continued only once.

## Camera result

Before the park command, the mounted camera returned a 53,461-byte, 800×1280
RGB JPEG with SHA-256
`3bf830f3f01f6ea936f95065a8687952f733350fcf9b6ad595e8ee25faa3a96d`.
After the controller returned Idle, a fresh request returned 53,361 bytes
with SHA-256
`5cb4e58794b4a7eb980717ce4a82bb6f34b0068e0225ff8104c63658d2c8d8aa`.
The camera status frame counter advanced from 325 to 327, proving these were
newly encoded responses.

The two images show the same ceiling/workshop scene. Mean absolute RGB
differences were only `(1.963, 1.370, 2.112)` 8-bit levels, consistent with
compression/noise changes rather than camera or bed motion. The post-park
image contains no visible bed centre, magnet or bed surface.

## Decision and next action

1. The operator should visually confirm whether the toolhead is fully
   retracted and physically off the bed. Do not repeat P116 merely to obtain a
   response; the machine already moved and returned Idle.
2. Physically reorient the camera so its lens faces the bed. The current
   stream is fresh but still points at the same overhead scene that preceded
   mounting.
3. Once downward-facing, capture first at 800×1280 and inspect for bed-center
   magnet, bed edges and west fiducials before any further motion or
   calibration.
4. Separately reconcile the deployed P116 revision/target and the passive
   commissioning-evidence parser before treating P116 as fully verified.
