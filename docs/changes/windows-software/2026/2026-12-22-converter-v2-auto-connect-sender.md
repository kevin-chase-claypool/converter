---
id: WSW-20261222-008
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/README.md
  - docs/architecture/CONVERTER_V2_WORKFLOW.md
tags:
  - converter-v2
  - sender
  - startup
  - authentication
  - send-to-printer
  - slice
  - ux
related:
  - WSW-20261222-007
  - ADR-107
---

# Auto-connect a configured sender when Converter V2 starts

## Summary

A completed **Slice plate** result no longer leaves **Send to printer**
grayed out on a normal launch merely because **Check sender** has not been
clicked. When the Windows sender token is configured, Converter V2 performs
the existing read-only sender authentication during window startup. A healthy
sender is already connected when slicing completes.

## Reason

The operator completed a large 92,460-line slice and observed **Send to
printer** disabled. The slice status was correct; the bottom status showed
“No authenticated Pi sender is connected.” The token and URL were configured,
and a direct authenticated status request returned HTTP 200 with
`grblhal-telnet`, hardware authority, and Idle, but the Host had only recorded
the token as configured. Authentication previously occurred only after a
manual Device -> **Check sender** click.

## Implementation

- `MainWindow_Loaded` now invokes one shared `CheckSenderAsync` path after the
  normal UI and fixture load when the token environment variable is present.
- The automatic path performs the same bounded, read-only status,
  controller-settings, and diagnostics requests as **Check sender**. It does
  not upload, start, home, register, park, or write controller settings.
- The explicit **Check sender** command uses the same method and remains the
  retry action after a transient network or token failure.
- A missing token leaves the sender locked, and render self-tests skip the
  startup request. Closing the window cancels an outstanding automatic request
  without recording cancellation as an authentication failure.
- Sender selection, owner lease, profile matching, upload validation,
  Preflight, hardware authority, and fresh Start safety gates are unchanged.

## Verification

- Direct authenticated `GET /api/v1/status` returned HTTP 200,
  `grblhal-telnet`, `hasHardwareAuthority=true`, and `Idle`.
- Clicking **Check sender** once in the already-open Release instance changed
  only the authentication evidence. The existing completed slice remained
  intact and **Send to printer** became enabled with “Upload is available.”
- A fresh Debug launch with the configured token was inspected before any
  **Check sender** click: the locked reason was only “No planned G-code job is
  ready,” not missing sender authentication. After **Slice plate**, **Send to
  printer** was enabled and the gate reported “Upload is available” without a
  manual Device step.
- Debug and isolated Release builds completed with zero warnings and errors;
  the complete Debug suite passed **499/499**.

## Struggles and rejected approaches

- Treating the configured token as authentication without contacting the
  sender was rejected. Configuration presence does not prove the service is
  reachable, the token is accepted, or hardware authority is currently
  reported.
- Making the Send button trigger authentication was rejected while it is
  disabled and because it would mix connection work into a motion-authority
  action. Startup authentication preserves one explicit read-only boundary.
- Moving authentication into the `Sender.Client` constructor was rejected;
  the client remains a stateless transport and the interactive Host owns
  startup policy.

## Risks and follow-up

- If the Pi is unavailable at launch, automatic authentication records the
  existing failure status; **Check sender** remains the manual retry after the
  network recovers. There is no background retry loop.
- The Release process already open with the operator's completed slice was
  deliberately not closed or replaced during this fix. The source and Debug
  verification contain automatic startup authentication; the local Release
  executable receives it on the next rebuild after that process closes.

## Files

- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: shared sender check and
  configured-token startup invocation.
- `v2/README.md`, `v2/src/ConverterV2.Sender.Client/README.md`, and
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`: current startup behavior and
  live evidence.
- `docs/project/ENGINEERING_LOG.md`: session result and deployment boundary.
