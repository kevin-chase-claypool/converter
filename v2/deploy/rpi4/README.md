# RPi4 Sender Staging Deployment

These files prepare a future Pi-local sender service but do not install it.
The staged service uses a mock transport and has no hardware authority.

Current owner:

```text
Windows Converter V2
    -> no direct controller connection
    -> Device webview/client only

RPi4 service
    -> future sole controller transport and job supervisor
```

## Prerequisites

- Raspberry Pi 4 on the existing Debian 13 ARM64 installation.
- .NET 10 ASP.NET Core runtime for the Pi architecture.
- Dedicated `converter` service account.
- Writable `/var/lib/converter-v2/sender` for future persistent job state.
- Token file at `/etc/converter-v2/sender.env`, owned by root and mode `0600`.

## Staged install sequence

1. Review the service's mock-only state and merge no hardware transport yet.
2. Publish `ConverterV2.Sender.Service` for `linux-arm64`.
3. Copy the published files to `/opt/converter-v2/sender`.
4. Copy `converter-v2-sender.service` to `/etc/systemd/system`.
5. Copy `sender.env.example` to `/etc/converter-v2/sender.env`, replace the
   token, and apply mode `0600`.
6. Create the service account and state directory.
7. Run `systemctl daemon-reload`, enable, start, and inspect `/healthz`.
8. Verify `hardwareAuthority=false` before attaching any client.

## Acceptance before hardware transport

- API token rejection and malformed upload tests.
- Idempotent upload and job hash tests.
- Start/pause/resume/stop state-machine tests.
- Mock controller and grblHAL simulator tests.
- Network isolation proves the API is loopback-only.
- No serial/Telnet/WebSocket controller connection is created by this stage.

Do not copy a real controller transport or enable HMI Run controls merely
because the service starts. The machine-side safety gates remain external
acceptance requirements.
