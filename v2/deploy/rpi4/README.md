# RPi4 Sender OTA Deployment

This directory owns the repeatable Windows-to-Pi4 deployment path for the
sender service. The installer preserves the root-owned environment file and
accepts the configured `hasHardwareAuthority` boolean while still requiring a
supported service mode and controller observation. It does not grant or remove
authority; action-level gates remain in the service.

Current ownership remains:

```text
Windows Converter V2
    -> authenticated tailnet Sender API
    -> no direct controller connection

RPi4 sender service
    -> authenticated loopback job API / SSE monitor
    -> sole grblHAL Telnet transport
    -> guarded jobs, commissioning, runtime controls, and fresh evidence
```

## Current Pi4 state

The staging service was deployed and verified on 2026-12-12:

| Item | Verified state |
|---|---|
| Host | Raspberry Pi4, Debian 13, ARM64 |
| Service | `converter-v2-sender.service`, active and enabled |
| Release | `514cd54f-dirty-20261223021152` |
| Active path | `/opt/converter-v2/sender-releases/...` through the `sender` symlink |
| Listener | `127.0.0.1:8767` only |
| Health | `grblhal-telnet`, active with controller `Disconnected` while the operator intentionally left the plotter off for a storm |
| Active safety profile | `converter-v2-python-bridge` |
| Token file | `/etc/converter-v2/sender.env`, `0600 root:root` |
| State directory | `/var/lib/converter-v2/sender`, `0750 converter:converter` |
| Existing HMI | `xytheta-hmi-web.service` remained active |
| Serial access | none; the mock stage removes `converter` from `dialout` and the unit uses `PrivateDevices=true` |

Latest deployment (2026-12-22, no active job/operation): Sender
`514cd54f-dirty-20261223021152` is active as PID `339228`, with rollback
`20a30fee-dirty-20261223014008` and archive SHA-256
`074e7b68f6eeb485808b53fee96a9f5e3dc8922f0d2de5e2f844e98ac22f74b3`.
It adds manual sequential Y→C→M→K pen-change gating, Sender-owned
P115-boundary pause-after-stroke, and per-command-kind phase telemetry. HMI
`514cd54f-dirty-20261223021324` is active over rollback
`20a30fee-dirty-20261223014358` (archive SHA-256
`2f2cb8693a7e37c6f5fed3758cf39bf1c1b6b50adf0214affd401e036a0e40d9`) with
`20261222-smartops` assets, sequential Cyan/Magenta/Black prompts, pause
status, and phase/package ETA.

The operator intentionally powered the plotter off because of an approaching
storm before this OTA, so `eth0` is `NO-CARRIER` and hardware observation is
already `Disconnected`. The first Sender OTA attempt
(`514cd54f-dirty-20261223020859`) rolled back because startup `ConnectAsync`
terminated the host when the controller was unreachable. Startup now logs that
failure, keeps `/healthz` available, and `ControllerProbeMonitor` retries at
the configured reconnect interval. Corrected OTA health passed with zero
service restarts, no active job/operation, and an empty queue. No network
profile change, controller command, or motion test was performed.

The active `514cd54f-dirty-20261223021152` build contains the startup
connection-retry fix, but it was cut before the final established-link cleanup.
If the controller disappears after Sender was already connected, that deployed
build can remain detached until the Sender service is restarted or a newer
release is installed. The current working tree now detaches and disposes the
dead client after a poll failure so `ControllerProbeMonitor` can reconnect
without restart; loopback regression coverage is in
`GrblHalControllerTransportTests`. That final cleanup was not deployed because
the operator intentionally powered the plotter off for the storm.

On 2026-12-21 the environment was backed up to
`/etc/converter-v2/sender.env.bak-desktop-ready-20261221225242Z` and configured
with hardware authority, job-runtime controls, guarded commissioning, exact
`ZA` baseline, and `converter-v2-python-bridge` profile. The clean two-inch
square and later operator print were run under that configuration. Restarting
the service clears volatile evidence, so operators refresh P113 before job
authority is used. P116 remains available as optional full retract and
off-bed park. The exact release target can change; preserving the reviewed
environment and retaining explicit gates is the stable contract.

The Task 5 deployment on 2026-12-12 also replaced the HMI static server with
`hmi/server.py`. `xytheta-hmi-web.service` now loads
`/etc/converter-v2/sender.env` as a systemd credential and proxies only the
fixed SSE and G-code preview routes. Its loopback SSE verification returned
`event: sender-state`; source-file requests return `404`; the Chromium kiosk
restarted on the live monitor URL. Both HMI units and the sender remained
active/enabled after deployment.

