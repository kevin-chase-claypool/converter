---
id: RPSW-20261217-006
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/mockup/app.js
  - hmi/mockup/mockup.css
  - hmi/mockup/README.md
tags:
  - raspberry-pi
  - hmi
  - mockup
  - coverflow
  - status-dock
  - loaded-gcode
  - transport
  - feed-rate
related:
  - RPSW-20261217-005
---

# Consolidate the HMI mockup into a persistent status lower dock

## Summary

The mockup keeps the **A — Coverflow Carousel** package concept and removes
the separate top coordinate row, machine-status strip, and repeated in-page
transport controls. A single persistent lower dock now stays anchored below
the scrolling page on every route and contains:

- the loaded G-code identity, or `---` when nothing is loaded;
- package name plus loaded Y/C/M/K channel and selected G-code filename;
- controller, pen-clearance, and X/Y home/G54 health;
- live X, Y, and A position cells;
- reported feed rate and feed override;
- feed override actions and the only Start, Hold/Resume, and Stop controls.

Package and single-program pages now keep only their details, preflight
readiness, progress, and per-individual-G-code ETA.

## Reason

The owner asked what a persistent status lower third would look like while
keeping the A carousel, and requested removal of redundant controls. The
desired model is:

- X/Y/A, feed, Start, Hold, and Stop stay persistent;
- a loaded-program area shows either `---` or the active G-code;
- a package shows the package name followed by whichever YCMK G-code is loaded.

## Implementation

- Added explicit mock state for `loadedItemId` and `loadedChannel`.
- Opening a single G-code loads that file into the dock. Opening a package
  loads its current YCMK channel and filename. Selecting another idle channel
  updates the loaded program and dock; while a job is running, channel browsing
  does not steal focus or change the loaded program.
- The dock displays `--- / No G-code loaded` until an item is opened.
- Added a two-line loaded-program presentation with a color-coded Y/C/M/K badge
  and selected package G-code filename.
- Moved X/Y/A, reported feed (including feed-override scaling), override
  percentage, controller/pen/home status, feed actions, and all transport
  buttons into the lower dock.
- Start operates on the loaded program only. Hold toggles to Resume while held.
  Stop retains its protected confirmation dialog. Controls work from any route,
  including Home, while retaining the loaded program through navigation.
- Finishing a package channel automatically advances the loaded dock to the next
  required channel; completing the last channel resets the feed override.
- Removed the old top axes DOM/CSS, machine-status strip, and inline
  control/feed panels from package and single screens.
- Updated the prototype’s Finish control to find the active runtime globally,
  so it remains a simulation helper and is not duplicated inside the HMI UI.

## Verification

- `node --check hmi/mockup/app.js`,
  `node --check hmi/mockup/scenarios.js`, and `git diff --check` passed.
- Headless Chromium at 720×1280 verified:
  - Home shows `--- / No G-code loaded`; Start, Hold, Stop, and feed actions are
    disabled while X/Y/A, reported feed, override, and machine health remain
    visible.
  - The obsolete `.axes`, `.machine-status-strip`, `.control-row`, and
    `.feed-control` elements are absent; package and single screens contain
    zero inline transport controls.
  - Opening the CMYK package shows
    `Golden Sunset Winter Family Selfie` with an **M** badge and
    `poster-compare-magenta.gcode`; Start becomes enabled.
  - Selecting K changes the dock to package + **K** and
    `poster-compare-black.gcode`; Start is disabled with the reason
    `M must finish before K can start.`
  - Starting M changes reported feed to `700 mm/min`, enables Hold/Stop, and
    enables the external mock Finish action.
  - +10 changes the dock to `110%` and reported feed to `770 mm/min`.
  - Hold changes controller state to Hold, feed to `0 mm/min`, and the middle
    button to Resume; Resume restores Run and `770 mm/min`.
  - With M running at 110%, selecting the K preview tile leaves the dock's
    loaded program on M and keeps Hold/Stop enabled at `770 mm/min`.
  - Navigating Home while running preserves the loaded program and dock
    controls.
  - Finishing M advances the loaded dock to K and returns reported feed/override
    to `0 mm/min` / `100%`.
  - The single scenario loads `black-pen-poster.gcode`, starts and holds it,
    and its Stop confirmation preserves Run on Cancel and returns Idle on
    confirm.
  - The empty scenario renders `---` with all transport/feed controls disabled.
  - Variants A, B, and C all keep the 250 px lower dock without horizontal
    overflow; the 500 px responsive layout also has no horizontal overflow.
- Repository documentation index write/check commands passed.

## Struggles and rejected approaches

- Keeping X/Y/A in a top DRO and duplicating it in the lower dock was rejected
  because the owner explicitly asked to remove redundancies.
- Keeping Start, Hold, Stop, and feed controls inside package/single cards was
  rejected because it creates two sources of control state.
- Treating the currently highlighted package tile as the loaded program while
  another channel is running was rejected because it would switch the
  persistent Stop/Hold controls away from the running job.

## Risks and follow-up

- The dock is 250 px high on the 720×1280 target, leaving roughly 887 px for
  scrolling content. Longer pages scroll more than before; verify comfort on
  the physical touch panel before promoting the layout.
- The mock still uses fixed reported feed values derived from a 700 mm/min
  nominal rate and override. Production must bind this cell to the sender or
  controller-reported feed for the active G-code.
- `hmi/mockup/app.js` remains a single script; the new loaded-program state and
  dock should move into a dedicated module when the mockup is split.

## Files

- `hmi/mockup/app.js`: loaded-program state, global dock actions, package
  channel tracking, and removal of inline control markup.
- `hmi/mockup/mockup.css`: persistent lower dock, loaded-program styling,
  removal of old top DRO/status/inline control styles, and responsive updates.
- `hmi/mockup/README.md`: current dock behavior and navigation semantics.
