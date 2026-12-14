# ADR-052: Audit and publish CMYK sets natively before screening migration

- Status: accepted
- Date: 2026-12-13
- Related: ADR-035, ADR-037, ADR-042, ADR-043, ADR-044

## Context

Python already screens CMYK artwork, emits four separate programs, validates
their shared frame and A schedule, reconstructs registration marks from G-code,
and writes a set manifest. Porting image separation and every screen algorithm
at once would delay reusable safety and file-release behavior that applies to
all future native CMYK producers.

## Decision

Add a native CMYK set boundary before native CMYK screening:

1. require exactly Cyan, Magenta, Yellow, and Black programs;
2. require shared G54, frame center, reach guard, compensation identity, final
   scale, and A-schedule identity;
3. parse registration crosses from final emitted G-code;
4. invert raw or row-locked bed compensation before comparing recovered marks;
5. enforce declared pen offsets, four non-collinear marks, translation,
   rotation, scale, RMS, and maximum residual gates;
6. publish staged G-code and manifest files with backup, install, and rollback.

The publisher consumes final channel G-code strings. Native separation and
screening will later produce those strings without changing the release gate.

## Consequences

- A Python-free native producer can reuse one audited publication path.
- Unsafe or misregistered channel sets cannot reach final filenames.
- The transaction protects both a prior G-code set and its manifest.
- Software registration is explicitly not physical registration; P100 remains
  the machine registration owner and a physical overlay test remains required.
- CMYK image preparation and screen generation remain open.
- The multi-file commit is rollback-safe but not one atomic filesystem rename;
  consumers must wait for successful completion.

## Verification

Tests cover identity mismatch, whole-ink translation, raw compensation
inversion, row-locked compensation inversion, successful publication,
pre-write audit blocking, forced mid-commit rollback, and a direct per-ink
maximum/RMS comparison with the Python registration oracle. The complete .NET
suite passes `173/173`.
