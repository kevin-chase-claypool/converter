"""Tests for stopped-angle provisional tape-session integration."""

from __future__ import annotations

import importlib.util
import os
from pathlib import Path
import tempfile
import unittest


HAS_VISION_DEPS = all(
    importlib.util.find_spec(name) is not None for name in ("cv2", "numpy")
)

if HAS_VISION_DEPS:
    import numpy as np

    from tools.provisional_tape_session import (
        REPORT_SCHEMA,
        analyze_fine_sweep,
        controller_snapshot,
        enhance_for_recon,
    )


TEMP_ROOT = Path(os.environ.get("TEMP", tempfile.gettempdir()))
FINE_DIR = TEMP_ROOT / "xytheta-marker-fine"
RECON_DIR = TEMP_ROOT / "xytheta-marker-recon"
OBSERVATIONS = FINE_DIR / "observations.json"


@unittest.skipUnless(HAS_VISION_DEPS, "OpenCV/numpy absent")
class ProvisionalTapeSessionTests(unittest.TestCase):
    def test_enhancement_preserves_shape_and_channels(self):
        image = np.full((80, 120, 3), 30, dtype=np.uint8)
        image[20:60, 30:90] = (140, 105, 80)
        enhanced = enhance_for_recon(image)
        self.assertEqual(enhanced.shape, image.shape)
        self.assertEqual(enhanced.dtype, np.uint8)
        self.assertGreater(float(enhanced.std()), 0.0)

    def test_controller_snapshot_requires_complete_capture_posture(self):
        record = {
            "step_id": "fwd-D-010",
            "captured_at": "2026-12-25T19:08:02Z",
            "controller_updated_at": "2026-12-25T13:07:58.8214885-06:00",
            "controller_state": "Idle",
            "final_job_state": "Completed",
            "evidence": {
                "homed": True,
                "registered": True,
                "penClear": True,
                "parked": True,
            },
        }
        snapshot = controller_snapshot(record, work_offset="G54")
        self.assertTrue(snapshot.ready_for_provisional_capture)
        self.assertAlmostEqual(snapshot.sample_age_seconds, 3.178512, places=6)

        record["evidence"]["parked"] = False
        with self.assertRaisesRegex(ValueError, "not eligible"):
            controller_snapshot(record, work_offset="G54")

    @unittest.skipUnless(
        OBSERVATIONS.is_file()
        and (RECON_DIR / "avg-030-enh.png").is_file()
        and any(FINE_DIR.glob("*.jpg")),
        "captured fine sweep frames are not present",
    )
    def test_real_fine_sweep_builds_provisional_session(self):
        session, report, recognized = analyze_fine_sweep(
            OBSERVATIONS,
            frames_dir=FINE_DIR,
            exemplar_dir=RECON_DIR,
        )
        self.assertEqual(report["schema"], REPORT_SCHEMA)
        self.assertTrue(report["provisional"])
        self.assertFalse(report["fiducial_ring_installed"])
        self.assertFalse(report["angular_truth"])
        self.assertTrue(report["excluded_from_profile_activation"])
        self.assertFalse(report["authorizes_mesh_update"])
        self.assertFalse(report["changes_gcode"])
        self.assertEqual(
            report["ring_handoff"]["pre_ring_session_sha256"],
            session.sha256,
        )
        self.assertTrue(
            report["ring_handoff"]["pre_ring_flags_are_immutable"]
        )
        self.assertFalse(
            report["ring_handoff"]["ring_fit_uses_tape_checkpoints"]
        )

        self.assertEqual(len(session.steps), 31)
        self.assertEqual(len(session.observations), 20)
        self.assertEqual(len(recognized), 31)
        self.assertEqual(report["recognition"]["accepted_count"], 20)
        self.assertEqual(report["recognition"]["rejected_count"], 11)
        self.assertEqual(
            report["recognition"]["accepted_label_conflicts"], 0
        )
        self.assertEqual(
            report["recognition"]["matched_forward_reverse_positions"], 10
        )
        self.assertEqual(
            report["source_observations"]["verified_frame_count"], 248
        )
        self.assertTrue(
            all(
                record["expected_match"]
                for record in report["recognition"]["records"]
                if record["accepted"]
            )
        )

        rotation = report["rotation"]
        self.assertEqual(rotation["tracking"]["sample_count"], 20)
        self.assertLess(
            rotation["tracking"]["maximum_absolute_residual_deg"], 0.02
        )
        self.assertEqual(len(rotation["backlash"]), 10)
        self.assertTrue(
            all(item["backlash_deg"] == 0.0 for item in rotation["backlash"])
        )
        hysteresis = report["image_space_direction_difference"]
        self.assertEqual(len(hysteresis["pairs"]), 10)
        self.assertAlmostEqual(
            hysteresis["mean_center_distance_px"], 3.001, places=3
        )
        self.assertAlmostEqual(
            hysteresis["maximum_center_distance_px"], 5.76, places=2
        )


if __name__ == "__main__":
    unittest.main()
