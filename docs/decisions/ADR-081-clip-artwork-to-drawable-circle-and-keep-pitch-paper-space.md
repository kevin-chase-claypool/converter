# ADR-081: Clip scaled CMYK artwork inside the drawable area and keep screen pitch in paper space

- Status: accepted
- Date: 2026-12-14
- Amends: ADR-077
- Related: ADR-069, ADR-078, ADR-079

## Context

The CMYK preview shows an 18.1-inch bed boundary and a green 14.5-inch
drawable-area boundary. Manual artwork scale and placement were clipped at the
rectangular page (`252 x 252 mm` in the Golden Sunset setup), so scaling stopped
at the PNG/page square before reaching the green circle.

Screen spacing was also expressed in pre-placement coordinates. Artwork scale
was applied after screening, so doubling artwork scale doubled the paper-space
pitch. At 200% the configured 5 mm sinusoids appeared 10 mm apart.

## Decision

### Drawable-circle clipping and paper

- Move the shared 18.1-inch bed and 14.5-inch draw-area constants into
  `ConverterV2.Domain.Primitives.PlotterMachineGeometry`; preview guides reuse
  those exact values.
- `CmykArtworkPlacement` accepts a centered clip radius. Isolated placement
  defaults to the `184.15 mm` drawable radius; the live workspace passes the
  effective planning radius from the same profile used by export.
- The workspace resolves the known legacy 360 mm production compensation path
  to the repository's documented `368 mm` stock profile and sets its planning
  reach to `184.15 mm`. Custom compensation profiles remain unchanged.
- `CmykPlanningEnvelope` owns the shared machine/planning calculation.
  With the default `1.141625 mm` maximum compensation reserve and the `0.95 mm`
  Tombow pen, the default pre-compensation artwork clip is
  `184.15 - 1.141625 - 0.475 = 182.533 mm`. Scaling therefore carries artwork
  beyond the original PNG/page box, and the excess is cut at the safe planning
  circle just inside the green drawable guide.
- Subtractive preview renders its white paper as a disc with that same
  `184.15 mm` drawable radius. Registration crosses remain fixed.
- Fixed-angle and shared-A generators validate the final mapped centerline plus
  pen radius against the resolved machine radius. The planning radius reserves
  the maximum compensation vector before mapping; the post-mapping check
  preserves that reserve without rejecting harmless inward or sub-reserve
  corrections.

### Paper-space screen pitch

- Pass `ScreenSpacingMm / effectiveArtworkScale` into native screening. The
  later placement transform multiplies that source pitch by the same effective
  scale, so the final paper pitch equals the configured screen spacing.
- Rename the control to **Screen pitch (paper mm)** and explain that Manual
  artwork scale does not grow it.
- Keep path tolerance, filter radii, Wave clearance, and physical pen width
  compensated as before.

## Consequences

- Scaling a full-bleed photo up makes it overflow its original PNG/page box
  and fill the safe planning circle inside the green drawable guide rather than
  stopping at the page rectangle.
- A 5 mm sine pitch remains 5 mm on paper at 100%, 150%, or 200% artwork scale;
  increasing scale adds more screen rows over the larger artwork instead of
  separating them.
- A page remains the default fit/margin and registration frame; it is no
  longer the hard visual clip for manually scaled artwork.
- The visual 14.5-inch guide remains the physical drawable-area reference.
  Compensation-reserve and pen-radius inset is explicit in the planning
  radius, still leaving the final compensated ink envelope within
  `184.15 mm`. This is not a safety bypass.

## Verification

- Unit tests verify planning-circle-edge clipping, singleton rejection outside
  the circle, and the preview paper disc radius/vertex extent.
- A scale-parity test confirms doubling Manual scale roughly doubles candidate
  row count because paper pitch stays 6 mm instead of expanding to 12 mm.
- A full-bleed 200% regression verifies artwork extends beyond all four source
  image edges, stops at the `182.533 mm` planning circle, and publishes all four
  G-code programs with the `184.15 mm` reach and `368 mm` compensation profile.
- Complete Debug and Release suites pass `348/348`; the WPF runtime render probe
  passes.
- Live Release verification of the Golden Sunset preset at Manual 200% shows
  482 rows at 5 mm paper pitch, full-disc clipping, and four published programs
  (482 marks / 233,600 points). The largest emitted ink envelope is
  `183.448 mm`, inside the `184.15 mm` reach.
