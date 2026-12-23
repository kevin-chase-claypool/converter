# HMI OTA Deployment

## Scope

One HMI release transaction includes:

- touch files `index.html`, `styles.css`, `app.js`, `sender-client.js`,
  `operator-controls.js`;
- browser console files under `desktop/`;
- the loopback HMI/proxy server;
- the root settings/power service;
- the loopback ESP32-P4 camera adapter and its disabled default configuration;
- the passive display-power helper and its `wlopm`/`wlrctl` wake contract;
- the X728 battery guard and its `i2c-dev` module-load configuration;
- `xytheta-hmi-web.service`;
- `xytheta-settings.service`;
- `xytheta-camera.service`;
- `xytheta-display-power.service`;
- `xytheta-battery-guard.service`;
- the user `xytheta-hmi-kiosk.service`;
- the Labwc autostart entry;
- static assets.

The transaction does not modify Wi-Fi, Ethernet/NetworkManager, SSH, Tailscale,
the sender release, RP23CNC settings, or firmware.

An existing `/etc/converter-v2/camera.env` is preserved byte-for-byte. A new
installation creates it with `CAMERA_ENABLED=false` and the staged
`10.10.10.20:80/81` endpoints. The service can therefore be installed and
health-checked before the camera or Ethernet switch exists without making
upstream requests.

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
active    c281917d-20261223204621
rollback  99f04c16-20261223204316
archive   c319e05dad3786177495aca30440ad6e8db1c23877bcec92f47285c151dfee8f
```

Both release directories are `0755 root:root`. The latest bundle passed
checksum, service, HTTPS-policy, settings, camera, and Sender health gates and
remained active after the transaction. Independent post-OTA checks confirmed
`xytheta-hmi-web.service` active/running as PID `3255` with `NRestarts=0`,
phone and desktop documents on `20261222-monitor`, and the read-only battery
snapshot (`82.4%`, `4.08 V`, not charging). The Converter embedded HMI in
`embed=monitor` mode was visually verified without sidebar, operator controls,
commissioning actions, or card overlap; it shows live status, metrics, battery,
and a dedicated Live monitor preview. One installer curl probe timed out at
3 seconds after receiving data, so page, script, service, and visual checks
were repeated separately and passed.

The active release is built from clean commit `c281917d`. The rollback keeps
clean `99f04c16`. The allowlisted bundle does not include
unrelated workspace edits such as untracked `G-code`, `host`, and `ioSender`.
The camera configuration was created disabled and the installed 0640 root-owned
file is preserved by later OTAs.

## Health gate

The installer requires:

- `xytheta-settings.service`, `xytheta-hmi-web.service`, and the user kiosk
  service active;
- `xytheta-camera.service` active on `127.0.0.1:8768`;
- `xytheta-display-power.service` and `xytheta-battery-guard.service` active;
- HTTP `200` from HMI touch and desktop routes on port `8766`;
- valid same-origin JSON from `/api/settings/status`;
- `runtimeControlsEnabled=true` from `/api/sender/runtime-policy`;
- `commissioningMacrosEnabled=true` from `/api/sender/runtime-policy`;
- valid integer minutes from `/api/settings/screen-off`;
- valid camera JSON from both `/api/camera/status` and camera `/healthz`;
- valid JSON from settings port `8765`;
- valid sender health on port `8767`;
- `event: sender-state` from the HMI sender proxy;
- source-file requests returning `404`;
- Wi-Fi connected;
- NetworkManager, SSH, Tailscale, and sender services active.

Failure restores the previous release, units, module-load configuration, and
autostart before the command reports failure.

## Recovery

Installer metadata is stored under
`/var/backups/converter-v2/hmi/<release-id>/`. The previous release remains at
the target recorded in `install-result.json`.

Do not manually repoint `/home/rpi/xytheta-hmi` during normal operation. Use the
installer or a separately reviewed recovery procedure.
