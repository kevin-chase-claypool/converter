---
id: RPSW-20261212-004
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - rpi4
  - sender-ota
  - sender-release-retention
  - systemd
tags:
  - pi4
  - microsd
  - storage-retention
  - sender-ota
  - release-pruning
  - rollback
  - zram
  - swap
  - disk-space
related:
  - RPSW-20261212-003
  - WSW-20261212-009
  - WSW-20261212-003
---

# Bound sender OTA releases and reclaim Pi storage

## Summary

Reclaimed obsolete sender OTA storage on the 8 GB Raspberry Pi microSD and
changed future OTA behavior to retain only the active release and its immediate
rollback release.

Free root-filesystem space increased from about `214 MiB` before the verified
cleanup to about `1.32 GiB` afterward. The sender, HMI proxy, kiosk, and zram
swap remained active.

## Reason

The installer had accumulated 12 self-contained sender releases at roughly
`115 MiB` each, consuming about `1.4 GiB` on a microSD whose root filesystem was
97% used. A stale `44 MiB` OTA archive also remained in `/tmp`.

That left insufficient margin for another release, inspection images, or
ordinary growth.

## Implementation

- Added `prune-sender-releases.sh`, which validates that the release root,
  active release, and rollback release resolve into the expected directory and
  removes only direct child release directories other than those two.
- The pruner skips symlinks, non-directories, staging/dot entries, unsafe names,
  and paths that do not resolve beneath the release root.
- Updated the OTA bundle to include the pruner.
- Updated the Pi installer to run pruning only after restart and mock/
no-authority health checks pass. `-NoRestart` installations explicitly skip
pruning until a health-verified activation.
- The immediate cleanup preserved the then-active release
  `ca508a95-20261213014019` and rollback release
  `c77ae134-dirty-20261213012332`.
- Removed ten older release directories and the stale
  `/tmp/converter-v2-sender-6b9cbfaa-20261212214759.tar.gz`.

## Verification

- Shell syntax and the isolated release-pruning regression test passed.
- Live preflight verified the candidate directories, active release, rollback
  release, and exact reclaimable paths before deletion.
- The first live attempt ran without `sudo` and failed safely before deleting a
  release; the same checksummed script was then run as root.
- Live cleanup reported `PRUNED_COUNT=10`; exactly two release directories
  remain.
- A production OTA from commit `d073b393` then installed
  `d073b393-20261213014935`, retained `ca508a95-20261213014019` as rollback,
  and automatically pruned `c77ae134-dirty-20261213012332` with
  `PRUNED_COUNT=1`. Exactly two releases remain after the OTA.
- `converter-v2-sender.service`, `xytheta-hmi-web.service`, and the user kiosk
  service remained active.
- Sender health remained `serviceMode=mock` with
  `hasHardwareAuthority=false`.
- The HMI proxy still returned `event: sender-state`.
- Root free space became `1,420,095,488` bytes (`1.32 GiB`, `80%` used) after
  the retention-verifying OTA.

## Struggles and rejected approaches

- `/var/swap` was initially identified as a possible orphan because
  `/proc/swaps` lists only `/dev/zram0`. A deeper check showed
  `/sys/block/zram0/backing_dev=/dev/loop0`, and loop0 is backed by
  `/var/swap`. Deleting it could have broken hybrid zram/file swap and was
  rejected.
- Removing releases before service health verification was rejected because
  the immediately previous release must remain available for rollback.
- Bypassing the pruner with an inline recursive deletion was rejected. The
  committed pruner owns path validation and is also exercised by its test.

## Risks and follow-up

- Exactly one rollback generation is now retained. Older historical releases
  are no longer available locally; Git/GitHub remains the source backup.
- A failed or `NoRestart` deployment does not prune releases, which is
  intentional.
- The microSD remains an 8 GB card with limited long-term headroom. Camera
  inspection storage or a larger image corpus should use a larger
  high-endurance card or external SSD.
- Reducing the file-backed zram writeback file requires a separately reviewed
  memory-pressure and reboot test; it was not changed.

## Files

- `v2/deploy/rpi4/prune-sender-releases.sh`: fail-closed release retention.
- `v2/deploy/rpi4/test-prune-sender-releases.sh`: isolated pruning regression.
- `v2/deploy/rpi4/install-sender-release.sh`: post-health pruning.
- `v2/tools/deploy-rpi4-sender.ps1`: bundle the pruner.
- `v2/deploy/rpi4/README.md`, `v2/README.md`: retention and storage policy.
- `docs/project/ROADMAP.md`, `docs/project/ENGINEERING_LOG.md`: task/evidence
  status.
