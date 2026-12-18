---
id: RPSW-20261217-003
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
  - run-queue
  - upload-time
  - file-explorer
related:
  - RPSW-20261217-002
---

# Show upload date and time on every mockup queue row

## Summary

Every single-G-code and CMYK-package row in the parallel HMI mockup now shows
its upload date and time. The default Coverflow layout displays an explicit
`Uploaded Mon D, YYYY · HH:MM` line under each item's details, and the other
two layouts expose the same date and time in their row metadata.

## Reason

The owner reviewed the **Packages / Run** list and requested upload date and
time for each item. Previously, the default layout showed only `HH:MM` beside
the completion percentage, which did not distinguish items uploaded on
different days.

## Implementation

- Centralized mockup date formatting in `dateLabel()` so dates now include the
  four-digit year, and added `uploadDateTimeLabel()` for the combined display.
- Added an explicit `.row-upload` line to each variant-A queue row for both
  packages and individual G-codes.
- Kept the percentage detail focused on program progress instead of mixing the
  upload timestamp into that value.
- Updated variant B to label its metadata column **UPLOADED** and show
  `HH:MM` plus the full date.
- Updated variant C so each tree row shows both the upload time and date rather
  than relying only on the shared day group heading.
- The single-program detail's existing **Uploaded** field now also includes the
  year.

The implementation is confined to `hmi/mockup/`; production HMI assets were
not changed.

## Verification

- `node --check hmi/mockup/app.js` and `git diff --check` passed.
- Headless Chromium at 720×1280 opened **Home → Packages / Run** for the
  `compare` scenario.
- Variant A rendered:
  - `Uploaded Dec 17, 2026 · 15:48` on the CMYK package row.
  - `Uploaded Dec 17, 2026 · 15:30` on the single G-code row.
- Package and single rows measured 87 px and 86 px high, with no horizontal
  overflow and the full explorer fitting without vertical scrolling.
- Variant B rendered `15:48 / Dec 17, 2026` and
  `15:30 / Dec 17, 2026`; variant C rendered the same times and dates in each
  tree row. Neither variant had horizontal overflow.
- Repository documentation index write/check commands passed.

## Struggles and rejected approaches

None.

## Risks and follow-up

This mockup formats fixture timestamps directly without timezone conversion.
Production integration must define whether Converter V2 upload timestamps are
stored and displayed in UTC, the Pi's local timezone, or the operator's
configured timezone.

## Files

- `hmi/mockup/app.js`: full date formatting, combined upload labels, and row
  metadata for all three mockup variants.
- `hmi/mockup/mockup.css`: styling for upload metadata in Coverflow and tree
  layouts.
- `hmi/mockup/README.md`: records upload date/time visibility for queue rows.