HMI and settings-service releases use the separate atomic OTA documented in
[`../../../hmi/deploy/OTA.md`](../../../hmi/deploy/OTA.md). The sender installer
does not edit HMI files or units.

The deployed HMI unit starts `server.py` with `--allow-runtime-controls`.
Authenticated tailnet clients at `/` (phone/touch) and `/desktop/`
(laptop/browser) can adjust feed override and Start, Pause/Resume, or Stop the
current job. Start remains a fixed proxy that claims the Sender owner lease,
validates, preflights, starts only from Ready, and releases the lease. Raw
G-code, tokens, controller settings, jogging, registration, and recovery are
not exposed to browser JavaScript.

The read-only probe is controlled by `Sender__ControllerProbe__*` variables in
`/etc/converter-v2/sender.env`. It defaults to disabled and can send only the
grblHAL real-time status query `?`. Enabling it does not unlock job, motion, or
HMI controls.

The current deployment runs `GrblHalControllerTransport` with the isolated
machine Ethernet profile and the bench-supported `ZA` baseline. Its
desktop-ready environment enables hardware authority, job-runtime controls,
and commissioning behind the service's action gates; the separate probe is
disabled because the real transport owns the single connection. `G65 P113`,
`G65 P116`, and a corrected wireless square passed, including automatic
completion and full-retract park under that configuration. One earlier P113
attempt returned unexplained error39; paper does not affect Hall-effect magnet
detection and is not the attributed cause. Controller settings and loaded
production limits remain separate reviews.

The deployed release also contains verified job-completion monitoring and the
separated job command/completion timeouts. Job `58f6082b1daf-f9df97d3` was the
first staged 2-inch fixed-A0 square, but its live attempt Faulted on the former
10-second timeout. Visual paper/pen inspection and a fresh retry job remain.

On 2026-12-21 the plotter switch was installed, `converter-machine-eth0` was
manually activated at `10.10.10.10/24`, and RP23CNC answered at
`10.10.10.2:23` as `GrblHAL 1.1f`, Idle, position zero, raw `Pn:ZAP`. The
environment was backed up as
`/etc/converter-v2/sender.env.bak-probe-20261221T205508Z` and only
`Sender__ControllerProbe__Enabled=true` was added. The restarted service
reported the probe enabled, connected, fresh, and error-free while remaining
`serviceMode=mock`, `hasHardwareAuthority=false`, and
`canStartMotion=false`. The `eth0` profile still has `autoconnect=false`.
See `docs/report/lab-notes/2026-12-21-machine-network-and-readonly-controller-probe.md`.

## Deploy a release

Run from any checkout of this repository on Windows:

```powershell
.\v2\tools\deploy-rpi4-sender.ps1 `
  -RemoteHost rpi4-hmi.local `
  -User rpi
```

The script requires a clean worktree by default, publishes a self-contained
`linux-arm64` build, creates a checksummed OTA archive, and uses interactive
`scp`/`ssh` authentication. Do not put a login password or service bearer
token in the script, command arguments, repository, or logs. An SSH key can be
selected with `-IdentityFile`; password authentication remains interactive.

Useful bounded options:

- `-DryRun` publishes and validates the local archive without uploading it.
- `-NoRestart` installs and activates a release without restarting the service;
  health and rollback verification are skipped for that operation.
- `-AllowDirty` must be explicit when intentionally deploying uncommitted code.

The normal deployment performs these steps:

1. Verify the worktree is clean unless `-AllowDirty` was explicitly supplied.
2. Publish the self-contained ARM64 service and bundle the systemd unit.
3. Create a release ID from the commit, an optional `dirty` marker, and UTC
   timestamp.
4. SCP the archive and installer to `/tmp` on the Pi.
5. Verify the archive SHA-256 on the Pi.
6. Extract into a new versioned directory under
   `/opt/converter-v2/sender-releases`.
7. Create or preserve the root-owned token environment file and enforce mode
   `0600`.
8. Atomically switch `/opt/converter-v2/sender` to the new release.
9. Restart the service and require a mock or grblHAL-Telnet response with
   boolean `hasHardwareAuthority`, a present controller observation, and the
   preserved environment configuration.
10. Roll back to the prior release if restart or health verification fails.
11. Remove the temporary archive and installer from `/tmp`.

