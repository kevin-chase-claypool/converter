# Lab Note: 2026-12-23 - Offline post-print synthetic inspection

## Objective

Verify the first Windows-side post-print adjustment seam without camera motion,
live machine commands, physical image processing or profile activation.

## Configuration

- Working tree milestone: `WSW-20261223-001`.
- Interpreter: Windows Python `3.13.13`.
- New module: `software/converter_core/post_print/`.
- Test module: `software/tests/test_post_print_adjustment.py`.
- Baseline: synthetic non-identity `theta-bed-compensation-v2` profile with
  four 90-degree angle slices and five spatial samples per slice.
- Geometry: twelve disjoint open strokes per pattern, three non-collinear
  groups at each of `0`, `90`, `180` and `270` bed degrees.
- Registration: synthetic bed RMS `0.03 mm` / maximum `0.08 mm`, and paper RMS
  `0.02 mm` / maximum `0.06 mm`, both local to the fixture.

Exact command:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  -m unittest software.tests.test_post_print_adjustment -v
```

## Procedure and results

### Residual recovery

The generated ink coordinates differed from the executed paper trajectories
by known fields:

| Fixture | Applied field | Measured result |
|---|---|---|
| Translation | constant `(0.45, -0.30) mm` | Mean, RMS and maximum matched independently calculated values within `1e-9`; all 60 executed samples matched |
| Rotation | `0.08 deg` about the origin | Mean, RMS and maximum matched independently calculated values within `1e-9`; all 60 executed samples matched |
| Center offset | `(0.80, -0.60) mm` mapped through the rotation-center error model | Mean, RMS and maximum matched independently calculated values within `1e-9`; all 60 executed samples matched |

### Candidate and held-out validation

Candidate fitting added the residual-derived machine correction to the
approved baseline mesh. Each case used one training pattern and two independent
held-out patterns, with two jobs per held-out pattern.

| Fixture | Baseline RMS | Candidate RMS | Candidate maximum | Repeatability RMS |
|---|---:|---:|---:|---:|
| Translation | `0.540832691 mm` | `0.000000000 mm` | `0.000000000 mm` | `0.000000000 mm` |
| Rotation | `0.066895512 mm` | `0.000000000 mm` | `0.000000000 mm` | `0.000000000 mm` |
| Center offset | `1.414213562 mm` | `0.000000000 mm` | `0.000000000 mm` | `0.000000000 mm` |

Those zero values are a consequence of exact, noiseless affine synthetic
fields and an angle-matched grid. They are not expected camera or machine
performance. The fit/validation assertions intentionally used synthetic gates
of `0.02 mm` RMS / `0.05 mm` maximum for translation and rotation and
`0.05 mm` RMS / `0.10 mm` maximum for center offset.

### Refusal and safety cases

- Two identical reference strokes and their observations were recorded as
  `overlapping_reference_strokes`; neither reference was matched and neither
  produced fitted samples. The other ten strokes still matched.
- Removing one observation and adding a distant ink mark reported one missing
  stroke, one extra observation, and positive missing/extra lengths. Candidate
  eligibility became false.
- A measured paper transform differing by `1.5 deg` and
  `(3.0, -2.0) mm` produced a maximum sample-point delta greater than `3 mm`,
  set `paper_registration_changed`, and blocked a permanent candidate while
  the registered paper residual remained near zero.
- Changing the supplied profile, pinned fingerprint, manifest hash or
  pre-park capture flag raised `PostPrintContractError`.
- A candidate validated on only one independent pattern with no repeated jobs
  failed the independent-pattern and repeatability gates. Explicit approval
  raised `ApprovalGateError`; explicit rejection returned no generation and no
  profile.
- The successful approval review advanced only the caller-supplied generation
  from 7 to 8, retained the baseline JSON byte-for-byte, and recorded
  `effective_scope: future_prints_only`,
  `activation_performed: false` and
  `applied_to_completed_job_ids: ()`.

The complete new suite passed **8/8 tests**.

Repository verification after documentation updates:

- new plus existing bed-compensation and rotation-calibration suites:
  **75/75 passed**;
- complete converter discovery: **846 tests passed, one expected
  OpenGL-context skip**;
- documentation index rebuild/check: passed for **626 change notes**.

## Outcome

The offline record-to-residual-to-candidate-to-validation-to-review path is
implemented and verified for synthetic fixtures. It does not read camera
frames, write a profile store, emit G-code, import a motion transport or
command the plotter. No physical tolerance or improvement claim follows from
this test.

## Follow-up

Integrate real registered centerlines from captured stills. Production policies
and adaptive mesh density require measured camera scale, registration
uncertainty and independent physical prints.
