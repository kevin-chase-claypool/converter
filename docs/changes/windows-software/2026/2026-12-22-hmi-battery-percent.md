---
id: WSW-20261222-027
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/pi/xytheta-settings-service.py
  - hmi/server.py
  - hmi/app.js
  - hmi/desktop/desktop.js
  - hmi/styles.css
  - hmi/desktop/desktop.css
tags:
  - hmi
  - battery
  - max17043
  - x728
  - telemetry
  - pi-settings
  - desktop
  - phone
related:
  - WSW-20261222-026
  - WSW-20261221-017
---

# Show live HMI battery percentage

## Summary

The phone/touch and desktop HMI headers now show the Raspberry Pi battery
percentage from the existing X728 MAX17043 fuel gauge, including charging
state and warning color for low or stale readings. **Pi settings** shows the
saved percent, charge state, cell voltage, reading age, and data source.

## Reason

The battery guard already measured the HMI pack every 30 seconds and wrote
percent and voltage to `/run/xytheta-battery/status.json`, but neither HMI
surface displayed it. The operator could see the charge guard's 75–80%
hysteresis in documentation and logs but could not see the current charge
while using the touch screen, phone, or embedded Device console.

## Implementation

- Added read-only `battery_status()` to the Pi settings service. It validates
  the guard snapshot, exposes percent, charging, cell voltage, update time,
  age, and a 90-second stale threshold, and refuses to expose an old percent
  after a failed gauge read.
- Added loopback settings route `GET /battery` and the fixed same-origin HMI
  proxy route `GET /api/settings/battery`.
- Added a persistent battery pill to the phone/touch header and desktop
  topbar. It refreshes every 30 seconds and shows charge percent plus `CHG`
  when charging; low charge uses danger styling and stale/unavailable readings
  use warning styling.
- Added an **HMI battery** card to Pi settings with charge, power state,
  voltage, reading age, and source.
- Advanced the HMI asset key from `20261222-singlepause` to
  `20261222-battery`.
- Updated the operator-interface proposal mockup to show the same persistent
  battery indicator in the proposed header.

## Verification

- Focused settings-service battery tests pass, including fresh reading,
  stale-after-90-seconds, missing/corrupt status, invalid data, and failed
  gauge read with no reused percent.
- HMI Python suite passes **83/83**, including same-origin battery proxy
  coverage and cache-key checks.
- Node JavaScript syntax, phone smoke, desktop smoke, ETA-estimator, and WebGL
  renderer checks pass. Phone smoke verifies `18% · CHG` and the detailed
  settings card; desktop smoke verifies `Battery 18% · Charging`.
- Live pre-deploy snapshot: X728 status was healthy, percent `17.5`,
  voltage `3.865 V`, `charging_enabled=true`, battery-guard service active.
- HMI OTA `f499fa74-20261223194121` is active as PID `6986` with
  `NRestarts=0`, archive SHA-256
  `dc4ae21e4979cc2e9139133ce44d91bb5fedbf47287e45f7f427f180b0b4d0a6`,
  rollback `0f51ca95-20261223182300`. Independent post-OTA checks passed for
  both entry documents, served battery UI markers, and
  `/api/settings/battery`; the live reading was `23.1%`, `3.896 V`, charging,
  fresh, age `11.2 seconds`. The embedded Converter Device HMI visibly showed
  the rounded `24% · Charging` pill after relaunch.

## Struggles and rejected approaches

- Returning a percent from a failed gauge read would have shown a stale value
  as current. The service now returns `available=false` and `percent=null`
  whenever the guard reports `ok=false`.
- Extending `/api/settings/status` would have mixed a frequently changing
  battery snapshot with slower network/display queries and made polling reset
  the HMI inactivity state. A separate read-only `/battery` route keeps the
  refresh isolated.
- Percent is the MAX17043's measured state of charge; no synthetic voltage
  curve or estimated runtime was added.

## Risks and follow-up

- The fuel gauge is a battery-pack estimate, not a coulomb-counting runtime
  measurement. It can move abruptly under load or charging.
- The pill refreshes every 30 seconds to match the guard poll. A reading older
  than 90 seconds is marked stale.
- The live display was verified in the Converter embedded HMI. The separate
  physical touch panel and a remote phone browser were not photographed during
  this check, though both consume the same verified assets/endpoint.

## Files

- `hmi/pi/xytheta-settings-service.py`: validated read-only battery snapshot
  and `/battery` route.
- `hmi/server.py`: fixed same-origin battery proxy allowlist entry.
- `hmi/app.js`, `hmi/styles.css`, `hmi/theta-turnstone-theme.css`: phone/touch
  header pill and Pi settings detail card.
- `hmi/desktop/index.html`, `hmi/desktop/desktop.js`,
  `hmi/desktop/desktop.css`: desktop topbar pill and network/settings detail.
- `hmi/tests/test_settings_service.py`, `hmi/tests/test_monitor_proxy.py`,
  `hmi/tests/smoke.cjs`, `hmi/tests/desktop_smoke.cjs`: battery, proxy, and UI
  coverage.
- `hmi/README.md`, `docs/integration/INTERFACES.md`, `software/README.md`:
  current-state documentation.
