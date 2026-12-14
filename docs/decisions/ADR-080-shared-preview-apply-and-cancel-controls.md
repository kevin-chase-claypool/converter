# ADR-080: Put Preview and Cancel preview controls in the shared preview box

- Status: accepted
- Date: 2026-12-14
- Related: ADR-020, ADR-038, ADR-068

## Context

Preview behavior previously differed by preparation feature. The single-pen
artwork preview loaded immediately and had no explicit apply control, while
CMYK regenerated automatically and exposed cancellation only as an internal
auto-preview concern (export had its own Cancel export button). The operator
asked for Preview and Cancel controls at the bottom of the preview box for
both CMYK and single-pen work.

## Decision

- Add a bottom-center action bar inside the shared viewport. Its **Preview**
  button applies the currently open preparation feature and **Cancel preview**
  cancels only that feature's preview work.
- For Convert/single-pen, Preview asynchronously re-reads and rebuilds the
  current SVG into the shared GPU scene. Cancel cancels/ignores that rebuild;
  a stale result cannot replace the displayed scene.
- For CMYK, Preview immediately requests a fresh four-ink screen with the
  current settings. Cancel cancels pending debounce or generation work while
  preserving the last completed scene.
- Keep automatic live preview updates. The explicit Preview button is an
  on-demand reapply action, not a replacement for reactive updates.
- Keep **Cancel preview** separate from **Cancel export**. Preview cancellation
  affects only viewport geometry; export cancellation continues to stop at a
  publication checkpoint and preserves existing output files.

## Consequences

- Both currently available preparation tools have the same operator model in
  the viewport: edit, Preview, or Cancel preview.
- Preview controls have no upload, controller, registration, or motion
  authority.
- Future preparation tools must supply the same apply/cancel contract when
  enabled.

## Verification

- View-model tests cover enabled/disabled state, Preview request emission,
  Cancel preview state, and completion transitions for both MainViewModel and
  CmykWorkspaceViewModel.
- The WPF runtime probe validates XAML parsing and rendering with both action
  bars present.
- Complete Debug and Release suites pass `346/346`.
