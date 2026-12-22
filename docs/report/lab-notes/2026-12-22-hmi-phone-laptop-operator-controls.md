# Lab Note: 2026-12-22 - Phone and laptop HMI operator controls

## Objective

Enable feed override and Start/Pause/Resume/Stop from the phone/touch HMI and
the laptop `/desktop/` HMI without exposing tokens, arbitrary commands, or
persistent controller settings to browser JavaScript.

## Configuration

- Pi Sender: `grblhal-telnet`, hardware authority enabled, controller
  Connected/fresh Idle, no active job or owner lease before deployment.
- HMI release: `529b73ac-dirty-20261222133931`.
- Archive SHA-256:
  `f7068673c1a3f6050cfc510642f564cb718d92111e389a2feea69932ab629feb`.
- Rollback release: `097e7618-dirty-20261222004744`.
- HMI unit adds `--allow-runtime-controls`.

## Procedure and evidence

1. Collect the HMI Python suite and both dependency-free browser smoke suites.
2. Run `bash -n` on the HMI installer and deploy through the atomic Pi HMI OTA.
3. Verify the active release, all six HMI/sender services, runtime policy, and
   effective service command line over SSH.
4. Open the live desktop and touch pages through an authenticated SSH local
   forward to Pi loopback `127.0.0.1:8766`; the Windows Tailscale client was
   in `NoState` during review, so the tunnel reached the same deployed pages
   without changing the Pi.
5. Inspect rendered controls in an authenticated Chromium browser and verify
   all actions are disabled for a Completed job with no active or startable
   job.

## Results

- HMI Python: **68/68 passed**.
- `node --check`, touch smoke, and desktop smoke passed.
- Live release:
  `/home/rpi/xytheta-hmi-releases/529b73ac-dirty-20261222133931`.
- Active services: HMI web, settings, camera, display power, battery guard,
  Sender.
- `/api/sender/runtime-policy` returned
  `{"runtimeControlsEnabled":true}`.
- Effective HMI command includes `--allow-runtime-controls`.
- Laptop Overview showed the `Operator controls` badge and a visible feed
  deck (−10, slider, +10, 100%) plus Start, Pause, and Stop. The latest job was
  Completed, so feed and motion actions were correctly disabled.
- Phone/touch view showed header `RUNTIME CONTROL` and the persistent bottom
  transport deck with feed controls and Start/Pause/Stop. Controls were
  disabled because no startable or active job existed.

## Interpretation

The deployed browser surfaces and Pi proxy now support the requested operator
controls. No live motion command was sent during this UI deployment because
there was no active job and the latest job was Completed.

## Decisions and next action

Use the first suitable uploaded/Idle job to verify an HMI-originated Start
confirmation, then exercise feed override, Pause/Resume, and confirmation Stop
while observing the controller. The Sender remains the authority and the
physical E-stop remains independent.
