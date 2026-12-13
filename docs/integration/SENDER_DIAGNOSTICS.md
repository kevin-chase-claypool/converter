# Sender Diagnostics, Integrity, and Token Rotation

## Diagnostics routes

All routes require the sender bearer token and remain on `127.0.0.1:8767`.

| Route | Result |
|---|---|
| `GET /api/v1/diagnostics` | Status, monitor, probe, owner snapshot, storage summary, runtime, configuration, job summaries |
| `GET /api/v1/storage` | Storage capacity, bytes, quota, quarantine, filesystem availability |
| `GET /api/v1/storage/integrity` | Read-only manifest/program identity results per job |
| `GET /api/v1/support-bundle` | Authenticated redacted diagnostic ZIP |

### Integrity states

```text
Valid
ManifestMissing
ProgramMissing
ManifestInvalid
IdentityMismatch
SizeMismatch
HashMismatch
ReadError
```

Inspection does not modify lifecycle state, quarantine, or delete anything.
Run it during a known Idle period if an exact point-in-time snapshot is needed.

## Support bundle

```text
README.txt
diagnostics.json
SHA256SUMS
```

Excluded by design:

- `CONVERTER_V2_SENDER_TOKEN`;
- owner-lease secret token;
- G-code contents;
- controller credentials/private keys;
- arbitrary repository or host files.

The Windows Device stage exposes **Refresh diagnostics**, **Inspect job store**,
and **Download support bundle** controls.

### Live verification

The routes were verified against sender release
`4209fb12-20261213023344` on 2026-12-12. Authenticated diagnostics, storage,
integrity, and support-bundle requests returned HTTP `200`; an unauthenticated
diagnostics request returned `401`. The live job store contained zero jobs,
integrity reported `allValid=true`, and quarantine was empty.

The support bundle was 1,605 bytes with the expected three entries and no token
material. Diagnostics latency was about 0.218 seconds; storage, integrity, and
bundle requests completed in about 0.011, 0.062, and 0.155 seconds respectively.

## Token rotation

Run from Windows:

```powershell
.\v2\tools\rotate-rpi4-sender-token.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519"
```

The helper updates the current Windows user's
`CONVERTER_V2_SENDER_TOKEN`. Restart Converter V2 afterward. To rotate from a
different admin host without changing that host's environment:

```powershell
.\v2\tools\rotate-rpi4-sender-token.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile <path-to-key> `
  -SkipWindowsEnvironmentUpdate
```

The rotation refuses non-Idle or active-job sender state. It preserves all
non-token environment settings.

### Recovery

The prior environment file is stored only with root permission under:

```text
/var/backups/converter-v2/sender/token-rotations/<timestamp>/sender.env
```

The newest five rotation backups are retained. The Windows helper removes the
temporary root-only token export after updating the user environment. If local
environment update fails, it leaves the known export path in place and prints a
warning without printing the token.

Live rotation completed on 2026-12-12. The old token was rejected with `401`,
the new token was accepted with `200`, and Windows persistent user state was
updated without printing the credential. Sender, HMI proxy, kiosk, SSH,
NetworkManager, Tailscale, and SSE health checks passed. The prior environment
is retained at
`/var/backups/converter-v2/sender/token-rotations/20261213023454/sender.env`
with mode `0600 root:root`.
