#!/usr/bin/env python3
"""Rotate every white marking in the original dense integrated-bed release.

The bed and its index-magnet geometry remain fixed.  All white solids are
rotated CCW by 16.730839 degrees in the final face-down 3MF print view, then
complementary black cavities are cut at the rotated positions.  Because the
pre-flipped print transform reverses Y, the equivalent original face-up CAD
rotation is clockwise.  The familiar print transform is applied only after
that construction.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

import cadquery as cq


TOOLS_CAD_DIR = Path(__file__).resolve().parent
if str(TOOLS_CAD_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_CAD_DIR))

import generate_integrated_bed as generator  # noqa: E402


ROTATION_CCW_DEG = 16.730839
BASE_RELEASE_COMMIT = "b208072e"
BASE_RELEASE_SHA256 = (
    "67d48df3b9acf803c7848436ddf0442514bf836031d7e4e52c27cf04d5d9e1d5"
)
STEM = "plotter-bed-apriltag-two-color-first-face-down-ccw16.730839"
MF_PATH = generator.GEN_DIR / f"{STEM}.3mf"
LAYOUT_PATH = generator.GEN_DIR / f"{STEM}-layout.json"
ORIGINAL_ARCHIVE = (
    generator.GEN_DIR
    / "plotter-bed-apriltag-two-color-first-face-down.3mf"
)


def generate(
    output_3mf: Path = MF_PATH,
    output_layout: Path = LAYOUT_PATH,
    bed_brep: Path | None = None,
) -> dict:
    if generator.sha256_file(ORIGINAL_ARCHIVE) != BASE_RELEASE_SHA256:
        raise ValueError("owner-selected original archive hash changed")

    bed = generator.load_bed(generator.SOURCE_STEP, bed_brep)
    bed_info = generator.inspect_bed(bed)
    white_solids, guide_details = generator.make_white_inlay(bed_info)
    axis = cq.Vector(0.0, 0.0, 1.0)
    origin = cq.Vector(0.0, 0.0, 0.0)
    rotated_white = [
        # R_x(180) reverses Y, so a print-view CCW rotation corresponds to a
        # face-up clockwise rotation before the pre-flip transform.
        solid.rotate(origin, axis, -ROTATION_CCW_DEG).clean()
        for solid in white_solids
    ]
    if not all(solid.isValid() for solid in rotated_white):
        raise ValueError("rotated white inlay contains an invalid solid")

    white_compound = cq.Compound.makeCompound(rotated_white)
    black_body = generator.make_black_body(bed, rotated_white)
    bed_volume = bed.Volume()
    white_volume = white_compound.Volume()
    black_volume = black_body.Volume()
    volume_delta = black_volume + white_volume - bed_volume
    if abs(volume_delta) > 1e-3:
        raise ValueError(f"rotated inlay volume closure failed: {volume_delta}")

    white_vertices, white_triangles = generator.tessellate_and_weld(
        white_compound, 0.02, 0.1
    )
    black_vertices, black_triangles = generator.tessellate_and_weld(
        black_body, 0.02, 0.1
    )
    white_vertices = generator.rot_x_180_to_build_plate(
        white_vertices, bed_info["z_max_mm"]
    )
    black_vertices = generator.rot_x_180_to_build_plate(
        black_vertices, bed_info["z_max_mm"]
    )
    white_report = generator.mesh_report(white_vertices, white_triangles)
    black_report = generator.mesh_report(black_vertices, black_triangles)
    white_report["brep_volume_mm3"] = white_volume
    black_report["brep_volume_mm3"] = black_volume

    generator.write_two_color_3mf(
        output_3mf,
        (white_vertices, white_triangles),
        (black_vertices, black_triangles),
        bed_info,
    )
    layout = {
        "schema": "xytheta-integrated-bed-inlay-rotation-variant-v1",
        "status": "owner-requested-prototype-generated-unprinted",
        "units": "mm",
        "base_release": {
            "commit": BASE_RELEASE_COMMIT,
            "archive_file": ORIGINAL_ARCHIVE.name,
            "archive_sha256": BASE_RELEASE_SHA256,
        },
        "rotation": {
            "white_markings_print_view_rotation_deg_ccw": ROTATION_CCW_DEG,
            "direction_in_delivered_3mf": "counter-clockwise about print +Z",
            "equivalent_original_face_up_cad_rotation_deg": -ROTATION_CCW_DEG,
            "reason": "pre-flipped transform reverses Y; rotations reverse sign",
            "axis": "Z through bed origin",
            "includes": [
                "all white AprilTag cells and quiet zones",
                "white 15-inch paper circle annulus",
                "white portrait and landscape paper-box strokes",
            ],
            "bed_and_index_magnet_geometry_fixed": True,
        },
        "geometry": {
            "bed_volume_mm3": bed_volume,
            "white_volume_mm3": white_volume,
            "black_volume_mm3": black_volume,
            "black_plus_white_minus_bed_mm3": volume_delta,
            "original_bed": bed_info,
            "guides": guide_details,
            "white_solid_count": len(rotated_white),
            "black_solid_count": 1,
            "expected_tag_centers_in_delivered_print_view": {
                f"B{index:02d}": round(
                    (ROTATION_CCW_DEG - 9.0 - index * 18.0) % 360.0,
                    6,
                )
                for index in range(20)
            },
            "expected_index_magnet_gap": {
                "between_print_order_last_first": ["B01", "B00"],
                "last_angle_deg": 349.730839,
                "first_angle_deg": 7.730839,
                "wrap_angular_gap_deg": 18.0,
                "magnet_reference_angle_deg": 0.0,
                "magnet_is_between_last_and_first": True,
            },
        },
        "print_orientation": {
            "pre_flipped_for_build_plate": True,
            "transform": "(x, y, z) -> (x, -y, original_top_z - z)",
            "white_z_range_mm": [0.0, 0.2],
            "black_z_range_mm": [0.0, bed_info["overall_thickness_mm"]],
            "post_print": "turn finished bed over so embedded markings face up",
        },
        "mesh": {
            "linear_deflection_mm": 0.02,
            "angular_deflection_rad": 0.1,
            "white": white_report,
            "black": black_report,
            "total_facets": len(white_triangles) + len(black_triangles),
        },
        "qualification": {
            "exact_brep_and_volume_checks": "passed",
            "closed_manifold_mesh_checks": "passed",
            "physical_print": "pending",
        },
        "artifacts": {output_3mf.name: generator.sha256_file(output_3mf)},
    }
    output_layout.write_text(
        json.dumps(layout, indent=2, sort_keys=True) + "\n", encoding="utf-8"
    )
    return layout


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--bed-brep", type=Path)
    parser.add_argument("--output-3mf", type=Path, default=MF_PATH)
    parser.add_argument("--output-layout", type=Path, default=LAYOUT_PATH)
    args = parser.parse_args()
    layout = generate(args.output_3mf, args.output_layout, args.bed_brep)
    print(
        f"Generated {args.output_3mf}: rotation +{ROTATION_CCW_DEG:.6f} deg "
        f"CCW, {layout['mesh']['total_facets']} facets"
    )
    print(json.dumps(layout["artifacts"], indent=2, sort_keys=True))


if __name__ == "__main__":
    main()
