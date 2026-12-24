---
id: WSW-20261223-002
date: 2026-12-23
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: implemented
components:
  - camera-inspection
  - hmi
  - docs/decisions/ADR-021-optional-post-print-recalibration-workflow.md
tags:
  - post-print
  - calibration
  - operator-workflow
  - compensation-mesh
  - ease-of-use
  - activation
related:
  - ADR-021
  - ADR-020
  - WSW-20261223-001
---

# Define optional per-print recalibration and immediate future-print activation

## Summary

Defined the operator-controlled workflow for every completed print. The job
runs with pinned `c_old`. After normal completion and confirmed safe pen park,
the UI first asks whether to create a new compensation mesh. Keep-current is
the default and skips scanning. If the operator chooses **Create and apply
validated mesh**, Pi scans/syncs, Windows computes and validates
`c_candidate = c_old + delta_camera`, and a passing result is durably activated
as `c_new` for future unstarted jobs. Declining, insufficient evidence or
failed validation keeps `c_old`.

## Reason

The previous technical sequence could inspect every completed print or make
the operator navigate to a separate calibration workflow. The owner requires
ease of use: offer the choice immediately after each print, do nothing unless
accepted, then update the future-print profile without requiring manual file
handling if validation passes.

## Implementation

This change records the interface decision. Its offline/synthetic
implementation landed under `WSW-20261223-003`.

- `ADR-021` defines the eight-step state transition, default, explicit scoped
  approval, failure behavior, future-print boundary and crash-safe activation
  rules.
- HMI/touchscreen, camera architecture, inspection plan and roadmap now show
  the optional prompt before capture rather than automatic scanning.
- The second button is explicit approval to attempt one validated update; it
  cannot activate missing, ambiguous, failed or insufficient evidence.
- Jobs already generated/submitted/running stay pinned to the profile used
  for that job. Immediate activation affects only new G-code generation and
  future unstarted submissions.

## Verification

The offline state machine, durable store, manifest sidecar, synthetic analyzers,
end-to-end promotion and HMI demo are verified under `WSW-20261223-003`. Live
hardware adapters remain unimplemented.

## Struggles and rejected approaches

- Auto-scanning every completed print was rejected because it spends time and
  storage without operator intent.
- Waiting until after a candidate is generated for the only operator decision
  adds friction the owner does not want. The accepted choice explicitly
  scopes both the calibration attempt and automatic promotion only when all
  validation gates pass.
- Applying the new profile to an already generated next job would break
  profile pinning; such a job must be regenerated before it can use `c_new`.

## Risks and follow-up

- Implement an offline synthetic state-machine milestone first: decline,
  success/activate, validation failure, camera/Windows recovery, cancel and
  idempotent restart.
- Then add converter manifest emission, Pi sender/capture coordinator,
  Windows worker and durable generation/activation store.
- Ordinary artwork may lack enough independent coverage. The UI must clearly
  report insufficient evidence and may offer a separately approved validation
  print; it must never invent a mesh update.
- Activation transaction, profile pinning and rollback require hardware/Pi
  integration testing before production use.

## Files

- `docs/decisions/ADR-021-optional-post-print-recalibration-workflow.md`
- `camera-inspection/architecture.md`, `inspection.md`,
  `IMPLEMENTATION_PLAN.md`, `roadmap.md`, `touchscreen.md`
- `hmi/README.md`
- `docs/project/ENGINEERING_LOG.md`
