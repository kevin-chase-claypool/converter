---
id: RPSW-20261221-012
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/deploy/rpi4/install-sender-release.sh
  - v2/deploy/rpi4/rotate-sender-token.sh
  - v2/tools/deploy-rpi4-sender.ps1
tags:
  - converter-v2
  - sender
  - ota
  - staged-update
  - hardware-authority
  - rollback
related:
  - RPSW-20261221-011
  - WSW-20261221-017
  - WSW-20261221-018
  - WSW-20261221-019
---

# Preserve desktop-ready Sender authority through staged OTA health checks

## Summary

The Sender OTA installer and token-rotation helper now accept the health
payload's actual boolean `hasHardwareAuthority` value instead of requiring
`false`. This lets the already configured desktop-ready Pi environment survive
a staged release restart without a false rollback.

## Reason

The live Pi was intentionally moved to the desktop-ready environment
(`EnableHardwareAuthority`, runtime controls, and commissioning enabled behind
the normal action gates). However, both maintenance helpers still treated any
`hasHardwareAuthority=true` response as unhealthy. Applying the next Sender
release with those helpers would have restarted successfully and then rolled
back because the environment's deliberate setting no longer matched the old
health assertion.

## Implementation

- `install-sender-release.sh` accepts `true` or `false` for
  `hasHardwareAuthority`, while still requiring a supported transport mode and
  a present `controllerProbe`.
- The installer never edits authority or commissioning variables; it preserves
  the root-owned mode-0600 environment file and reports that health passed with
  the preserved configuration.
- `rotate-sender-token.sh` uses the same authority-aware health predicate so
  token rotation remains usable with the deployed desktop-ready environment.
- No safety action gate is weakened: authority in the monitor does not bypass
  owner lease, fresh evidence, expected input baseline, profile, or
  commissioning guards.

## Verification

- `bash -n` passes for installer, token-rotation helper, and release pruner.
- Static inspection confirms both helpers accept either boolean while still
  requiring a supported mode and `controllerProbe`.
- Current HMI `3b9ed62b-dirty-20261222002032`
  (`bc6fef23…f25b7`) and Linux-ARM64 Sender
  `07fbe842-dirty-20261222000546` (`8601c5f5…d6943`) OTA bundles are staged by
  dry run only; no file was uploaded and no service was restarted.
- Live deployment waits for operator signal after the active print finishes.

## Struggles and rejected approaches

Temporarily setting authority false before deployment and restoring it after
would add two unnecessary restarts and a window where the configured system
differs from its intended state. Using `-NoRestart` would skip automatic
health verification and rollback, so it was also rejected for the normal apply
path.

## Risks and follow-up

- The OTA still preserves whatever environment is on the Pi. Operators must
  review `sender.env` separately before changing authority; this installer is
  not an authorization mechanism.
- Existing documentation describing the historical read-only staging state
  remains historical evidence; the current deployment guide records the
  desktop-ready authority-aware contract.

## Files

- `v2/deploy/rpi4/install-sender-release.sh`: authority-aware health and
  rollback-safe activation.
- `v2/deploy/rpi4/rotate-sender-token.sh`: matching rotated-service health.
- `v2/deploy/rpi4/README.md`: current staged configuration and apply contract.
