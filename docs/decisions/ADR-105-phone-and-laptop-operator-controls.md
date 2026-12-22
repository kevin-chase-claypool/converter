# ADR-105: Phone and laptop operator controls over the authenticated HMI

- Status: accepted
- Date: 2026-12-22
- Related: ADR-026, ADR-027, ADR-032, ADR-096
- Amends: the monitor-only HMI clauses of ADR-032 and ADR-096

## Context

The Pi HMI already had typed Sender routes for feed override and active-job
hold/resume/stop, but its proxy flag was disabled and both browser surfaces
kept Start locked. The operator can be away from the plotter and needs the
same practical play/pause/stop and feed controls from a phone and from the
laptop `/desktop/` view.

The Sender remains the only motion authority. Arbitrary command passthrough,
persistent controller-setting writes, jogging, homing, macros, recovery, and
registration must stay outside this operator channel.

## Decision

- Enable `--allow-runtime-controls` in the deployed `xytheta-hmi-web.service`.
- Keep the existing typed same-origin proxy routes for feed override,
  hold, resume, and stop.
- Add one fixed same-origin route,
  `POST /api/sender/jobs/{jobId}/start`, with no request body.
- The HMI server owns the owner lease during Start: it reads the job, claims
  the single lease with its server-side Sender token, runs Validate and
  Preflight only for states that require them, calls Start only after Ready,
  and releases the lease before returning the final response.
- Start is accepted only for `Uploaded`, `Validated`, `Ready`, or `Stopped`
  jobs. It never auto-recovers `Interrupted` jobs and never bypasses current
  Sender safety checks.
- Share operator policy and requests in `operator-controls.js`. Both the
  phone touch console and the laptop desktop console require policy enabled,
  hardware authority, runtime capability, and Sender-reported action state.
- Start additionally requires a fresh connected Idle controller and
  `canStartMotion=true`. Start and Stop use explicit confirmation; Pause,
  Resume, and feed changes follow Sender state immediately.
- Never expose a bearer token or owner-lease token to browser JavaScript.
  Reject cross-origin control requests, arbitrary job paths, bodies on Start,
  and invalid feed values.

## Consequences

- The phone and laptop views can adjust feed and pause, resume, or stop an
  active job, and can start an uploaded job after fresh validation and
  preflight.
- The HMI origin remains reachable only through the existing tailnet HTTPS
  exposure; enabling controls intentionally gives authenticated tailnet clients
  operator authority.
- Persistent settings, raw G-code, jogging, homing, registration, macros, and
  recovery remain unavailable through this proxy.
- A Converter V2 owner lease can temporarily block HMI Start until it expires;
  the Sender conflict is returned to the operator without weakening the
  single-owner rule.

## Verification

- Proxy tests cover default-disabled controls, same-origin enforcement,
  Uploaded -> Validated -> Ready -> Running ordering, lease ownership and
  release, invalid bodies, disabled states, and fixed-path allowlisting.
- Touch and desktop smoke tests cover Start/Pause/Resume/Stop, feed override,
  confirmation behavior, disabled policy, and absence of browser tokens.
- Live deployment verification is recorded in the dated lab note.
