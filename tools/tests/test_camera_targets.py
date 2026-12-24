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


if __name__ == "__main__":
    unittest.main()
