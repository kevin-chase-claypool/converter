# Converter V2 CMYK Set Audit and Publication

## Status

Converter V2 now has a native, Windows-side release gate for four-channel CMYK
G-code sets. It validates the shared machine identity, audits software
registration from emitted geometry, and publishes the four programs plus a set
manifest with rollback on commit failure.

Native image preparation and composite-aware CMYK separation are available as
the color-processing input, and the
rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave
native generator set routes every workspace style through the shared rotating-A
generator. The fixed-angle generator remains an internal/low-level parity path.
The final physical four-pen overlay test remains open.

## Boundary

```text
four final channel programs
  -> exact C/M/Y/K set validation
  -> shared G54/frame/reach/profile/A-schedule identity
  -> planned pointwise A check plus emitted A-sequence hash verification
  -> registration-mark recovery and compensation inversion
  -> translation/rotation/scale/residual audit
  -> staged durable writes
  -> backup + install + rollback transaction
  -> four G-code files + <stem>-set.json
```

The publisher does not connect to a controller and does not grant sender or
motion authority. P100 remains the physical registration owner; this audit is
software geometry evidence only.

## Set identity

Every program must declare:

- `G54`;
- one identical frame center;
- the same machine reach, compensation reserve, pen radius, and planning radius;
- the same final artwork scale;
- the same A-schedule identity;
- the same bed-compensation profile fingerprint, including no profile.

Expected frame center, profile fingerprint, reach, row angles, and per-ink pen
offsets can be supplied explicitly. A mismatch blocks the set before any output
file is replaced.

For workspace shared-A sets, the publisher receives the exact
`SharedThetaSchedule` through `SharedThetaTrajectory` and the planned
per-program draw counts/A-sequence hashes through
`SharedATrajectoryEvidence`. The generator already checked every planned
pen-down/draw paper point against that schedule within `0.01` bed degree. The
publisher now parses every G1 movement made while pen-down and requires the
actual modal A sequence and length to reproduce the planned hash exactly.
Header identity alone is not accepted as proof that the four G-code streams
share the commanded A axis.

Hash evidence is used instead of recovering paper X by inverting bed
compensation. The measured compensation field is a local-neighbour spatial
fit whose inverse can be non-unique near steep or discontinuous regions.
Registration recovery retains compensation inversion for its physically
tolerant cross check; it is not reused as the exact A-sequence proof.

## Registration audit

The parser reads `(registration mark id=... arm=... center=... offset=...)`
comments and reconstructs the first and last pen-down machine points for each
arm. It supports machine shapes with `parked_a_rotates_xy` enabled or disabled.

When a bed-compensation profile is configured, recovered machine points are
inverted through the same fixed-point relation used by the planner:

```text
machine = R(theta) * bed + correction(theta, bed)
```

Row-locked profiles are reconstructed per ink from the declared row angle, or
the C15/M75/Y0/K45 screen default when no row angle is present.

Each channel must provide at least four complete marks with both horizontal and
vertical arms. The audit requires:

- identical mark IDs across all four inks;
- non-collinear, non-coincident marks;
- matching expected centers and declared per-ink offsets;
- one correctly applied pen offset;
- normalized per-mark residual RMS at most `0.05 mm`;
- maximum residual and absolute translation at most `0.10 mm`;
- rotation and scale within the radius-derived `0.10 mm` envelope.

The report records per-ink translation, rotation, scale, RMS, maximum residual,
pen-offset error, arm endpoints, and per-mark residuals.

## Transactional publication

The publisher writes to hidden staging and backup directories on the target
volume. All channel programs and the manifest are flushed before commit.

Commit sequence:

1. move every existing target into the backup directory;
2. move each staged G-code file into its final name;
3. move the staged manifest into place.

Any failure deletes newly installed files and restores every backup. If rollback
itself cannot complete, the backup directory is preserved and the operation
throws an aggregate rollback error rather than deleting recovery data.

This is a rollback transaction, not a filesystem-wide atomic multi-file rename.
Another process can observe the short commit interval, and the caller must not
treat the set as finalized until `PublishAsync` returns successfully.

## Manifest

`<stem>-set.json` records:

- transaction identity and UTC publish time;
- profile identity and settings fingerprint;
- shared frame/reach/compensation/A-schedule identity;
- per-ink identity;
- registration audit metrics and mark geometry;
- optional `sharedAExactTrajectory` fingerprint, peak, travel, maximum step,
  angle, and identity when supplied by the shared-A generator;
- `sharedAProgramEvidence` with six-decimal precision, per-program draw counts,
  and SHA-256 hashes of the planned/emitted motor-A sequences;
- `auditScope`, including `shared_a_trajectory_pointwise` for shared-A sets;
- exact output paths, SHA-256 hashes, and byte counts;
- `pending physical four-pen test`.

The publisher never includes bearer credentials, sender state, controller
commands, or motion authority.

## Verification

- clean four-ink identity and registration set passes;
- frame or A-schedule mismatch blocks the set;
- a whole-ink translation fails the registration residual gate;
- raw and row-locked compensation both invert back to the declared marks;
- per-ink maximum and RMS residuals match the Python registration oracle;
- the existing Python layer-set and G-code-overlay suites pass `14/14`;
- successful publication writes four programs and a manifest;
- blocked audit leaves the prior set untouched;
- an injected third-move failure restores every prior file.
- a one-motor-degree A-word mutation changes the emitted sequence hash and is
  blocked even though its headers and schedule identity still match;
- the production-profile Golden Sunset/fam3 regeneration publishes four
  `shared-a-bf803e9d560f` files; independent parsing reproduces every
  `sharedAProgramEvidence` hash and all four files pass the strict motion
  checker.

The complete .NET suite passes `381/381`, including pointwise shared-A
rejection of one altered drawing A value.
