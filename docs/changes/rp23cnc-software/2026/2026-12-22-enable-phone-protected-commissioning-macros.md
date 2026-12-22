---
id: RPSW-20261222-001
date: 2026-12-22
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/app.js
  - hmi/operator-controls.js
  - hmi/server.py
  - hmi/deploy/xytheta-hmi-web.service
tags:
  - hmi
  - phone
  - operator-controls
  - commissioning
  - macro
  - p113
  - p116
  - home-register
  - pen-up-park
  - tailscale
  - safety
related:
  - ADR-108
  - RPSW-20261221-007
---

# Enable protected commissioning macros on the phone HMI

## Summary

The live phone **Pen tools** screen now enables **Home & Register** and
**Pen Lift & Park** when the Pi HMI reports its commissioning proxy enabled and
the Sender reports a connected, fresh, Idle controller with hardware and
commissioning authority and no active job. Each action requires a second
physical-safety confirmation and then reaches only its fixed guarded Sender
commissioning route.

## Reason

The deployed Sender reported `hasHardwareAuthority=true`, fresh `Idle`, and
`canRunCommissioningActions=true`, and the header showed `IDLE · READY`.
Nevertheless, both phone buttons were greyed out. `renderPen()` reused the
demo-only `canJog()` predicate in live mode, the HMI proxy had no route for
either macro, and its startup policy could not opt into them separately.

The Sender already implements the safe underlying operations. `G65 P113`
records home and registration evidence only after its exact wrapper completion
message and fresh Idle reports; `G65 P116` does the same for pen-clear and
off-bed park. Exposing arbitrary Sender access or executing commands in browser
JavaScript would bypass the single-authority and token-isolation boundary.

## Implementation

- Added shared `operator-controls.js` policy requiring runtime policy,
  hardware authority, `canRunCommissioningActions`, no active job, and a
  connected, fresh, Idle controller with no active operation. Requests are
  bodyless POSTs to two fixed allowlisted HMI paths.
- Replaced the live macro buttons' demo-only predicate with that policy. Demo
  behavior remains simulated and unchanged. Both live actions use explicit
  confirmations describing the commanded `G65 P113` or `G65 P116` motion.
- Added default-off `--allow-commissioning-macros` to `server.py`; it requires
  `--allow-runtime-controls`. The proxy maps only `home-register` and
  `pen-up-park`, claims and releases the owner lease server-side, supplies the
  exact Sender confirmation header, and allows 610 seconds for completion.
- Enabled the separate flag in the deployed web unit and made the OTA health
  gate require both policy flags.
- Updated the HMI, Sender API, Tailnet access, OTA, and ADR authorities.

## Verification

- Red regression: `node hmi/tests/smoke.cjs` failed on the fresh-Idle
  live-shaped snapshot because `data-action="home-park"` contained `disabled`.
- Green regression after the fix: `node hmi/tests/smoke.cjs` passed, including
  policy-off and stale-controller lockouts, confirmation-before-POST, both
  bodyless macro requests, and credential-free responses.
- `node --check hmi/app.js`, `node --check hmi/operator-controls.js`, and
  `node --check hmi/tests/smoke.cjs` passed.
- `py -3.13 -u -m unittest discover -s hmi/tests -p "test_monitor_proxy.py" -v`
  passed `36/36` tests. New cases cover default-off routes, unsafe flag
  combinations, same-origin and body rejection, unlisted paths, fixed upstream
  mapping, lease release, and exact confirmation headers.
- The complete HMI Python suite passed `75/75` tests on its final run.
- Read-only live inspection before deployment returned HTTP `200` from
  `/api/sender/monitor` with `serviceMode=grblhal-telnet`,
  `hasHardwareAuthority=true`, `controllerState=Idle`, probe fresh and
  `canRunCommissioningActions=true`.
- HMI-only OTA
  `196706ea-dirty-20261222174048` is active with rollback
  `7e1796f4-dirty-20261222172407`; archive SHA-256
  `76ed0fbff4635ee77775124c232278720ebc6cf1aaf28063f788345bf7aed99b`.
  Post-deploy checks found the web, user kiosk, settings, camera,
  display-power, battery-guard and Sender services active. The tailnet policy
  returned both flags true, remote UI assets contained the gate and fixed
  routes, and the installed web unit carried both flags. Sender telemetry stayed
  connected, fresh and Idle with commissioning capability true and no active
  operation. No macro POST was sent.

## Struggles and rejected approaches

- Reusing the Jog predicate made the controls look like a controller-state
  problem even though Jog is intentionally demo-only. Commissioning now has its
  own Sender-backed policy and does not unlock Jog.
- Folding the macro routes into `--allow-runtime-controls` would silently
  broaden existing runtime-only deployments. A separate dependent flag keeps
  the exposed motion surface explicit.
- Sending G-code or the commissioning confirmation header from the browser was
  rejected because it would reveal the action contract and weaken token and
  lease isolation.
- The first complete suite run hit a Windows socket reset on the pre-existing
  unlisted-POST negative case because the server rejects without reading the
  body. The test now accepts either HTTP 404 or that reset as proof of
  rejection; it passed three isolated repeats and the complete `75/75` rerun.
- No motion-producing POST was sent through the new HMI proxy during automated
  verification. The Sender's P113/P116 actions have separate supervised bench
  evidence, but a real phone request through this new relay still needs a
  planned, physically supervised acceptance run.

## Risks and follow-up

The Pi web unit now intentionally exposes both protected actions to every
authenticated client allowed by tailnet ACLs. The Sender still checks hardware
authority, commissioning enablement, fresh Idle state, input baseline, active
operation, and exact completion evidence, and the physical E-stop remains
independent. A P113 or P116 request may remain in flight for several minutes;
losing the phone page does not cancel a controller-owned macro that has already
started. Deployment and read-only live policy verification are recorded in
`hmi/README.md`; the supervised physical phone test remains open.

## Files

- `hmi/app.js`: live commissioning policy, confirmations and fixed requests.
- `hmi/operator-controls.js`: capability/state gate and two-path request map.
- `hmi/server.py`: default-off proxy, lease/confirmation handling and policy.
- `hmi/deploy/xytheta-hmi-web.service`: explicit deployed opt-in.
- `hmi/deploy/install-hmi-release.sh`: OTA health assertion.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: regressions.
- `hmi/README.md`, `hmi/deploy/OTA.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`,
  `docs/integration/TAILSCALE_ACCESS.md`,
  `docs/integration/INTERFACES.md`: current-state authorities.
- `docs/decisions/ADR-108-hmi-protected-commissioning-macros.md`: decision.
- `docs/project/ENGINEERING_LOG.md`: implementation and deployment event.
