# ADR-060: Add native CMYK stipple and TSP screens

- Status: accepted
- Date: 2026-12-14
- Related: ADR-055, ADR-056, ADR-059

## Context

CMYK `stipple` and `tsp` both begin with the same seeded Poisson-disc point
field. TSP only changes how those points are traversed. Porting them separately
would duplicate sampling, seed handling, point limits, and cancellation, and
using a different random stream would break the project's Python parity gate.

## Decision

Add `CmykStippleScreen` with one shared sampler and two output styles:

- implement Python `random.Random(integer)` MT19937 seeding and 53-bit
  `random()` output in an internal deterministic stream;
- sample uniform page-space candidates, apply the stipple `0.04` tone floor,
  spatial-grid minimum spacing, point budget, attempt budget, and cancellation;
- render `stipple` as closed 8-step circles with the existing radius formula;
- route `tsp` with a greedy nearest-neighbor spatial grid preserving Python's
  cell and index tie order;
- support deterministic one-to-three-pass overdraw for both styles;
- resolve fixed-angle channel seeds as `Seed + channelIndex` in C/M/Y/K order
  and use the profile pen diameter;
- reject fixed-angle base seeds that cannot accept a three-channel offset.

## Consequences

- Stipple and TSP output matches Python point-for-point without adding a random
  package or depending on `System.Random`.
- The `0.04` stipple floor remains intentionally distinct from the `0.06` line
  and halftone floor.
- Wave screens are the only remaining Python CMYK screen family.
- Maximum-attempt workloads and the visual density of stipple/TSP still need
  production timing and paper validation.

## Verification

Native stipple and TSP marks match Python `screen_channel` point-for-point at
eight-decimal precision for one and two overdraw passes. The MT19937 stream
matches Python `random.Random` for zero, small, negative, and above-32-bit
seeds. Shared-point routing, blank tone, point caps, cancellation, and
fixed-angle routing are covered. The complete .NET suite passes `235/235`.
