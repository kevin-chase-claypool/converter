---
id: WSW-20261222-003
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - v2/src/ConverterV2.Host/Views/DeviceWebView.xaml.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - hmi/server.py
tags:
  - converter-v2
  - webview2
  - hmi
  - cache
  - reload
  - live-preview
related:
  - WSW-20261222-002
  - WSW-20261222-001
---

# Refresh embedded Device HMI assets after deployment

## Summary

Converter V2's embedded Device view now clears WebView2 disk/cache storage and
calls a real CoreWebView2 reload for initialization and **Open / reload
webview**. The HMI serves static assets with `Cache-Control: no-store`.
The embedded view now receives newly deployed preview code and mouse-wheel
zoom works there.

## Reason

The desktop browser showed the new zoom controls, but the Device-stage
WebView2 still displayed the previous long preview caption and no zoom
controls. The roller consequently did nothing in that embedded surface.
The host also reassigned the same `Browser.Source` for the reload button,
which does not reliably navigate when the URI is unchanged, and the Python HMI
server did not provide explicit no-store headers for static assets.

## Implementation

- Detect same-URL navigation in `DeviceWebView` and invoke
  `CoreWebView2.Reload()` rather than assigning an identical source.
- Clear `DiskCache` and `CacheStorage` during WebView initialization and
  same-URL reload; failure to clear does not block navigation.
- Serve allowlisted static HMI files with `Cache-Control: no-store`.
- Update Device-stage copy to describe the HMI as a Pi-owned operator surface
  whose controls use Sender authority, separate from the Windows workflow
  supervisor.

## Verification

- HMI Python cache-header test passed; zoom/monitor proxy tests passed.
- .NET Release build completed with 0 warnings/errors; full tests passed.
- Final HMI OTA `d3100a70-dirty-20261222135714` passed checksum and service
  health with rollback `d3100a70-dirty-20261222135334`.
- Live Converter V2 Device-stage review showed the new caption
  `LIVE PLASMA · pending → completed` and the `− / 100% / +` controls.
- With the pointer over the embedded preview, a real roller event changed
  zoom from 100% to 122% and the WebView page did not scroll.

## Struggles and rejected approaches

- Adding `no-store` alone did not invalidate the WebView's already-cached old
  JavaScript. Explicit DiskCache/CacheStorage cleanup was required once.
- Reassigning the same URL was insufficient; CoreWebView2 needs `Reload()`.
- Clearing cookies, local storage, or profile settings was rejected as
  unnecessary and broader than asset-cache invalidation.

## Risks and follow-up

- Any future HMI static asset loaded outside this same origin must also use
  cacheable-content invalidation; current bundled HTML/JS/CSS is covered.
- Clearing disk/cache storage adds a small delay on first Device initialization
  and explicit reload, but no extra work during ordinary SSE updates.

## Files

- `v2/src/ConverterV2.Host/Views/DeviceWebView.xaml.cs`: real reload and cache
  cleanup.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: truthful Device-stage authority
  copy.
- `hmi/server.py`: no-store static response headers.
- `hmi/tests/test_monitor_proxy.py`: cache header contract.
- `software/README.md`, `v2/README.md`,
  `docs/integration/INTERFACES.md`, `hmi/README.md`: current-state docs.
- `docs/report/lab-notes/2026-12-22-embedded-webview-preview-refresh.md`:
  live embedded roller evidence.
