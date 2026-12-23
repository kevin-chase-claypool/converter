# Tailnet-only Browser and Sender Access

## Current state

RPI4-HMI publishes two explicit HTTPS endpoints through Tailscale Serve:

| Surface | Tailnet URL | Loopback target |
|---|---|---|
| Touch display HMI | `https://rpi4-hmi.tail9c7564.ts.net/` | `127.0.0.1:8766` |
| Browser console | `https://rpi4-hmi.tail9c7564.ts.net/desktop/` | `127.0.0.1:8766/desktop/` |
| Sender API | `https://rpi4-hmi.tail9c7564.ts.net:8443` | `127.0.0.1:8767` |

Serve is tailnet-only. Funnel remains disabled. Tailscale SSH remains disabled,
no subnet routes are advertised, and the HMI, settings, and sender services
remain bound to Pi loopback.

The verified configuration backup is:

```text
/var/backups/converter-v2/tailscale/serve/20261213T031936Z/
```

The touch console is the fixed 720×1280 portrait operator surface. The browser
console is a wide, sidebar-based monitoring view intended for a laptop or
desktop. Both consume the same read-only sender snapshot and Pi settings. Neither
surface receives the Sender bearer token, owner-lease token or arbitrary Sender
access. The deployed Pi HMI intentionally enables its fixed operator proxy:
authenticated tailnet clients can use job runtime, guarded job Start, FIFO-head
package Start/Resume, history reprint, and the touch console's guarded Home &
Register (`G65 P113`) and Pen Up & Park (`G65 P116`) actions. The single Pi
Sender remains the motion authority and
applies the hardware-authority, state, safety-evidence and completion checks.
Tailnet ACLs are therefore part of the motion-control trust boundary.

## Why Shields Up is disabled

Tailscale `1.106.5` rejected peer TCP traffic to Serve while `ShieldsUp=true`,
even though the Serve configuration was correct. Lowering Shields Up is required
for these explicit routes to be reachable. The exposure remains bounded because:

- Funnel is disabled;
- Tailscale SSH is disabled;
- no subnet routes, exit node, or app connector are advertised;
- the HMI, settings, and sender processes still bind only to `127.0.0.1`;
- only Serve ports `443` and `8443` listen on `tailscale0`.

Tailnet ACLs remain the network identity boundary. Do not add `0.0.0.0`
listeners, Tailscale SSH, subnet routes, or Funnel merely to simplify access.

## Configure or repair

Tailscale Serve must first be enabled once for the tailnet by the tailnet owner.
After that, run from Windows:

```powershell
.\hmi\tools\configure-rpi4-tailscale-serve.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519"
```

The helper:

1. requires the HMI, settings, sender, SSH, NetworkManager, and Tailscale
   services to be healthy;
2. refuses an unrelated existing Serve configuration;
3. backs up Tailscale status, preferences, Serve status, and Funnel status under
   `/var/backups/converter-v2/tailscale/serve/<timestamp>/`;
4. disables Shields Up;
5. creates the loopback `443` and `8443` routes;
6. verifies local HTTP and HTTPS, HMI settings, no Funnel, Tailscale SSH off, no
   advertised routes, and all services;
7. enables Tailscale DNS on Windows and verifies the Pi name resolves;
8. updates the current Windows user's `CONVERTER_V2_DEVICE_URL` and
   `CONVERTER_V2_SENDER_URL` without printing a bearer token.

Restart Converter V2 after the environment update.

## Windows client requirements

- Tailscale is connected and the system tray reports `rpi4-hmi` online.
- Tailscale DNS is enabled on Windows. The helper does this automatically; the
  manual equivalent is:

```powershell
tailscale set --accept-dns=true
```

- Converter V2 uses:

```text
CONVERTER_V2_DEVICE_URL=https://rpi4-hmi.tail9c7564.ts.net/desktop/
CONVERTER_V2_SENDER_URL=https://rpi4-hmi.tail9c7564.ts.net:8443
CONVERTER_V2_SENDER_PROFILE_ID=converter-v2-python-bridge
CONVERTER_V2_SENDER_TOKEN=<unchanged user secret>
```

Command-line `--device-url` and `--sender-url` values override these defaults.

## Verification

From Windows:

```powershell
curl.exe --noproxy "*" https://rpi4-hmi.tail9c7564.ts.net/
curl.exe --noproxy "*" https://rpi4-hmi.tail9c7564.ts.net/desktop/
curl.exe --noproxy "*" https://rpi4-hmi.tail9c7564.ts.net:8443/healthz
```

Required HMI responses are HTTP `200`. Sender health must continue to report
`serviceMode` as `grblhal-telnet` when the real transport owns the controller.
`hasHardwareAuthority` and `canRunCommissioningActions` are deployment safety
state, not reachability checks; observed Idle state alone never proves that a
motion action is permitted.

On the Pi:

```bash
tailscale serve status
tailscale funnel status
tailscale debug prefs
sudo ss -ltn 'sport = :443 or sport = :8443 or sport = :8765 or sport = :8766 or sport = :8767'
```

Serve must say `tailnet only`; Funnel must not be active. Preferences must show
`ShieldsUp=false`, `RunSSH=false`, and no advertised routes.

## Rollback

The helper restores prior Serve routes and Shields Up on verification failure.
For an explicit maintenance rollback:

```bash
sudo tailscale serve reset
sudo tailscale set --shields-up=true
```

Then verify Wi-Fi SSH, NetworkManager, Tailscale, HMI, settings, and sender are
still active. The root-only backup directory records the prior state.

## Related

- [`ADR-032`](../decisions/ADR-032-dual-ui-tailnet-access.md)
- [`RPSW-20261212-008`](../changes/rp23cnc-software/2026/2026-12-12-dual-ui-tailnet-access.md)
- [`INTERFACES.md`](INTERFACES.md)
- [`CAMERA_DEVICE_API.md`](CAMERA_DEVICE_API.md)
