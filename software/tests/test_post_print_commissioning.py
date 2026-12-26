"""Offline acceptance tests for the guided camera/ring bring-up bundle."""

from __future__ import annotations

from contextlib import redirect_stderr, redirect_stdout
import hashlib
import importlib.util
import io
import json
import math
from pathlib import Path
import sys
import tempfile
import unittest
from unittest import mock


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))
sys.path.insert(0, str(ROOT))

from converter_core.post_print.camera_model import (  # noqa: E402
    CameraCalibrationResult,
    CameraIntrinsics,
)
from converter_core.post_print.commissioning import (  # noqa: E402
    AUTHORITY,
    BUNDLE_SCHEMA,
    GUIDE_STEPS,
    STATE_ACCEPTED,
    STATE_BLOCKED,
    STATE_INCOMPLETE,
    STATE_PROVISIONAL,
    STATE_RING_CALIBRATED,
    TAPE_CHECK_SCHEMA,
    InstallationBundle,
    RingImageDecode,
    build_installation_bundle,
    decode_ring_image,
)
from converter_core.post_print.fiducials import (  # noqa: E402
    prototype_fiducial_layout,
)
from converter_core.post_print.still_capture import CAPTURE_SCHEMA  # noqa: E402
from tools import camera_ring_bringup  # noqa: E402


GENERATED_AT = "2026-12-25T18:00:00Z"
CAPTURED_AT = "2026-12-25T17:59:30Z"
HAS_OPENCV = bool(importlib.util.find_spec("cv2"))


def make_jpeg(path: Path, width: int = 80, height: int = 128) -> bytes:
    from PIL import Image

    Image.new("RGB", (width, height), (112, 112, 108)).save(
        path, format="JPEG", quality=90
    )
    return path.read_bytes()


def camera_status(
    sensor: str = "OV5647",
    chip: int = 0x5647,
    width: int = 80,
    height: int = 128,
) -> dict:
    return {
        "state": "ready",
        "ready": True,
        "detail": "streaming",
        "sensor": sensor,
        "sensor_chip_id": chip,
        "low_luma_guard_enabled": sensor == "OV5647",
        "width": width,
        "height": height,
        "jpeg_quality": 80,
        "frames_encoded": 20,
        "last_jpeg_bytes": 1024,
    }


def calibration_fixture(width: int = 80, height: int = 128) -> dict:
    intrinsics = CameraIntrinsics(
        image_width=width,
        image_height=height,
        fx=91.0,
        fy=92.0,
        cx=39.5,
        cy=63.5,
        k1=-0.08,
        k2=0.012,
        p1=0.0004,
        p2=-0.0002,
        k3=-0.001,
        calibrated_at=CAPTURED_AT,
        source="synthetic commissioning fixture",
    )
    return CameraCalibrationResult(
        intrinsics=intrinsics,
        rms_reprojection_error_px=0.35,
        view_count=10,
        pattern_columns=9,
        pattern_rows=6,
        square_size_mm=20.0,
    ).as_dict()


def stability_fixture(
    *,
    luma_range: float = 1.2,
    red_range: float = 0.003,
    blue_range: float = 0.004,
) -> dict:
    return {
        "schema": "xytheta-camera-color-stability-v1",
        "endpoint": "http://10.10.10.3/camera/frame.jpg",
        "summary": {
            "sample_count": 3,
            "neutral_luma_min": 96.0,
            "neutral_luma_max": 96.0 + luma_range,
            "neutral_luma_range": luma_range,
            "red_green_ratio_range": red_range,
            "blue_green_ratio_range": blue_range,
            "jpeg_bytes_min": 800,
            "jpeg_bytes_max": 820,
        },
    }


