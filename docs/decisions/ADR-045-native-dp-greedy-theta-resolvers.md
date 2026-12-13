# ADR-045: Isolate native DP and greedy resolver selection

- Status: accepted
- Date: 2026-12-13
- Related: ADR-037, ADR-041, ADR-044

## Context

Native optimized motion initially supported only the axis-cost rTheta resolver.
DP and greedy profiles therefore fell back to Python despite sharing the same
geometry, compensation, motion-event, and G-code contracts.

The two algorithms need whole-contour state, candidate lattices, smoothing, and
post-processing. Embedding them directly in the motion emitter would make the
solver harder to verify and expand.

## Decision

Add an isolated `DpGreedyThetaResolver` that returns per-point theta and
per-segment strategy arrays.

The greedy resolver uses per-segment axis-lock/tangent candidates followed by
configured smoothing. The DP resolver uses a Viterbi lattice with tangent,
axis-lock, and optional hold-grid candidates.

Both:

- resolve from nominal geometry only;
- preserve the incoming travel orientation as the first draw pose;
- run center-hold and hard bed-step post-processing;
- feed the existing motion-event, compensation, reach, G-code, and playback
  paths.

## Consequences

- Optimized rTheta, DP, and greedy profiles are all native.
- DP/greedy sequence logic is testable without G-code or OpenGL.
- The first orientation is deliberately pinned to travel rather than performing
  an implicit pen-down relocation.
- Full theta-aware multi-contour ordering and monotonic entry scheduling remain
  separate work.

## Verification

Focused tests enforce sequence step bounds for both resolvers. Native plans pass
the saved-G-code motion guard, emit axis-lock motion, and have Python parity
scenarios.
