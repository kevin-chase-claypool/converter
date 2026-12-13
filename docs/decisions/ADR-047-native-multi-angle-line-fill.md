# ADR-047: Reuse the scanline clipper for multi-angle line fills

- Status: accepted
- Date: 2026-12-13
- Related: ADR-040, ADR-046

## Context

The native fill dispatcher supported linear and crosshatch passes, while
`diagonal`, `diagonal_crosshatch`, and `cubic` still fell back to Python. These
patterns use the same even-odd interval clipping as linear fill and only differ
in their angle families.

## Decision

Generalize the native line-family dispatcher to:

| Pattern | Offsets from configured fill angle |
|---|---|
| `linear` | `0` |
| `crosshatch` | `0`, `90` |
| `diagonal` | `45` |
| `diagonal_crosshatch` | `45`, `135` |
| `cubic` | `30`, `90`, `150` |

Every pass uses `HatchFillGenerator.GenerateAnglePass`, accumulating into the
same scanline, segment, and length limits.

## Consequences

- Three additional line-family patterns are native.
- Hole, contour, density, reach, compensation, and playback behavior is
  unchanged because the clipping algorithm is shared.
- Lattice patterns (`diamonds`, `hexagonal`, `triangular`, `circles`, `dots`),
  concentric, gyroid, terrain, and tone-driven fills remain Python fallback.

## Verification

Tests compare each multi-angle family with the sum of equivalent individual
linear passes. Native planner tests cover diagonal crosshatch and cubic, and
Python parity has separate scenarios for both.
