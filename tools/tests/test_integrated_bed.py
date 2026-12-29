"""Checks for the two-color AprilTag inlay integrated into the Onshape bed."""

from __future__ import annotations

import hashlib
import importlib.util
import json
import math
from pathlib import Path
import struct
import unittest
from xml.etree import ElementTree
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[2]
GEN_DIR = ROOT / "camera-inspection" / "fiducial-ring" / "integrated-bed"
STEM = "plotter-bed-apriltag-two-color"
HAS_DXF_DEPS = all(
    importlib.util.find_spec(name) for name in ("ezdxf", "shapely")
)


class IntegratedBedTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.layout = json.loads(
            (GEN_DIR / f"{STEM}-layout.json").read_text(encoding="utf-8")
        )

    def test_layout_preserves_bed_magnet_and_thickness(self):
        layout = self.layout
        self.assertEqual(layout["schema"], "xytheta-integrated-bed-inlay-v1")
        self.assertEqual(
            layout["status"], "two-material-prototype-generated-unprinted"
        )

        source = layout["source"]
        source_path = GEN_DIR / source["snapshot_file"]
        self.assertEqual(
            hashlib.sha256(source_path.read_bytes()).hexdigest(),
            source["snapshot_sha256"],
        )
        self.assertEqual(source["element_name"], "Part Studio 2")
        self.assertEqual(source["solid_count"], 1)

        bed = layout["original_bed"]
        self.assertAlmostEqual(bed["diameter_mm"], 462.184405138, places=9)
        self.assertAlmostEqual(bed["z_min_mm"], -7.5, places=9)
        self.assertAlmostEqual(bed["z_max_mm"], 7.77, places=9)
        self.assertAlmostEqual(bed["overall_thickness_mm"], 15.27, places=9)
        self.assertTrue(bed["top_planar_face_is_full_unbroken_disc"])
        self.assertEqual(bed["top_face_wire_count"], 1)
        self.assertTrue(bed["magnet_geometry_preserved"])
        self.assertFalse(bed["magnet_knockout_added"])

        inlay = layout["inlay"]
        self.assertEqual(inlay["depth_mm"], 0.2)
        self.assertEqual(inlay["original_face_z_range_mm"], [7.57, 7.77])
        self.assertEqual(inlay["material_added_above_original_top_face_mm"], 0.0)
        self.assertEqual(
            inlay["finished_overall_thickness_mm"],
            inlay["original_overall_thickness_mm"],
        )
        self.assertEqual(inlay["overall_thickness_increase_mm"], 0.0)
        self.assertEqual(inlay["white_solid_count"], 60)
        self.assertEqual(inlay["black_solid_count"], 1)
        self.assertLess(
            abs(inlay["black_plus_white_minus_original_volume_mm3"]),
            1e-3,
        )

    def test_guides_match_approved_dimensions_and_strokes(self):
        guides = self.layout["guides"]
        fiducials = self.layout["fiducials"]
        self.assertEqual(guides["stroke_mm"], 1.5)
        self.assertEqual(guides["stroke_mm"], fiducials["module_mm"])
        self.assertAlmostEqual(guides["circle_diameter_mm"], 381.0, places=9)
        self.assertAlmostEqual(guides["circle_centerline_radius_mm"], 190.5)
        self.assertAlmostEqual(guides["circle_inner_radius_mm"], 189.75)
        self.assertAlmostEqual(guides["circle_outer_radius_mm"], 191.25)
        self.assertAlmostEqual(guides["portrait_width_mm"], 215.9)
        self.assertAlmostEqual(guides["portrait_height_mm"], 279.4)
        self.assertAlmostEqual(guides["landscape_width_mm"], 279.4)
        self.assertAlmostEqual(guides["landscape_height_mm"], 215.9)
        self.assertEqual(guides["tag_component_count"], 58)
        self.assertEqual(guides["circle_component_count"], 1)
        self.assertEqual(guides["paper_box_network_component_count"], 1)
        self.assertEqual(guides["total_white_component_count"], 60)

        self.assertEqual(fiducials["count"], 20)
        self.assertEqual(fiducials["ids"][0], "B00")
        self.assertEqual(fiducials["ids"][-1], "B19")
        self.assertEqual(fiducials["center_radius_mm"], 215.9)
        self.assertEqual(fiducials["angle_pitch_deg"], 18.0)
        self.assertEqual(fiducials["angle_offset_deg"], 9.0)

    def test_mesh_is_closed_preflipped_and_manifold(self):
        mesh = self.layout["mesh"]
        orientation = self.layout["print_orientation"]
        self.assertTrue(orientation["pre_flipped_for_build_plate"])
        self.assertTrue(orientation["original_top_face_on_build_plate"])
        self.assertEqual(orientation["white_z_range_mm"], [0.0, 0.2])
        self.assertEqual(orientation["black_z_range_mm"], [0.0, 15.27])
        self.assertEqual(orientation["finished_print_z_range_mm"], [0.0, 15.27])

        relative_volume_tolerance = {
            "white": 0.001,
            "black_core": 0.003,
            "rim_overlays": 0.001,
            "black": 0.006,
        }
        for color in ("white", "black_core", "rim_overlays", "black"):
            report = mesh[color]
            self.assertTrue(report["is_closed_manifold"])
            self.assertEqual(report["boundary_edges"], 0)
            self.assertEqual(report["nonmanifold_edges"], 0)
            self.assertEqual(report["winding_conflicts"], 0)
            self.assertEqual(report["degenerate_triangles"], 0)
            self.assertGreater(report["triangles"], 0)
            self.assertLess(
                abs(report["signed_volume_mm3"] - report["brep_volume_mm3"])
                / report["brep_volume_mm3"],
                relative_volume_tolerance[color],
            )

        self.assertEqual(mesh["linear_deflection_mm"], 0.05)
        self.assertEqual(mesh["angular_deflection_rad"], 0.8)
        self.assertEqual(mesh["white_linear_deflection_mm"], 0.02)
        self.assertEqual(mesh["white_angular_deflection_rad"], 0.1)
        self.assertEqual(mesh["rim_linear_deflection_mm"], 0.02)
        self.assertEqual(mesh["rim_angular_deflection_rad"], 0.05)
        self.assertEqual(mesh["rim_inner_margin_mm"], 0.5)
        self.assertEqual(
            mesh["rim_original_z_ranges_mm"],
            [[-7.5, -5.5], [4.5, 7.77]],
        )
        self.assertEqual(mesh["white"]["triangles"], 4304)
        self.assertEqual(mesh["black_core"]["triangles"], 79992)
        self.assertEqual(mesh["rim_overlays"]["triangles"], 4032)
        self.assertEqual(mesh["black"]["triangles"], 85186)
        self.assertEqual(mesh["black"]["fused_mesh_connected_components"], 1)
        self.assertTrue(
            mesh["black"]["overlap_shells_removed_by_boolean_union"]
        )
        self.assertEqual(self.layout["qualification"]["orca_manifold_load"], "passed")
        self.assertEqual(
            self.layout["qualification"]["orca_headless_two_color_slice"],
            "passed",
        )
        self.assertEqual(
            self.layout["qualification"]["exact_brep_and_volume_checks"], "passed"
        )
        self.assertEqual(
            self.layout["qualification"]["closed_manifold_mesh_checks"], "passed"
        )

    def test_paper_circle_is_smooth_and_not_a_polygon(self):
        path = GEN_DIR / f"{STEM}.3mf"
        ns = {"core": "http://schemas.microsoft.com/3dmanufacturing/core/2015/02"}
        with ZipFile(path) as archive:
            model = ElementTree.fromstring(archive.read("3D/3dmodel.model"))
        white = next(
            obj
            for obj in model.findall("./core:resources/core:object", ns)
            if obj.attrib.get("name") == "white_fiducial_and_guide_inlay"
        )
        vertices = [
            (
                float(vertex.attrib["x"]),
                float(vertex.attrib["y"]),
            )
            for vertex in white.findall("core:mesh/core:vertices/core:vertex", ns)
        ]
        guides = self.layout["guides"]
        for radius_key in ("circle_inner_radius_mm", "circle_outer_radius_mm"):
            radius = guides[radius_key]
            angles = sorted(
                {
                    round(math.degrees(math.atan2(y, x)) % 360.0, 4)
                    for x, y in vertices
                    if abs(math.hypot(x, y) - radius) < 0.01
                }
            )
            gaps = [
                (angles[(index + 1) % len(angles)] - angles[index]) % 360.0
                for index in range(len(angles))
            ]
            self.assertGreaterEqual(len(angles), 120)
            self.assertLessEqual(max(gaps), 3.0)
            sag_mm = radius * (1.0 - math.cos(math.radians(max(gaps) / 2.0)))
            self.assertLess(sag_mm, 0.065)

    def test_outer_bed_rim_is_smooth_not_source_coarse_polygon(self):
        path = GEN_DIR / f"{STEM}.3mf"
        ns = {"core": "http://schemas.microsoft.com/3dmanufacturing/core/2015/02"}
        with ZipFile(path) as archive:
            model = ElementTree.fromstring(archive.read("3D/3dmodel.model"))
        black = next(
            obj
            for obj in model.findall("./core:resources/core:object", ns)
            if obj.attrib.get("name") == "black_bed_body_with_flush_cavities"
        )
        vertices = [
            (
                float(vertex.attrib["x"]),
                float(vertex.attrib["y"]),
                float(vertex.attrib["z"]),
            )
            for vertex in black.findall(
                "core:mesh/core:vertices/core:vertex", ns
            )
        ]
        source_radius = self.layout["original_bed"]["radius_mm"]
        radii = [
            math.hypot(x, y)
            for x, y, z in vertices
            if abs(math.hypot(x, y) - source_radius) < 0.01
            and (z <= 3.28 or z >= 13.26)
        ]
        angles = sorted(
            {
                round(math.degrees(math.atan2(y, x)) % 360.0, 4)
                for x, y, z in vertices
                if abs(math.hypot(x, y) - source_radius) < 0.01
                and (z <= 3.28 or z >= 13.26)
            }
        )
        gaps = [
            (angles[(index + 1) % len(angles)] - angles[index]) % 360.0
            for index in range(len(angles))
        ]
        sag_mm = source_radius * (
            1.0 - math.cos(math.radians(max(gaps) / 2.0))
        )
        self.assertGreaterEqual(len(angles), 250)
        self.assertLessEqual(max(gaps), 1.5)
        self.assertLess(sag_mm, 0.02)
        self.assertLess(max(radii) - source_radius, 0.001)
        self.assertLess(source_radius - min(radii), 0.01)

    def test_3mf_contains_grouped_white_and_black_meshes(self):
        path = GEN_DIR / f"{STEM}.3mf"
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        self.assertEqual(
            self.layout["artifacts"][path.name],
            digest,
        )

        with ZipFile(path) as archive:
            self.assertIsNone(archive.testzip())
            self.assertIn("Metadata/README.txt", archive.namelist())
            readme = archive.read("Metadata/README.txt").decode("utf-8")
            model = ElementTree.fromstring(archive.read("3D/3dmodel.model"))

        self.assertIn("No geometry is added", readme)
        self.assertIn("no magnet knockout", readme.lower())
        readme_lower = readme.lower()
        self.assertIn("all white layer-1 paths occur before any black", readme_lower)

        ns = {"core": "http://schemas.microsoft.com/3dmanufacturing/core/2015/02"}
        bases = model.findall(".//core:base", ns)
        self.assertEqual(
            [base.attrib["name"] for base in bases],
            [
                "White fiducial and paper-guide inlay",
                "Black plotter bed body",
            ],
        )
        self.assertEqual(
            [base.attrib["displaycolor"] for base in bases],
            ["#F5F5F5FF", "#141414FF"],
        )

        meshes = model.findall(".//core:mesh", ns)
        objects = model.findall("./core:resources/core:object", ns)
        components = model.findall(".//core:component", ns)
        items = model.findall("./core:build/core:item", ns)
        self.assertEqual(len(meshes), 2)
        self.assertEqual(len(objects), 3)
        self.assertEqual(len(components), 2)
        self.assertEqual(len(items), 1)
        self.assertEqual(items[0].attrib["objectid"], "4")

        vertex_counts = [len(mesh.find("core:vertices", ns)) for mesh in meshes]
        triangle_counts = [len(mesh.find("core:triangles", ns)) for mesh in meshes]
        self.assertEqual(
            vertex_counts,
            [
                self.layout["mesh"]["white"]["vertices"],
                self.layout["mesh"]["black"]["vertices"],
            ],
        )
        self.assertEqual(
            triangle_counts,
            [
                self.layout["mesh"]["white"]["triangles"],
                self.layout["mesh"]["black"]["triangles"],
            ],
        )
        by_id = {obj.attrib["id"]: obj for obj in objects}
        self.assertEqual(by_id["4"].attrib["type"], "model")
        self.assertEqual(
            [obj.attrib["name"] for obj in objects if obj.attrib["id"] in {"2", "3"}],
            [
                "white_fiducial_and_guide_inlay",
                "black_bed_body_with_flush_cavities",
            ],
        )

    def test_approved_face_preview_is_present(self):
        path = GEN_DIR / "integrated-bed-face-preview.png"
        with path.open("rb") as stream:
            header = stream.read(24)
        self.assertEqual(header[:8], b"\x89PNG\r\n\x1a\n")
        width, height = struct.unpack(">II", header[16:24])
        self.assertEqual((width, height), (2400, 2250))

    def test_owner_selected_first_face_down_3mf_is_recovered_exactly(self):
        path = (
            GEN_DIR / "plotter-bed-apriltag-two-color-first-face-down.3mf"
        )
        self.assertEqual(path.stat().st_size, 4281267)
        self.assertEqual(
            hashlib.sha256(path.read_bytes()).hexdigest(),
            "67d48df3b9acf803c7848436ddf0442514bf836031d7e4e52c27cf04d5d9e1d5",
        )
        with ZipFile(path) as archive:
            self.assertIsNone(archive.testzip())
            self.assertIn("3D/3dmodel.model", archive.namelist())

    def test_first_release_rotated_ccw_places_magnet_between_last_and_first(self):
        stem = (
            "plotter-bed-apriltag-two-color-first-face-down-ccw16.730839"
        )
        model = GEN_DIR / f"{stem}.3mf"
        layout = json.loads(
            (GEN_DIR / f"{stem}-layout.json").read_text(encoding="utf-8")
        )
        self.assertEqual(model.stat().st_size, 4289655)
        self.assertEqual(
            hashlib.sha256(model.read_bytes()).hexdigest(),
            "f2e358da7510a9947cde3b37ad199a17dabbf1d80bc37e81d5f18cd095407c74",
        )
        self.assertEqual(
            layout["rotation"]["white_markings_print_view_rotation_deg_ccw"],
            16.730839,
        )
        self.assertEqual(
            layout["rotation"]["equivalent_original_face_up_cad_rotation_deg"],
            -16.730839,
        )
        centers = layout["geometry"][
            "expected_tag_centers_in_delivered_print_view"
        ]
        self.assertEqual(centers["B00"], 7.730839)
        self.assertEqual(centers["B01"], 349.730839)
        self.assertEqual(centers["B19"], 25.730839)
        self.assertEqual(
            sorted(centers, key=lambda tag_id: centers[tag_id])[0], "B00"
        )
        self.assertEqual(
            sorted(centers, key=lambda tag_id: centers[tag_id])[-1], "B01"
        )
        gap = layout["geometry"]["expected_index_magnet_gap"]
        self.assertEqual(gap["between_print_order_last_first"], ["B01", "B00"])
        self.assertTrue(gap["magnet_is_between_last_and_first"])
        self.assertEqual(layout["mesh"]["white"]["triangles"], 4304)
        self.assertEqual(layout["mesh"]["black"]["triangles"], 365242)
        self.assertEqual(layout["mesh"]["total_facets"], 369546)
        self.assertLess(
            abs(layout["geometry"]["black_plus_white_minus_bed_mm3"]),
            1e-3,
        )

    @unittest.skipUnless(HAS_DXF_DEPS, "optional DXF dependencies absent")
    def test_dxf_interchange_has_clean_mm_layers_and_exact_circles(self):
        import ezdxf

        path = GEN_DIR / "plotter-bed-apriltag-guides-white-inlay.dxf"
        doc = ezdxf.readfile(path)
        audit = doc.audit()
        self.assertEqual(len(audit.errors), 0)
        self.assertEqual(len(audit.fixes), 0)
        self.assertEqual(doc.dxfversion, "AC1009")

        entities = list(doc.modelspace())
        entity_types = {entity.dxftype() for entity in entities}
        self.assertEqual(entity_types, {"LINE", "CIRCLE"})
        self.assertEqual(
            sum(entity.dxftype() == "LINE" for entity in entities), 2408
        )
        self.assertEqual(
            sum(entity.dxftype() == "CIRCLE" for entity in entities), 4
        )
        boundaries = [
            entity
            for entity in entities
            if entity.dxf.layer == "WHITE_BOUNDARIES"
        ]
        self.assertEqual(len(boundaries), 2322)
        self.assertEqual(
            sum(entity.dxftype() == "LINE" for entity in boundaries), 2320
        )
        self.assertEqual(
            sum(entity.dxftype() == "CIRCLE" for entity in boundaries), 2
        )

        circles = sorted(
            (entity.dxf.layer, entity.dxf.radius)
            for entity in entities
            if entity.dxftype() == "CIRCLE"
        )
        self.assertEqual(len(circles), 4)
        self.assertEqual(
            [layer for layer, _radius in circles],
            [
                "BED_OUTER_REFERENCE",
                "CENTERLINE_CIRCLE",
                "WHITE_BOUNDARIES",
                "WHITE_BOUNDARIES",
            ],
        )
        self.assertAlmostEqual(circles[0][1], 231.092202569)
        self.assertAlmostEqual(circles[1][1], 190.5)
        self.assertAlmostEqual(circles[2][1], 189.75)
        self.assertAlmostEqual(circles[3][1], 191.25)

        footprints = [
            entity
            for entity in entities
            if entity.dxf.layer == "TAG_FOOTPRINT_REFERENCE"
        ]
        self.assertEqual(len(footprints), 80)
        self.assertTrue(all(entity.dxftype() == "LINE" for entity in footprints))
        paper_centerlines = [
            entity
            for entity in entities
            if entity.dxf.layer
            in {"CENTERLINE_PORTRAIT", "CENTERLINE_LANDSCAPE"}
        ]
        self.assertEqual(len(paper_centerlines), 8)
        self.assertTrue(all(entity.dxftype() == "LINE" for entity in paper_centerlines))

    def test_source_comparison_preserves_teeth_roundness_and_scale(self):
        report_path = (
            GEN_DIR / "plotter-bed-apriltag-two-color-comparison.json"
        )
        report = json.loads(report_path.read_text(encoding="utf-8"))
        self.assertEqual(
            report["schema"], "xytheta-integrated-bed-mesh-comparison-v1"
        )
        self.assertTrue(report["source"]["valid"])
        self.assertEqual(report["source"]["solid_count"], 1)
        self.assertAlmostEqual(
            report["source"]["diameter_mm"], 462.184405138, places=9
        )

        teeth = report["drive_teeth"]
        self.assertTrue(teeth["tooth_count_preserved"])
        self.assertEqual(teeth["source_profile"]["tooth_count_from_harmonic"], 720)
        self.assertEqual(teeth["mesh_profile"]["tooth_count_from_harmonic"], 720)
        self.assertEqual(teeth["source_profile"]["tooth_pitch_deg"], 0.5)
        self.assertLess(teeth["radial_profile_error_rms_mm"], 0.01)
        self.assertLess(teeth["radial_profile_error_max_mm"], 0.08)

        roundness = report["outer_rim_roundness"]
        self.assertGreaterEqual(roundness["outer_boundary_segments"], 250)
        self.assertLess(roundness["angular_pitch_deg"], 1.5)
        self.assertLess(roundness["maximum_chord_sag_mm"], 0.018)
        self.assertLess(roundness["vertex_radius_error_mm"], 1e-5)
        self.assertLess(roundness["diametral_roundness_zone_mm"], 0.036)

        precision = report["precision"]
        self.assertLess(
            abs(precision["exact_brep_black_plus_white_minus_source_mm3"]),
            1e-3,
        )
        self.assertLess(abs(precision["rim_overlay_volume_error_percent"]), 0.02)
        self.assertTrue(
            precision["rim_overlays_confirmed_subsets_of_original_black_body"]
        )


if __name__ == "__main__":
    unittest.main()
