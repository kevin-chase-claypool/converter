# ADR-077: Apply native CMYK artwork placement after screening

- Status: accepted
- Date: 2026-12-14
- Amended by: ADR-081
- Related: ADR-053, ADR-056, ADR-062, ADR-063, ADR-073

## Context

The native CMYK workspace prepared every raster image as a centered
aspect-fit inside the page margins. It had no way to fill the page, resize the
screened artwork, or place it at a paper offset even though those controls
exist in Converter V1 and are needed for practical page composition.

CMYK has four independently screened plates that must remain registered.
Moving the source, scaling the paper-space geometry, scaling the plotter's pen
width, and moving an individual pen-offset correction are different
operations. Applying them in multiple generators or in the preview alone
would let the picture, registration crosses, and saved programs drift apart.

## Decision

### One typed placement contract

Store artwork placement in `CmykWorkspaceSettings` and pass it through
`CmykArtworkPlacement` to image preparation, live preview, fixed-angle export,
and shared rotating-A export.

- `Inside` is the compatibility default. It preserves the full source aspect
  and fits it inside the page margins.
- `Fill` crops the source centrally to the margin rectangle's aspect before
  resampling, separation, and screening.
- `Manual` keeps the Inside-prepared tone field and multiplies the screened
  artwork around page center by a bounded `10-1000%` factor.
- Paper-space placement offsets are bounded to `+/-1000 mm`; positive Y moves
  down the page like the rest of CMYK page space.

### Transform artwork, not the registration contract

Manual scale and X/Y placement transform each screened polyline after the
screen generator has produced its native geometry. Transformed polylines are
clipped to the physical page and their mark, point, and length statistics are
recomputed. The four shared registration crosses are appended after this
transform and remain at their page positions.

Per-ink pen offsets remain a separate final translation, as before. Artwork
placement therefore does not change pen-to-pen alignment corrections or the
fixed registration geometry.

### Preserve physical dimensions

Artwork scale changes the effective screen pitch, but not the physical pen
diameter, pen offsets, or the paper-space meaning of settings. Before
screening, divide path tolerance, sharpening radius, and k-only radius by the
effective scale so they contract by the same factor when the output geometry
is scaled. Likewise divide Wave row clearance by the effective scale before
generation; the resulting on-paper clearance still contains the physical pen
width and edge gap. A manual Wave downscale that cannot satisfy this contract
is rejected rather than emitted with overlapping rows.

### Preserve preset compatibility

Keep the workspace preset at schema version `1`. Placement members are added
with validated defaults, and older presets that omit them load as `Inside`,
`100%`, and `0,0 mm`. When native CMYK generation builds a typed planner
profile, it resolves the selected mode to Manual source placement and records
the effective scale and offsets there.

## Consequences

- Preview and both native G-code generators use one tested transform, clipper,
  and statistics implementation.
- Fill can remove source pixels outside the centered crop, while Manual scale
  and placement never alter the source tone sampling itself.
- Clipping can split a polyline into multiple marks at the page boundary;
  exported and preview geometry reflect the same split segments.
- Placement may intentionally move artwork beyond the default margin rectangle,
  up to the physical page edge, where it is clipped.
- Scaling is limited to `10-1000%` per axis-equivalent factor; non-uniform
  stretch, rotation, and interactive drag handles remain separate future
  controls.
- Physical four-pen overlay validation after one `G65 P113` registration
  remains open.

## Verification

- Unit tests cover scaling around page center, page-edge clipping, singleton
  preservation, offset bounds, Fill centering/cropping, and preview/export
  registration invariance.
- Fixed-angle and shared rotating-A generator tests apply scale and offsets,
  leave registration G-code unchanged, and reject unsafe downscaled Wave
  clearance.
- Workspace tests cover disabled-scale validation, native option mapping,
  shared-A export propagation, preset round-trip, and older-preset defaults.
- Debug and Release builds have zero warnings or errors; both complete .NET
  suites pass `332/332`.
- The WPF/OpenGL runtime render probe passes on the AMD Radeon 880M with
  OpenGL 4.6, a complete framebuffer, and `NoError`.
- Interactive verification with the upright Golden Sunset CMYK preview
  confirmed fit-mode text, Manual scale enablement, visible 80% centering, and
  X/Y placement movement with fixed registration crosses.

## Amendment

ADR-081 replaces the page-rectangle placement clip with a centered planning
circle inside the 14.5-inch drawable guide and keeps screen pitch as a final
paper-space value under artwork scaling. The placement and registration
ordering from this ADR remain unchanged.
