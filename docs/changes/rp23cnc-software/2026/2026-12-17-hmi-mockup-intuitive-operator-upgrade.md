---
id: RPSW-20261217-005
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/mockup/index.html
  - hmi/mockup/app.js
  - hmi/mockup/mockup.css
  - hmi/mockup/README.md
tags:
  - raspberry-pi
  - hmi
  - mockup
  - ux
  - iosender
  - grblhal
  - diagnostics
  - safety
  - accessibility
related:
  - RPSW-20261217-004
---

# Make the HMI mockup operator workflow intentionally intuitive

## Summary

The parallel HMI mockup received a full operator-experience pass based on a
three-way UX, ioSender, and grblHAL/RP23CNC review. The pass adds a persistent
machine-status strip, a controller/sender diagnostics screen, state-aware
Home/Inspect/Jog behavior, explicit package progression and start preflight,
functional feed override, safer run controls, confirmed protected macros, and
a complete case-sensitive Wi-Fi keyboard. The mockup toolbar now sits outside
the simulated device instead of covering its bottom controls.

## Reason

The owner requested a swarm-driven review to make the mockup ultra-intuitive
and to consider useful HMI features grounded in the available ioSender and
grblHAL capabilities.

The review found concrete usability and safety gaps: Stop executed immediately
without confirmation, Jog displayed lockout copy without actually locking the
pad, Home ignored active single G-codes, feed override was decorative, the
Inspect page claimed readiness without a completed print, the Wi-Fi keyboard
could not enter uppercase or symbol characters, and the floating prototype
toolbar covered lower HMI content.

## Implementation

### Operator state and navigation

- Added a persistent status strip below the X/Y/A DRO showing controller
  state, pen-clear/cycling state, X/Y home plus G54 readiness, and a details
  affordance that opens controller diagnostics from every screen.
- Home now prioritizes an active package or active single G-code over queued
  packages, labels blocked/stopped work as needing attention, and displays
  explicit progress.
- Added the **Controller & sender** diagnostics child screen under System.
  It models single-authority ownership, controller state, firmware/board,
  WPos/MPos, requested/reported feed override, reported feed rate, planner/RX
  buffers, Pn inputs, X/Y homed bits, soft limits, pen clearance, alarms,
  recovery boundaries, retention integrity, and redacted support export.
- Added `mm` units to the X/Y DRO and contextual package titles (`Package`
  versus `Active package`).
- Docked the prototype switcher above the HMI shell and enabled **Finish
  active** only while a running job screen is open.

### Run controls and safety

- Added a per-channel/single preflight panel showing controller freshness and
  Idle state, HMI control lease, G54, pen clearance, profile, hash integrity,
  queue order, job/channel state, and CMYK ink order.
- Added explicit **Feed hold** / **Resume** semantics and changed Stop to
  **Stop & reset**, which opens a confirmation dialog explaining terminal
  consequences and the separate physical E-stop circuit.
- Added functional controller-compatible feed override controls (`−10`, `+10`,
  and `100%`) that mutate mock requested/reported state and reset on a new
  Start or Stop.
- Added visible package sequencing such as `2 of 4 inks complete · Next:
  Magenta (M)` and changed future channels to **Waiting**.
- Added controller readiness derivation from active runtimes so Run/Hold/Idle,
  reported feed, pen-cycle indication, and the status strip update together.

### Jog, inspection, and protected operations

- Enforced Jog locking in both the rendered controls and `applyJog()` when an
  active print, inspection, alarm, stale status, or missing home/frame would
  make motion unsafe.
- Added 0.01 mm precision Pen XY jogging and kept rotary A on 0.1/1/10 degree
  increments.
- Made Inspect state-driven: it shows "No completed print yet" until a mock
  job reaches verified completion and safe park, then exposes the scan
  workflow.
- Added preconditions and a confirmation sheet to protected **Home + Register
  (G65 P113)** and **Pen Up + Park (G65 P116)** operations. P116 remains
  labelled as pending its supervised first clean full-motion run.
- Locked Raspberry Pi restart/power-off while a print is active or the
  controller is non-Idle.

### Keyboard, touch, and accessibility

- Added ABC and `?123` Wi-Fi keyboard layers, one-shot Shift, and Caps Lock.
  Keys now enter the actual character displayed, including uppercase and
  punctuation, while preserving 48 px targets and high contrast.
- Raised primary filter, choice, action, and password controls to 48 px minimum
  height and widened the ledger date column.
- Removed `aria-live` from the rerendered app root, added `:focus-visible`
  outlines, and added left/right keyboard behavior for filter tabs.