def ring_observations_fixture(
    *,
    center: tuple[float, float] = (4.0, -2.0),
    phase_deg: float = 2.25,
    angles=(0.0, 90.0, 180.0, 270.0),
    noise_mm: float = 0.0,
) -> dict:
    layout = prototype_fiducial_layout()
    observations = []
    for angle in angles:
        for tag in layout.tags:
            local_x, local_y = tag.center_mm
            radians = math.radians(angle + phase_deg)
            x = (
                center[0]
                + math.cos(radians) * local_x
                - math.sin(radians) * local_y
            )
            y = (
                center[1]
                + math.sin(radians) * local_x
                + math.cos(radians) * local_y
            )
            if noise_mm:
                index = int(tag.tag_id[1:])
                x += noise_mm * math.sin((index + angle) * 0.31)
                y += noise_mm * math.cos((index * 3 + angle) * 0.27)
            observations.append(
                {
                    "schema": "xytheta-fiducial-observation-v1",
                    "observation_id": "%s-at-%g" % (tag.tag_id, angle),
                    "tag_id": tag.tag_id,
                    "plane_x_mm": x,
                    "plane_y_mm": y,
                    "bed_angle_deg": angle,
                    "station_id": "west-station",
                    "gantry_x_mm": 0.0,
                    "gantry_y_mm": 0.0,
                    "uncertainty_mm": 0.02,
                    "quality": 0.95,
                }
            )
    return {"observations": observations}


def tape_fixture(
    *,
    offsets: dict[str, tuple[float, float]] | None = None,
    omit: str | None = None,
) -> dict:
    base = {
        "A": (100.0, 0.0),
        "B": (0.0, 100.0),
        "C": (-100.0, 0.0),
        "D": (0.0, -100.0),
    }
    offsets = offsets or {}
    checkpoints = []
    for label, (expected_x, expected_y) in base.items():
        if label == omit:
            continue
        dx, dy = offsets.get(label, (0.03, -0.02))
        checkpoints.append(
            {
                "label": label,
                "expected_plane_x_mm": expected_x,
                "expected_plane_y_mm": expected_y,
                "observed_plane_x_mm": expected_x + dx,
                "observed_plane_y_mm": expected_y + dy,
                "uncertainty_mm": 0.05,
            }
        )
    return {
        "schema": TAPE_CHECK_SCHEMA,
        "independent_of_ring_fit": True,
        "pre_ring_session_sha256": "a" * 64,
        "checkpoints": checkpoints,
    }


