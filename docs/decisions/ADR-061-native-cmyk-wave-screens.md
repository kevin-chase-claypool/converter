# ADR-061: Add native CMYK Wave screens

- Status: accepted
- Date: 2026-12-14
- Related: ADR-055, ADR-056, ADR-060

## Context

Wave is the final Python CMYK channel-screen family. It contains three
production geometry contracts (`waves_even`, `waves_fixed`, and
`waves_fidelity`) plus two stored legacy diagnostics (`waves` and `waves_zero`)
that are normally promoted to equidistant rows. All styles share tone and
depth sampling, white-paper masking, and exact stroke-clearance checks, while
their row baselines, phases, density gating, and tonal response differ.

## Decision

Add `CmykWaveScreen` as the single native Wave implementation:

- support all five stored styles and return explicit per-row metadata;
- preserve Python parity for tone/depth smoothing, local frequency and
  amplitude response, fidelity density dithering, contrast spikes, paper
  masking, and shortest-segment clearance;
- keep `waves` and `waves_zero` promoted to `waves_even` unless variable
  spacing is explicitly requested by a diagnostic caller;
- bound candidate rows and samples and honor cancellation;
- route Wave styles through `CmykFixedAngleGCodeGenerator` with the production
  C45/M67.5/Y22.5/K0 Wave angle map and one shared seed, while leaving legacy
  diagnostics on ordinary fixed-angle defaults and channel seed offsets;
- return row index, baseline, policy, period controls, depth intensity, and
  clearance scale so rotating-A planning can consume the native geometry.

## Consequences

- No current CMYK screen family requires the Python implementation when
  generating fixed-angle marks or four-channel fixed-angle G-code.
- Native Wave geometry matches the Python oracle without changing saved
  production recipes.
- Shared rotating-A CMYK planning remains a separate slice. It can reuse the
  native row contract rather than recovering row identities from G-code.
- Physical four-pen registration, ink spread, row clearance, and runtime on
  production-size Wave jobs remain verification work.

## Verification

Native Wave marks match Python `screen_channel` with identical topology and a
maximum coordinate difference below `1e-7 mm` across shared and per-row
`waves_even`, `waves_fixed`, non-tight and tight `waves_fidelity`,
`waves_zero`, and legacy `waves`. Fixed-angle routing, the production angle
map, internal audit, publication, and strict saved-G-code motion checks pass.
The complete .NET suite passes `255/255`.
