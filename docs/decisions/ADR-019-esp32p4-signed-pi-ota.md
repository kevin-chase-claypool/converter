# ADR-019: Signed, PI4-hosted OTA for the ESP32-P4 Ethernet endpoint

- Status: accepted and implemented; production PoE path and PI4-triggered
  manifest check verified, newer-release PI4 rollout and rollback pending
- Date: 2026-12-23

## Context

The UeeKKoo ESP32-P4-POE-ETH camera endpoint will be a headless, PoE-powered
node on the plotter's closed three-port Ethernet switch. Its microSD/TF slot
will remain empty. Initial provisioning can use USB-C and the onboard CH343
serial bridge, but routine firmware maintenance must not require opening the
enclosure or attaching a workstation.

The ESP32 is not a motion authority and must not become a general remote
command surface for the RP23CNC. The update path therefore needs a narrow
trigger, authenticated firmware, staged writes that do not disturb the running
slot, and automatic recovery from an image that fails to start its network
services.

## Decision

The PI4 hosts immutable signed release files and explicitly triggers update
checks. The ESP32 pulls the files:

1. An operator publishes `manifest.json` and the application binary under
   `/var/lib/xytheta-esp32p4-ota/` on the PI4 at `10.10.10.1`.
2. A PI4-side `POST /ota/check` to the ESP32 at `10.10.10.3` queues one check.
   There is no periodic or background update polling.
3. The ESP32 fetches only its fixed PI4 manifest URL. The manifest supplies a
   validated basename below that same directory; it cannot select an
   arbitrary host or URL.
4. Schema 1 signs a canonical payload containing the numeric major/minor/patch
   version, filename, byte length, and lowercase SHA-256 using ECDSA P-256.
   The public key is compiled into the application; the private key remains
   outside the repository and is not needed on the PI4 server.
5. The ESP32 accepts only a numerically newer version, verifies the manifest
   signature before downloading, streams into the inactive OTA slot, checks
   the signed byte count and SHA-256, and only then changes `otadata`.
6. ESP-IDF rollback remains enabled. A new application must start Ethernet, OTA,
   and HTTP services before it cancels pending verification. Failure or reset
   before that point returns boot selection to the previous slot.

Plain HTTP is retained on the isolated private plotter LAN. The manifest
signature supplies firmware authenticity and integrity; HTTP supplies neither
confidentiality nor denial-of-service protection. Physical serial access can
still overwrite a device whose Secure Boot and flash-encryption eFuses are not
enabled. Enabling irreversible boot security is a separate production decision.

The application owns only reachability, health/status telemetry, OTA, and later
camera capture/transport. It receives no RP23CNC motion authority, reads no
microSD card, and does not replace P100 or any safety function.

## Consequences

- The PI4 can distribute firmware without becoming the source of a forged
  image, and a revoked or stale public manifest cannot downgrade a newer
  running version.
- The firmware needs two correctly sized OTA slots and an initial serial flash;
  the onboard 32 MB flash provides two 8 MiB slots without removable media.
- A bad network configuration or server outage can deny an update but does not
  affect the currently running slot.
- Certificate expiry, private-key delivery, and device-clock trust are avoided
  at this stage; key custody and secure-boot hardening remain explicit
  production concerns.
- Any future camera/streaming API must be added as a separate interface and
  must not cross the single-motion-authority boundary.

## Verification

Host tests cover valid signing/verification, firmware and manifest tampering,
non-ESP images, embedded-version mismatch, and invalid version syntax. The
firmware builds for ESP32-P4 with ESP-IDF 5.5.4. Hardware reachability, flash
layout, OTA trigger behavior, real PI4-hosted installation, rollback, and
production PoE supply remain recorded in the dated laboratory evidence rather
than presumed from compilation.
