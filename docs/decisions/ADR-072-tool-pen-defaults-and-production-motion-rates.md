# ADR-072: Set tool-specific pen defaults and production motion rates

- Status: accepted
- Date: 2026-12-14
- Related: ADR-036, ADR-063, ADR-068, ADR-071

## Context

Converter V2 inherited the legacy Python parity defaults of a `0.20 mm` pen
width and `700/3000 mm/min` draw/travel rates. The physical workflows differ:
the CMYK workspace uses four `0.95 mm` Tombow watercolor pens, while the other
converter tools use fine pens expected to start at `0.15 mm`. The desired
production draw feed is `1000 mm/min` with travel unchanged at `3000 mm/min`.

The editable pen width and motion rates must remain typed profile inputs:
the `0.15`, `0.95`, `1000`, and `3000` values are defaults, not constants baked
into generated G-code.

## Decision

Separate the legacy parity baseline from the Converter V2 production default.

- `PlannerSettingsProfiles.CreateDefault` continues to reproduce the Python
  settings mapping and parity fixtures, including `0.20 mm` and
  `700/3000 mm/min`.
- `PlannerSettingsProfiles.CreateProductionDefault` applies the V2 operator
  defaults: `0.15 mm` non-CMYK pen width, `1000 mm/min` draw feed and theta
  tangential speed, and `3000 mm/min` travel rate.
- The Convert tool exposes an editable pen-width field initialized from the
  production profile. Values must be finite, positive, and no more than
  `6.0 mm`. Valid edits rebuild the typed planning profile and its fingerprint;
  planning passes that profile through the normal native/Python capability
  route.
- The CMYK workspace owns its own editable pen-width field, defaulting to
  `0.95 mm` for the Tombow watercolor pen set. Its export profile overrides the
  base profile pen width with the CMYK value while retaining the production
  `1000/3000 mm/min` motion defaults.
- Existing saved profiles and CMYK presets retain their stored pen widths and
  rates; loading them is not silently rewritten to the new defaults.

## Consequences

- Operators see hardware-relevant pen defaults immediately instead of
  inheriting the legacy fine-pen baseline.
- Changing the non-CMYK pen width updates the typed profile fingerprint and
  reaches either the native planner or Python fallback as an explicit value.
- CMYK can use a larger watercolor nib without contaminating non-CMYK tools or
  the Python parity oracle.
- The Python legacy application defaults remain unchanged; V2 fallback calls
  receive the selected V2 profile explicitly.

## Verification

Tests assert `0.15 mm` and `1000/3000 mm/min` in the V2 production profile,
`0.95 mm` in a fresh CMYK workspace, editable Convert pen-width validation and
profile propagation, and real Python-fallback G-code containing the selected
`1000 mm/min`, `3000 mm/min`, and `0.15 mm` values. Debug and Release builds
pass with zero warnings or errors; the complete .NET suite passes `309/309`.
Interactive WPF inspection showed `Production default | Optimized | 1000/3000
mm/min`, editable `0.15 mm` for Convert, and `0.95 mm` for CMYK.
