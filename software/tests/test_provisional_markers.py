"""Tests for the session-local provisional tape marker schema."""

from __future__ import annotations

from dataclasses import FrozenInstanceError
import json
import math
from pathlib import Path
import sys
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))


SHA_A = "a" * 64
SHA_B = "b" * 64
SHA_C = "c" * 64


def controller_snapshot(**overrides):
    from converter_core.post_print.provisional_markers import (
        ControllerEvidenceSnapshot,
    )

    values = {
        "captured_at": "2026-12-25T12:00:00Z",
        "state": "Idle",
        "work_offset": "G54",
        "homed": True,
        "registered": True,
        "pen_clear": True,
        "parked": True,
        "pose_stable": True,
        "sample_age_seconds": 0.08,
    }
    values.update(overrides)
    return ControllerEvidenceSnapshot(**values)


def observation(
    *,
    observation_id="obs-A-300",
    session_id="tape-session-01",
    step_id="step-300",
    label="A",
    pixel_center=(410.25, 612.5),
    corners_px=((390.0, 590.0), (430.0, 590.0), (430.0, 635.0), (390.0, 635.0)),
    apparent_orientation_deg=5.0,
    confidence=0.93,
    quality=0.88,
    margin=0.41,
    source_frame_ids=("burst-300-001", "burst-300-002"),
    source_frame_sha256s=(SHA_A, SHA_B),
    commanded_work_a_deg=3609.869,
    observed_work_a_deg=3609.793,
    observed_machine_a_deg=25434.251,
    controller_evidence=None,
    **overrides,
):
    from converter_core.post_print.provisional_markers import TapeLabelObservation

    values = {
        "observation_id": observation_id,
        "session_id": session_id,
        "step_id": step_id,
        "label": label,
        "pixel_center": pixel_center,
        "corners_px": corners_px,
        "apparent_orientation_deg": apparent_orientation_deg,
        "confidence": confidence,
        "quality": quality,
        "margin": margin,
        "source_frame_ids": source_frame_ids,
        "source_frame_sha256s": source_frame_sha256s,
        "commanded_work_a_deg": commanded_work_a_deg,
        "observed_work_a_deg": observed_work_a_deg,
        "observed_machine_a_deg": observed_machine_a_deg,
        "controller_evidence": controller_evidence or controller_snapshot(),
    }
    values.update(overrides)
    return TapeLabelObservation(**values)


def session(*, steps=None, session_id="tape-session-01", **overrides):
    from converter_core.post_print.provisional_markers import (
        ProvisionalMarkerSession,
        ProvisionalMarkerStep,
    )

    if steps is None:
        steps = (
            ProvisionalMarkerStep(
                step_id="step-300",
                direction="forward",
                commanded_bed_angle_deg=300.0,
                observations=(
                    observation(
                        observation_id="obs-A-300",
                        session_id=session_id,
                        step_id="step-300",
                        label="A",
                    ),
                ),
            ),
        )
    values = {
        "session_id": session_id,
        "created_at": "2026-12-25T12:05:00Z",
        "camera_source": "http://192.168.1.50/capture",
        "image_width": 800,
        "image_height": 1280,
        "raw_orientation_deg": 90.0,
        "steps": steps,
    }
    values.update(overrides)
    return ProvisionalMarkerSession(**values)


