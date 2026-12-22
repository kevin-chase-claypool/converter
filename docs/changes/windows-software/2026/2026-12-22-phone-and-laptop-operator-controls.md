---
id: WSW-20261222-001
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/operator-controls.js
  - hmi/server.py
  - hmi/app.js
  - hmi/desktop/desktop.js
  - hmi/deploy/xytheta-hmi-web.service
tags:
  - converter-v2
  - hmi
  - phone
  - laptop
  - operator-controls
  - start
  - pause
  - resume
  - stop
  - feed-override
  - tailscale
related:
  - ADR-105
  - WSW-20261221-022
---

# Add phone and laptop operator controls to the HMI

## Summary

The phone/touch view and laptop `/desktop/` view now share feed override and
Start/Pause/Resume/Stop controls through the authenticated Pi Sender. The
deployed HMI proxy is enabled for only those fixed operator routes.

## Reason

The phone transport deck already rendered feed and active-job controls, but
the Pi proxy disabled them and the deployed desktop Overview intentionally
remained read-only. The operator needs to monitor, adjust feed, pause/stop,
and start an uploaded job while away from the plotter.

## Implementation

- Added shared `operator-controls.js` policy and requests used by both UI
  surfaces. Controls require enabled proxy policy, hardware authority, current
  runtime capabilities, and Sender-reported state.
- Start additionally requires `canStartMotion`, connected/fresh Idle
  observation, no active job, and an Uploaded, Validated, Ready, or Stopped
  job. Start and Stop require confirmation.
- Added a bodyless, same-origin `POST /api/sender/jobs/{jobId}/start` HMI
  route. The server claims the single owner lease, runs Validate and Preflight
  as required, starts only from Ready, and releases the lease before replying.
- Enabled feed/hold/resume/stop and the Start route with
  `--allow-runtime-controls` in the deployed HMI unit.
- Added the operator deck to desktop Overview and Jobs, enabled the existing
  phone transport deck, and updated status/copy so it no longer claims the
  browser is read-only.
- Kept bearer tokens, owner-lease tokens, raw G-code, persistent controller
  settings, uploads, jogging, homing, macros, registration, and recovery out
  of browser access.

## Verification

- HMI Python suite: **68/68 passed**, including Start disabled-by-default,
  same-origin and body rejection, Uploaded -> Validated -> Ready -> Running
  ordering, owner-lease headers, lease release, and final response isolation.
- `node --check` passed for `operator-controls.js`, `app.js`, and
  `desktop.js`; touch and desktop smoke suites passed with feed and
  Start/Pause/Resume/Stop actions and confirmations.
- HMI OTA `529b73ac-dirty-20261222133931`, archive SHA-256
  `f7068673c1a3f6050cfc510642f564cb718d92111e389a2feea69932ab629feb`,
  installed and passed checksum/service/proxy health. Rollback is
  `097e7618-dirty-20261222004744`.
- Live `/api/sender/runtime-policy` returned `runtimeControlsEnabled=true`.
- Authenticated browser review through a loopback SSH tunnel showed the
  laptop operator deck with feed slider/−10/+10/100 and Start/Pause/Stop, plus
  the phone view header `RUNTIME CONTROL` and fixed feed/Start/Pause/Stop
  transport deck. Buttons were correctly disabled while the latest job was
  Completed and no active job existed.

## Struggles and rejected approaches

- The first proxy version returned the Start response before releasing the
  owner lease, creating a small race for a following request. The route now
  releases the lease before relaying the final outcome.
- Letting browser JavaScript send arbitrary `/jobs/{id}/start` calls directly
  to the Sender would expose owner-lease orchestration or weaken the
  single-owner boundary. Start remains a fixed HMI-server transaction.
- Automatically recovering Interrupted jobs was rejected; they remain on the
  separate reviewed recovery path.

## Risks and follow-up

- Live proxy/UI activation was verified with no active job. The first real
  HMI-originated Start, feed change, hold, resume, and stop remain to be
  observed on the next suitable print.
- An unexpired Converter V2 owner lease can block HMI Start with a Sender
  conflict until it expires; the single-owner rule is intentionally preserved.
- Enabling the proxy grants operator authority to every authenticated client
  that can reach the tailnet-only HMI. Tailscale access must remain private.

## Files

- `hmi/operator-controls.js`: shared policy and typed same-origin requests.
- `hmi/server.py`: operator Start orchestration and fixed route allowlist.
- `hmi/app.js`: phone Start action and current runtime copy.
- `hmi/desktop/desktop.js`, `desktop.css`,
  `theta-turnstone-desktop.css`, `desktop/index.html`: laptop operator deck.
- `hmi/deploy/xytheta-hmi-web.service`: enables the typed operator proxy.
- `hmi/deploy/install-hmi-release.sh`, `hmi/tools/deploy-rpi4-hmi.ps1`: bundle
  and health-gate the new module and policy.
- `hmi/tests/test_monitor_proxy.py`, `smoke.cjs`, `desktop_smoke.cjs`:
  proxy, phone, and laptop contract coverage.
- `docs/decisions/ADR-105-phone-and-laptop-operator-controls.md`: authority and
  scope decision.
- `hmi/README.md`, `hmi/deploy/OTA.md`,
  `docs/integration/INTERFACES.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`,
  `v2/deploy/rpi4/README.md`: current-state documentation.
- `docs/report/lab-notes/2026-12-22-hmi-phone-laptop-operator-controls.md`:
  live deployment and UI evidence.
