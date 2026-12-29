"""Checks for the generated 18.196236-inch-OD fiducial-ring prototype."""

from __future__ import annotations

import hashlib
import importlib.util
import json
import math
from pathlib import Path
import sys
import unittest
from xml.etree import ElementTree
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "tools" / "cad" / "generate_fiducial_ring.py"
GEN_DIR = ROOT / "camera-inspection" / "fiducial-ring"
STEM = "fiducial-ring-18in-outer-1in"
HAS_CAD_DEPS = all(
    importlib.util.find_spec(name)
    for name in ("cadquery", "cv2", "numpy", "PIL")
)


def load_generator():
    spec = importlib.util.spec_from_file_location("generate_fiducial_ring", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


@unittest.skipUnless(HAS_CAD_DEPS, "optional CAD/OpenCV generator dependencies absent")
class FiducialRingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.generator = load_generator()

    def test_preview_decodes_all_twenty_unique_tag36h11_ids(self):
        import cv2

        image = cv2.imread(str(GEN_DIR / "fiducial-ring-preview.png"))
        self.assertIsNotNone(image)
        dictionary = cv2.aruco.getPredefinedDictionary(
            cv2.aruco.DICT_APRILTAG_36h11
        )
        parameters = cv2.aruco.DetectorParameters()
        parameters.cornerRefinementMethod = cv2.aruco.CORNER_REFINE_SUBPIX
        _corners, ids, _rejected = cv2.aruco.ArucoDetector(
            dictionary, parameters
        ).detectMarkers(cv2.cvtColor(image, cv2.COLOR_BGR2GRAY))
        self.assertIsNotNone(ids)
        self.assertEqual(sorted(ids.ravel().tolist()), list(range(20)))

    def test_geometry_stays_inside_annulus_with_fixed_tag_orbit(self):
        masks = self.generator.build_marker_masks()
        self.assertEqual(len(masks), 20)
        self.assertEqual(len({tuple(mask.ravel()) for mask in masks}), 20)
        solids, geometry = self.generator.make_white_relief(masks)
        self.assertGreater(len(solids), 40)
        self.assertTrue(all(solid.isValid() for solid in solids))
        self.assertGreaterEqual(geometry["inner_radial_clearance_mm"], 5.0)
        self.assertGreaterEqual(geometry["outer_radial_clearance_mm"], 5.0)
        self.assertLess(
            geometry["maximum_white_radius_mm"],
            self.generator.RING_OUTER_RADIUS_MM,
        )
        self.assertGreater(
            geometry["minimum_white_radius_mm"],
            self.generator.RING_INNER_RADIUS_MM,
        )
        self.assertAlmostEqual(
            self.generator.RING_OUTER_DIAMETER_MM,
            462.1843944,
            places=7,
        )
        self.assertAlmostEqual(
            self.generator.RING_INNER_DIAMETER_MM,
            406.4,
            places=7,
        )
        self.assertAlmostEqual(
            self.generator.TAG_CENTER_RADIUS_MM,
            215.9,
            places=7,
        )

        base_volume = self.generator.make_base_ring().val().Volume()
        expected_base = (
            math.pi
            * (
                self.generator.RING_OUTER_RADIUS_MM**2
                - self.generator.RING_INNER_RADIUS_MM**2
            )
            * self.generator.BASE_THICKNESS_MM
            - math.pi
            * self.generator.MAGNET_HOLE_RADIUS_MM**2
            * self.generator.BASE_THICKNESS_MM
        )
        self.assertAlmostEqual(base_volume, expected_base, places=3)
        expected_white = (
            sum(int(mask.sum()) for mask in masks)
            * self.generator.TAG_MODULE_MM**2
            * self.generator.WHITE_RELIEF_MM
        )
        self.assertAlmostEqual(
            sum(solid.Volume() for solid in solids),
            expected_white,
            delta=expected_white * 0.01,
        )

    def test_step_3mf_and_layout_are_internally_consistent(self):
        step_path = GEN_DIR / f"{STEM}.step"
        mf_path = GEN_DIR / f"{STEM}.3mf"
        first_layer_path = GEN_DIR / f"{STEM}-first-layer-inlay.3mf"
        preview_path = GEN_DIR / "fiducial-ring-preview.png"
        layout = json.loads(
            (GEN_DIR / "fiducial-ring-layout.json").read_text(encoding="utf-8")
        )

        self.assertEqual(
            layout["schema"], "xytheta-fiducial-ring-layout-v1"
        )
        self.assertEqual(
            layout["status"], "prototype-printable-optically-unqualified"
        )
        self.assertEqual(layout["ring"]["outer_diameter_in"], 18.196236)
        self.assertAlmostEqual(
            layout["ring"]["outer_diameter_mm"],
            462.1843944,
            places=7,
        )
        self.assertEqual(layout["ring"]["inner_diameter_in"], 16.0)
        self.assertEqual(layout["ring"]["inner_diameter_mm"], 406.4)
        self.assertAlmostEqual(
            layout["ring"]["outer_radius_mm"],
            231.0921972,
            places=7,
        )
        self.assertAlmostEqual(
            layout["ring"]["radial_width_mm"],
            27.8921972,
            places=7,
        )
        self.assertEqual(layout["ring"]["swap_z_mm"], 1.2)
        self.assertEqual(layout["fiducials"]["count"], 20)
        self.assertEqual(
            layout["fiducials"]["family"], "AprilTag tag36h11"
        )
        magnet = layout["magnet_index"]
        self.assertAlmostEqual(magnet["center_radius_mm"], 223.675804)
        self.assertAlmostEqual(
            magnet["hole_diameter_mm"],
            6.0 + 0.005 * 25.4,
            places=12,
        )
        self.assertTrue(magnet["through_hole"])
        self.assertEqual(magnet["tolerance_basis"], "diametral")
        self.assertAlmostEqual(
            magnet["outer_ring_clearance_mm"],
            4.3528932,
            places=7,
        )
        self.assertAlmostEqual(
            layout["fiducials"]["center_radius_mm"],
            215.9,
            places=7,
        )
        self.assertAlmostEqual(
            layout["fiducials"]["angle_pitch_deg"],
            18.0,
            places=12,
        )
        self.assertAlmostEqual(
            layout["fiducials"]["tags"][0]["angle_deg"],
            9.0,
            places=12,
        )
        self.assertAlmostEqual(
            layout["fiducials"]["tags"][-1]["angle_deg"],
            351.0,
            places=12,
        )
        self.assertEqual(
            layout["fiducials"]["magnet_centered_between_ids"],
            ["B19", "B00"],
        )

        for name in (
            step_path.name,
            mf_path.name,
            first_layer_path.name,
            preview_path.name,
        ):
            digest = hashlib.sha256((GEN_DIR / name).read_bytes()).hexdigest()
            self.assertEqual(layout["artifacts"][name], digest)

        with ZipFile(mf_path) as archive:
            self.assertIsNone(archive.testzip())
            model = ElementTree.fromstring(archive.read("3D/3dmodel.model"))
        namespace = {"core": "http://schemas.microsoft.com/3dmanufacturing/core/2015/02"}
        bases = model.findall(".//core:base", namespace)
        self.assertEqual(
            [base.attrib["name"] for base in bases],
            ["Black background then white relief after one swap"],
        )
        self.assertEqual(len(model.findall(".//core:mesh", namespace)), 1)
        self.assertEqual(len(model.findall(".//core:item", namespace)), 1)

        with ZipFile(first_layer_path) as archive:
            self.assertIsNone(archive.testzip())
            first_model = ElementTree.fromstring(
                archive.read("3D/3dmodel.model")
            )
        first_bases = first_model.findall(".//core:base", namespace)
        self.assertEqual(
            [base.attrib["name"] for base in first_bases],
            ["White fiducial inlay", "Black embedded body"],
        )
        self.assertEqual(
            len(first_model.findall(".//core:mesh", namespace)), 2
        )
        inlay = layout["print_variants"]["first_layer_inlay"]
        self.assertTrue(inlay["pre_flipped"])
        self.assertEqual(
            inlay["co_planar_first_layer_z_mm"],
            [0.0, 0.2],
        )
        self.assertTrue(inlay["first_layer_is_complementary_black_and_white"])
        self.assertEqual(inlay["overhang_relief_mm"], 0.0)
        self.assertAlmostEqual(
            layout["geometry_check"]["inlay_black_volume_mm3"]
            + layout["geometry_check"]["inlay_white_volume_mm3"],
            layout["geometry_check"]["inlay_full_ring_volume_mm3"],
            places=6,
        )

        step_text = step_path.read_text(encoding="utf-8", errors="replace")
        self.assertIn("ISO-10303-21", step_text)
        self.assertIn("black_background", step_text)
        self.assertIn("white_fiducial_relief", step_text)
        self.assertIn("SI_UNIT(.MILLI.,.METRE.)", step_text)
        self.assertIn("COLOUR_RGB", step_text)
        self.assertIn("MANIFOLD_SOLID_BREP", step_text)


if __name__ == "__main__":
    unittest.main()
