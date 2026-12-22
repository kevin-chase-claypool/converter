# ADR-108: Explicit HMI proxy for protected commissioning macros

- Status: accepted
- Date: 2026-12-22
- Related: ADR-027, ADR-032, ADR-105
- Amends: the monitor-only macro clauses of ADR-032 and ADR-105

## Context

The real Sender already owns two typed, guarded commissioning actions:
`POST /api/v1/controller/home-register` sends only `G65 P113`, and
`POST /api/v1/controller/pen-up-park` sends only `G65 P116`. Both require the
owner lease, an exact `X-Commissioning-Confirm` value, real hardware authority,
commissioning enablement, a connected fresh Idle controller, no conflicting
operation and the configured asserted-input baseline. The Sender records
evidence only after the exact macro completion message and fresh Idle reports.

The deployed Pi reports `canRunCommissioningActions=true`, but the phone Pen
tools screen still rendered both controls disabled. Its buttons reused the
demo-only jog predicate, and the HMI proxy exposed no commissioning paths.

## Decision

- Add a default-off `--allow-commissioning-macros` HMI server flag. It is valid
  only with `--allow-runtime-controls` and is enabled explicitly in the
  deployed Pi web unit.
- Publish only two bodyless, same-origin HMI routes:
  `POST /api/sender/controller/commissioning/home-register` and
  `POST /api/sender/controller/commissioning/pen-up-park`.
- Map each route to its one fixed Sender commissioning endpoint. The HMI server
  claims and releases the owner lease with its server-side credential, supplies
  the exact fixed confirmation header, and allows up to 610 seconds for the
  Sender's guarded completion response.
- Never accept a command, macro number, confirmation value, header or upstream
  path from browser input. Never return the Sender token or owner-lease token.
- Enable the phone buttons only when the commissioning policy is on, hardware
  authority and `canRunCommissioningActions` are reported, no job is active,
  and the controller observation is connected, fresh, Idle and has no active
  operation. Require a second confirmation that describes the physical motion.
- Keep Jog, optical registration, recovery, arbitrary macros, G-code upload,
  persistent controller-setting writes and all other Sender operations outside
  the HMI proxy.

## Consequences

- An authenticated phone or laptop on the tailnet can invoke the same two
  guarded commissioning actions already available to Converter V2. Tailnet ACLs
  become part of the authority boundary for those actions.
- The Sender remains the only controller authority and still performs every
  hardware, safety-evidence, state and completion check. The HMI gate prevents
  misleading enablement but cannot bypass a Sender rejection.
- A P113 or P116 request can remain open for several minutes. HMI or network
  loss after the Sender accepts it does not cancel the controller-owned macro;
  operators must supervise the machine and use the independent physical stop.
- Generic checkouts and monitor-only deployments remain unable to invoke
  macros because both proxy flags default off.

## Verification

- The phone DOM regression failed before the fix on the live-shaped fresh Idle
  snapshot and passes after it. It verifies policy-off and stale-state lockouts,
  both confirmations, bodyless requests and the two exact HMI paths.
- Proxy tests verify default-off behavior, configuration dependency,
  same-origin and body rejection, fixed upstream allowlisting, lease ownership
  and release, exact confirmation headers and absence of either credential
  from browser responses.
- The live Pi was read-only inspected before deployment: it reported
  `hasHardwareAuthority=true`, fresh Idle state and
  `canRunCommissioningActions=true`.
- No motion-producing POST was sent through the new proxy as an automated
  check. A supervised physical phone request remains required acceptance
  evidence.
