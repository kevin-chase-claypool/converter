"""Executed-job sidecar emission from the real converter planner."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core import gcode
from converter_core.bed_compensation import BedCompensationProfile
from converter_core.job_manifest import (
    build_conversion_sidecar,
    job_manifest_from_plan,
    manifest_path_for,
)
from converter_core.post_print import JobManifest, profile_record
from converter_core.settings import Settings


def profile_for_manifest() -> BedCompensationProfile:
    samples = ((-20.0, -20.0), (20.0, -20.0), (20.0, 20.0))
    return BedCompensationProfile(
        angle_values_deg=(0.0, 90.0, 180.0, 270.0),
        samples_mm=(samples,) * 4,
        corrections_mm=(
            ((0.05, 0.0),) * 3,
            ((0.0, 0.05),) * 3,
            ((-0.05, 0.0),) * 3,
            ((0.0, -0.05),) * 3,
        ),
        coverage_radius_mm=180.0,
        source="job-manifest test",
    )


class JobManifestEmissionTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="job-manifest-")
        self.addCleanup(self.temporary.cleanup)
        self.directory = Path(self.temporary.name)
        self.profile = profile_for_manifest()
        self.profile_path = self.directory / "profile.json"
        self.profile_path.write_text(
            self.profile.to_json(), encoding="utf-8"
        )
        self.settings = Settings(
            bed_compensation_path=str(self.profile_path),
            theta_drive_ratio=12.03324,
        )
        self.contours = [
            [(0.0, 0.0), (12.0, 0.0), (12.0, 6.0)],
            [(2.0, 8.0), (10.0, 8.0)],
        ]

    def test_sidecar_pins_real_plan_and_preserves_gcode_bytes(self):
        sidecar = build_conversion_sidecar(
            self.contours,
            self.settings,
            job_id="manifest-job",
            svg_sha256="a" * 64,
        )
        direct = gcode.contours_to_gcode(self.contours, self.settings)

        self.assertEqual(sidecar.program, direct)
        manifest = sidecar.manifest
        self.assertEqual(
            manifest.gcode_sha256,
            hashlib.sha256(direct.encode("utf-8")).hexdigest(),
        )
        pinned = profile_record(self.profile)
        self.assertEqual(manifest.pinned_profile_schema, pinned["schema"])
        self.assertEqual(
            manifest.pinned_profile_fingerprint, pinned["fingerprint"]
        )
        self.assertEqual(manifest.pinned_profile_sha256, pinned["sha256"])
        self.assertEqual(len(manifest.strokes), 2)
        self.assertRegex(
            manifest.strokes[0].stroke_id,
            r"^stroke-\d{4}-[0-9a-f]{8}$",
        )
        self.assertTrue(
            all(
                sample.controller_a_deg
                == sample.bed_angle_deg * self.settings.theta_drive_ratio
                for stroke in manifest.strokes
                for sample in stroke.samples
            )
        )

        restored = JobManifest.from_dict(manifest.as_dict())
        self.assertEqual(restored, manifest)
        self.assertEqual(restored.manifest_sha256, manifest.manifest_sha256)

    def test_repeated_emission_is_stable_and_tampering_changes_hash(self):
        first = build_conversion_sidecar(
            self.contours,
            self.settings,
            job_id="stable-job",
            svg_sha256="b" * 64,
        ).manifest
        second = build_conversion_sidecar(
            self.contours,
            self.settings,
            job_id="stable-job",
            svg_sha256="b" * 64,
        ).manifest
        self.assertEqual(first, second)
        self.assertEqual(first.manifest_sha256, second.manifest_sha256)

        data = first.as_dict()
        data["gcode_sha256"] = "f" * 64
        altered = JobManifest.from_dict(data)
        self.assertNotEqual(altered.manifest_sha256, first.manifest_sha256)

    def test_uncompensated_path_pins_an_explicit_identity_profile(self):
        settings = Settings(bed_compensation_path="")
        manifest = build_conversion_sidecar(
            self.contours,
            settings,
            job_id="identity-job",
            svg_sha256="c" * 64,
        ).manifest
        self.assertRegex(manifest.pinned_profile_fingerprint, r"^[0-9a-f]{12}$")
        self.assertRegex(manifest.pinned_profile_sha256, r"^[0-9a-f]{64}$")
        self.assertNotEqual(
            manifest.pinned_profile_fingerprint, self.profile.fingerprint
        )

    def test_convert_file_automatically_writes_sidecar_without_changing_gcode(self):
        svg_path = self.directory / "shape.svg"
        svg_path.write_text(
            '<svg xmlns="http://www.w3.org/2000/svg" width="30mm" height="20mm" '
            'viewBox="0 0 30 20"><path d="M5 5 L25 5 L25 15 L5 15 Z" '
            'fill="none" stroke="black" stroke-width="0.5"/></svg>',
            encoding="utf-8",
        )
        gcode_path = self.directory / "shape.gcode"
        gcode.convert_file(
            str(svg_path),
            str(gcode_path),
            self.settings,
            job_id="auto-sidecar-job",
        )
        sidecar_path = manifest_path_for(gcode_path)
        self.assertTrue(sidecar_path.is_file())
        manifest = JobManifest.from_dict(
            json.loads(sidecar_path.read_text(encoding="utf-8"))
        )
        self.assertEqual(manifest.job_id, "auto-sidecar-job")
        self.assertEqual(
            manifest.svg_sha256,
            hashlib.sha256(svg_path.read_bytes()).hexdigest(),
        )
        self.assertEqual(
            manifest.gcode_sha256,
            hashlib.sha256(gcode_path.read_bytes()).hexdigest(),
        )

        emitted_bytes = gcode_path.read_bytes()
        contours = gcode.read_svg(str(svg_path), self.settings)
        direct = gcode.contours_to_gcode(contours, self.settings)
        self.assertEqual(emitted_bytes, direct.encode("utf-8"))

    def test_plan_must_expose_complete_profile_for_row_locked_projection(self):
        settings = Settings(
            bed_compensation_path=str(self.profile_path),
            row_locked_compensation=True,
            row_lock_screen_angle_deg=0.0,
        )
        sidecar = build_conversion_sidecar(
            self.contours,
            settings,
            job_id="row-locked-job",
            svg_sha256="d" * 64,
        )
        self.assertEqual(
            sidecar.manifest.pinned_profile_fingerprint,
            self.profile.fingerprint,
        )


if __name__ == "__main__":
    unittest.main()
