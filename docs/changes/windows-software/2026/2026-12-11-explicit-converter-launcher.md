---
id: WSW-20261211-002
date: 2026-12-11
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - converter.bat
  - software/tests/test_converter_launcher.py
tags:
  - launcher
  - python
  - windows
  - startup
  - qt
related:
  - WSW-20261211-001
---

# Make the converter launcher use Python 3.13 explicitly

## Summary

`converter.bat` now launches the GUI with the explicit Python 3.13
`pythonw.exe`, verifies that PySide6 is available, and reports actionable errors
instead of invoking the known-bad bare `python` alias.

## Reason

After the stroke-router update, the source UI contained **Route intersecting
strokes (keep pen down)**, but double-clicking the launcher left only a Python
3.13 console prompt and no converter window. The repository already documented
that the bare `python` launcher hangs on this machine. The batch file still
called `python qt_svg_to_gcode.pyw`.

## Implementation

- Use `CONVERTER_PYTHON` when supplied.
- Otherwise use
  `%LOCALAPPDATA%\Programs\Python\Python313\python.exe`.
- Select sibling `pythonw.exe` when present so the GUI does not inherit a
  console window.
- Preflight `import PySide6` with the selected interpreter.
- Print the selected path and installation command when validation fails.
- Add `CONVERTER_LAUNCH_PROBE=1` as a side-effect-free launcher test seam.

## Verification

```powershell
C:\Users\jacks\AppData\Local\Programs\Python\Python313\python.exe -m unittest discover -s software\tests -p test_converter_launcher.py -v
```

Result: 2 tests passed. Launching the explicit Python 3.13 executable also
opened the converter window, and the new **Route intersecting strokes (keep pen
down)** checkbox was visible in Geometry.

Complete converter discovery: 837 tests, 836 passed and one expected OpenGL
context skip.

## Struggles and rejected approaches

The first failing launcher test started the old batch and inherited its GUI
process output pipes, so the test run did not terminate promptly. The fix
introduces the probe branch before any `start` command.

Keeping the direct `python.exe qt_svg_to_gcode.pyw` launch was rejected because
it leaves a console window and reproduces the user's startup symptom.

## Risks and follow-up

- The default path is specific to the project owner's per-user Python 3.13
  installation. `CONVERTER_PYTHON` covers other installations.
- `pythonw.exe` intentionally hides the console; startup exceptions before
  PySide6 import are reported by the batch preflight instead.
- A physical process-level smoke test on a machine without Python 3.13 remains
  outside this repository.

## Files

- `converter.bat`: explicit interpreter selection and preflight.
- `software/tests/test_converter_launcher.py`: probe and bare-python regression.
- `README.md`, `software/README.md`: corrected run instructions.