class ProvisionalMarkerObservationTests(unittest.TestCase):
    def test_observation_records_fixed_provisional_authority(self):
        record = observation()

        self.assertTrue(record.provisional)
        self.assertFalse(record.fiducial_ring_installed)
        self.assertFalse(record.angular_truth)
        self.assertTrue(record.excluded_from_profile_activation)
        payload = record.as_dict()
        self.assertIs(payload["provisional"], True)
        self.assertIs(payload["fiducial_ring_installed"], False)
        self.assertIs(payload["angular_truth"], False)
        self.assertIs(payload["excluded_from_profile_activation"], True)
        self.assertEqual(payload["label"], "A")
        self.assertEqual(record.source_frame_count, 2)

    def test_observation_round_trip_is_deterministic(self):
        from converter_core.post_print.provisional_markers import (
            TapeLabelObservation,
        )

        record = observation(apparent_orientation_deg=-5.0)
        restored = TapeLabelObservation.from_dict(json.loads(record.to_json()))

        self.assertEqual(restored, record)
        self.assertEqual(restored.sha256, record.sha256)
        self.assertEqual(restored.apparent_orientation_deg, 355.0)
        self.assertEqual(restored.to_json(), record.to_json())
        self.assertTrue(json.loads(record.to_json())["provisional"])

        without_corners = observation(corners_px=())
        self.assertEqual(
            TapeLabelObservation.from_dict(without_corners.as_dict()),
            without_corners,
        )

    def test_observation_rejects_unknown_or_lowercase_labels(self):
        for label in ("E", "a", "", "AB", 1):
            with self.subTest(label=label):
                with self.assertRaisesRegex(ValueError, "label"):
                    observation(label=label)

    def test_observation_rejects_bad_coordinates_metrics_and_corners(self):
        for value in (math.nan, math.inf, -math.inf, True, "not-a-number"):
            with self.subTest(pixel_center=value):
                with self.assertRaisesRegex(ValueError, "pixel center"):
                    observation(pixel_center=(value, 10.0))
        for name in ("confidence", "quality", "margin"):
            for value in (-0.01, 1.01, math.nan, True):
                with self.subTest(name=name, value=value):
                    with self.assertRaisesRegex(ValueError, name):
                        observation(**{name: value})
        malformed = (
            ((0.0, 0.0), (1.0, 0.0), (1.0, 1.0)),
            ((0.0, 0.0), (10.0, 10.0), (10.0, 0.0), (0.0, 10.0)),
            ((0.0, 0.0), (1.0, 0.0), (2.0, 0.0), (2.0, 1.0)),
            ((0.0, 0.0), (1.0, 0.0), (1.0, math.nan), (0.0, 1.0)),
        )
        for corners in malformed:
            with self.subTest(corners=corners):
                with self.assertRaisesRegex(ValueError, "corner|corners"):
                    observation(corners_px=corners)

    def test_observation_rejects_bad_frame_provenance_and_pose(self):
        with self.assertRaisesRegex(ValueError, "equal length"):
            observation(source_frame_sha256s=(SHA_A,))
        with self.assertRaisesRegex(ValueError, "unique"):
            observation(source_frame_ids=("frame-1", "frame-1"))
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            observation(source_frame_sha256s=("not-a-digest", SHA_B))
        with self.assertRaisesRegex(ValueError, "observed_work_a_deg"):
            observation(observed_work_a_deg=math.inf)
        with self.assertRaisesRegex(ValueError, "ControllerEvidence"):
            observation(controller_evidence={"state": "Idle"})

    def test_controller_snapshot_preserves_evidence_and_requires_g54(self):
        snapshot = controller_snapshot()

        self.assertTrue(snapshot.ready_for_provisional_capture)
        self.assertEqual(
            snapshot,
            type(snapshot).from_dict(json.loads(json.dumps(snapshot.as_dict()))),
        )
        self.assertFalse(controller_snapshot(state="Alarm").ready_for_provisional_capture)
        self.assertFalse(controller_snapshot(homed=False).ready_for_provisional_capture)
        self.assertFalse(
            controller_snapshot(pose_stable=False).ready_for_provisional_capture
        )
        with self.assertRaisesRegex(ValueError, "G54"):
            controller_snapshot(work_offset="G55")
        with self.assertRaisesRegex(ValueError, "sample age"):
            controller_snapshot(sample_age_seconds=-1.0)
        with self.assertRaisesRegex(ValueError, "homed"):
            controller_snapshot(homed=1)

    def test_observation_payload_cannot_claim_authority_or_activation(self):
        from converter_core.post_print.provisional_markers import (
            TapeLabelObservation,
        )

        payload = observation().as_dict()
        for key, value in (
            ("provisional", False),
            ("fiducial_ring_installed", True),
            ("angular_truth", True),
            ("excluded_from_profile_activation", False),
        ):
            changed = dict(payload)
            changed[key] = value
            with self.subTest(key=key):
                with self.assertRaisesRegex(ValueError, "fixed authority"):
                    TapeLabelObservation.from_dict(changed)
        for field in (
            "profile_activation",
            "profile_activation_eligible",
            "authoritative",
            "activate_profile",
        ):
            with self.subTest(field=field):
                self.assertFalse(hasattr(observation(), field))
        with self.assertRaises(FrozenInstanceError):
            observation().provisional = False


