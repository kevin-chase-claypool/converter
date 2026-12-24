---
id: RPSW-20261223-004
date: 2026-12-23
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/styles.css
  - hmi/tests/smoke.cjs
  - hmi/README.md
tags:
  - rpi4-hmi
  - touchscreen
  - css-grid
  - 720x1280
  - layout
  - turnstone
related:
  - RPSW-20261113-001
---

# Repair native 720×1280 HMI grid overflow

## Summary

Repaired the Raspberry Pi Touch Display 2 HMI horizontal clipping. The current
installed dark Turnstone release was laying out every app-shell row at
`828.078 px` inside a 696 px inner area, clipping the right side of the
header, status values, cards and STOP button.

Repository CSS now explicitly constrains the single app-shell grid column with
`minmax(0,1fr)` and permits direct grid children to shrink with
`min-width:0;max-width:100%`. The live installed release was backed up,
patched with the same rules, and restarted successfully.

## Reason

The physical display and browser viewport were already correct. Live client
diagnostics reported:

```text
inner=720x1280
screen=720x1280
dpr=1
visual=720x1280 at scale 1
body zoom=1
phone-fit plan=null
```

A phone photograph made the interface look like a resolution/scaling failure,
but exact DevTools geometry found an implicit CSS grid-column sizing error.
The app shell had 12 px themed borders and `clientWidth=696 px`, while the
automatic grid column expanded to the widest row's min-content width:
`828.078 px`.

## Implementation

Repository:

- `hmi/styles.css` adds
  `grid-template-columns:minmax(0,1fr)` to `.app-shell` and
  `.app-shell>*{min-width:0;max-width:100%}`.
- `hmi/tests/smoke.cjs` asserts both source rules so the zero-min-width
  constraint cannot silently disappear.

Live installed release:

- Active symlink target:
  `/home/rpi/xytheta-hmi-releases/c281917d-20261223204621`.
- Original stylesheet backup:
  `/var/backups/xytheta-hmi-layout-20261223/styles.css`.
- Appended the same two grid constraints and restarted
  `xytheta-hmi-kiosk.service`.
- Temporary runtime diagnostic override, debugging port, remote screenshots
  and temporary `grim`/`python3-websocket` packages were removed after
  verification; local ignored diagnosis captures remain under
  `work/hmi-diagnosis/`.

## Verification

- Before: `#app` rect width `720`, client width `696`, children width
  `828.078`; STOP ended beyond the native viewport.
- After clean reload:
  `#app-bar`, `.dro`, `#view`, `.transport` and cards all matched their client
  width with no horizontal overflow.
- Transport buttons each measured `214 px`; all three (including STOP) fit
  inside 720 px.
- Cards measured `660 px` outer / `648 px` content with equal scroll/client
  widths.
- Framebuffer capture was exactly `720x1280 RGB` before and after; the repaired
  live capture showed complete right-side status, values and STOP button.
- Normal kiosk returned active on `http://127.0.0.1:8766/`; debug port 9222
  closed.
- `node hmi/tests/smoke.cjs` passed with the new CSS source assertions.

## Struggles and rejected approaches

- Changing the display resolution or Chromium device scale would have been
  wrong: diagnostics already showed exact 720×1280 at DPR 1 without zoom.
- Applying phone-fit scaling would not help because this is not a wide mobile
  viewport misreported by a coarse-pointer browser; `pointer:coarse` is false
  and the target is already the native 720 px design width.
- A first remote shell append used `printf` with an unescaped `%`, truncating
  the rule. The original backup was restored immediately and the corrected
  append was verified by clean reload before retaining it.

## Risks and follow-up

- The live Turnstone/server release `c281917d-20261223204621` is newer than
  this checkout and its source is not present in this Git object database.
  The runtime fix and backup are recorded here, but its source should be
  synchronized/backported so future release generation preserves the rule.
- Vertical content remains intentionally scrollable; screenshots may show the
  next home tile partially behind the fixed transport deck until scrolled.
- Physical finger/touch behavior is unchanged and still requires its existing
  acceptance checks.

## Files

- `hmi/styles.css`
- `hmi/tests/smoke.cjs`
- `hmi/README.md`
- `docs/report/lab-notes/2026-12-23-rpi4-hmi-720-grid-overflow.md`
- `docs/project/ENGINEERING_LOG.md`