After a successful restart and health check, the installer retains exactly:

- the active release;
- the immediately previous release for rollback.

Older direct child release directories are pruned with
`prune-sender-releases.sh`. The pruner rejects paths outside the release root
and skips staging entries, symlinks, files, active, and rollback targets.
`-NoRestart` deployments skip pruning because health has not been verified.
Git and GitHub remain the long-term archive for older source versions.

The 2026-12-12 cleanup removed ten obsolete releases and a stale `/tmp` OTA
archive, raising root free space from about `214 MiB` to `1.32 GiB`. The active
and previous releases remained intact. `/var/swap` was deliberately retained:
`/sys/block/zram0/backing_dev=/dev/loop0`, and loop0 is backed by that file for
the Pi's hybrid zram/file swap.

A production OTA from commit `d073b393` then verified the automatic policy. It
installed `d073b393-20261213014935`, kept
`ca508a95-20261213014019` as rollback, and pruned
`c77ae134-dirty-20261213012332`. Exactly two release directories remain, the
sender and HMI services are active, health remains mock/no-authority, and root
free space is `1,420,095,488` bytes (`1.32 GiB`, 80% used).

A later production OTA from commit `4209fb12` activated
`4209fb12-20261213023344` and retained
`5e167de9-20261213023155` as rollback. The archive SHA-256 matched
`0aff0e9ad8ed8a674ef54eb74dbe92de54334290a4140fc85d54d89235fc6105`;
exactly two release directories remained. Live diagnostics, storage,
integrity, and support-bundle requests passed, and the HMI remained healthy
after credential rotation. Root free space at the prior verification was
`1,419,669,504` bytes.

## Safety boundary

The installer is intentionally limited to:

- `/opt/converter-v2`, the versioned releases, and the active symlink;
- `/etc/systemd/system/converter-v2-sender.service`;
- `/etc/converter-v2/sender.env`;
- `/var/lib/converter-v2/sender`;
- the dedicated `converter` system account/group and removal of any `dialout`
  membership while the service is mock-only;
- the sender unit's enable/restart state and loopback port `8767`.
- removal of obsolete sender release directories except active/rollback after a
  successful health gate.

It does not edit SSH configuration, network or Wi-Fi configuration, firewall
rules, the HMI application, `xytheta-hmi-web.service`, or RP23CNC settings. A
failed first install disables the sender unit. A failed update restores the
previous release link and restarts that release.

## Verify over SSH

These checks expose state only and do not read the bearer token:

```bash
systemctl is-active converter-v2-sender.service
systemctl is-enabled converter-v2-sender.service
systemctl show -p PrivateDevices -p NoNewPrivileges converter-v2-sender.service
readlink -f /opt/converter-v2/sender
curl --silent --show-error http://127.0.0.1:8767/healthz
sudo ss -ltn 'sport = :8767'
systemctl is-active xytheta-hmi-web.service
id -nG converter
```

Required result: active, enabled, `serviceMode` either `"mock"` or
`"grblhal-telnet"`, a boolean `hasHardwareAuthority` matching the preserved
environment, listener `127.0.0.1:8767`, HMI still active,
`PrivateDevices=yes`, and no `dialout` membership.

## Rotate the sender bearer token

Run from Windows:

```powershell
.\v2\tools\rotate-rpi4-sender-token.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519"
```

The helper refuses non-Idle or active-job sender state, backs up the prior
root-only environment file, atomically preserves all non-token settings,
restarts sender and HMI proxy, and verifies new-token API/SSE plus SSH,
NetworkManager, Tailscale, and kiosk health. Failed verification restores the
old token and services. The new token is not printed; the Windows wrapper
updates the current user's `CONVERTER_V2_SENDER_TOKEN`, and Converter V2 must be
restarted.

## Acceptance before hardware transport

- API token rejection, malformed upload, and oversized upload tests.
- Idempotent upload and immutable job hash tests.
- Start/pause/resume/stop state-machine tests.
- Mock controller and grblHAL simulator tests.
- Persistent atomic job storage and restart recovery.
- Controller status freshness, stale-state rejection, and acknowledged
  preflight.
- P100 frame, pen-clear, completion, park, and recovery evidence.
- A separately reviewed service-account permission change before any serial
  device is opened.

Do not add a real controller transport, grant serial access, connect the HMI
Run controls, or unlock Converter V2 Upload/Start merely because this mock
service is deployed. The machine-side safety gates remain required.