class ProvisionalMarkerSessionTests(unittest.TestCase):
    def test_session_round_trip_and_json_preserve_authority(self):
        from converter_core.post_print.provisional_markers import (
            ProvisionalMarkerSession,
        )

        record = session()
        payload = json.loads(record.to_json())
        restored = ProvisionalMarkerSession.from_dict(payload)

        self.assertEqual(restored, record)
        self.assertEqual(restored.sha256, record.sha256)
        self.assertEqual(restored.to_json(), record.to_json())
        self.assertTrue(restored.provisional)
        self.assertFalse(restored.fiducial_ring_installed)
        self.assertFalse(restored.angular_truth)
        self.assertTrue(restored.excluded_from_profile_activation)
        self.assertIn("No fiducial ring is installed", restored.authority_note)
        self.assertEqual(len(restored.observations), 1)

    def test_session_rejects_duplicate_step_and_observation_identities(self):
        from converter_core.post_print.provisional_markers import (
            ProvisionalMarkerStep,
        )

        first = ProvisionalMarkerStep(
            step_id="step-300",
            direction="forward",
            commanded_bed_angle_deg=300.0,
            observations=(observation(),),
        )
        with self.assertRaisesRegex(ValueError, "step IDs must be unique"):
            session(steps=(first, first))

        second_observation = observation(
            observation_id="obs-A-300",
            step_id="step-forward-2",
            label="B",
        )
        second = ProvisionalMarkerStep(
            step_id="step-forward-2",
            direction="reverse",
            commanded_bed_angle_deg=300.0,
            observations=(second_observation,),
        )
        with self.assertRaisesRegex(ValueError, "observation IDs must be unique"):
            session(steps=(first, second))

    def test_session_rejects_inconsistent_ids_direction_and_empty_content(self):
        from converter_core.post_print.provisional_markers import (
            ProvisionalMarkerStep,
        )

        wrong_session = observation(session_id="another-session")
        step = ProvisionalMarkerStep(
            step_id="step-300",
            direction="forward",
            commanded_bed_angle_deg=300.0,
            observations=(wrong_session,),
        )
        with self.assertRaisesRegex(ValueError, "session ID"):
            session(steps=(step,))

        wrong_step = observation(step_id="different-step")
        with self.assertRaisesRegex(ValueError, "step ID"):
            ProvisionalMarkerStep(
                step_id="step-300",
                direction="forward",
                commanded_bed_angle_deg=300.0,
                observations=(wrong_step,),
            )
        duplicate_label = observation(observation_id="other", label="A")
        with self.assertRaisesRegex(ValueError, "at most once"):
            ProvisionalMarkerStep(
                step_id="step-300",
                direction="forward",
                commanded_bed_angle_deg=300.0,
                observations=(observation(), duplicate_label),
            )
        with self.assertRaisesRegex(ValueError, "direction"):
            ProvisionalMarkerStep(
                step_id="step-300",
                direction="sideways",
                commanded_bed_angle_deg=300.0,
                observations=(observation(),),
            )
        empty_step = ProvisionalMarkerStep(
            step_id="empty",
            direction="forward",
            commanded_bed_angle_deg=0.0,
        )
        with self.assertRaisesRegex(ValueError, "observation"):
            session(steps=(empty_step,))
        for name, value in (("image_width", 0), ("image_height", True)):
            with self.subTest(name=name, value=value):
                with self.assertRaisesRegex(ValueError, name.replace("_", " ")):
                    session(**{name: value})

    def test_session_serialization_rejects_changed_or_extra_authority_fields(self):
        from converter_core.post_print.provisional_markers import (
            ProvisionalMarkerSession,
        )

        payload = session().as_dict()
        for key, value in (
            ("provisional", False),
            ("fiducial_ring_installed", True),
            ("angular_truth", True),
            ("excluded_from_profile_activation", False),
        ):
            changed = dict(payload)
            changed[key] = value
            with self.subTest(key=key):
                with self.assertRaisesRegex(ValueError, "fixed authority"):
                    ProvisionalMarkerSession.from_dict(changed)
        changed = dict(payload)
        changed["authority_note"] = "authoritative bed registration"
        with self.assertRaisesRegex(ValueError, "authority note"):
            ProvisionalMarkerSession.from_dict(changed)
        changed = dict(payload)
        changed["profile_activation"] = True
        with self.assertRaisesRegex(ValueError, "unsupported fields"):
            ProvisionalMarkerSession.from_dict(changed)


