"""The Windows launcher must not resolve the known-bad bare Python alias."""

import os
import subprocess
import sys
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
LAUNCHER = ROOT / "converter.bat"


class ConverterLauncherTests(unittest.TestCase):
    def test_launcher_uses_the_explicit_python_installation(self):
        environment = os.environ.copy()
        environment["CONVERTER_PYTHON"] = sys.executable
        environment["CONVERTER_LAUNCH_PROBE"] = "1"

        result = subprocess.run(
            ["cmd", "/c", str(LAUNCHER)],
            cwd=ROOT,
            env=environment,
            capture_output=True,
            text=True,
            timeout=10,
            check=False,
        )

        self.assertEqual(0, result.returncode, result.stderr)
        selected = result.stdout.splitlines()
        self.assertIn(str(Path(sys.executable).resolve()), selected)
        expected_pythonw = Path(sys.executable).with_name("pythonw.exe")
        if expected_pythonw.exists():
            self.assertIn(str(expected_pythonw.resolve()), selected)

    def test_launcher_does_not_call_bare_python(self):
        text = LAUNCHER.read_text(encoding="utf-8")

        self.assertNotRegex(
            text,
            r"(?im)^\s*python(?:\.exe)?\s+qt_svg_to_gcode\.pyw",
        )


if __name__ == "__main__":
    unittest.main()
