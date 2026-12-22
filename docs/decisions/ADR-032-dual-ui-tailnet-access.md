# ADR-032: Separate touch and browser UIs behind tailnet-only Serve

- Status: accepted
- Date: 2026-12-12
- Amended by: ADR-105 for operator controls on both HMI surfaces
- Refines: ADR-024, ADR-027, ADR-029

## Context

The Touch Display 2 console is intentionally optimized for a fixed 720×1280
portrait viewport and touch targets. That layout is not an effective laptop
browser console. Making one responsive page serve both contexts would either
weaken the touch workflow or leave the browser experience crowded and
operator-inefficient.

The Pi services are bound to loopback. Windows needs an authenticated path to
the HMI and sender without exposing the house LAN or internet.

Tailscale Serve initially failed when the Pi had `ShieldsUp=true`: Tailscale
accepted discovery traffic but returned a peer rejection for Serve TCP traffic.

## Decision

Maintain two explicit presentation surfaces over shared read-only contracts:

```text
Touch Display 2     https://rpi4-hmi.tail9c7564.ts.net/
                    -> 127.0.0.1:8766/

Laptop/desktop      https://rpi4-hmi.tail9c7564.ts.net/desktop/
                    -> 127.0.0.1:8766/desktop/

Windows sender      https://rpi4-hmi.tail9c7564.ts.net:8443
                    -> 127.0.0.1:8767
```

Use Tailscale Serve only. Keep Funnel, Tailscale SSH, subnet routes, exit-node
advertising, and non-loopback application listeners disabled. Disable Shields
Up because this Tailscale version rejects Serve TCP traffic while it is enabled.

The HMI server provides a bounded same-origin settings proxy. It is restricted
to the existing get/brightness/timeout/reboot/poweroff routes, enforces JSON
size and origin checks, and never exposes arbitrary settings paths. The root
settings service remains loopback-only.

The same HMI token-isolation boundary proxies fixed read-only sender status,
controller, monitor, diagnostics, storage, and integrity routes. The desktop
console can therefore show complete monitor state without receiving the bearer
token or arbitrary API access.

Both browser UIs consume the same sender SSE and preview routes. Neither grants
G-code upload, Start, Stop, jog, macro, registration, or controller authority.
Windows mutation remains in the typed Converter V2 sender client behind the
existing safety gate.

## Consequences

- Touch layout remains optimized for the physical display.
- The browser gets navigation, job, network, and diagnostic layouts suited to a
  wide viewport.
- Shared APIs prevent the two surfaces from inventing different safety state.
- Remote settings work through one origin without exposing port `8765`.
- Tailnet access depends on Tailscale being connected and DNS resolving on the
  Windows client.
- `ShieldsUp=false` means tailnet peers can reach explicit tailnet-facing
  listeners; current non-Serve services remain loopback-only, so Serve ports
  `443` and `8443` are the bounded exceptions.

## Rejected alternatives

- User-agent or viewport sniffing to switch interfaces was rejected because it
  makes the active surface unpredictable.
- One compressed desktop layout reusing the touch hierarchy was rejected
  because it does not produce the requested browser workflow.
- Binding Python or ASP.NET directly to `0.0.0.0` or `tailscale0` was rejected.
- Exposing the raw settings service on another Serve port was rejected.
- Tailscale Funnel and public URLs were rejected.
- Tailscale SSH, subnet routing, or an exit node was rejected as broader than
  the required application access.

## Verification

- HMI tests cover desktop static serving, settings proxy reads, same-origin
  mutations, cross-origin rejection, and loopback-only upstream URLs.
- Touch and desktop smoke tests cover the read-only boundary.
- Converter tests cover environment defaults and command-line overrides.
- Live verification shows HTTP `200` from both HMI surfaces, settings proxy, and
  authenticated sender; unauthenticated sender returns `401`.
- Serve reports `tailnet only`; Funnel is inactive, Shields Up is false,
  Tailscale SSH and subnet routes are disabled, and the sender remains
  mock/no-authority.

## Related

- [`TAILSCALE_ACCESS.md`](../integration/TAILSCALE_ACCESS.md)
- [`RPSW-20261212-008`](../changes/rp23cnc-software/2026/2026-12-12-dual-ui-tailnet-access.md)
