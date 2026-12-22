---
id: WSW-20261222-005
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/app.js
  - hmi/styles.css
  - hmi/theta-turnstone-theme.css
  - hmi/tests/smoke.cjs
tags:
  - hmi
  - phone
  - status
  - navigation
  - splash
  - responsive
related:
  - WSW-20261222-004
---

# Keep basic HMI status visible and shrink the splash logo

## Summary

Every touch HMI page now has a fixed **STATUS** control in the app header. It
always shows the basic machine/job state and opens the detailed **Run** view
when tapped. The startup and inactivity-timeout splash also uses a smaller XYθ
core so the logo no longer overwhelms the rune ring and status text.

## Reason

The previous static machine badge showed only a raw machine label and was not
an obvious path to details. From other pages, the operator had no persistent,
plain-language summary of whether the machine was offline, ready, running,
held, busy, or faulted. The transport deck was already fixed and always
visible, so the basic status needed equivalent permanence and a direct link to
Run. The phone timeout screenshot also showed the splash `XYθ` core at the
desktop-sized 52% / 118 px maximum, which dominated the overlay.

## Implementation

- `persistentStatusView()` derives one short label with explicit precedence:
  offline/connecting, alarm, active job state and reported progress, busy
  controller operation, then idle/ready or live/stale machine state. The
  fuller job name, operation, or latest-job detail is retained in the
  accessible label instead of crowding the header.
- The fixed app header renders a semantic button (`data-action="status-run"`)
  with colored dot, `STATUS` caption, strong state label, and chevron. Tapping
  it opens Run; tapping it again while already on Run scrolls that view to the
  top. It replaces the old static machine badge while retaining the separate
  runtime-policy badge on wider layouts.
- Progress-only sender snapshots update the persistent label in place through
  `updatePersistentStatus()`, so running percentage changes do not rebuild the
  page or disturb scroll position.
- Base, Turnstone, compact-phone, and `html.phone-fit-active` styles size the
  control to fit the existing header without adding a third transport row.
  Phone mode keeps a 132–160 logical-pixel status target and ellipsizes an
  unusually long label.
- Phone layouts reduce `.splash-core` to 34% of the rune stage and cap its font
  at `clamp(44px, 8.5vw, 58px)`, preserving the rune ring and all timeout text.

## Verification

- `node --check hmi/app.js` and `node hmi/tests/smoke.cjs` passed. Smoke checks
  cover presence of the persistent status control, `IDLE · READY`,
  `RUNNING · 42%`, busy fallback, and navigation to `#/run`.
- The focused HMI server contract test passed, including base/theme/phone-fit
  selectors and the compact splash-logo rule.
- Fitted-phone Chromium render measured the shell at `979.81×1782.71` layout
  pixels with no shell overflow. The status control rendered at 154 logical
  pixels wide and the Run title retained 244 logical pixels; the 980 px
  layout then maps through the existing 0.4199 phone visual scale.
- The local fitted phone render showed the new `STATUS · READY ›` control in
  the fixed header without displacing the title, DRO, or transport deck. The
  timeout render measured the XYθ core at 112.4 logical pixels square inside a
  330.8-pixel stage, replacing the former 52% / up-to-118 px treatment.
- OTA release `6e4134e1-dirty-20261222153018` installed successfully with
  rollback `a935f0b1-dirty-20261222151452` and archive SHA-256
  `eefd3c10748bfc198e0af8e49dd1d41c73f0575b8af4c069bc53105c8778a7ed`.
  The live service and Tailscale-served `app.js`/`styles.css` contain the new
  control and splash rules.
- Live Tailscale browser verification on the deployed page reported
  `IDLE · READY`, exposed the latest job in the accessible label, retained
  shell scroll/client width `470/470`, and clicking the control changed the
  route from `#/home` to `#/run`.

## Struggles and rejected approaches

- Adding a status row to the bottom transport deck was rejected because the
  compact phone deck is already about 145 logical pixels tall and must retain
  Feed plus three equal-width motion actions. The fixed app header is already
  ever-present and provides the link with no vertical content loss.
- Keeping the old raw machine badge beside the new control was rejected
  because the phone header would lose too much title width and the two states
  could disagree visually.

## Risks and follow-up

- Progress appears only when the sender supplies a numeric job percentage;
  otherwise the label intentionally stays at the job state.
- Very long status values are ellipsized on narrow screens. The button's
  accessible label and the linked Run view retain the complete detail.
- The operator should reload the normal Tailscale URL to confirm the fresh
  no-store assets visually on the handset.

## Files

- `hmi/app.js`: persistent status model, markup, tap-to-Run action, and
  progress-in-place update.
- `hmi/styles.css`: always-visible header control and phone/phone-fit sizing;
  compact splash core dimensions.
- `hmi/theta-turnstone-theme.css`: status-control colors, typography, dot, and
  interactive states.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: behavior and CSS
  contract coverage.
- `hmi/README.md`, `hmi/deploy/OTA.md`: current-state and deployed-release
  documentation.
- `docs/report/lab-notes/2026-12-22-persistent-hmi-status-and-splash.md`:
  rendered geometry evidence.
- `docs/project/ENGINEERING_LOG.md`: milestone entry.
