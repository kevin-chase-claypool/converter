---
id: WSW-20261222-013
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/server.py
  - hmi/index.html
  - hmi/desktop/index.html
  - hmi/tests/test_monitor_proxy.py
tags:
  - hmi
  - cache
  - pwa
  - deployment
  - phone
  - desktop
related:
  - WSW-20261222-012
  - WSW-20261222-011
---

# Cache-bust HMI assets and clear stale mobile cache

## Summary

Both HMI entry pages now request every stylesheet and script with a deployment
version query. Static responses carry a full no-store/no-cache header set and
HTML document responses request `Clear-Site-Data: "cache"`. A phone/PWA holding
the old loaded document must still close or fully reload once; after that it
cannot keep using the prior unversioned renderer URL.

## Reason

The Pi served the new WebGL/full-gantry renderer with `Cache-Control: no-store`,
but the phone still displayed the previously loaded document. Normal
subresource caching or an open mobile page can therefore defeat deployment
visibility even when the origin files are current.

## Implementation

- Touch and desktop entry pages append
  `?v=20261222-6d405f47` to every CSS and JavaScript URL, including
  `live-preview.js`, `plasma-renderer.js`, app logic, operator controls, and
  styles.
- `server.py` returns
  `Cache-Control: no-store, no-cache, must-revalidate, max-age=0`, `Pragma:
  no-cache`, and `Expires: 0` for static paths.
- Root, index, and desktop HTML responses add `Clear-Site-Data: "cache"`.
  Query strings remain outside path allowlisting and routing.
- Asset version strings are release constants. Any future deployed JS/CSS
  change should advance the token when packaging the entry documents.

## Verification

- Proxy tests assert the exact versioned script URLs on touch and desktop
  documents, assert viewport-fit remains touch-only, and verify the root HTML
  response contains `Clear-Site-Data: "cache"`.
- Static asset proxy test verifies the longer `Cache-Control` value still
  contains `no-store`.
- HMI/desktop smoke and renderer contract suites are unchanged by URL query
  routing and remain green.
- HMI OTA `4179ce26-dirty-20261222184630` installed over rollback
  `5b324ed6-dirty-20261222184346`, archive SHA-256
  `db6994faaf9dd5a2fbb75287196c34f0531397d342b1b0cb0fa1fc7a6b285e9f`.
  The tailnet-served HTML contains versioned `plasma-renderer.js` and `app.js`
  URLs, returns the full no-cache header set plus `Clear-Site-Data: "cache"`,
  and the versioned renderer contains the full-gantry axes. The Sender stayed
  PID `311654` with the job still `Running` and active operation
  `Running plotropolis-1908.gcode`.

## Struggles and rejected approaches

- Adding only another `no-store` header was rejected because that header was
  already present on the deployed origin while the phone still held the old
  loaded document.
- Changing the Tailscale Serve route was rejected because the application
  origin and authentication boundary are correct; cache identity belongs to
  the static frontend.
- A service-worker purge was rejected because this HMI does not register one.
  Clearing the HTTP cache and versioning asset URLs addresses the observed
  failure without introducing PWA lifetime behavior.

## Risks and follow-up

- No HTTP header can replace JavaScript already executing in an open phone
  document. The user must close/reopen or fully reload the phone HMI once after
  this release; the deployed origin now makes that reload fetch versioned
  renderer/app URLs.
- The version token is manual. Automating it from `BUILD_ID` during bundling
  would prevent a future deploy from forgetting to advance it.

## Files

- `hmi/index.html` and `hmi/desktop/index.html`: versioned CSS/JS URLs.
- `hmi/server.py`: strict static cache headers and entry-document cache clear.
- `hmi/tests/test_monitor_proxy.py`, `hmi/README.md`, and
  `docs/project/ENGINEERING_LOG.md`: regression coverage and operator guidance.
