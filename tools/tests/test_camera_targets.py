"""Printable mounted-camera qualification target checks."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path
import unittest
from xml.etree import ElementTree


ROOT = Path(__file__).resolve().parents[2]
DIRECTORY = ROOT / "camera-inspection" / "camera-calibration"


class CameraTargetTests(unittest.TestCase):
    def test_manifest_hashes_and_vector_target_geometry(self):
        manifest = json.loads(
            (DIRECTORY / "targets.json").read_text(encoding="utf-8")
        )
        self.assertEqual(
            manifest["schema"], "xytheta-camera-qualification-targets-v1"
        )
        self.assertTrue(manifest["temporary_only"])
        self.assertEqual(manifest["checkerboard"]["inner_corners_x"], 9)
        self.assertEqual(manifest["checkerboard"]["inner_corners_y"], 6)
        self.assertEqual(manifest["ruler"]["calibrated_length_mm"], 200.0)
        for name, metadata in manifest["files"].items():
            path = DIRECTORY / name
            self.assertEqual(
                metadata["sha256"],
                hashlib.sha256(path.read_bytes()).hexdigest(),
            )
            document = ElementTree.fromstring(path.read_text(encoding="utf-8"))
            self.assertTrue(document.tag.endswith("svg"))

        checker = ElementTree.fromstring(
            (DIRECTORY / "temporary-checkerboard-10x7-20mm.svg").read_text(
                encoding="utf-8"
            )
        )
        rects = [
            element
            for element in checker.iter()
            if element.tag.endswith("rect") and element.attrib.get("fill") == "#000"
        ]
        self.assertEqual(len(rects), 35)

        ring_layout = json.loads(
            (
                ROOT
                / "camera-inspection"
                / "fiducial-ring"
                / "fiducial-ring-layout.json"
            ).read_text(encoding="utf-8")
        )
        expected_black_modules = sum(
            row.count("B")
            for tag in ring_layout["fiducials"]["tags"]
            for row in tag["rows"]
        )
        tags = ElementTree.fromstring(
            (
                DIRECTORY / "temporary-tags-B00-B19-1p5mm-modules.svg"
            ).read_text(encoding="utf-8")
        )
        black_rects = [
            element
            for element in tags.iter()
            if element.tag.endswith("rect")
            and element.attrib.get("fill") == "#000"
        ]
        self.assertEqual(len(black_rects), expected_black_modules)
        labels = [
            element.text
            for element in tags.iter()
            if element.tag.endswith("text")
        ]
        self.assertEqual(labels, ["B%02d" % index for index in range(20)])

    def test_print_ready_pdfs_match_manifest_without_claiming_a_physical_print(self):
        directory = DIRECTORY / "print-ready"
        manifest = json.loads(
            (directory / "print-manifest.json").read_text(encoding="utf-8")
        )
        self.assertEqual(
            manifest["schema"],
            "xytheta-camera-qualification-print-manifest-v1",
        )
        self.assertEqual(
            manifest["printer_state"]["canon_ts6300_series"], "offline"
        )
        self.assertFalse(manifest["printer_state"]["physical_print_performed"])
        self.assertFalse(
            manifest["printer_state"]["physical_measurements_performed"]
        )
        self.assertEqual(manifest["digital_verification"]["page_count_each"], 1)
        self.assertEqual(manifest["digital_verification"]["tags_decoded_at_200dpi"], 20)
        for name, metadata in manifest["files"].items():
            payload = (directory / name).read_bytes()
            self.assertEqual(metadata["bytes"], len(payload))
            self.assertEqual(
                metadata["sha256"],
                hashlib.sha256(payload).hexdigest(),
            )
            self.assertTrue(payload.startswith(b"%PDF-"))
            self.assertIn(b"%%EOF", payload[-1024:])
        readme = (directory / "README.md").read_text(encoding="utf-8")
        self.assertIn("100%", readme)
        for name in (
            "checkerboard-letter.html",
            "ruler-letter.html",
            "tags-letter.html",
        ):
            self.assertTrue((directory / name).is_file())


if __name__ == "__main__":
    unittest.main()
