# ADR-030: Deploy the HMI and settings service as atomic releases

- Status: accepted
- Date: 2026-12-12

## Context

The HMI and local settings API were deployed by copying files directly into
`/home/rpi/xytheta-hmi`. Manual backups and an ad hoc rollback wrapper made the
2026-12-12 updates recoverable, but the process depended on operator discipline.
It did not provide a repeatable checksum gate, versioned activation, or
automatic rollback.

The HMI bundle includes browser files, the loopback sender proxy, the root-owned
settings/power API, two system units, one user unit, and the Labwc autostart
entry. A partial update could leave these components mismatched.

## Decision

Deploy complete HMI releases under:

```text
/home/rpi/xytheta-hmi-releases/<release-id>/
/home/rpi/xytheta-hmi -> active release
```

The Windows deployment command:

1. requires a clean worktree unless explicitly overridden;
2. copies only the allowlisted HMI files, settings service, units, assets, and
   autostart entry into a release bundle;
3. writes `BUILD_ID` and `SHA256SUMS`;
4. creates and hashes one archive;
5. uploads the archive and root installer.

The Pi installer:

1. verifies the archive SHA-256;
2. extracts into a same-filesystem staging directory;
3. verifies every bundled file with `SHA256SUMS`;
4. backs up the current units and quits the HMI/settings/kiosk services;
5. preserves the current release for rollback;
6. atomically switches the HMI symlink;
7. installs the release units and starts settings, web, and kiosk services;
8. requires HTTP, JSON, sender SSE, systemd, kiosk, Wi-Fi, SSH, Tailscale, and
   sender health;
9. automatically restores the previous release and units on failure;
10. retains the active and immediate rollback HMI release.

NetworkManager profiles, Wi-Fi, SSH configuration, Tailscale state,
`converter-v2-sender.service`, controller settings, and machine motion are
outside the transaction.

## Consequences

- HMI and settings-service files activate as one versioned unit.
- Failed activation does not remain live.
- The previous HMI and units remain available for rollback.
- The root settings service can be updated without direct mutable-file edits.
- Deployment still requires root SSH, but the password and sender token are not
  stored in repository scripts.
- Current and previous releases consume space; older HMI releases are pruned
  only after health succeeds.

## Out of scope

- Remote Tailscale Serve.
- Sender OTA, which has its own installer.
- NetworkManager profile activation.
- Camera firmware.
- Motion or controller authority.

## Verification

- The bundle dry run produces the expected archive, `BUILD_ID`, and
  `SHA256SUMS`.
- Shell and PowerShell syntax checks pass.
- A live first migration passed every HTTP/systemd/kiosk/network gate.
- A controlled bad release verified automatic rollback after enabling Bash
  `errtrace`; the failed release returned to the known-good target and all
  services recovered.
- Final OTA `7c5c8adc-20261213022255` retained
  `33e7b5db-20261213021747` as rollback, pruned the legacy copy, and passed the
  complete health gate.

## Related

- [`RPSW-20261212-006`](../changes/rp23cnc-software/2026/2026-12-12-hmi-ota-deployment.md)
- [`hmi/deploy/OTA.md`](../../hmi/deploy/OTA.md)
- [`hmi/README.md`](../../hmi/README.md)
