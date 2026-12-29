#!/usr/bin/env python3
"""Compare the delivered integrated-bed mesh with the exact Onshape BRep."""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
from xml.etree import ElementTree
from zipfile import ZipFile

import cadquery as cq
import numpy as np


ROOT = Path(__file__).resolve().parents[2]
GEN_DIR = ROOT / "camera-inspection" / "fiducial-ring" / "integrated-bed"
SOURCE_STEP = GEN_DIR / "onshape-part-studio-2-2026-12-29.step"
MODEL_3MF = GEN_DIR / "plotter-bed-apriltag-two-color.3mf"
LAYOUT_JSON = GEN_DIR / "plotter-bed-apriltag-two-color-layout.json"
OUTPUT_JSON = GEN_DIR / "plotter-bed-apriltag-two-color-comparison.json"
NS = {"core": "http://schemas.microsoft.com/3dmanufacturing/core/2015/02"}


def load_black_mesh():
    with ZipFile(MODEL_3MF) as archive:
        model = ElementTree.fromstring(archive.read("3D/3dmodel.model"))
    obj = next(
        obj
        for obj in model.findall("./core:resources/core:object", NS)
        if obj.attrib.get("name") == "black_bed_body_with_flush_cavities"
    )
    mesh = obj.find("core:mesh", NS)
    vertices = np.asarray(
        [
            [float(v.attrib["x"]), float(v.attrib["y"]), float(v.attrib["z"])]
            for v in mesh.find("core:vertices", NS)
        ],
        dtype=np.float64,
    )
    triangles = np.asarray(
        [
            [int(t.attrib["v1"]), int(t.attrib["v2"]), int(t.attrib["v3"])]
            for t in mesh.find("core:triangles", NS)
        ],
        dtype=np.int32,
    )
    return vertices, triangles


def _outer_radius_profile(points_xy: np.ndarray, bins: int = 7200) -> np.ndarray:
    radii = np.hypot(points_xy[:, 0], points_xy[:, 1])
    keep = radii > 220.0
    points_xy = points_xy[keep]
    radii = radii[keep]
    angles = np.degrees(np.arctan2(points_xy[:, 1], points_xy[:, 0])) % 360.0
    indices = np.floor(angles / (360.0 / bins)).astype(int) % bins
    profile = np.full(bins, np.nan)
    for index, radius in zip(indices, radii):
        if np.isnan(profile[index]) or radius > profile[index]:
            profile[index] = radius
    good = np.where(~np.isnan(profile))[0]
    return np.interp(
        np.arange(bins),
        np.r_[good - bins, good, good + bins],
        np.r_[profile[good], profile[good], profile[good]],
    )


def _section_xy(triangles_3d: np.ndarray, z: float) -> np.ndarray:
    points = []
    for start, end in ((0, 1), (1, 2), (2, 0)):
        z_start = triangles_3d[..., start, 2] - z
        z_end = triangles_3d[..., end, 2] - z
        crosses = z_start * z_end < 0
        fraction = z_start[crosses] / (z_start[crosses] - z_end[crosses])
        points.append(
            triangles_3d[crosses, start, :2]
            + fraction[:, None]
            * (triangles_3d[crosses, end, :2] - triangles_3d[crosses, start, :2])
        )
    return np.vstack(points)


def _harmonics(profile: np.ndarray) -> dict:
    spectrum = np.abs(np.fft.rfft(profile - profile.mean()))
    dominant = int(np.argmax(spectrum[1:1000]) + 1)
    neighbours = range(dominant - 5, dominant + 6)
    strongest_other = max(
        float(spectrum[index])
        for index in range(1, 1000)
        if index not in neighbours
    )
    return {
        "dominant_harmonic": dominant,
        "tooth_count_from_harmonic": dominant,
        "tooth_pitch_deg": 360.0 / dominant,
        "dominant_component": float(spectrum[dominant]),
        "strongest_other_component": strongest_other,
        "dominance_ratio": float(spectrum[dominant] / strongest_other),
    }


