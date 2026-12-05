---
id: WSW-20261204-012
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/cmyk.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_cmyk_tab.py
  - software/README.md
  - docs/integration/INTERFACES.md
tags:
  - cmyk
  - bed-motion
  - fixed-bed-angle
  - xy-only
  - bed-compensation
related:
  - WSW-20261203-005
  - ADR-009
  - ADR-016
---

# Add a bed-assisted XY-only CMYK mode

## Summary

The CMYK **Kinematics > Bed motion** control now has a third choice:
**XY only + 22.5 degree ink offsets (parked bed)**. It assigns one startup bed
angle per ordinary CMYK ink:

| Ink | Bed angle |
|---|---:|
| Yellow | `0` degrees |
| Cyan | `22.5` degrees |
| Black | `45` degrees |
| Magenta | `67.5` degrees |

Each file then keeps A parked and executes every drawing move in X/Y.

## Reason

The owner wants the bed to supply the per-ink additive starting angle while the
X/Y motors perform the complete drawing pass. The prior ordinary CMYK mode
shared one flat A trajectory at `A0`, so X/Y did all drawing but the bed did not
position each file at its requested offset.

## Implementation

- Add `CMYK_PARKED_OFFSET_ANGLES_DEG` as the per-ink ordinary-screen angle map.
- Add the third CMYK-only Bed motion bullet without changing the main Convert
  tab or the existing production Wave map.
- Resolve one shared fitted page frame, then plan each ordinary ink at its own
  parked angle. This preserves the image frame that the former shared-A path
  established.
- Disable stroke-width opening in this fixed-image mode so registration and
  artwork geometry do not acquire a channel-specific fit.
- Record the fixed bed-angle map, `fixed_per_ink_bed_angles`, and
  `shared_paper_frame_bed_rotated_xy` in the set manifest.

## Verification

- The new focused CMYK test verifies the UI choice, one startup A per file, no
  later A motion, Y/X-only drawing, fixed-angle magnitude, and manifest
  metadata.
- The same test runs with the default bed-compensation profile enabled and
  passes software registration.
- The complete CMYK tab module passes `152` tests.
- Complete converter discovery passes `795` tests with one expected
  OpenGL-context skip.
- Existing rotating-bed and single-angle XY-only modes remain unchanged.

## Struggles and rejected approaches

- Planning each layer through the generic per-channel path fitted every plate
  independently, leaving up to `0.071 mm` registration RMS. The implementation
  resolves the page frame once before applying the per-ink parked angle.
- Merely adding an A offset to the current G-code would rotate the whole image
  and would apply bed compensation at the wrong angle. The files must be
  regenerated through the converter.

## Risks and follow-up

- The ordinary CMYK offset map is different from the established production
  Wave map: this mode uses Y/C/K/M `0/22.5/45/67.5`, while Wave uses
  K/Y/C/M `0/22.5/45/67.5`.
- A fresh four-pass physical coupon remains required to verify registration,
  row spacing, and overprint after the bed changes angle between files.
- The outer `165.100-180.000 mm` compensation annulus remains extrapolated.

## Files

- `software/converter_core/cmyk.py`: ordinary CMYK parked-angle map.
- `software/generator_tabs/cmyk_tab.py`: UI mode, shared fitted frame,
  per-channel fixed-angle planning, and manifest metadata.
- `software/tests/test_cmyk_tab.py`: UI, G-code, registration, and manifest
  coverage.
- `software/README.md` and `docs/integration/INTERFACES.md`: current behavior
  and interface contract.
