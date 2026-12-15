---
id: WSW-20261215-001
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: superseded
components:
  - converter-v2
  - native-cmyk
  - waves-color
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - detail
  - color-reproduction
  - shared-carrier
  - 4mm
  - preview-state
  - tests
related:
  - ADR-086
  - ADR-087
  - ADR-088
  - WSW-20261214-030
  - WSW-20261214-031
---

# Restore calibrated CMYK sine detail at the accepted 4 mm pitch

> Superseded by `WSW-20261215-002` and ADR-089: strict row stationarity now
> prohibits tone-dependent envelope changes, tone-driven row deletion, and
> clipped-entry phase resets.

## Summary

Color-matched CMYK sine rows again use their measured tone-dependent
excursion, restoring facial, clothing, and background detail and color
coverage. The shared phase-locked carrier remains, uniform-tone rows stay
parallel on fixed baselines, the Tombow workspace default is `4 mm`, and
preview-view toggles no longer leave a false “Building...” state behind.

## Reason

The fixed `0.30 * pitch` excursion introduced to keep rows stationary removed
the calibrated depth response. Operator review of the Golden Sunset portrait
showed that detail had disappeared and color reproduction was poor. A
side-by-side 4 mm evaluation confirmed that keeping the shared carrier while
restoring the measured amplitude curve gives the best balance: stronger
detail/color response without bringing back independent row-phase noise.

During live verification, toggling the source photo or ink visibility also
left the status at “Building four-ink screen preview...” and left Cancel
preview enabled even though the view change was synchronous.

## Implementation

- Restore `0.06..0.44 * pitch` calibrated tone-dependent excursion, capped at
  `0.48`, while retaining six-point-per-cycle sampling, the `1.4x` channel and
  `0.55x` scene-luminance band probes, and row-mean preservation.
- Keep `CmykWaveScreen.CommonWavePhases` for the shared carrier and common
  starting phase. Tone changes only the calibrated frequency departure and
  amplitude; no random row phase or warp is reintroduced.
- Gate whole rows from mean tone rather than an extra dense-pitch gain, which
  had suppressed calibrated cyan response.
- Change the Tombow workspace default from `5 mm` to the accepted `4 mm`
  production pitch.
- Treat non-geometry preview toggles as synchronous scene updates so they do
  not set `IsPreviewing` or replace the completed summary.

## Verification

- Debug and Release suites pass `355/355`; Release solution build reports zero
  warnings and zero errors.
- Golden Sunset Manual `160%`, `4 mm`, `512 px`: effective C/M/Y/K coverage
  `0.169 / 0.556 / 0.613 / 0.452` against target
  `0.129 / 0.508 / 0.586 / 0.358`; channel/global RGB correlation and MAE are
  `0.700/0.769/0.148` at 2 px, `0.836/0.883/0.108` at 3 px,
  `0.915/0.944/0.088` at 6 px, and `0.928/0.956/0.083` at 12 px blur.
- Fresh export publishes four audited programs (`888` marks / `465,783`
  points), manifest `passed=true`, zero errors. Python configured-reach motion
  checks at `0.95 mm` pen and `177.8 mm` reach report no problems and maximum
  ink radii K `177.027`, C `176.991`, M `176.951`, Y `176.875 mm`.
- WPF/OpenGL runtime probe reports `64/64` temporal samples, complete
  framebuffer, and `NoError` on AMD Radeon 880M.
- Interactive preview inspection verifies visible faces, glasses, eyelids,
  clothing, and background structure; source/screened switching immediately
  restores the completed summary and disables Cancel preview.

## Struggles and rejected approaches

- Keeping the fixed `0.30 * pitch` amplitude was rejected because it erased
  detail and degraded color reproduction.
- Restoring the older independent per-row phase offsets was rejected because
  it broke the equidistant shared-carrier behavior; the hybrid keeps the
  shared carrier.
- Keeping the dense-pitch gain was rejected because it suppressed calibrated
  cyan response without improving the result.
- `3 mm` remains rejected for this portrait and `0.95 mm` Tombow pen after
  repeated striation checks; `4 mm` is the accepted production pitch.

## Risks and follow-up

- The absolute coverage floor of continuous full-width rows still leaves a
  modest positive cyan/magenta/yellow overprint bias relative to the separated
  target. Changing separation weights or lowering GCR was previously shown to
  make overall RGB error worse.
- Physical four-pen overlay validation on paper remains open; software
  registration and configured-reach checks do not replace it.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`