class CommissioningTests(unittest.TestCase):
    def setUp(self):
        self._temp = tempfile.TemporaryDirectory(prefix="xytheta-bringup-")
        self.addCleanup(self._temp.cleanup)
        self.temp = Path(self._temp.name)
        self.image_path = self.temp / "still.jpg"
        self.image_bytes = make_jpeg(self.image_path)
        self.record = {
            "schema": CAPTURE_SCHEMA,
            "capture_id": "bringup-still",
            "source_url": "http://10.10.10.3/camera/frame.jpg",
            "captured_at": CAPTURED_AT,
            "image_path": str(self.image_path),
            "metadata_path": str(self.temp / "still.json"),
            "byte_count": len(self.image_bytes),
            "image_sha256": hashlib.sha256(self.image_bytes).hexdigest(),
            "image_width": 80,
            "image_height": 128,
            "image_format": "JPEG",
            "motion_commanded": False,
        }
        self.framing = {
            "bed_center_visible": True,
            "outer_ring_region_visible": True,
            "image_orientation_confirmed": True,
            "lens_unobstructed": True,
            "working_distance_mm": 288.29,
            "notes": "synthetic framing fixture",
        }

    def full_evidence(self):
        return {
            "name": "bench-ring-install",
            "generated_at": GENERATED_AT,
            "camera_status": camera_status(),
            "health": {"schema": 1, "service": "xytheta-esp32p4-eth", "version": "0.2.19"},
            "still_record": dict(self.record),
            "still_image_path": self.image_path,
            "framing_attestation": dict(self.framing),
            "stability_report": stability_fixture(),
            "calibration_result": calibration_fixture(),
            "ruler_observations": [
                {"location": "center", "pixels_per_mm": 1.14},
                {"location": "west-edge", "pixels_per_mm": 1.10},
            ],
            "ring_observations": ring_observations_fixture(),
            "tape_check": tape_fixture(),
            "hardware_metadata": {
                "sensor": "IMX477",
                "lens": "3.9mm M12 low-distortion",
                "focus_locked": True,
            },
        }

    def test_empty_guide_is_explicitly_incomplete_and_has_no_authority(self):
        bundle = build_installation_bundle(generated_at=GENERATED_AT)
        data = bundle.as_dict()
        self.assertEqual(data["schema"], BUNDLE_SCHEMA)
        self.assertEqual(bundle.status, STATE_INCOMPLETE)
        self.assertEqual([step.step_id for step in GUIDE_STEPS], [
            "camera_detection",
            "preview_and_framing",
            "brightness_color_stability",
            "focus_lens_and_intrinsics",
            "fiducial_ring",
            "independent_tape_check",
        ])
        self.assertTrue(all(step["status"] == "pending" for step in bundle.steps))
        self.assertEqual(bundle.authority, AUTHORITY)
        self.assertTrue(all(value is False for value in bundle.authority.values()))
        self.assertEqual(data["angle_reference"]["state"], "not_commissioned")
        self.assertFalse(data["angle_reference"]["absolute_angular_truth"])
        self.assertEqual(len(data["post_print_update_path"]), 5)
        self.assertRegex(bundle.sha256, r"^[0-9a-f]{64}$")
        self.assertEqual(InstallationBundle.from_dict(data), bundle)
        self.assertIn("no physical ring angle", bundle.summary.lower())

    def test_bundle_round_trip_and_tamper_detection(self):
        bundle = build_installation_bundle(**self.full_evidence())
        self.assertEqual(bundle.status, STATE_ACCEPTED)
        self.assertEqual(InstallationBundle.from_dict(bundle.as_dict()), bundle)
        tampered = bundle.as_dict()
        tampered["summary"] = "tampered"
        with self.assertRaisesRegex(ValueError, "SHA-256"):
            InstallationBundle.from_dict(tampered)

    def test_camera_detection_accepts_ov_and_imx_and_rejects_mismatches(self):
        ov = build_installation_bundle(
            generated_at=GENERATED_AT, camera_status=camera_status()
        )
        imx_status = camera_status("IMX477", 0x0477, 1920, 1520)
        imx = build_installation_bundle(
            generated_at=GENERATED_AT, camera_status=imx_status
        )
        self.assertEqual(ov.steps[0]["status"], "pass")
        self.assertIn("OV5647", ov.steps[0]["summary"])
        self.assertEqual(imx.steps[0]["status"], "pass")
        self.assertIn("IMX477", imx.steps[0]["summary"])
        self.assertIn("low-luma guard off", imx.steps[0]["summary"])

        wrong_chip = camera_status("IMX477", 0x5647)
        mismatch = build_installation_bundle(
            generated_at=GENERATED_AT, camera_status=wrong_chip
        )
        self.assertEqual(mismatch.steps[0]["status"], "fail")
        self.assertEqual(mismatch.status, STATE_BLOCKED)

        missing_sensor = camera_status()
        missing_sensor.pop("sensor")
        missing = build_installation_bundle(
            generated_at=GENERATED_AT, camera_status=missing_sensor
        )
        self.assertEqual(missing.steps[0]["status"], "pending")

        adapter = build_installation_bundle(
            generated_at=GENERATED_AT,
            camera_status={
                "connectionState": "Ready",
                "isFresh": True,
                "sources": [
                    {"currentResolution": {"width": 800, "height": 1280}}
                ],
            },
        )
        self.assertEqual(adapter.steps[0]["status"], "pending")
        self.assertIn("omits sensor identity", adapter.steps[0]["summary"])

        not_ready = camera_status()
        not_ready["ready"] = False
        not_ready["state"] = "error"
        failed = build_installation_bundle(
            generated_at=GENERATED_AT, camera_status=not_ready
        )
        self.assertEqual(failed.steps[0]["status"], "fail")

    def test_preview_requires_fresh_verified_still_and_four_yes_answers(self):
        valid = build_installation_bundle(
            generated_at=GENERATED_AT,
            camera_status=camera_status(),
            still_record=dict(self.record),
            still_image_path=self.image_path,
            framing_attestation=dict(self.framing),
        )
        self.assertEqual(valid.steps[1]["status"], "pass")
        self.assertEqual(valid.steps[1]["evidence"]["framing"]["basis"], "operator_attestation")

        no_framing = build_installation_bundle(
            generated_at=GENERATED_AT,
            still_record=dict(self.record),
            still_image_path=self.image_path,
        )
        self.assertEqual(no_framing.steps[1]["status"], "pending")

        preview_record = dict(self.record)
        preview_record["source_url"] = "http://rpi4-hmi/api/v1/stream"
        preview = build_installation_bundle(
            generated_at=GENERATED_AT,
            still_record=preview_record,
            still_image_path=self.image_path,
            framing_attestation=dict(self.framing),
        )
        self.assertEqual(preview.steps[1]["status"], "fail")
        self.assertIn("preview", preview.steps[1]["summary"])

        bad_hash = dict(self.record)
        bad_hash["image_sha256"] = "0" * 64
        hash_failure = build_installation_bundle(
            generated_at=GENERATED_AT,
            still_record=bad_hash,
            still_image_path=self.image_path,
            framing_attestation=dict(self.framing),
        )
        self.assertEqual(hash_failure.steps[1]["status"], "fail")
        self.assertIn("SHA-256", hash_failure.steps[1]["summary"])

        stale = build_installation_bundle(
            generated_at="2026-12-27T18:00:00Z",
            still_record=dict(self.record),
            still_image_path=self.image_path,
            framing_attestation=dict(self.framing),
        )
        self.assertEqual(stale.steps[1]["status"], "fail")
        self.assertIn("older", stale.steps[1]["summary"])

        wrong_framing = dict(self.framing)
        wrong_framing["outer_ring_region_visible"] = False
        framed_out = build_installation_bundle(
            generated_at=GENERATED_AT,
            still_record=dict(self.record),
            still_image_path=self.image_path,
            framing_attestation=wrong_framing,
        )
        self.assertEqual(framed_out.steps[1]["status"], "fail")

    def test_stability_gate_passes_fails_and_is_not_imx_guard_dependent(self):
        stable = build_installation_bundle(
            generated_at=GENERATED_AT,
            camera_status=camera_status("IMX477", 0x0477),
            stability_report=stability_fixture(),
        )
        self.assertEqual(stable.steps[2]["status"], "pass")
        evidence = stable.steps[2]["evidence"]
        self.assertFalse(evidence["low_luma_guard_enabled"])
        self.assertIn("not a requirement for IMX477", evidence["guard_note"])

        unstable = build_installation_bundle(
            generated_at=GENERATED_AT,
            stability_report=stability_fixture(luma_range=14.0),
        )
        self.assertEqual(unstable.steps[2]["status"], "fail")
        self.assertIn("neutral_luma_range", unstable.steps[2]["summary"])

        inconsistent = stability_fixture(luma_range=14.0)
        inconsistent["verdict"] = {"passed": True, "checks": {}, "thresholds": {}}
        bad = build_installation_bundle(
            generated_at=GENERATED_AT, stability_report=inconsistent
        )
        self.assertEqual(bad.steps[2]["status"], "fail")
        self.assertIn("disagrees", bad.steps[2]["summary"])

    def test_checkerboard_calibration_requires_views_rms_and_matching_size(self):
        valid = build_installation_bundle(
            generated_at=GENERATED_AT,
            camera_status=camera_status(),
            calibration_result=calibration_fixture(),
        )
        self.assertEqual(valid.steps[3]["status"], "pass")
        self.assertEqual(valid.steps[3]["evidence"]["calibration"]["view_count"], 10)

        bad_rms = calibration_fixture()
        bad_rms["rms_reprojection_error_px"] = 1.4
        failed = build_installation_bundle(
            generated_at=GENERATED_AT, calibration_result=bad_rms
        )
        self.assertEqual(failed.steps[3]["status"], "fail")
        self.assertIn("RMS", failed.steps[3]["summary"])

        few = calibration_fixture()
        few["view_count"] = 7
        failed_views = build_installation_bundle(
            generated_at=GENERATED_AT, calibration_result=few
        )
        self.assertEqual(failed_views.steps[3]["status"], "fail")

        mismatch = build_installation_bundle(
            generated_at=GENERATED_AT,
            camera_status=camera_status(width=800, height=1280),
            calibration_result=calibration_fixture(),
        )
        self.assertEqual(mismatch.steps[3]["status"], "fail")
        self.assertIn("image size disagrees", mismatch.steps[3]["summary"])

    def test_ring_decode_and_multangle_fit_are_separate_gates(self):
        all_ids = prototype_fiducial_layout().tag_ids
        decoded = RingImageDecode(
            status="decoded",
            detector="fixture",
            image_width=1000,
            image_height=1000,
            detected_tag_ids=all_ids,
            minimum_quality=0.8,
        )
        decode_only = build_installation_bundle(
            generated_at=GENERATED_AT, ring_decode=decoded
        )
        self.assertEqual(decode_only.steps[4]["status"], "pending")
        self.assertIn("All 20 ring tags decoded", decode_only.steps[4]["summary"])

        complete = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_decode=decoded,
            ring_observations=ring_observations_fixture(),
        )
        self.assertEqual(complete.steps[4]["status"], "pass")
        fit = complete.steps[4]["evidence"]["fit"]
        self.assertAlmostEqual(fit["center_x_mm"], 4.0, places=8)
        self.assertAlmostEqual(fit["center_y_mm"], -2.0, places=8)
        self.assertAlmostEqual(fit["rotation_offset_deg"], 2.25, places=8)
        self.assertFalse(fit["absolute_angular_truth"])
        orbit = complete.steps[4]["evidence"]["orbit_summary"]
        self.assertAlmostEqual(orbit["nominal_center_radius_mm"], 215.9, places=8)
        self.assertAlmostEqual(orbit["observed_radius_mean_mm"], 215.9, places=8)
        self.assertAlmostEqual(orbit["radial_rms_from_nominal_mm"], 0.0, places=8)
        self.assertAlmostEqual(orbit["angular_rms_deg"], 0.0, places=8)

        incomplete_obs = ring_observations_fixture()
        incomplete_obs["observations"] = [
            row for row in incomplete_obs["observations"] if row["tag_id"] != "B00"
        ]
        missing = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_observations=incomplete_obs,
        )
        self.assertEqual(missing.steps[4]["status"], "fail")
        self.assertIn("missing-required-tag-ids", missing.steps[4]["summary"])
        self.assertIn(
            "B00",
            missing.steps[4]["evidence"]["observation_audit"]["missing_required_tag_ids"],
        )

        noisy = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_observations=ring_observations_fixture(
                noise_mm=3.0, angles=(0.0, 45.0, 90.0, 135.0, 180.0, 225.0, 270.0, 315.0)
            ),
        )
        self.assertEqual(noisy.steps[4]["status"], "fail")
        self.assertIn("residual-gate", noisy.steps[4]["summary"])

        missing_image = RingImageDecode(
            status="decoded",
            detector="fixture",
            detected_tag_ids=all_ids[:-1],
            missing_tag_ids=(all_ids[-1],),
        )
        contradictory = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_decode=missing_image,
            ring_observations=ring_observations_fixture(),
        )
        self.assertEqual(contradictory.steps[4]["status"], "fail")
        self.assertIn("missing readable tags", contradictory.steps[4]["summary"])

    def test_ring_observations_preserve_covariance_weighting_evidence(self):
        observations = ring_observations_fixture()
        for row in observations["observations"]:
            row["covariance_mm2"] = {"xx": 0.0004, "xy": 0.00005, "yy": 0.0009}
        bundle = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_observations=observations,
        )
        self.assertEqual(bundle.steps[4]["status"], "pass")
        evidence = bundle.steps[4]["evidence"]
        self.assertEqual(
            evidence["covariance_weighting"]["full_covariance_observation_count"],
            80,
        )
        self.assertEqual(
            evidence["fit"]["full_covariance_observation_count"], 80
        )
        self.assertIn("80 full-covariance weights", bundle.steps[4]["summary"])

        invalid = json.loads(json.dumps(ring_observations_fixture()))
        invalid["observations"][0]["covariance_mm2"] = {
            "xx": 1.0,
            "xy": 2.0,
            "yy": 1.0,
        }
        rejected = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_observations=invalid,
        )
        self.assertEqual(rejected.steps[4]["status"], "fail")
        self.assertIn("malformed", rejected.steps[4]["summary"])

    def test_independent_tape_check_requires_all_labels_and_bounded_residuals(self):
        passed = build_installation_bundle(
            generated_at=GENERATED_AT, tape_check=tape_fixture()
        )
        self.assertEqual(passed.steps[5]["status"], "pass")
        self.assertFalse(passed.steps[5]["evidence"]["used_for_ring_fit"])
        self.assertLess(passed.steps[5]["evidence"]["summary"]["rms_mm"], 0.1)

        missing = build_installation_bundle(
            generated_at=GENERATED_AT, tape_check=tape_fixture(omit="D")
        )
        self.assertEqual(missing.steps[5]["status"], "fail")
        self.assertIn("missing checkpoint", missing.steps[5]["summary"])

        bad = build_installation_bundle(
            generated_at=GENERATED_AT,
            tape_check=tape_fixture(offsets={"A": (3.0, 0.0)}),
        )
        self.assertEqual(bad.steps[5]["status"], "fail")
        self.assertIn("failed", bad.steps[5]["summary"])

        undeclared = tape_fixture()
        undeclared["independent_of_ring_fit"] = False
        rejected = build_installation_bundle(
            generated_at=GENERATED_AT, tape_check=undeclared
        )
        self.assertEqual(rejected.steps[5]["status"], "fail")

    def test_status_progression_matches_operator_vocabulary(self):
        evidence = self.full_evidence()
        evidence.pop("ring_observations")
        evidence.pop("tape_check")
        provisional = build_installation_bundle(**evidence)
        self.assertEqual(provisional.status, STATE_PROVISIONAL)
        self.assertIn("Provisional camera ready", provisional.summary)

        evidence["ring_observations"] = ring_observations_fixture()
        ring_only = build_installation_bundle(**evidence)
        self.assertEqual(ring_only.status, STATE_RING_CALIBRATED)
        self.assertEqual(
            ring_only.as_dict()["angle_reference"]["state"],
            "commissioned_ring_relative_fit",
        )
        self.assertFalse(
            ring_only.as_dict()["angle_reference"]["absolute_angular_truth"]
        )

        evidence["tape_check"] = tape_fixture()
        accepted = build_installation_bundle(**evidence)
        self.assertEqual(accepted.status, STATE_ACCEPTED)
        self.assertEqual(accepted.authority, AUTHORITY)

        evidence["tape_check"] = tape_fixture(offsets={"D": (3.0, 0.0)})
        blocked = build_installation_bundle(**evidence)
        self.assertEqual(blocked.status, STATE_BLOCKED)
        self.assertIn("Independent A-D tape check", blocked.summary)

    def test_cli_plan_and_pending_bundle_save(self):
        stdout = io.StringIO()
        with redirect_stdout(stdout):
            code = camera_ring_bringup.main(["--plan"])
        self.assertEqual(code, 0)
        text = stdout.getvalue()
        self.assertIn("1. Camera detection", text)
        self.assertIn("6. Independent A-D tape check", text)
        self.assertIn("no motion", text.lower())

        output = self.temp / "pending-bundle.json"
        stdout = io.StringIO()
        with redirect_stdout(stdout):
            code = camera_ring_bringup.main(
                [
                    "--name",
                    "pending-check",
                    "--generated-at",
                    GENERATED_AT,
                    "--output",
                    str(output),
                ]
            )
        self.assertEqual(code, 2)
        self.assertIn("WAIT", stdout.getvalue())
        loaded = InstallationBundle.from_dict(json.loads(output.read_text(encoding="utf-8")))
        self.assertEqual(loaded.status, STATE_INCOMPLETE)

    def test_cli_reads_full_evidence_files_and_returns_zero(self):
        evidence = self.full_evidence()
        paths = {}
        for key in (
            "camera_status",
            "health",
            "stability_report",
            "calibration_result",
            "ruler_observations",
            "ring_observations",
            "tape_check",
            "hardware_metadata",
        ):
            path = self.temp / (key + ".json")
            path.write_text(json.dumps(evidence[key]), encoding="utf-8")
            paths[key] = path
        still_record = self.temp / "still.json"
        still_record.write_text(json.dumps(self.record), encoding="utf-8")
        framing = self.temp / "framing.json"
        framing.write_text(json.dumps(self.framing), encoding="utf-8")
        versions = self.temp / "versions.json"
        versions.write_text(json.dumps({"camera_service": "fixture"}), encoding="utf-8")
        output = self.temp / "installation.json"
        stdout = io.StringIO()
        with redirect_stdout(stdout):
            code = camera_ring_bringup.main(
                [
                    "--name",
                    "bench-ring-install",
                    "--generated-at",
                    GENERATED_AT,
                    "--camera-status",
                    str(paths["camera_status"]),
                    "--health",
                    str(paths["health"]),
                    "--still-record",
                    str(still_record),
                    "--framing",
                    str(framing),
                    "--stability-report",
                    str(paths["stability_report"]),
                    "--calibration",
                    str(paths["calibration_result"]),
                    "--ruler-observations",
                    str(paths["ruler_observations"]),
                    "--ring-observations",
                    str(paths["ring_observations"]),
                    "--tape-check",
                    str(paths["tape_check"]),
                    "--hardware-metadata",
                    str(paths["hardware_metadata"]),
                    "--versions",
                    str(versions),
                    "--extra-evidence",
                    "operator_note=%s" % framing,
                    "--output",
                    str(output),
                ]
            )
        self.assertEqual(code, 0, stdout.getvalue())
        loaded = InstallationBundle.from_dict(json.loads(output.read_text(encoding="utf-8")))
        self.assertEqual(loaded.status, STATE_ACCEPTED)
        kinds = {item["kind"] for item in loaded.as_dict()["evidence"]}
        self.assertIn("still_image", kinds)
        self.assertIn("stability_file", kinds)
        self.assertIn("operator_note", kinds)
        self.assertEqual(loaded.as_dict()["versions"]["esp32p4_firmware"], "0.2.19")
        self.assertEqual(loaded.as_dict()["versions"]["camera_service"], "fixture")

    def test_cli_runs_checkerboard_adapter_and_records_each_view_hash(self):
        raw = calibration_fixture()
        result = CameraCalibrationResult(
            intrinsics=CameraIntrinsics.from_dict(raw["intrinsics"]),
            rms_reprojection_error_px=raw["rms_reprojection_error_px"],
            view_count=raw["view_count"],
            pattern_columns=raw["pattern_columns"],
            pattern_rows=raw["pattern_rows"],
            square_size_mm=raw["square_size_mm"],
        )
        images = []
        for index in range(3):
            path = self.temp / ("checker-%d.jpg" % index)
            path.write_bytes(("checker-view-%d" % index).encode("ascii"))
            images.append(path)
        calibration_output = self.temp / "camera-intrinsics.json"
        bundle_output = self.temp / "calibration-bundle.json"
        arguments = []
        for image in images:
            arguments.extend(["--checkerboard-image", str(image)])
        arguments.extend(
            [
                "--checkerboard-columns",
                "9",
                "--checkerboard-rows",
                "6",
                "--checkerboard-square-mm",
                "20",
                "--calibration-output",
                str(calibration_output),
                "--generated-at",
                GENERATED_AT,
                "--output",
                str(bundle_output),
            ]
        )
        with mock.patch.object(
            camera_ring_bringup,
            "calibrate_camera_from_checkerboards",
            return_value=result,
        ) as calibrate, redirect_stdout(io.StringIO()):
            code = camera_ring_bringup.main(arguments)
        self.assertEqual(code, 2)
        calibrate.assert_called_once()
        call = calibrate.call_args
        self.assertEqual(call.args[0], images)
        self.assertEqual(call.kwargs["pattern_columns"], 9)
        self.assertEqual(call.kwargs["pattern_rows"], 6)
        self.assertEqual(call.kwargs["square_size_mm"], 20.0)
        saved_calibration = json.loads(calibration_output.read_text(encoding="utf-8"))
        self.assertEqual(saved_calibration, result.as_dict())
        bundle = InstallationBundle.from_dict(
            json.loads(bundle_output.read_text(encoding="utf-8"))
        )
        self.assertEqual(bundle.steps[3]["status"], "pass")
        kinds = [item["kind"] for item in bundle.as_dict()["evidence"]]
        self.assertEqual(kinds.count("checkerboard_image"), 3)

    @unittest.skipUnless(HAS_OPENCV, "optional OpenCV decoder unavailable")
    def test_optional_opencv_ring_preview_decodes_complete_set(self):
        preview = (
            ROOT
            / "camera-inspection"
            / "fiducial-ring"
            / "fiducial-ring-preview.png"
        )
        decoded = decode_ring_image(preview)
        self.assertEqual(decoded.status, "decoded")
        self.assertEqual(len(decoded.detected_tag_ids), 20)
        self.assertEqual(decoded.missing_tag_ids, ())
        self.assertGreater(decoded.minimum_quality, 0.5)
        bundle = build_installation_bundle(
            generated_at=GENERATED_AT,
            ring_decode=decoded,
            ring_observations=ring_observations_fixture(),
        )
        self.assertEqual(bundle.steps[4]["status"], "pass")


if __name__ == "__main__":
    unittest.main()
