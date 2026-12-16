# Converter V2 CMYK Set Audit and Publication

## Status

Converter V2 now has a native, Windows-side release gate for four-channel CMYK
G-code sets. It validates the shared machine identity, audits software
registration from emitted geometry, and publishes the four programs plus a set
manifest with rollback on commit failure.

Native image preparation and composite-aware CMYK separation are available as
the color-processing input, and the
rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave
fixed-angle generator and the ordinary-screen shared rotating-A generator are
native. The final physical four-pen overlay test remains open.

## Boundary

```text
four final channel programs
  -> exact C/M/Y/K set validation
  -> shared G54/frame/reach/profile/A-schedule identity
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

## Registration audit

Registration audit is enabled when corner fiducials are emitted. The workspace
checkbox starts unchecked. While it is off, the parser is skipped and the
report records
`Evaluated=false`, status `not_evaluated`, and physical registration
unverified; identity and motion checks remain active.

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
The audit proves self-consistency between emitted G-code, the declared
compensation reconstruction, and declared offsets. It cannot prove that a
physical pen's tip is offset relative to the machine frame; that requires the
five-cross A0 alignment coupon and the per-angle conversion in ADR-100.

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
- registration `evaluated`/`status` and, when enabled, audit metrics and mark
  geometry;
- optional `sharedAExactTrajectory` fingerprint, peak, travel, maximum step,
  angle, and identity when supplied by the shared-A generator;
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

The complete .NET suite passes `404/404`.
