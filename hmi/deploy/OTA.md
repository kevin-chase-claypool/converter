# HMI OTA Deployment

## Scope

One HMI release transaction includes:

- touch files `index.html`, `styles.css`, `app.js`, `sender-client.js`;
- browser console files under `desktop/`;
- the loopback HMI/proxy server;
- the root settings/power service;
- `xytheta-hmi-web.service`;
- `xytheta-settings.service`;
- the user `xytheta-hmi-kiosk.service`;
- the Labwc autostart entry;
- static assets.

The transaction does not modify Wi-Fi, Ethernet/NetworkManager, SSH, Tailscale,
the sender release, RP23CNC settings, or firmware.

## Deploy

From the repository root:

```powershell
.\hmi\tools\deploy-rpi4-hmi.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519"
```

Useful bounded options:

- `-DryRun` creates and checks the local bundle without uploading it.
- `-AllowDirty` is required only for intentional non-commit deployments.

Normal deployment requires a clean worktree and uses root `sudo` over the
existing SSH session.

## Release layout

```text
/home/rpi/xytheta-hmi-releases/<release-id>/
/home/rpi/xytheta-hmi -> /home/rpi/xytheta-hmi-releases/<release-id>
/var/backups/converter-v2/hmi/<release-id>/
```

The first OTA migrates the existing real directory to a versioned legacy
rollback directory and replaces the old path with a symlink.

Current state:

```text
active    c5019252-dirty-20261213135801
rollback  57d21117-20261213134926
archive   abc25d8110315ee60798ec8db47efd6dd1190245de732db25ce76646a42bfc27
```

Both release directories are `0755 root:root`. The first legacy copy was
pruned after the second successful OTA.

## Health gate

The installer requires:

- `xytheta-settings.service`, `xytheta-hmi-web.service`, and the user kiosk
  service active;
- HTTP `200` from HMI touch and desktop routes on port `8766`;
- valid same-origin JSON from `/api/settings/status`;
- valid JSON from settings port `8765`;
- sender mock/no-authority health on port `8767`;
- `event: sender-state` from the HMI sender proxy;
- source-file requests returning `404`;
- Wi-Fi connected;
- NetworkManager, SSH, Tailscale, and sender services active.

Failure restores the previous release, units, and autostart before the command
reports failure.

## Recovery

Installer metadata is stored under
`/var/backups/converter-v2/hmi/<release-id>/`. The previous release remains at
the target recorded in `install-result.json`.

Do not manually repoint `/home/rpi/xytheta-hmi` during normal operation. Use the
installer or a separately reviewed recovery procedure.
