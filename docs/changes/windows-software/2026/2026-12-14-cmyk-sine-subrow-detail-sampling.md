---
id: WSW-20261214-028
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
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
  - subrow-sampling
  - facial-detail
  - preview-resolution
  - tests
related:
  - ADR-079
  - ADR-082
  - ADR-083
  - ADR-084
---

# Sample within sine bands for closed-eye and image detail

## Summary

Every color-matched sine row now probes channel and scene-luminance detail
inside its band instead of reading only the center baseline. The default
Tombow pitch is `5 mm` and the default bounded CMYK preview resolution is
`512 px`, preserving closed eyelids, clothing structure, and background
detail more faithfully.

## Reason

The previous `6 mm` screen improved color and crispness but still made the
boy's closed eyes appear open. A thin closed-eyelid line can fall entirely
between row baselines; baseline-only tone sampling then fills the band with
surrounding skin tone, and the white spaces of the lattice read as sclera.
The 256-pixel preview tone field also discarded fine source structure before
the waves were generated.

## Implementation

- Probe channel tone and scene depth at each row's baseline and at
  `baseline +/- 0.32 * pitch`.
- Select the largest per-field deviation from the row mean, combine `1.4x`
  channel detail with `0.55x` signed scene-luminance detail, clamp, and
  renormalize to the row's target mean.
- Retain bounded values and placement-aware coverage-floor gain.
- Change the default Tombow paper pitch to `5 mm`.
- Raise the bounded live-preview tone resolution default from 256 to 512
  pixels. Explicit lower per-request resolutions remain available for tests
  and bounded callers.

## Verification

- Golden Sunset Manual 200% at `5 mm`: 482 rows / 512 px preview;
  three-pixel detail correlation `0.854` versus `0.716` before ADR-082 and
  `0.803` in ADR-083; two-pixel correlation `0.742` versus `0.654`.
- Color error is `0.076`, roughly half the pre-calibration `0.154`.
- Four programs publish at `967` marks / `414,039` points; configured-reach
  motion analysis reports zero problems, maximum ink `183.448 mm` inside
  `184.150 mm`.
- A dedicated between-baseline stripe regression verifies that sub-row probes
  change wave excursion.
- Debug and Release suites pass `353/353`.

## Struggles and rejected approaches

- Raising only the `1.8x` horizontal channel contrast was rejected because it
  amplified wave pattern without recovering tone that was never sampled.
- Positive-only shadow boosting was rejected because it reduced small-scale
  correlation and brightness control.
- Keeping `6 mm` as the default was rejected after the operator specifically
  requested better closed-eye and whole-image detail; `6 mm` and `8 mm` remain
  selectable.
- Changing planner resolution or G-code tolerance was rejected; this is a
  tone-sampling and preview-resolution problem, not a motion approximation
  problem.

## Risks and follow-up

- The `5 mm` set contains about 414k points, increasing planning/plotting time
  versus `6 mm` and `8 mm`.
- Sub-row probes increase CPU sampling by roughly threefold per row, still
  within the existing sample/time bounds.
- This improves fidelity to the source raster; it cannot recreate source
  detail absent from the input image or resolve features finer than the
  physical pen trace.
- Physical four-pen overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: sub-row channel
  and luminance probes, signed detail weighting, row-mean preservation.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs` and
  `CmykWorkspacePreviewService.cs`: 512 px preview default.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: 5 mm default.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`: between-baseline
  detail regression.
