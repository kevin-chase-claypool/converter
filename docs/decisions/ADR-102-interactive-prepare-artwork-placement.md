# ADR-102: Make Prepare an interactive bed-placement surface

- Status: accepted
- Date: 2026-12-21
- Related: ADR-036, ADR-069, ADR-101
- Refines: ADR-069 source-scene guide center for Convert Prepare

## Context

The operator expects the Prepare viewport to behave like a printer's placement
surface: the bed and drawable area stay fixed, the artwork can be moved within
them, and Preview then shows which portions the planner cuts away.

Converter V2 previously rendered the raw source centered on its own bounds.
The guides therefore followed the artwork rather than remaining fixed on the
registered bed, and left-drag only panned the camera. Artwork offsets existed
in the typed profile and affected Preview/Plan G-code, but had no direct
placement interaction in Prepare.

## Decision

- Convert Prepare scenes are centered on the registered bed origin. The gray
  bed and green drawable circles stay fixed at `(0,0)`.
- `PrepareArtworkSceneBuilder` converts the upright black source scene into
  bed-space for display:
  - Fill bed uses the longer source-bound side and targets the planning
    diameter with the planner's `0.98` auto-fit margin;
  - Fit inside uses the farthest source vertex from the bounds center and
    targets the same radius/margin;
  - Manual uses `Artwork.Scale`.
- The planning radius is the smaller of bed/stock radius and configured gantry
  reach, minus the compensation profile reserve and pen radius. The
  compensation profile is cached while dragging.
- The source center is placed at `Artwork.OffsetXmm`, `OffsetYmm`. Prepare
  intentionally does not clip the artwork, so overflow outside the green draw
  area remains visible and movable.
- In single-artwork Prepare, left-drag moves the artwork by viewport world
  millimetres. `ConvertSettingsViewModel.MoveArtworkBy` updates both offset
  fields atomically, validates the profile, raises one profile-change event,
  and rebuilds the scene without resetting pan/zoom. Shift-left-drag retains
  camera panning; the wheel retains zoom.
- Preview remains authoritative. It runs the normal planner with the updated
  typed profile and clips against the actual planning envelope, including fill
  and stroke operations. Returning to Prepare shows the placed unclipped source
  in the same frame.

## Consequences

- The operator can stage overflow outside the drawable circle and see it cut
  away in Preview.
- Bed guides no longer follow artwork bounds for Convert Prepare. CMYK preview
  composition and its source-relative guides are unchanged.
- Prepare is a placement/source view, not a substitute for planning: generated
  fill, stroke expansion, clipping, compensation subdivision, and final path
  density appear only after Preview/Plan.
- Letter paper/three-hole composition remains Preview-authoritative.
  Interactive Prepare placement currently uses the circular bed fit model and
  artwork offsets; it does not draw the physical paper/punch frame or adjust
  paper-fit offsets automatically.

## Verification

- `PrepareArtworkSceneBuilderTests` verifies auto-fit span, fixed zero guide
  center, black-on-white output, offset movement without clipping, and Manual
  scale.
- `ConvertSettingsViewModelTests` verifies one drag movement updates both offset
  fields, typed settings, and fingerprint.
- Interactive Debug placement of `plotropolis-1908.svg` showed the fixed bed
  and drawing circles in Prepare. Dragging produced offsets
  `X 63.30217 mm`, `Y 35.167872 mm` and changed the fingerprint. Preview from
  that placement clipped the right/up overflow, reducing 2,192 contours to
  1,844 and gantry travel from 81,897.6 mm to 102,022.1 mm while preserving
  upright black artwork on the white viewport.
- Debug and Release suites pass `443/443`; Release builds with zero warnings
  and errors.
