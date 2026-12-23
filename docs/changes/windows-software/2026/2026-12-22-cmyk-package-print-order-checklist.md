---
id: WSW-20261222-023
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - cmyk
  - package
  - print-order
  - checklist
  - sender
  - preflight
related:
  - WSW-20261217-001
  - WSW-20261222-022
  - WSW-20261222-019
---

# Give CMYK the same package print-order workflow as Convert

## Summary

Converter V2 now keeps the **PRINT ORDER** checklist visible for CMYK and
presents its package workflow explicitly:

1. **Generate CMYK** -> audited four-program Y → C → M → K package;
2. **Connect sender** -> authenticated Pi Sender with hardware authority;
3. **Home + register** -> fresh P113 home/registration/pen-clear evidence;
4. **Print** -> **Send to printer** or **Send and print**.

The existing package uploader remains one atomic four-job upload. **Send to
printer** unlocks after package generation plus authenticated Sender and queues
Y → C → M → K without motion. **Send and print** additionally requires fresh
safe-state evidence and invokes the existing package print route that advances
one channel at a time only after verified completion.

## Reason

The package uploader, Y→C→M→K queue, work-queue monitor, and automatic channel
continuation already existed, but CMYK hid the top checklist because its
visibility was bound only to single-artwork Convert. Its `Send and print`
Windows gate also checked hardware authority without checking fresh
home/registration/pen-clear evidence, unlike Convert. That made the workflow
look absent or appear to accept unsafe timing until Sender rejected Start.

## Implementation

- Removed the single-artwork-only visibility restriction from the checklist
  border.
- Added `RefreshCmykPrintReadiness`: package result/manifest drives Generate,
  authenticated hardware authority drives Connect sender, P113 freshness drives
  Home & Register, and completed state enables the Print card.
- Reused the same commissioning confirming/running presentation and P113
  requirement used by Convert.
- `CanUploadAndPrintCmykPackage` now requires `HasHardwareAuthority` plus fresh
  `HasFreshSafeState` or `HasFreshCommissioningEvidence`.
- `CreateCmykGateSummary` explains missing fresh Home & Register evidence for
  upload-and-print while leaving upload-only package transfer available.
- CMYK summary text explicitly offers both **Send to printer** and **Send &
  print** once ready.

## Verification

- Regression-first proof:
  `Cmyk_print_order_matches_convert_workflow_after_package_generation` failed
  before the fix with expected step count `4`, actual `0`.
- After the fix, it verifies Generate current → package/Sender complete →
  Home & Register current, including that upload-only Send to printer is
  available before commissioning while Send and print remains locked until
  P113 evidence, then both become available with a “Ready” summary.
- Existing CMYK upload-and-print gate coverage now verifies that hardware
  authority alone is insufficient and fresh Home & Register evidence is
  required.
- Release build completed with zero warnings and zero errors; full Release
  suite passed **514/514**. Live WPF selection of CMYK showed the four-card
  package checklist with **Generate CMYK** first, **Connect sender** complete,
  **Home + register** waiting for the package, and **Print** waiting.

## Struggles and rejected approaches

- Treating Generate CMYK as an ordinary file export with no workflow was
  rejected; it now reads as the CMYK equivalent of Slice plate.
- Reusing `HasResult` alone without `ManifestPath` was rejected because the
  package uploader needs the audited manifest and four files.
- Allowing Send and print on hardware authority alone was rejected; it would
  defer the safety failure until Sender Start instead of making the requirement
  visible in the checklist.

## Risks and follow-up

- Package generation still has its existing output-folder/manifest behavior;
  no Sender API, package schema, queue ordering, or channel continuation logic
  changed.
- Upload-only Send to printer remains intentionally available before P113
  because it does not start motion.

## Files

- `MainViewModel.cs`: CMYK checklist state, summaries, and upload-print gate.
- `MainWindow.xaml`: checklist shown for CMYK.
- `SenderMainViewModelTests.cs`: red-to-green CMYK workflow and safety-gate
  coverage.
- `v2/README.md` and `docs/project/ENGINEERING_LOG.md`: current behavior and
  verification record.
