---
id: HW-20261223-005
date: 2026-12-23
category: hardware
affected_categories:
  - hardware
status: superseded
components:
  - camera-inspection/fiducial-ring
  - tools/cad/generate_fiducial_ring.py
  - tools/tests/test_fiducial_ring.py
tags:
  - camera-inspection
  - fiducial-ring
  - magnet-clearance
  - p112
  - angular-layout
  - step
  - 3mf
related:
  - HW-20261223-004
  - HW-20261223-006
  - RPSW-20260911-012
---

# Add east index-magnet clearance and re-index fiducial stations

> **Superseded by `HW-20261223-006`:** The east magnet through-hole was
> correct, but this version removed the tag at east and changed the fiducial
> pitch to 17.142857°. The owner clarified that all 20 fiducials remain at
> 18° spacing with the whole pattern tilted 9°. Current artifacts use
> `B00=+9°` and `B19=-9°`.

## Summary

Updated all fiducial-ring artifacts for the existing embedded east perimeter
index magnet. The ring now has a `6.127 mm` through-hole centered at the
P112-documented `223.675804 mm` center-to-index radius. The ring itself does
not contain a magnet; the opening is only a clearance/locating feature for
placement and gluing over the already embedded bed magnet.

The 20 fiducials now occupy the other 20 stations of a 21-position angular
pattern. `B00` is `+17.142857°`, `B19` is `-17.142857°`, and the east magnet is
centered exactly between them.

## Reason

Hand placement of the printed ring could shift the optical baseline before
the adhesive sets. The owner identified the existing perimeter index magnet
as the repeatable east placement reference and requested a magnet-clearance
feature centered between the last and first fiducials.

The authoritative repository value is in
`firmware/grblhal/macros/P112.macro`:

```text
#<measured_center_to_index_radius> = 223.675804
```

The P112 sensor path stops about 2 mm inboard of that radius for machine
travel clearance; the inboard scan path is not the physical magnet center.

## Implementation

- Nominal magnet diameter: `6.000 mm`.
- Added diameter allowance: `0.005 in` = `0.127 mm`.
- Modeled through-hole diameter: `6.127 mm`, treating the allowance as total
  diametral clearance.
- Hole center: `(223.675804, 0) mm`, east/+X.
- The hole passes through the full ring height, so ring/magnet thickness does
  not affect fit; the ring does not encapsulate the magnet.
- The hole's outer extent is `226.739304 mm`, leaving `1.860696 mm` nominal
  material to the `228.6 mm` outer rim.
- Angular pattern: `360° / 21 = 17.142857°` pitch.
- East magnet station: `0°`.
- `B00`: `+17.142857°`; tag top still points radially outward.
- `B19`: `-17.142857°` = `342.857143°`.
- All tags remain at 215.9 mm radius with the unchanged 12 mm coded size and
  1.5 mm quiet zone.
- The hole is cut from the colored STEP body, normal top-relief print mesh and
  both material volumes of the flush first-layer-inlay 3MF.
- Preview and layout JSON draw/record the east hole, clearance values, source
  radius and shifted tag angles.

The placement datum is the east embedded magnet. The optical Theta-zero
procedure still brings unique `B00` to the calibrated east camera station
when establishing optical zero; ring installation simply begins with `B00`
one station counter-clockwise from the magnet.

## Verification

- `tools.tests.test_fiducial_ring`: **3/3 passed** with Python 3.12.
- OpenCV still decodes all 20 IDs `0-19` from the regenerated top preview.
- Base-ring volume verifies the subtractive `6.127 mm` through-hole.
- Full inlay ring volume verifies white plus black equals ring minus hole with
  no overlaps or gaps.
- OrcaSlicer `--info` on the normal print 3MF: exit 0,
  `457.199280 x 457.199646 x 1.400000 mm`, `manifold = yes`,
  `number_of_parts = 1`, volume `41794.484375 mm^3`.
- OrcaSlicer `--info` on the flush inlay 3MF: exit 0, same envelope,
  `manifold = yes`, `number_of_parts = 59`, volume `48179.710938 mm^3`.
- Documentation index generation/check passes.

No physical fit or print was performed.

## Struggles and rejected approaches

- The ring does not need a blind pocket or magnet thickness. It must clear a
  magnet already embedded in the bed, so a through-hole is the correct and
  thickness-independent feature.
- The 223.675804 mm P112 radius was not replaced with the approximately
  221.638 mm inboard X scan length; that scan position is deliberately offset
  to respect machine travel.
- Keeping 18° spacing and merely rotating the first tag by 9° would leave only
  a half-pitch gap at the magnet. The owner requested that the magnet occupy
  an angular station, so the pattern is 21 equal positions.

## Risks and follow-up

- The outer hole edge leaves only 1.861 mm nominal material to the rim. Print
  tolerance, hole shrinkage, cracking, rim warp and first-article strength
  must be checked. Increase rim allowance or adjust hole position only from
  measured evidence.
- The hole is a clearance locator, not a structural fastener. Glue and a
  separate clamping/fastening method still need qualification.
- The 6 mm magnet diameter is owner-reported; the actual installed magnet and
  visible pocket/envelope should be measured non-destructively before relying
  on the 6.127 mm fit.
- B00 is no longer at the mechanical east magnet station. Update camera
  commissioning to use the commissioned offset and never assume nominal
  angles.

## Files

- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.step`
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-preview.png`
- `camera-inspection/fiducial-ring/fiducial-ring-layout.json`
- `tools/cad/generate_fiducial_ring.py`
- `tools/tests/test_fiducial_ring.py`
- camera-inspection current-state docs, hardware CAD/mechanics docs,
  engineering log and lab notes
