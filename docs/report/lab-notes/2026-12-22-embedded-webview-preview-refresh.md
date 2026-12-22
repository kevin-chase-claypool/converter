# Lab Note: 2026-12-22 - Embedded WebView preview refresh

## Objective

Make Converter V2's Device-stage WebView load the deployed interactive zoom
preview instead of stale cached HMI JavaScript, and verify the roller button
zooms that embedded preview.

## Configuration

- Converter V2 Host: rebuilt Release from worktree containing the WebView2
  reload/cache-clear change.
- HMI release: `d3100a70-dirty-20261222135714`.
- HMI archive SHA-256:
  `3b25ef688553ab3d90981f8621b429cebd2b2f54d4112e974bbab1ff469d15fc`.
- Rollback: `d3100a70-dirty-20261222135334`.
- Embedded URL: `https://rpi4-hmi.tail9c7564.ts.net/desktop/`.

## Procedure and evidence

1. Add no-store static headers and rebuild/redeploy the HMI.
2. Change DeviceWebView same-URL navigation to clear WebView2 DiskCache and
   CacheStorage and call `CoreWebView2.Reload()`.
3. Rebuild/restart Converter V2 Host and enter the Device stage.
4. Scroll the embedded HMI to the completed-job live preview and verify the
   shortened caption and zoom overlay are the current release.
5. Put the pointer over the preview and send a native roller event.

## Results

- The embedded view displayed `LIVE PLASMA · pending → completed` with the
  `− / 100% / +` controls, proving the new script loaded.
- The roller event changed the embedded preview from 100% to 122%.
- The embedded page did not scroll during that wheel event; scroll position
  stayed on the same Operator Controls/Current Print region.
- The HMI cache-header test passed, and the Release host build completed with
  zero warnings/errors.

## Interpretation

The earlier failure was stale WebView2 cache plus a no-op same-URL source
assignment, not a preview zoom defect. Cache invalidation plus a real reload
restores the deployed interactive preview inside Converter V2.

## Decisions and next action

Keep no-store headers on HMI static assets. Future same-URL reload requests in
the Device stage should continue to use CoreWebView2.Reload with the existing
DiskCache/CacheStorage cleanup.
