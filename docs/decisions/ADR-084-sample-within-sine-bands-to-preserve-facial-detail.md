# ADR-084: Sample within sine bands and use 5 mm default pitch for facial detail

- Status: accepted
- Date: 2026-12-14
- Amends: ADR-083
- Related: ADR-079, ADR-081, ADR-082, ADR-083

## Context

Color was strong and local contrast improved the result, but operator review
found the little boy's closed eyes looked open and detail across faces,
clothing, and background remained soft.

The critical failure was vertical sampling. Each row read channel tone only on
its center baseline. Closed eyelids are only about a millimeter tall and can
fall between `6 mm` baselines, so the screen filled the band from surrounding
skin values and left bright screen gaps that read as open eyes. Preview tone
preparation was also capped at 256 pixels, limiting source detail before
screening.

## Decision

- Before setting a row's local wave response, probe its channel tone and scene
  luminance at the baseline plus both `0.32 * pitch` offsets. Use the largest
  deviation from the row mean in each respective field.
- Combine mean-preserving channel detail at `1.4x` with signed scene-detail
  influence at `0.55x`, then normalize the row back to its target channel
  mean. Dark eyelid/lash features therefore add consistent luminance contrast
  while bright highlights remain available.
- Raise the default Tombow paper pitch from `6 mm` to `5 mm`, giving 482 rows
  for the Golden Sunset planning circle.
- Increase the default bounded CMYK live-preview tone resolution from 256 to
  512 pixels so narrow facial and background structures survive resampling.
- Keep placement-aware coverage-floor calibration and exact configured
  screening/export correspondence.

## Consequences

- Golden Sunset at Manual 200% now has 482 rows and `512 px` preview tone
  sampling. Three-pixel low-pass detail correlation rises to `0.854` from
  `0.716` before ADR-082 and `0.803` in ADR-083; two-pixel correlation is
  `0.742` versus `0.654` before ADR-082.
- Mean blurred RGB error is `0.076`, still roughly half the pre-calibration
  `0.154`. The extra light-ink floor at `5 mm` trades a small color difference
  for materially higher spatial detail.
- The four-program Golden Sunset set rises to `967` marks / `414,039` points.
  Exports remain below sample limits and within the same reach/ink envelope.
- `6 mm` and `8 mm` settings remain available from the pitch control or saved
  presets; this decision changes only the workspace default and preset.
- Physical four-pen overlay validation remains open.

## Verification

- `Band_probes_capture_a_feature_between_row_baselines` places a narrow
  between-baseline stripe and verifies that its row excursion increases
  relative to a control row.
- Existing coverage-range, continuous-row gating, placement, and reach tests
  remain green. Debug and Release suites pass `353/353`.
- Four audited programs publish at `967` marks / `414,039` points. Configured
  reach motion analysis reports zero problems and maximum ink envelope
  `183.448 mm` inside `184.150 mm`.
