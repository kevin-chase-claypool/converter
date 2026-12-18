---
id: RPSW-20261217-004
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/mockup/app.js
  - hmi/mockup/mockup.css
  - hmi/mockup/scenarios.js
  - hmi/mockup/README.md
tags:
  - raspberry-pi
  - hmi
  - mockup
  - run-queue
  - retention
  - active-print
related:
  - RPSW-20261217-003
---

# Replace past-prints tab with rolling retention and Active print

## Summary

The parallel HMI mockup's **Packages / Run** explorer now has only two tabs:
**All** and **Active print**. The **All** view retains the newest 10 combined
single-G-code and CMYK-package uploads and removes older entries from mock
state. **Active print** contains a package once it has started and a single
G-code only while it is running or held; a never-started, ready single G-code
remains visible under **All** but not under **Active print**.

## Reason

The owner asked to remove the separate **Past prints · last 10** tab. The
required model is a single rolling 10-item **All** history plus an **Active
print** filter. In the default comparison fixture, the CMYK package has
already started two channels and therefore belongs in **Active print**, while
the ready single G-code has not started and does not belong there.

## Implementation

- Removed the `past` filter and replaced **Active / queued** with **Active
  print**.
- Added `QUEUE_RETENTION_LIMIT = 10` and `pruneQueueItems()`. Startup, scenario
  changes, resets, and each render sort packages and singles together by
  descending `uploadedAt`, keep the newest 10, and delete older entries from
  both mock collections and any matching runtime records.
- Defined `isActivePrint()` as a package whose synchronized state is
  `InProgress`, or a single G-code whose state is `Running` or `Held`.
  `Ready`, `Uploaded`, `Validated`, `Queued`, `Completed`, and stopped or
  blocked entries are excluded from **Active print**.
- Added a dedicated **Active print** empty state instead of showing the
  upload-oriented "No uploaded work" message.
- Changed the explorer eyebrow to **RUN QUEUE · NEWEST 10 RETAINED** and made
  **All** use a two-column filter bar.
- Added a `retention` mock scenario with 12 uploads: two packages and ten
  singles. Its two oldest fixtures are pruned during initialization, leaving
  ten rows in **All** and the partially completed newest package in **Active
  print**.
- Corrected singular/plural item-count badges (`1 item` versus `N items`).

## Verification

- `node --check hmi/mockup/app.js` and
  `node --check hmi/mockup/scenarios.js` passed.
- Headless Chromium at 720×1280 verified the default `compare` scenario:
  - Tabs: **All 2** and **Active print 1**.
  - **All** showed the CMYK package and the ready single G-code.
  - **Active print** showed only the CMYK package.
- The `retention` scenario contains 12 fixture uploads. After initialization:
  - **All** showed exactly 10 rows.
  - `Expired CMYK Package` and `archive-study-01.gcode` were absent.
  - `archive-study-02.gcode` was the oldest retained row.
  - **Active print** showed only `Retained Active CMYK Package`.
- The `single` scenario with one ready G-code showed **All 1** and
  **Active print 0**, with the dedicated "No active prints" empty state.
- Variants A, B, and C all produced 10 rows under **All**, one row under
  **Active print**, no horizontal overflow, and `1 item` badge wording.
- `git diff --check` and repository documentation index checks passed.

## Struggles and rejected approaches

Keeping a third tab or merely hiding older fixtures was rejected because the
owner requested two tabs and actual removal from the rolling 10-item state.

Filtering **Active print** by `state !== "Completed"` was rejected because it
incorrectly included never-started `Ready`, `Uploaded`, `Validated`, and
`Queued` work.

## Risks and follow-up

This change enforces retention in the local mockup state; there is no real file
store yet, so production deletion and storage cleanup remain unimplemented.
The mockup also applies the 10-item cap uniformly to all entries. Production
retention must decide whether an actively printing or recovering job may ever
be evicted, and must delete its stored files and metadata together.

## Files

- `hmi/mockup/app.js`: retention pruning, Active print predicate, two-tab
  explorer, empty state, and count wording.
- `hmi/mockup/mockup.css`: two-column filter layout.
- `hmi/mockup/scenarios.js`: 12-upload retention scenario and updated fixture
  labels.
- `hmi/mockup/README.md`: documents the two-tab rolling retention model.
