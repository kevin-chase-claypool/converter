# ADR-018: Optional intersection-aware stroke router

- Status: accepted and implemented; physical over-ink validation pending
- Date: 2026-12-11

## Context

Endpoint joining only merges contours whose ends meet within the path-join
tolerance. Picture2Plotter artwork commonly ends one short stroke in the middle
of another, producing thousands of unavoidable M3/M5 cycles under endpoint-only
joining.

Splitting every segment at every crossing creates a valid graph but does not
scale to dense scribble artwork. A live 19,826-path source expanded to 1.34
million graph nodes and a 4.6 million-point route when all crossings were
included.

## Decision

Keep endpoint joining as the default transform. Add a separate opt-in setting,
**Route intersecting strokes (keep pen down)**, with these contracts:

- Open artwork may be split at true segment crossings and at
  endpoint-to-segment projections within `Path join tolerance mm`.
- Routing stays on existing segment geometry except for snapped T-junction
  connectors no longer than that tolerance.
- Each connected open component becomes one pen-down traversal.
- Components with zero or two odd vertices use an Euler route. Components with
  more odd vertices use a minimum spanning-tree T-join and retrace existing
  edges where graph parity requires it.
- Closed contours preserve their original planning. Wave, registration, and
  generated-fill trails retain their specialized behavior.
- `ArtworkTrail` and `InkTrail` provenance is preserved; different inks are
  routed independently.
- For inputs above 50,000 source segments, endpoint-to-stroke T-junction
  routing remains enabled but incidental crossing-to-crossing splitting is
  suppressed. This is the dense-crossing guard.
- G-code and preview statistics report contour counts, components, junctions,
  connector length, retraced length, and whether the dense guard was active.

The router is off by default because retracing existing geometry can darken
ink, and because the movement stays on a connected component rather than
guaranteeing the original contour order.

## Consequences

- Dense Picture2Plotter jobs can replace thousands of toolhead cycles with
  hundreds, reducing pen-dwell and handshake time substantially.
- The routed program may be longer than the source path because it retraces
  existing edges, and portions may receive heavier ink coverage.
- The route is not a globally optimal Chinese-postman solution for large
  components. The spanning-tree T-join is a bounded deterministic
  approximation.
- Sparse vector artwork still receives full crossing routing. Dense artwork
  deliberately leaves mid-stroke X-crossings un-split to avoid path explosion.
- No controller command, unit, coordinate frame, or P100 registration behavior
  changes.

## Verification

Synthetic T, X, hairline-T, visible-gap, ink-group, semantic-trail, planner,
and G-code tests pass. The live family source reduced from 17,888 endpoint-joined
contours to about 868 planned pen-down routes, with roughly 27% retracing.

A physical coupon must verify junction quality, over-ink, legibility, and the
absence of unintended marks before the route becomes a recommended or default
production mode.
