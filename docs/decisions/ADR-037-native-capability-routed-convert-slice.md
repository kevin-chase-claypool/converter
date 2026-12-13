# ADR-037: Route native Convert capabilities before the Python fallback

- Status: accepted
- Date: 2026-12-13
- Related: ADR-019, ADR-020, ADR-035, ADR-036

## Context

Converter V2 now has typed settings and a frozen Python parity corpus. The first
native conversion path must become executable without silently approximating
features that have not been ported. Replacing the Python bridge directly would
risk omitting fill, compensation, clip behavior, or rotating-bed planning.

## Decision

Add `ConverterV2.NativePlanning` as a separate Windows-native planning adapter.
The host uses a capability-routed backend:

```text
typed profile
    -> native capability check
        supported: native motion program + G-code
        unsupported: authoritative Python fallback
```

The initial native capability is deliberately narrow:

- manual source-page placement;
- flattened SVG outline paths;
- no fill or geometry post-processing;
- no bed compensation;
- M3/M5 pen contract without Z;
- fixed-bed XY output;
- planner-optimized contour ordering.

The native adapter produces one ordered `MotionProgram` used to emit G-code. It
records travel, pen, and drawing events with bed points and X/Y/A machine
positions. G-code and future planned-motion preview must consume this same
source instead of reconstructing motion independently.

Unsupported native inputs throw a typed capability rejection before output is
written. `HybridPlannerBackend` catches only that rejection and invokes Python.
Native runtime failures do not fall through because fallback could hide a real
safety or integrity defect.

The converter describes registration requirements from bed motion but does not
insert P111/P100 execution into a normal artwork program. Registration remains
controller/HMI-owned, matching the existing machine contract.

## Consequences

- The app can execute and test a real Python-free conversion path now.
- Existing production profiles continue to use Python until their required
  native capabilities exist.
- Native support expands by removing explicit capability rejects only when
  parity and tests cover the feature.
- Motion event data becomes the stable source for future G-code and preview
  agreement.
- Native and Python backend identity remain visible in `PlanningResult`.

## Verification

The native suite covers G-code contract commands, registration derivation,
motion events, cancellation, reach rejection, Python geometry-envelope
comparison, supported native routing, and explicit unsupported-profile fallback.
