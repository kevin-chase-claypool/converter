# Lab Note: 2026-12-22 - Guarded HMI reprint from completed history

## Objective

Verify that phone and laptop HMI history entries can create a fresh guarded
Y→C→M→K reprint without mutating completed jobs or bypassing Sender safety.

## Automated procedure and results

1. Added sender core reprint logic that clones four immutable source programs
   into fresh job IDs and a fresh package linked by `reprintOfPackageId`, then
   calls the existing guarded package print path.
2. Added owner-leased Sender route and same-origin HMI proxy route; the proxy
   owns the short-lived lease server-side.
3. Added shared phone/desktop eligibility and confirmation UI for completed
   history cards.
4. Ran `dotnet test .\ConverterV2.slnx --no-restore -v minimal` with the
   user-local 10.0.405 SDK:
   - **494 passed, 0 failed, 0 skipped**.
   - New work-queue tests cover fresh identities, unchanged history, preserved
     hashes, blocked retry reuse without duplicate jobs, and non-empty queue
     conflict without side effects; the persisted `reprintOfPackageId` link
     also survives a filesystem-store restart.
5. Ran HMI Python discovery:
   - **72 passed, 0 failed**.
   - Reprint proxy tests cover default-disabled 403, cross-origin 403, body
     400, owner-lease claim/release, upstream relay, and fixed asset contracts.
6. Ran JavaScript syntax checks plus touch and desktop smoke suites: passed.
   They verify Reprint is disabled when unsafe/busy/queue-blocked, enabled for
   eligible empty queue, confirmation on first tap, second-tap POST to the
   fixed same-origin route with an empty body.
7. Chromium fitted-phone render measured the history Reprint button at
   `95.53×44.00` logical pixels with shell scroll/client width `470/470`.

## Deployment evidence

- First normal sender OTA candidate
  `7e1796f4-dirty-20261222172102` failed health and automatically rolled back
  to `097e7618-dirty-20261222004726`.
- Journal evidence: the old sender's SIGTERM shutdown timed out and systemd
  SIGKILLed it; the new process started immediately while the RP23CNC telnet
  listener still held/reset the old controller session. A concurrent manual
  start reproduced `SocketException (104): Connection reset by peer` in
  `GrblHalTelnetClient.ConnectAsync`, before the service bound its HTTP port.
- Safe recovery while controller state was Idle and no active job existed:
  1. stopped the old sender;
  2. waited six seconds and confirmed port 8767 closed;
  3. installed sender release `7e1796f4-dirty-20261222172326` with
     `-NoRestart`;
  4. started the service and health-checked it until
     `grblhal-telnet`, `hasHardwareAuthority=true`, Connected/fresh Idle;
  5. verified the new reprint route without a lease returned
     `409 {"error":"No active owner lease."}`.
- Archive SHA-256 for active sender release:
  `70b2a64cdfcf9a5b5e210c1f2f05d62bf4f174694091bf762d30ef9651382deb`.
- Pruned failed release and older out-of-policy release, leaving exactly active
  `7e1796f4-dirty-20261222172326` and rollback
  `097e7618-dirty-20261222004726`.
- Deployed HMI release `7e1796f4-dirty-20261222172407`, archive SHA-256
  `0054fb7b8b01cbfd0b39e150fdd75cd3f9160b0d3f219436d099539417ac15b7`, with
  rollback `6e4134e1-dirty-20261222153018`.
- End-to-end loopback probe through the real HMI proxy reached the Sender
  reprint route and returned `404 {"error":"Past print package probe was not
  found."}` after owning/releasing the lease. Controller remained Idle with no
  active job, queued package, or past history record modified.

## Interpretation and decision

Completed history is now reproducible without violating its immutable contract.
The clone/reprint package is the unit of safety and tracking, not a reset of the
old record. No physical reprint was executed because the deployed history was
empty; the first real use remains operator hardware evidence.

The sender OTA restart race is independent of reprint semantics but was exposed
by this deployment. Keep the manual stop/wait/install/start recovery documented
until the OTA installer owns controller-session release and retry.
