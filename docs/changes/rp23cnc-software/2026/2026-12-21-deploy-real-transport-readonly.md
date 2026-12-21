---
id: RPSW-20261221-006
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - RPI4-HMI converter-v2-sender.service
  - v2/deploy/rpi4/install-sender-release.sh
  - v2/deploy/rpi4/rotate-sender-token.sh
tags:
  - rp23cnc
  - raspi
  - sender
  - grblhal
  - telnet
  - tailscale
  - readonly
  - ota
related:
  - RPSW-20261221-005
  - docs/report/lab-notes/2026-12-21-wireless-real-transport-readonly-qualification.md
---

# Deploy the real controller transport in read-only mode

## Summary

Deployed `ed3a7601-dirty-20261221214123` to RPI4-HMI and enabled the real
grblHAL Telnet transport only for observation. Windows verified fresh `Idle`,
zero-position telemetry over the tailnet while hardware authority, runtime
controls, and commissioning remained disabled.

## Reason

The mock/read-only probe qualified the network but could not exercise the real
Sender transport or its authenticated settings/session implementation. The
operator requested a wireless test while preserving the controller settings
currently selected in ioSender.

## Implementation

- Deployed the current ARM64 self-contained Sender release and verified the
  existing mock/no-authority health before changing environment.
- Backed up `/etc/converter-v2/sender.env`, enabled
  `GrblHalControllerTransport`, disabled the separate probe, configured the
  exact `ZA` asserted-input baseline, and kept hardware authority, runtime
  controls, and commissioning false.
- Preserved the bearer token, controller settings, wiring, and all unrelated
  environment values.
- Updated `install-sender-release.sh` and `rotate-sender-token.sh` so their
  health gates accept either mock or real grblHAL Telnet read-only mode while
  still requiring `hasHardwareAuthority=false`.

## Verification

- Pi service active; active release
  `ed3a7601-dirty-20261221214123`.
- OTA archive SHA-256 matched
  `e3b049f2ea886c244ad1e9313d79e5cff0bf079f7465549c3ac6c6e885e1df02`.
- Pi loopback and Windows tailnet `/healthz` both reported
  `serviceMode:"grblhal-telnet"`, `hasHardwareAuthority:false`, fresh
  connected Idle state, zero position, and runtime/commissioning capability
  false.
- `bash -n` passed for both updated deployment scripts.
- No controller command, macro, file upload/start, setting write, or motion
  occurred.

## Struggles and rejected approaches

The existing installer and token-rotation health gates were mock-only and
would reject a valid real-transport read-only service. Updating them was
preferred over weakening the no-authority requirement or deploying a token
rotation that could roll back healthy read-only transport. Enabling hardware
authority in the same step was rejected because the wireless observation test
is sufficient without physical motion.

## Risks and follow-up

- The deployment is observation-only; `$21=1` hard-limit behavior with the
  asserted `ZA` baseline remains unexercised.
- A motion test still needs explicit enabling of hardware authority and
  commissioning, physical workspace confirmation, and operator readiness at
  the E-stop.
- The release identifier includes `dirty` because unrelated untracked
  workspace paths made the deploy script dirty; the tracked source was the
  committed `ed3a7601` tree.

## Files

- `v2/deploy/rpi4/install-sender-release.sh` and
  `rotate-sender-token.sh`: no-authority health gates accept read-only real
  transport.
- `v2/deploy/rpi4/README.md`, service README, `v2/README.md`, and
  `SENDER_SUPERVISOR_API.md`: deployed current state.
- `docs/report/lab-notes/2026-12-21-wireless-real-transport-readonly-qualification.md`:
  deployment and wireless evidence.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: progress and
  verification.
