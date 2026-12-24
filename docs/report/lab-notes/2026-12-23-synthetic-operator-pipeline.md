# Lab Note: 2026-12-23 - Synthetic operator workflow and analyzer swarm

## Objective

Complete and verify every post-print pipeline stage that does not require the
physical fiducial ring installed or the camera mounted at its final position.

The work was split into four non-overlapping streams: workflow/SQLite store,
converter manifest sidecar, fiducial detector/orbit fit, and parent integration
for ink extraction, synthetic end-to-end promotion and HMI behavior.

## Hardware state

The owner reported the camera plugged in for electronic completeness, but
explicitly confirmed it still faces the ceiling and is not mounted to the
plotter. Read-only PI4-to-ESP checks returned camera state `ready`, `800x800`,
quality `80`. No still was retained or used as optical/metrology evidence. The
fiducial ring is not installed.

## Implemented pieces

| Stage | Module / surface | Hardware dependence |
|---|---|---|
| Optional operator state machine | `post_print/workflow.py` | None; injected synthetic adapter |
| Durable generation/transaction store | `post_print/store.py` SQLite/WAL | Local file only |
| Executed job sidecar | `converter_core/job_manifest.py`, `gcode.convert_file` | Converter plan only |
| Tag layout/audit/orbit fit | `post_print/fiducials.py` | Synthetic planar observations; OpenCV optional |
| Dark-ink centerline extraction | `post_print/ink_extraction.py` | Synthetic raster images |
| End-to-end promotion | `test_post_print_synthetic_pipeline.py` | None |
| Operator prompt demo | `hmi/app.js` | Explicit simulation |

## Commands and results

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest `
  software.tests.test_post_print_adjustment `
  software.tests.test_post_print_workflow `
  software.tests.test_post_print_fiducials `
  software.tests.test_post_print_ink_extraction `
  software.tests.test_post_print_synthetic_pipeline `
  software.tests.test_job_manifest -v
```

Result: **34 passed, 1 skipped**. The skip is the optional OpenCV adapter in
the Python 3.13 environment. Python 3.12 with OpenCV contrib passed the
fiducial suite **7/7**, including decoding all 20 IDs from the generated
ring preview.

Complete converter discovery:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  -m unittest discover -s software\tests -p "test_*.py"
```

Result: **873 tests passed, 2 skipped** in 295 seconds. The expected skips are
the OpenGL context and optional OpenCV adapter under Python 3.13.

```powershell
node hmi\tests\smoke.cjs
```

Result: passed. It now covers:

- verified demo completion shows the optional recalibration buttons;
- no scan starts before acceptance;
- Analyze runs registration → scan → Windows evaluation → change summary;
- finalization pauses awaiting operator approval and displays mean/max mesh
  delta plus baseline/candidate RMS;
- Apply increments the demo profile CAL-003 → CAL-004;
- keep-current releases the next job without scan or generation change;
- Keep Current after validation also preserves CAL-003 and starts no apply;
- all prior 16 views, offline lockouts, transport/settings and Back behavior.

### Workflow/store specifics

The state machine refuses the offer unless normal program end, sender drain,
controller Idle and confirmed pen park are all true and no alarm/abort exists.
Keep-current makes zero adapter calls. Acceptance makes exactly
`scan`, `sync`, `analyze`, `validate`. Exceptions become durable failed states.
Retry repeats the pipeline without consuming a generation until validation
passes. Activation is idempotent across restart.

SQLite tests cover atomic activation, stale snapshot rejection, file reopen and
protection of current plus two previous generations referenced by unresolved
jobs. Completed/old jobs stay pinned to their original generation; only a new
job after promotion pins `N+1`.

### Manifest specifics

The sidecar builder consumes a real `ProgramPlan` and emitted G-code text. It:

- pins SVG/G-code SHA-256, converter/settings identity and full compensation
  profile schema/fingerprint/SHA-256;
- preserves plan contour order and derives stable IDs from index plus geometry;
- records paper/bed/theta and controller-A samples;
- handles row-locked profiles by recovering the underlying full profile;
- pins an explicit identity profile when compensation is disabled;
- writes `*.job.json` atomically from `convert_file` without changing a single
  G-code byte.

### Synthetic analyzer specifics

The fiducial fit uses the current 20-tag, 18° pitch, 9° overall tilt:
B00=+9°, B19=−9° around the east placement datum. It rejects unknown, missing,
duplicate, low-quality and insufficient-coverage evidence, includes weighted
uncertainty and never claims absolute angular truth.

The ink extractor applies dark threshold, small-component removal, Zhang-Suen
thinning, skeleton graph traversal and polyline simplification. Two clean
synthetic thick lines become two `ObservedStroke` records with measured paper
lengths; small specks are removed.

The integration acceptance fixture uses the real residual/candidate/validation
functions. Accepted analysis pauses with candidate mesh-change data; explicit
approval then promotes generation 8 from baseline 7, keeps the completed
training job pinned to 7 and pins a fresh job to 8.

## Outcome

The hardware-independent share of ADR-021 is implemented and tested. The
operator contract, persistence, job identity, synthetic image analysis and
future-only generation promotion work end to end without hardware.

## Remaining

- Real mounted-camera intrinsics/FOV/pixel scale and captured ring decode.
- Real photographed ink extraction and tile registration.
- Pi sender/capture coordinator and Windows background service adapters.
- HMI backend connection, authenticated file synchronization and real profile
  activation.
- GUI save-path integration beyond `gcode.convert_file`.
- First-article physical ring/magnet-hole qualification and real compensation
  validation.
