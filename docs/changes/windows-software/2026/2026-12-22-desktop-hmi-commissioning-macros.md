---
id: WSW-20261222-016
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/desktop/desktop.js
  - hmi/desktop/index.html
  - hmi/index.html
  - hmi/tests/desktop_smoke.cjs
tags:
  - hmi
  - desktop
  - converter-v2
  - commissioning
  - p113
  - p116
  - macros
related:
  - WSW-20261222-013
  - RPSW-20261222-001
---

# Expose guarded commissioning macros in the desktop Device console

## Summary

The desktop browser console—and therefore Converter V2's embedded Device
webview—now shows a **Protected commissioning** card with **Home & Register
(G65 P113)** and **Pen Up & Park (G65 P116)**. Buttons require a second
confirmation click and use the existing fixed same-origin Pi proxy routes,
owner lease, hardware authority, Idle freshness, and exact Sender confirmation
headers.

## Reason

The phone/touch HMI already implemented both protected macros, but the separate
desktop renderer did not render them. Converter V2 Device therefore had no
macro controls even when the Sender and proxy advertised them.

The ordinary feed/Pause/Stop controls remaining gray after a completed job was
expected fail-closed behavior: no active or Ready job existed after Sender
restart. Macros are available independently from a job when the controller is
connected, fresh, Idle, and commissioning capability/policy are enabled.

## Implementation

- Desktop runtime policy now tracks `commissioningMacrosEnabled` alongside
  `runtimeControlsEnabled`.
- Overview renders a Protected commissioning card using the shared
  `XYThetaOperatorControls.canRunCommissioning` predicate and
  `requestCommissioningAction` client.
- Home and Pen actions use two-click confirmation with explicit clear-bed/
  pen-lift wording. Disabled status explains which authority/policy/controller
  condition is missing.
- Existing `handleOperatorAction` dispatch accepts the macro actions even with
  no active job; runtime Start/Pause/Stop and feed controls retain their
  existing job/state requirements.
- Entry-page asset version advances to `20261222-penstate2` so an already
  loaded penstate1 page receives the desktop script.

## Verification

- Desktop smoke now advertises commissioning policy/capability, asserts both
  macro buttons render enabled for a connected fresh Idle controller, requires
  the second confirmation click, and verifies POSTs to the two fixed
  `/api/sender/controller/commissioning/...` paths.
- Existing feed/start/pause/resume/stop desktop control tests continue to pass.
- HMI OTA `ff695f96-dirty-20261222215652` installed over rollback
  `9fa5bf8e-dirty-20261222215121`, archive SHA-256
  `e0e4a24c07ac67330296efe143090977a5f082512daaf81023ac590a2f6ebfeb`.
  Tailnet desktop HTML serves `penstate2`, the script contains both macro
  actions, proxy policy reports runtime/commissioning enabled, and live Sender
  observation reports connected, fresh Idle with no active operation and
  `canRunCommissioningActions=true`.

## Struggles and rejected approaches

- Adding duplicate macro request code to Converter V2 host was rejected; the
  embedded desktop HMI already shares the validated operator-control client.
- Enabling runtime Start/Pause/Stop without an active/Ready job was rejected.
  Commissioning authority is separate from job authority.
- Reusing penstate1 asset URLs was rejected because a browser could retain the
  prior desktop script despite no-store policy.

## Risks and follow-up

- HMI deployment of `penstate2` must be followed by one page reload on phone or
  desktop. Physical macro execution still requires the operator's explicit
  confirmation and a clear machine envelope.
- Start requires an Uploaded/Validated/Ready/Stopped candidate job; Pause/feed
  require Running/Held. With only a completed historical job, those remain
  gray by design.

## Files

- `hmi/desktop/desktop.js`: policy state, macro card, confirmations, requests.
- `hmi/index.html`, `hmi/desktop/index.html`, and
  `hmi/tests/test_monitor_proxy.py`: penstate2 asset identity.
- `hmi/tests/desktop_smoke.cjs`, `hmi/README.md`, and
  `docs/project/ENGINEERING_LOG.md`: coverage and operator behavior.