def measure(bed_brep: Path | None) -> dict:
    layout = json.loads(LAYOUT_JSON.read_text(encoding="utf-8"))
    if bed_brep and bed_brep.exists():
        bed = cq.Shape.importBrep(str(bed_brep))
    else:
        bed = cq.importers.importStep(str(SOURCE_STEP)).val()
    box = bed.BoundingBox()

    vertices, triangles = load_black_mesh()
    source_radius = box.xlen / 2.0
    vertex_radii = np.hypot(vertices[:, 0], vertices[:, 1])
    outer_mask = (
        (np.abs(vertex_radii - source_radius) < 0.01)
        & ((vertices[:, 2] <= 3.28) | (vertices[:, 2] >= 13.26))
    )
    outer_angles = np.unique(
        np.round(
            np.degrees(np.arctan2(vertices[outer_mask, 1], vertices[outer_mask, 0]))
            % 360.0,
            4,
        )
    )
    gaps = np.diff(np.r_[outer_angles, outer_angles[0] + 360.0])
    max_gap = float(gaps.max())
    chord_sag = source_radius * (1.0 - math.cos(math.radians(max_gap / 2.0)))

    # The drive teeth are extruded through this representative mid-height.
    # Sample the exact BRep section, compare the delivered core mesh, and use
    # the dominant angular harmonic to measure the tooth count.
    print_z = 8.0
    original_z = box.zmax - print_z
    section_plane = cq.Face.makePlane(
        1000.0, 1000.0, (0.0, 0.0, original_z), (0.0, 0.0, 1.0)
    )
    section = bed.intersect(section_plane)
    exact_points = []
    for edge in section.Edges():
        for parameter in np.linspace(0.0, 1.0, 13):
            point = edge.positionAt(float(parameter))
            exact_points.append((point.x, point.y))
    exact_profile = _outer_radius_profile(np.asarray(exact_points))
    mesh_profile = _outer_radius_profile(
        _section_xy(vertices[triangles], print_z)
    )
    errors = []
    for shift in range(-3, 4):
        difference = np.roll(mesh_profile, shift) - exact_profile
        errors.append(
            (
                float(np.sqrt(np.mean(difference**2))),
                float(np.max(np.abs(difference))),
                shift,
            )
        )
    tooth_rms, tooth_max, best_shift = min(errors)
    source_harmonics = _harmonics(exact_profile)
    mesh_harmonics = _harmonics(mesh_profile)

    black = layout["mesh"]["black"]
    rim = layout["mesh"]["rim_overlays"]
    white = layout["mesh"]["white"]
    return {
        "schema": "xytheta-integrated-bed-mesh-comparison-v1",
        "source": {
            "solid_count": len(bed.Solids()),
            "valid": bed.isValid(),
            "face_count": len(bed.Faces()),
            "volume_mm3": bed.Volume(),
            "surface_area_mm2": bed.Area(),
            "x_extent_mm": box.xlen,
            "y_extent_mm": box.ylen,
            "diameter_mm": source_radius * 2.0,
            "radius_mm": source_radius,
            "z_min_mm": box.zmin,
            "z_max_mm": box.zmax,
            "overall_thickness_mm": box.zlen,
        },
        "delivered_mesh": {
            "black_core_faces": layout["mesh"]["black_core"]["triangles"],
            "black_rim_overlay_faces": rim["triangles"],
            "black_fused_final_vertices": black["vertices"],
            "white_inlay_faces": white["triangles"],
            "black_combined_faces": black["triangles"],
            "total_black_white_faces": black["triangles"] + white["triangles"],
            "black_combined_closed_manifold": black["is_closed_manifold"],
            "black_fused_connected_components": black[
                "fused_mesh_connected_components"
            ],
            "black_overlap_shells_removed": black[
                "overlap_shells_removed_by_boolean_union"
            ],
            "white_closed_manifold": white["is_closed_manifold"],
            "finished_thickness_mm": layout["print_orientation"][
                "finished_print_z_range_mm"
            ][1],
            "thickness_error_mm": abs(
                layout["print_orientation"]["finished_print_z_range_mm"][1]
                - box.zlen
            ),
        },
        "outer_rim_roundness": {
            "source_radius_mm": source_radius,
            "mesh_circumscribed_radius_mm": float(
                vertex_radii[outer_mask].max()
            ),
            "vertex_radius_error_mm": float(
                vertex_radii[outer_mask].max() - source_radius
            ),
            "outer_boundary_segments": int(len(outer_angles)),
            "angular_pitch_deg": max_gap,
            "maximum_chord_sag_mm": chord_sag,
            "minimum_zone_radial_roundness_error_mm": chord_sag,
            "diametral_roundness_zone_mm": 2.0 * chord_sag,
            "source_was_16_gon_sag_mm": source_radius
            * (1.0 - math.cos(math.radians(22.5 / 2.0))),
        },
        "drive_teeth": {
            "sample_original_z_mm": original_z,
            "sample_print_z_mm": print_z,
            "angular_profile_bins": 7200,
            "source_outer_radius_min_mm": float(exact_profile.min()),
            "source_outer_radius_max_mm": float(exact_profile.max()),
            "source_radial_tooth_depth_mm": float(
                exact_profile.max() - exact_profile.min()
            ),
            "mesh_outer_radius_min_mm": float(mesh_profile.min()),
            "mesh_outer_radius_max_mm": float(mesh_profile.max()),
            "radial_profile_error_rms_mm": tooth_rms,
            "radial_profile_error_max_mm": tooth_max,
            "best_profile_shift_bins": best_shift,
            "source_profile": source_harmonics,
            "mesh_profile": mesh_harmonics,
            "tooth_count_preserved": (
                source_harmonics["dominant_harmonic"]
                == mesh_harmonics["dominant_harmonic"]
            ),
        },
        "precision": {
            "exact_brep_black_plus_white_minus_source_mm3": layout["inlay"][
                "black_plus_white_minus_original_volume_mm3"
            ],
            "white_mesh_signed_volume_mm3": white["signed_volume_mm3"],
            "white_exact_brep_volume_mm3": white["brep_volume_mm3"],
            "white_volume_error_percent": 100.0
            * (white["signed_volume_mm3"] - white["brep_volume_mm3"])
            / white["brep_volume_mm3"],
            "black_core_mesh_volume_mm3": layout["mesh"]["black_core"][
                "signed_volume_mm3"
            ],
            "black_core_exact_brep_volume_mm3": layout["mesh"]["black_core"][
                "brep_volume_mm3"
            ],
            "black_core_volume_error_percent": 100.0
            * (
                layout["mesh"]["black_core"]["signed_volume_mm3"]
                - layout["mesh"]["black_core"]["brep_volume_mm3"]
            )
            / layout["mesh"]["black_core"]["brep_volume_mm3"],
            "rim_overlay_mesh_volume_mm3": rim["signed_volume_mm3"],
            "rim_overlay_exact_brep_volume_mm3": rim["brep_volume_mm3"],
            "rim_overlay_volume_error_percent": 100.0
            * (rim["signed_volume_mm3"] - rim["brep_volume_mm3"])
            / rim["brep_volume_mm3"],
            "black_fused_mesh_volume_mm3": black["signed_volume_mm3"],
            "black_fused_exact_brep_volume_mm3": black["brep_volume_mm3"],
            "black_fused_volume_error_percent": 100.0
            * (black["signed_volume_mm3"] - black["brep_volume_mm3"])
            / black["brep_volume_mm3"],
            "rim_overlays_confirmed_subsets_of_original_black_body": layout[
                "inlay"
            ]["smooth_rim_overlays_are_subsets_of_black_body"],
        },
    }


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--bed-brep", type=Path)
    parser.add_argument("--output", type=Path, default=OUTPUT_JSON)
    args = parser.parse_args()
    result = measure(args.bed_brep)
    args.output.write_text(
        json.dumps(result, indent=2, sort_keys=True) + "\n", encoding="utf-8"
    )
    print(json.dumps(result, indent=2, sort_keys=True))


if __name__ == "__main__":
    main()
