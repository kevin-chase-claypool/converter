---
id: WSW-20261204-011
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/path_join.py
  - software/tests/test_path_join.py
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - crosshatch
  - path-join
  - ink-trail
  - pen-cycles
  - keep-pen-down
  - runtime
related:
  - WSW-20261204-010
---

# Join ink-tagged touching contours

## Summary

The existing **Join touching contours (keep pen down)** option now works for
CMYK screen layers. Ink-colour tags survive a join, allowing nearby crosshatch
endpoints to become one continuous pen-down path instead of one M3/M5 cycle per
fragment.

## Reason

The owner's portrait contained `18,198` live pen-down cycles. Enabling endpoint
joining appeared to have almost no effect because CMYK parsing converts every
screen contour into an `InkTrail` carrying its preview colour. The conservative
join pass rejected every non-plain contour, so it skipped the entire CMYK
layer.

The join remains bounded by **Path join tolerance mm**. With the installed
`0.95 mm` pen, a `0.89 mm` tolerance can bridge only endpoints whose ink
footprints already touch.

## Implementation

- The join pass now accepts ordinary contours and contours carrying only an
  `ink` tag.
- The joined polyline retains the source `InkTrail` type and ink channel, so
  the CMYK preview remains correctly coloured.
- A combined multi-ink contour set is grouped by ink and joined independently.
  This prevents the first layer's Cyan tag from being copied onto the complete
  preview network.
- Wave rows, registration marks, and generated fill trails still bypass this
  pass because their metadata controls row geometry, placement, or a different
  keep-down bridge policy.
- Closed contours and very short invalid contours remain separate and keep
  their original traversal.

## Verification

- Focused path-join, infill-bridging, and CMYK tab suites pass `172 / 172`.
- New regressions join two `InkTrail` contours, preserve their ink channel, and
  prove the planned G-code emits one M3 cycle instead of two.
- The corrected portrait preview reports:
  `18,095 -> 14,655` drawing contours, removing `3,440` pen cycles at
  `0.890 mm` endpoint tolerance.
- The controller-time estimate falls from `19h 8m 52s` to `16h 18m 16s`, a
  reduction of `2h 50m 36s`.
- The four M3 counts remain distinct:
  C `2818`, M `3561`, Y `4349`, and K `3959`.
- Manual preview verification leaves Cyan, Magenta, and Yellow enabled, then
  disables Cyan; Magenta/Yellow/Black remain visible instead of the entire
  preview turning Cyan-only.
- The original image sidecar was preserved byte-for-byte after reopening and
  rebuilding: SHA-256
  `B88070DA9A2746E7A4FD3428F54D744C15E0F7150C1C858218763D54F912556D`.

## Struggles and rejected approaches

- Setting a `0.94 mm` or `0.90 mm` join tolerance failed preflight until the
  global **Pen stroke mm** was also set to `0.95 mm`; the global Settings object
  validates before the CMYK tab applies its own pen width.
- Enabling the option before fixing `InkTrail` handling produced almost no
  reduction because the pass was silently bypassed.
- The first ink-tag implementation joined all four layers as one network and
  copied the first Cyan tag across it, making every enabled preview layer
  appear blue. Per-ink grouping corrected that regression.
- A broader keep-down bridge between arbitrary nearby fill endpoints was not
  used because it can draw connectors across visibly blank paper.

## Risks and follow-up

- Endpoint joining does not merge two long strokes that cross only in their
  interiors. That requires an intersection-aware stroke router.
- Short keep-down connectors add ink within the combined pen footprints. A
  physical coupon should verify that the local darkening is acceptable.
- The global Pen stroke and join settings are not stored in the image sidecar;
  they must be restored after a Converter restart.

## Files

- `software/converter_core/path_join.py`: accepts and preserves CMYK ink tags,
  while continuing to protect specialized Wave and registration contours.
- `software/tests/test_path_join.py`: covers tag preservation and G-code cycle
  reduction.
- `software/README.md`: records the supported CMYK behavior and pen-width
  preflight note.
- `docs/project/ENGINEERING_LOG.md`: records the measured portrait result and
  reopened-sidecar preservation.
