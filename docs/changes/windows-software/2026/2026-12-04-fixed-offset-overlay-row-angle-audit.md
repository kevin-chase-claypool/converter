---
id: WSW-20261204-015
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_cmyk_tab.py
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - fixed-bed-angle
  - overlay-audit
  - row-angle
  - save-verification
  - bugfix
related:
  - WSW-20261204-012
  - WSW-20261204-013
  - WSW-20261204-014
---

# Accept fixed-offset sets without a Wave row-angle header

## Summary

The post-write CMYK audit now distinguishes row-locked Wave output from
ordinary fixed-offset output. A valid set using **XY only + 22.5 degree ink
offsets (parked bed)** is no longer rejected because its ordinary crosshatch
programs do not contain a Wave-only `at row angle` compensation header.

## Reason

The fixed-offset writer correctly emits one fixed starting bed angle per ink
and then no later A motion. The save path nevertheless passed the fixed bed
angle map to the overlay audit as if those angles were row-locked screen
angles. The audit then required a row-angle identity that ordinary fixed-offset
files do not emit, producing:

```text
Software registration/identity/reach BLOCKED - do not print this set:
c has no row angle identity.
```

The pointwise registration audit itself passed with all four corner marks.
The failure was therefore in identity classification, not geometry.

## Implementation

- `CmykTab._write_files` requests expected row angles from the post-write
  overlay only when the row-locked Wave spacing guard is active.
- Fixed-offset ordinary screens continue to identify themselves through
  `fixed-bed-angle-*`, their startup bed angle, shared page frame, compensation
  profile, reach identity, and registration crosses.
- The additive-offset regression now asserts that the complete post-write
  overlay audit passes, rather than checking only that files were written.

## Verification

- The strengthened regression failed before the fix with
  `c has no row angle identity` and passes after it.
- The complete CMYK tab module passes `154` tests.
- Motion-check and G-code-overlay modules pass `16` tests.
- Complete converter discovery passes `797` tests with one expected
  OpenGL-context skip.
- The existing four files in `samples/gcode/fam2` pass the corrected audit:
  software registration PASS, four marks per ink, maximum software residual
  `0.000046 mm`, RMS `0.000031 mm`, and maximum ink radius `176.724208 mm`
  inside the `180 mm` reach.
- `tools/check_cmyk_set.py` reports all four files inside the travel window.
- Strict motion checks pass all four files with no bed rotation during drawing.
  Each file contains exactly one A command at its assigned Y `0`, C `22.5`,
  K `45`, or M `67.5` bed angle, followed by no later A words.

## Struggles and rejected approaches

- The pre-write registration audit already passed, so changing the marker
  geometry or regenerating the crosses would not have addressed the failure.
- Emitting a synthetic Wave row-angle header would mislabel ordinary fixed
  screens and blur two different scheduling identities. The audit condition
  was corrected instead.

## Risks and follow-up

- Files generated during the failed run retain the old failed overlay and set
  manifests until the four-file save is repeated with the corrected code.
- The corrected result remains software-only evidence. A physical four-pen
  overlay after one HOME + REGISTER is still required before treating the set
  as physically registered.

## Files

- `software/generator_tabs/cmyk_tab.py`: requires row-angle identity only for
  row-locked Wave output.
- `software/tests/test_cmyk_tab.py`: regression covers the complete fixed-offset
  save and post-write overlay audit.
- `software/README.md`: records the identity distinction.
- `docs/project/ENGINEERING_LOG.md`: records the failure, cause, and verification.
