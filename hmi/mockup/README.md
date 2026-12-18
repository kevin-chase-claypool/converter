# Parallel HMI Mockup

This directory is a maintained, local-only UI mockup for evaluating HMI
workflow and layout changes without deploying to RPI4-HMI or touching the
sender. It is intentionally independent from production `hmi/app.js`.

## Run

```powershell
python hmi\mockup\serve_mockup.py
```

Open:

```text
http://127.0.0.1:8877/index.html?variant=A
```

The docked prototype toolbar above the device switches between three
structurally different variants and selects reusable mock scenarios:

- `A` — Coverflow Carousel
- `B` — Filmstrip + Command Dock
- `C` — Rolodex Folder Stack

The default `compare` scenario places one individual G-code and one CMYK
package in the same newest-first **Packages / Run** list. Each row displays a
large completion percentage and its upload date/time so the two program types
can be compared. The **All** tab retains the newest 10 uploads and deletes
older entries from mock state; **Active print** includes a package once any
channel has started and a single G-code only while it is running or held. The
`retention` scenario loads 12 fixtures so the oldest two can be seen being
removed at startup. In the ETA panel, percentage complete is the largest
metric, followed by remaining time, projected finish, and moving rate.

Use the left/right arrow keys to cycle variants. The nested flow is clickable:
Home → Packages / Run explorer → single program or package carousel → selected
channel controls. Every non-Home screen has a top-left back button.

The mockup has no persistence, hardware connection, or sender access. Start,
Hold/Resume, Stop, and **Finish active** only mutate in-memory
mock state so the layout can be exercised through active, held, stopped, and
completed states. The toolbar's finish control is enabled only while the mock
program is running.

## Covered HMI surfaces

The mockup mirrors the implemented HMI feature set inside the revised
navigation:

- **Persistent status lower dock** — remains anchored below the scrolling page
  on every screen. Shows `---` when no G-code is loaded, a single G-code name,
  or a package name plus its loaded Y/C/M/K program and filename. Also shows
  controller/pen/home health, X/Y/A position, reported feed rate, feed
  override, and the only Start, Hold/Resume, and Stop controls.
- **Home** — active print or next-queued-work summary, including active single
  G-codes, and five destinations: Packages / Run, Jog, Tools, Inspect, System.
- **Packages / Run** — newest-first mixed list of single G-codes and packages,
  upload date and time on every row, **All** with rolling 10-item retention,
  **Active print**, single-program detail, active-package carousel, explicit
  ink progression, preflight checklist, and per-individual-G-code ETA.
- **Jog** — Pen XY and Rotary A selection, increments, simulated direction pad,
  enforced lockout during active print/inspection, and protected-macro link.
  Pen increments are 0.01/0.1/1/10; rotary uses 0.1/1/10. Persistent
  coordinates are X/Y/A only; Z/B axes are intentionally absent.
- **Persistent run controls** — Start acts on the loaded G-code only; **Hold**
  becomes **Resume** while held; **Stop** requires confirmation and explains
  that the job cannot resume. Feed override uses controller-compatible
  −10/+10/100% actions and updates the reported feed rate.
- **Tools** — Optical registration, fiducial diagnostics, fixed camera
  inspection preview/last still/overlay, protected G65 P113/G65 P116 actions
  with confirmation and prerequisites, and X/Y/A coordinate references.
- **Inspect** — state-driven: displays a waiting state until a verified print
  completes, then exposes the scan and post-print workflow.
- **System** — connection health with current Wi-Fi/Ethernet connectivity and
  addresses, brightness presets, touch-resume splash and screen-off ordering
  rules, computed inactivity summary, Pi power lockout while work is active,
  and controller/sender diagnostics.
- **System → Controller diagnostics** — mock evidence modeled on ioSender and
  grblHAL capabilities: supervisor ownership, controller state, firmware/board,
  WPos/MPos, requested/reported feed override, reported feed, buffers, Pn
  inputs, X/Y homed state, soft limits, pen clearance, alarms, guarded
  recovery, retention integrity, and support-bundle export.
- **System → Wi-Fi & Networks** — simulated scan, saved/open/secured network
  selection, high-contrast on-screen password keyboard with 48 px keys and
  larger 17–18 px bold key labels, ABC/?123 layers, one-shot Shift and Caps,
  connect/disconnect/reconnect, success and failed-connection rollback.
  `LabFallback` intentionally fails and restores the previous Wi-Fi
  connection.

Every non-Home page has a top-left back button and follows the route stack.
Start/Hold/Stop and X/Y/A appear only once, in the persistent status lower
dock; package and single pages retain details, preflight, and per-G-code ETA.
Connection health is the current-address summary; Wi-Fi & Networks is the
mutation flow and does not duplicate it.

## Individual G-code ETA

ETA is deliberately scoped to one running G-code program:

- a single-file job shows its own ETA;
- a package shows ETA only for the currently selected/running Y, C, M, or K
  program;
- there is no package-level ETA or sum across remaining channels.

Start a single program or eligible package channel to animate percent complete,
time remaining, projected finish, executed blocks, and the rolling 30-second
moving-average rate. The rate is the moving slope of completed blocks over
active elapsed time; the Run list shows the same percentage and current
G-code's time-left. The simulated block rate varies over time so the moving
average can be evaluated. Hold freezes the estimate, Resume continues it,
and advancing to another channel resets the estimator for that new individual
G-code.
