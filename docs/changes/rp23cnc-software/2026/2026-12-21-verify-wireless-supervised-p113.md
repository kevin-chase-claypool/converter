---
id: RPSW-20261221-007
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
  - hardware
status: verified
components:
  - RP23CNC/RP23U5XBB V1.01
  - RPI4-HMI converter-v2-sender.service
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs
tags:
  - grblhal
  - sender
  - p113
  - home-register
  - p100
  - tailscale
  - wireless
  - commissioning
related:
  - RPSW-20261221-006
  - RPSW-20261221-004
  - docs/report/lab-notes/2026-12-21-wireless-supervised-p113.md
---

# Verify supervised wireless P113 HOME + REGISTER

## Summary

A Windows request over Tailscale successfully executed `G65 P113` through
the RPI4-HMI Sender and isolated Ethernet controller link. P100 magnetic
registration and the P113 wrapper acknowledged completion, and the service
was returned to no-authority read-only observation.

## Reason

The real Sender transport and its read-only observation path were deployed,
but physical commissioning-motion and exact controller completion handling
had only fake-controller evidence. The operator confirmed the bed and travel
envelope were clear, no pen was installed, and the E-stop was ready.

## Implementation

- Temporarily enabled hardware authority and commissioning while preserving
  the controller's current ioSender settings, expected `ZA` baseline,
  disabled runtime controls, and single real transport session.
- Submitted only the typed `/api/v1/controller/home-register` request from
  Windows over Tailscale with bearer, owner lease, and exact confirmation
  header.
- Restored hardware authority and commissioning to false immediately after
  completion and restarted the service in read-only observation mode.
- Did not change any RP23CNC setting, wiring, firmware, or installed ioSender
  configuration.

## Verification

- HTTP 200 after 176.6 seconds.
- Exact P113 wrapper completion observed:
  `[MSG:P113 HOME + REGISTER wrapper complete]`.
- P100 acknowledged outer-magnet G54 A0 registration, center registration,
  and HOME + REGISTER completion.
- Post-move fresh status: connected Idle, no error,
  `MPos X=-229.825 Y=-193.450 Z=0.000 A=8662.959`.
- No alarm occurred with the selected `$1=25`, `$37=10`, `$21=1`,
  `$121=300`, and steady `ZA` baseline.
- Restored health: active `grblhal-telnet`,
  `hasHardwareAuthority=false`, `canStartMotion=false`,
  `canRunCommissioningActions=false`, no active job or owner lease.
- Evidence:
  `docs/report/lab-notes/2026-12-21-wireless-supervised-p113.md`.

## Struggles and rejected approaches

No P113 execution failure occurred. The health snapshot was intentionally
stale while the single transport session awaited the terminal response; a
second diagnostic connection was rejected because it would violate the
single-controller-session boundary.

## Risks and follow-up

- P113 validates wireless commissioning and P100 registration, not loaded
  tooth-skip improvement, hard-limit trip behavior, or production job safety.
- P113 parks at bed center and does not prove pen-clear or off-bed park.
- Volatile safety evidence was cleared by the post-test restart and authority
  remains off.
- A separate supervised `G65 P116` run is required to exercise P115
  clear-completion and off-bed park through the same typed route.

## Files

- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs`:
  exercised P113 command and exact completion path.
- `docs/report/lab-notes/2026-12-21-wireless-supervised-p113.md`: complete
  bench evidence and configuration backups.
- `docs/report/lab-notes/README.md`, current Sender/deployment docs,
  `docs/project/ROADMAP.md`, and `docs/project/ENGINEERING_LOG.md`: verified
  result and remaining motion boundary.