- Replaced developer-oriented operational copy with task/state language while
  retaining one clear mock/simulation identity.

### Evidence used for new feature modeling

- ioSender 2.0.48 source evidence: rich controller status, job lifecycle,
  overrides, jog, configured P113/P116 macros, G-code preview, supervisor
  safety gates, owner lease, SSE/stale status, and diagnostics/storage.
- `docs/integration/SENDER_SUPERVISOR_API.md`: single-authority job and
  monitor contracts, fail-closed production safety, recovery sequence, and
  read-only controller probe.
- grblHAL/RP23CNC evidence: `Idle`/`Run`/`Hold`, MPos/WPos, `Bf`, `FS`, `Pn`,
  `Ov`, `H` status fields; `$39=1`, `$20=1`, `$40=1`; `$J=` jogging;
  configured 0.01/0.1/1/10 mm increments; P113/P115/P116 macro contracts;
  M3/M5 pen semantics; physical E-stop/ALARM:10 recovery; X/Y/A units and G54.

The mockup models these capabilities with local fixtures only. It does not
open a controller socket, invoke ioSender, or create a second motion authority.

## Verification

- `node --check hmi/mockup/app.js`,
  `node --check hmi/mockup/scenarios.js`, and `git diff --check` passed.
- Headless Chromium at 720×1280 and desktop width 1024 verified:
  - the prototype toolbar no longer overlaps the HMI at either width;
  - the persistent strip reports `Idle / Clear / Homed · G54` on the default
    Home screen;
  - default Home prioritizes the active CMYK package, and an active single
    G-code becomes the Home summary when that job runs;
  - package preflight reports 9/9 checks and `Next: Magenta (M)`;
  - Start changes controller state to Run and enables Feed hold, Stop, feed
    override, and Finish channel;
  - +10 updates requested override to 110%, Feed hold changes state to Hold
    and button text to Resume, Resume returns to Run, and disabling Finish
    while Held was verified;
  - Stop opens a confirmation dialog; Cancel preserves Run, while confirmation
    returns Idle/Clear and resets override to 100%;
  - Jog has all four direction buttons disabled while the default active
    package exists, but enabled with 0.01/0.1/1/10 increments in the idle
    single scenario;
  - Inspect shows the waiting state before completion and unlocks after a
    completed print;
  - controller diagnostics shows all expected panels/chips with no horizontal
    overflow;
  - the Wi-Fi keyboard entered `Q!` across Shift and `?123`, measured 56×48 px
    keys and a 48 px Show/Hide control, and rendered without horizontal
    overflow;
  - variants A, B, and C render the package preflight and controls without
    horizontal overflow.
- Repository documentation index write/check commands passed.

## Struggles and rejected approaches

- Keeping Stop as an immediate action was rejected because it is terminal and
  can be selected accidentally on a touchscreen.
- Treating every non-completed row as "active" was rejected; uploaded/Ready
  single files remain under All until they actually start.
- Direct raw controller controls (console, `$H`, `$X`, reset/unlock, WCS edits,
  arbitrary macros, spindle override, SD browsing) were rejected because the
  HMI is a supervised operator surface, not a second controller authority.
- Keeping the switcher as a fixed overlay was rejected after it visibly
  covered lower controls at the target portrait size.

## Risks and follow-up

- All diagnostics, preflight, macro, controller, and sender state remain
  in-memory mock data. Production must bind them to the single sender
  supervisor and stale-status/reconnect rules before enabling mutation.
- P116's first clean full-motion run and several physical safety acceptance
  tests remain pending. The HMI must continue showing commissioning status
  rather than claiming success.
- A production retention policy still needs to decide whether an active or
  recovering job may be evicted and must atomically delete stored files and
  metadata.
- The 720×1280 layout now scrolls by a small amount on the detailed package
  and System pages; physical-panel finger testing should confirm target sizes
  and scroll reach.
- `hmi/mockup/app.js` remains a single browser script and grew substantially
  with diagnostics, preflight, dialog, and keyboard state. Split controller
  status, run controls, diagnostics, and Wi-Fi UI into focused modules before
  the next major mockup feature.

## Files

- `hmi/mockup/index.html`: docked switcher order, disabled-by-default finish
  control, and removal of root-wide `aria-live`.
- `hmi/mockup/app.js`: controller state, diagnostics, preflight, run controls,
  confirmed dialogs, Jog/Inspect gating, keyboard layers, and navigation.
- `hmi/mockup/mockup.css`: status strip, preflight, dialog, diagnostics chips,
  keyboard toolbar, focus/touch baselines, and responsive layout.
- `hmi/mockup/README.md`: current mockup surfaces and interaction semantics.