class TapeRepeatabilityTests(unittest.TestCase):
    def test_repeatability_counts_pixel_work_and_circular_orientation(self):
        from converter_core.post_print.provisional_markers import (
            ProvisionalMarkerStep,
            summarize_tape_repeatability,
        )

        forward_step = ProvisionalMarkerStep(
            step_id="forward-300",
            direction="forward",
            commanded_bed_angle_deg=300.0,
            observations=(
                observation(
                    observation_id="A-forward",
                    step_id="forward-300",
                    pixel_center=(100.0, 200.0),
                    apparent_orientation_deg=350.0,
                    confidence=1.0,
                    observed_work_a_deg=3609.0,
                ),
                observation(
                    observation_id="B-forward",
                    step_id="forward-300",
                    label="B",
                    pixel_center=(300.0, 400.0),
                    apparent_orientation_deg=90.0,
                    confidence=0.5,
                    observed_work_a_deg=2526.0,
                ),
            ),
        )
        reverse_step = ProvisionalMarkerStep(
            step_id="reverse-300",
            direction="reverse",
            commanded_bed_angle_deg=300.0,
            observations=(
                observation(
                    observation_id="A-reverse",
                    step_id="reverse-300",
                    pixel_center=(102.0, 204.0),
                    apparent_orientation_deg=10.0,
                    confidence=0.8,
                    observed_work_a_deg=3611.0,
                ),
            ),
        )
        record = session(steps=(forward_step, reverse_step))
        summary = summarize_tape_repeatability(record)

        self.assertEqual(summary.observation_count, 3)
        self.assertEqual([label.label for label in summary.labels], ["A", "B"])
        label_a, label_b = summary.labels
        self.assertEqual(label_a.observation_count, 2)
        self.assertAlmostEqual(label_a.mean_pixel_x, 101.0)
        self.assertAlmostEqual(label_a.std_pixel_x, 1.0)
        self.assertAlmostEqual(label_a.mean_pixel_y, 202.0)
        self.assertAlmostEqual(label_a.std_pixel_y, 2.0)
        self.assertAlmostEqual(label_a.orientation_circular_mean_deg, 0.0)
        expected_circular_std = math.degrees(
            math.sqrt(-2.0 * math.log(math.cos(math.radians(10.0))))
        )
        self.assertAlmostEqual(
            label_a.orientation_circular_std_deg,
            expected_circular_std,
            places=12,
        )
        self.assertAlmostEqual(
            label_a.orientation_resultant_length,
            math.cos(math.radians(10.0)),
            places=12,
        )
        self.assertAlmostEqual(label_a.mean_observed_work_a_deg, 3610.0)
        self.assertAlmostEqual(label_a.std_observed_work_a_deg, 1.0)
        self.assertAlmostEqual(label_a.observed_work_a_range_deg, 2.0)
        self.assertAlmostEqual(label_a.mean_confidence, 0.9)

        self.assertEqual(label_b.observation_count, 1)
        self.assertEqual(label_b.std_pixel_x, 0.0)
        self.assertEqual(label_b.orientation_circular_std_deg, 0.0)
        self.assertEqual(label_b.orientation_resultant_length, 1.0)
        self.assertEqual(label_b.mean_confidence, 0.5)

        payload = summary.as_dict()
        self.assertTrue(payload["provisional"])
        self.assertFalse(payload["fiducial_ring_installed"])
        self.assertFalse(payload["angular_truth"])
        self.assertTrue(payload["excluded_from_profile_activation"])
        self.assertEqual(
            type(summary).__name__, "TapeRepeatabilitySummary"
        )
        self.assertTrue(json.loads(summary.to_json())["excluded_from_profile_activation"])

    def test_repeatability_rejects_non_session_input(self):
        from converter_core.post_print.provisional_markers import (
            summarize_tape_repeatability,
        )

        with self.assertRaisesRegex(TypeError, "ProvisionalMarkerSession"):
            summarize_tape_repeatability((observation(),))


if __name__ == "__main__":
    unittest.main()
