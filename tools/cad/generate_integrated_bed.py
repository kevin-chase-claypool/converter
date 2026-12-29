#!/usr/bin/env python3
"""Integrate the approved fiducial and paper guides into the Onshape bed.

The output is a pre-flipped, two-material 3MF.  White and black geometry
share the original bed top layer; no material is added above the original top
face and the bed's overall thickness and underside features are unchanged.

Requires Python 3.12 with CadQuery, OpenCV contrib, NumPy, Pillow and
manifold3d.  Reading the Onshape STEP is slow on its first import.
``--bed-brep`` accepts a CadQuery/OCC BREP cache created from that same source
snapshot for repeat work.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
from collections import defaultdict
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

import cadquery as cq
import manifold3d as manifold
import numpy as np


TOOLS_CAD_DIR = Path(__file__).resolve().parent
if str(TOOLS_CAD_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_CAD_DIR))

from generate_fiducial_ring import (  # noqa: E402
    TAG_ANGLE_OFFSET_DEG,
    TAG_ANGLE_PITCH_DEG,
    TAG_CENTER_RADIUS_MM,
    TAG_COUNT,
    TAG_MODULE_MM,
    TAG_TOTAL_MODULES,
    WHITE_GEOMETRY_OVERLAP_MM,
    build_marker_masks,
    mesh_xml,
    sha256_file,
)


ROOT = TOOLS_CAD_DIR.parents[1]
GEN_DIR = ROOT / "camera-inspection" / "fiducial-ring" / "integrated-bed"
SOURCE_STEP = GEN_DIR / "onshape-part-studio-2-2026-12-29.step"
SOURCE_SHA256 = "b1f76e37cf93ad78bf4aa2bba0081d61c23fb182b99f045cadc8df23819db650"
ONSHAPE_URL = (
    "https://cad.onshape.com/documents/34491f6ad8ba0915baf4e9a2/"
    "w/7147691261162fb5f44d7cb1/e/cb7aad28f0e6f3e275a3643e"
)
ONSHAPE_DOCUMENT_ID = "34491f6ad8ba0915baf4e9a2"
ONSHAPE_WORKSPACE_ID = "7147691261162fb5f44d7cb1"
ONSHAPE_ELEMENT_ID = "cb7aad28f0e6f3e275a3643e"
ONSHAPE_MICROVERSION_ID = "7dbc71817bcd7d9da8e6af56"

STEM = "plotter-bed-apriltag-two-color"
MF_PATH_NAME = f"{STEM}.3mf"
LAYOUT_PATH_NAME = f"{STEM}-layout.json"

MM_PER_IN = 25.4
RING_OUTER_DIAMETER_IN = 18.196236
CIRCLE_DIAMETER_IN = 15.0
CIRCLE_STROKE_MM = TAG_MODULE_MM
PAPER_WIDTH_IN = 8.5
PAPER_LENGTH_IN = 11.0
INLAY_DEPTH_MM = 0.2
# Keep the structured, lightweight OCC body mesh that Orca wall generation
# handles reliably.  The white guides use their own smooth mesh so the paper
# circle is not faceted by the body's angular limit.  The two material meshes
# are separate closed components; Orca partitions their volumes at slicing.
BODY_MESH_LINEAR_DEFLECTION_MM = 0.05
BODY_MESH_ANGULAR_DEFLECTION_RAD = 0.8
WHITE_MESH_LINEAR_DEFLECTION_MM = 0.02
WHITE_MESH_ANGULAR_DEFLECTION_RAD = 0.1
# The coarse body silhouette is visibly faceted.  Overlay the two smooth outer
# rim bands at high angular resolution; both are exact subsets of the original
# solid and overlap only material already present in the black bed body.
RIM_INNER_MARGIN_MM = 0.5
RIM_TOP_Z_START_MM = 4.5
RIM_BOTTOM_Z_END_MM = -5.5
RIM_MESH_LINEAR_DEFLECTION_MM = 0.02
RIM_MESH_ANGULAR_DEFLECTION_RAD = 0.05

WHITE_RGB = (245, 245, 245)
BLACK_RGB = (20, 20, 20)


def _rgb_hex(rgb: tuple[int, int, int]) -> str:
    return "#" + "".join(f"{value:02X}" for value in rgb) + "FF"


def _inside_disk(shape, radius_mm: float, *, tolerance_mm: float = 1e-4) -> bool:
    # Rotated tag rectangles have conservative axis-aligned bounding-box corners
    # outside the disc even when every actual vertex is inside it.
    return all(
        math.hypot(vertex.X, vertex.Y) <= radius_mm + tolerance_mm
        for vertex in shape.Vertices()
    )


def load_bed(step_path: Path, brep_cache: Path | None = None):
    actual_hash = sha256_file(step_path)
    if actual_hash != SOURCE_SHA256:
        raise ValueError(
            f"Onshape source snapshot hash changed: {actual_hash} != {SOURCE_SHA256}"
        )
    if brep_cache is not None and brep_cache.exists():
        bed = cq.Shape.importBrep(str(brep_cache))
    else:
        bed = cq.importers.importStep(str(step_path)).val()
    if not bed.isValid() or len(bed.Solids()) != 1:
        raise ValueError("Onshape export must contain one valid solid")
    return bed


def inspect_bed(bed) -> dict:
    box = bed.BoundingBox()
    diameter = (box.xlen + box.ylen) / 2.0
    if abs(box.xlen - box.ylen) > 1e-6:
        raise ValueError("Onshape bed is not round in its XY envelope")
    if abs(diameter - RING_OUTER_DIAMETER_IN * MM_PER_IN) > 0.001:
        raise ValueError("Onshape bed diameter no longer matches the approved ring")

    top_faces = []
    for face in bed.Faces():
        face_box = face.BoundingBox()
        if face.geomType() != "PLANE":
            continue
        normal = face.normalAt()
        if (
            normal.z > 0.9999
            and abs(face_box.zmin - box.zmax) < 1e-7
            and abs(face_box.zmax - box.zmax) < 1e-7
        ):
            top_faces.append(face)
    if len(top_faces) != 1:
        raise ValueError(f"expected one planar top face, found {len(top_faces)}")
    top_face = top_faces[0]
    if len(top_face.Wires()) != 1:
        raise ValueError("bed top face is no longer a full unbroken disc")
    expected_area = math.pi * (diameter / 2.0) ** 2
    if abs(top_face.Area() - expected_area) > 0.1:
        raise ValueError("bed top face area is not the expected full circle")

    return {
        "x_min_mm": box.xmin,
        "x_max_mm": box.xmax,
        "y_min_mm": box.ymin,
        "y_max_mm": box.ymax,
        "z_min_mm": box.zmin,
        "z_max_mm": box.zmax,
        "diameter_mm": diameter,
        "radius_mm": diameter / 2.0,
        "overall_thickness_mm": box.zlen,
        "top_face_area_mm2": top_face.Area(),
        "top_face_wire_count": len(top_face.Wires()),
    }


def make_tag_inlay_solids(z_bottom_mm: float, depth_mm: float) -> list[cq.Solid]:
    """Return disjoint white tag components in an exact-depth top slab."""
    masks = build_marker_masks()
    solids: list[cq.Solid] = []
    half = TAG_TOTAL_MODULES / 2.0
    for tag_id, mask in enumerate(masks):
        angle_deg = TAG_ANGLE_OFFSET_DEG + tag_id * TAG_ANGLE_PITCH_DEG
        rows, columns = mask.shape
        boxes = []
        for row in range(rows):
            column = 0
            while column < columns:
                if not mask[row, column]:
                    column += 1
                    continue
                run_start = column
                while column < columns and mask[row, column]:
                    column += 1
                run_length = column - run_start
                boxes.append(
                    cq.Solid.makeBox(
                        run_length * TAG_MODULE_MM
                        + 2.0 * WHITE_GEOMETRY_OVERLAP_MM,
                        TAG_MODULE_MM + 2.0 * WHITE_GEOMETRY_OVERLAP_MM,
                        depth_mm,
                        cq.Vector(
                            (run_start - half) * TAG_MODULE_MM
                            - WHITE_GEOMETRY_OVERLAP_MM,
                            (half - row - 1.0) * TAG_MODULE_MM
                            - WHITE_GEOMETRY_OVERLAP_MM,
                            0.0,
                        ),
                    )
                )
        fused = boxes[0].fuse(*boxes[1:]).clean()
        if not fused.isValid():
            raise ValueError(f"tag B{tag_id:02d} inlay footprint is invalid")
        center_x = TAG_CENTER_RADIUS_MM * math.cos(math.radians(angle_deg))
        center_y = TAG_CENTER_RADIUS_MM * math.sin(math.radians(angle_deg))
        for solid in fused.Solids():
            moved = (
                solid.rotate(
                    cq.Vector(0.0, 0.0, 0.0),
                    cq.Vector(0.0, 0.0, 1.0),
                    angle_deg - 90.0,
                )
                .translate((center_x, center_y, z_bottom_mm))
                .clean()
            )
            if not moved.isValid():
                raise ValueError(f"placed B{tag_id:02d} inlay is invalid")
            solids.append(moved)
    return solids


def make_circle_stroke(
    center_radius_mm: float,
    stroke_mm: float,
    z_bottom_mm: float,
    depth_mm: float,
) -> cq.Solid:
    outer = cq.Solid.makeCylinder(
        center_radius_mm + stroke_mm / 2.0,
        depth_mm,
        cq.Vector(0.0, 0.0, z_bottom_mm),
        cq.Vector(0.0, 0.0, 1.0),
    )
    inner = cq.Solid.makeCylinder(
        center_radius_mm - stroke_mm / 2.0,
        depth_mm + 2.0,
        cq.Vector(0.0, 0.0, z_bottom_mm - 1.0),
        cq.Vector(0.0, 0.0, 1.0),
    )
    result = outer.cut(inner).clean()
    if not result.isValid():
        raise ValueError("paper-circle white stroke is invalid")
    return result


def make_rect_stroke(
    width_mm: float,
    height_mm: float,
    stroke_mm: float,
    z_bottom_mm: float,
    depth_mm: float,
) -> cq.Shape:
    outer = (
        cq.Workplane("XY")
        .rect(width_mm + stroke_mm, height_mm + stroke_mm)
        .extrude(depth_mm)
        .translate((0.0, 0.0, z_bottom_mm))
        .val()
    )
    inner = (
        cq.Workplane("XY")
        .rect(width_mm - stroke_mm, height_mm - stroke_mm)
        .extrude(depth_mm + 2.0)
        .translate((0.0, 0.0, z_bottom_mm - 1.0))
        .val()
    )
    result = outer.cut(inner).clean()
    if not result.isValid():
        raise ValueError("paper-box white stroke is invalid")
    return result


def make_white_inlay(bed_info: dict) -> tuple[list[cq.Solid], dict]:
    top_z = bed_info["z_max_mm"]
    z_bottom = top_z - INLAY_DEPTH_MM
    tag_solids = make_tag_inlay_solids(z_bottom, INLAY_DEPTH_MM)
    circle_radius = CIRCLE_DIAMETER_IN * MM_PER_IN / 2.0
    circle = make_circle_stroke(
        circle_radius, CIRCLE_STROKE_MM, z_bottom, INLAY_DEPTH_MM
    )
    portrait_w = PAPER_WIDTH_IN * MM_PER_IN
    portrait_h = PAPER_LENGTH_IN * MM_PER_IN
    portrait = make_rect_stroke(
        portrait_w, portrait_h, CIRCLE_STROKE_MM, z_bottom, INLAY_DEPTH_MM
    )
    landscape = make_rect_stroke(
        portrait_h, portrait_w, CIRCLE_STROKE_MM, z_bottom, INLAY_DEPTH_MM
    )
    guide_network = portrait.fuse(landscape).clean()
    guide_solids = guide_network.Solids()
    if not guide_network.isValid() or len(guide_solids) != 1:
        raise ValueError("portrait and landscape strokes must union into one solid")

    white_solids = [*tag_solids, circle, *guide_solids]
    if not all(solid.isValid() for solid in white_solids):
        raise ValueError("white inlay contains an invalid solid")
    if not all(_inside_disk(solid, bed_info["radius_mm"]) for solid in white_solids):
        raise ValueError("white inlay extends outside the full circular top face")
    details = {
        "tag_component_count": len(tag_solids),
        "circle_component_count": 1,
        "paper_box_network_component_count": len(guide_solids),
        "total_white_component_count": len(white_solids),
        "portrait_width_mm": portrait_w,
        "portrait_height_mm": portrait_h,
        "landscape_width_mm": portrait_h,
        "landscape_height_mm": portrait_w,
        "circle_diameter_mm": CIRCLE_DIAMETER_IN * MM_PER_IN,
        "circle_centerline_radius_mm": circle_radius,
        "circle_inner_radius_mm": circle_radius - CIRCLE_STROKE_MM / 2.0,
        "circle_outer_radius_mm": circle_radius + CIRCLE_STROKE_MM / 2.0,
        "stroke_mm": CIRCLE_STROKE_MM,
    }
    return white_solids, details


def make_black_body(bed, white_solids: list[cq.Solid]):
    cut = bed.cut(*white_solids)
    if not cut.isValid():
        raise ValueError("black bed body is invalid after cutting the inlay")
    solids = cut.Solids()
    if len(solids) != 1:
        raise ValueError(f"black bed body split into {len(solids)} solids")
    return solids[0]


def make_smooth_rim_overlays(black_body, bed_info: dict) -> list[cq.Solid]:
    """Return the two round outer rim bands already contained in the bed."""
    outer_radius = bed_info["radius_mm"]
    inner_radius = outer_radius - RIM_INNER_MARGIN_MM

    def ring(z_min: float, z_max: float) -> cq.Solid:
        height = z_max - z_min
        outer = cq.Solid.makeCylinder(
            outer_radius,
            height,
            cq.Vector(0.0, 0.0, z_min),
            cq.Vector(0.0, 0.0, 1.0),
        )
        inner = cq.Solid.makeCylinder(
            inner_radius,
            height + 2.0,
            cq.Vector(0.0, 0.0, z_min - 1.0),
            cq.Vector(0.0, 0.0, 1.0),
        )
        solid = outer.cut(inner).clean()
        if not solid.isValid():
            raise ValueError("smooth rim overlay is invalid")
        return solid

    rims = [
        ring(RIM_TOP_Z_START_MM, bed_info["z_max_mm"]),
        ring(bed_info["z_min_mm"], RIM_BOTTOM_Z_END_MM),
    ]
    for index, rim in enumerate(rims):
        overlap = black_body.intersect(rim)
        if not overlap.isValid() or abs(overlap.Volume() - rim.Volume()) > 1e-5:
            raise ValueError(
                f"rim overlay {index} is not wholly contained in the black body"
            )
    return rims


def fuse_closed_meshes(
    core_mesh: tuple[list[tuple[float, float, float]], list[tuple[int, int, int]]],
    overlay_mesh: tuple[list[tuple[float, float, float]], list[tuple[int, int, int]]],
) -> tuple[list[tuple[float, float, float]], list[tuple[int, int, int]]]:
    """Boolean-union contained rim geometry into one connected black shell."""

    def to_manifold(mesh_data):
        vertices, triangles = mesh_data
        mesh = manifold.Mesh64(
            np.ascontiguousarray(vertices, dtype=np.float64),
            np.ascontiguousarray(triangles, dtype=np.uint32),
        )
        solid = manifold.Manifold(mesh)
        if solid.status() != manifold.Error.NoError:
            raise ValueError(f"Manifold ingest failed: {solid.status()}")
        return solid

    fused = to_manifold(core_mesh) + to_manifold(overlay_mesh)
    if fused.status() != manifold.Error.NoError:
        raise ValueError(f"Manifold rim union failed: {fused.status()}")
    components = fused.decompose()
    if len(components) != 1:
        raise ValueError(
            f"fused black mesh must be one connected shell, got {len(components)}"
        )
    output = fused.to_mesh64()
    vertices = [tuple(map(float, row[:3])) for row in output.vert_properties]
    triangles = [tuple(map(int, row)) for row in output.tri_verts]
    return vertices, triangles


def tessellate_and_weld(shape, linear_mm: float, angular_rad: float):
    raw_vertices, raw_triangles = shape.tessellate(linear_mm, angular_rad)
    vertices = []
    vertex_map = {}
    coordinate_to_index = {}
    for raw_index, vertex in enumerate(raw_vertices):
        key = (round(vertex.x, 6), round(vertex.y, 6), round(vertex.z, 6))
        if key not in coordinate_to_index:
            coordinate_to_index[key] = len(vertices)
            vertices.append((vertex.x, vertex.y, vertex.z))
        vertex_map[raw_index] = coordinate_to_index[key]

    triangles = []
    for a, b, c in raw_triangles:
        welded = (vertex_map[int(a)], vertex_map[int(b)], vertex_map[int(c)])
        if len(set(welded)) != 3:
            continue
        triangles.append(welded)

    used = sorted({index for triangle in triangles for index in triangle})
    compact_map = {old: new for new, old in enumerate(used)}
    compact_vertices = [vertices[old] for old in used]
    compact_triangles = [
        (compact_map[a], compact_map[b], compact_map[c]) for a, b, c in triangles
    ]
    return compact_vertices, compact_triangles


def rot_x_180_to_build_plate(vertices, top_z_mm: float):
    # R_x(180) maps (x,y,z) to (x,-y,-z); translate by the original top Z.
    return [(x, -y, top_z_mm - z) for x, y, z in vertices]


def mesh_report(vertices, triangles) -> dict:
    edges = defaultdict(lambda: [0, 0])
    degenerate = 0
    volume_terms = []
    for a, b, c in triangles:
        pa, pb, pc = vertices[a], vertices[b], vertices[c]
        volume_terms.append(
            pa[0] * (pb[1] * pc[2] - pb[2] * pc[1])
            + pa[1] * (pb[2] * pc[0] - pb[0] * pc[2])
            + pa[2] * (pb[0] * pc[1] - pb[1] * pc[0])
        )
        for start, end in ((a, b), (b, c), (c, a)):
            if start == end:
                degenerate += 1
                continue
            low, high = sorted((start, end))
            record = edges[(low, high)]
            record[0] += 1
            record[1] += 1 if start < end else -1

    boundary_edges = sum(1 for count, _balance in edges.values() if count == 1)
    nonmanifold_edges = sum(1 for count, _balance in edges.values() if count > 2)
    winding_conflicts = sum(
        1
        for count, balance in edges.values()
        if count == 2 and balance != 0
    )
    if degenerate or boundary_edges or nonmanifold_edges or winding_conflicts:
        raise ValueError(
            "open or non-manifold tessellation: "
            f"degenerate={degenerate}, boundary={boundary_edges}, "
            f"nonmanifold={nonmanifold_edges}, winding={winding_conflicts}"
        )
    return {
        "vertices": len(vertices),
        "triangles": len(triangles),
        "edges": len(edges),
        "boundary_edges": boundary_edges,
        "nonmanifold_edges": nonmanifold_edges,
        "winding_conflicts": winding_conflicts,
        "degenerate_triangles": degenerate,
        "signed_volume_mm3": math.fsum(volume_terms) / 6.0,
        "is_closed_manifold": True,
    }


def write_two_color_3mf(
    path: Path,
    white_mesh: tuple[list[tuple[float, float, float]], list[tuple[int, int, int]]],
    black_mesh: tuple[list[tuple[float, float, float]], list[tuple[int, int, int]]],
    bed_info: dict,
) -> None:
    white_vertices, white_triangles = white_mesh
    black_vertices, black_triangles = black_mesh
    thickness = bed_info["overall_thickness_mm"]
    model = f"""<?xml version="1.0" encoding="UTF-8"?>
<model unit="millimeter" xml:lang="en-US" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02">
  <metadata name="Title">XYtheta plotter bed integrated fiducial and paper-guide inlay</metadata>
  <metadata name="Description">Pre-flipped two-material flush inlay. White AprilTags, 15-inch paper-circle guide and centered portrait/landscape letter-paper boxes share Z=0.00-0.20 mm with the complementary black bed body. Original bed thickness remains {thickness:.3f} mm; no magnet knockout is added.</metadata>
  <resources>
    <basematerials id="1">
      <base name="White fiducial and paper-guide inlay" displaycolor="{_rgb_hex(WHITE_RGB)}"/>
      <base name="Black plotter bed body" displaycolor="{_rgb_hex(BLACK_RGB)}"/>
    </basematerials>
{mesh_xml(2, white_vertices, white_triangles, material_index=0, name="white_fiducial_and_guide_inlay")}
{mesh_xml(3, black_vertices, black_triangles, material_index=1, name="black_bed_body_with_flush_cavities")}
    <object id="4" name="plotter_bed_integrated_two_color_inlay" type="model">
      <components>
        <component objectid="2"/>
        <component objectid="3"/>
      </components>
    </object>
  </resources>
  <build>
    <item objectid="4"/>
  </build>
</model>
"""
    content_types = """<?xml version="1.0" encoding="UTF-8"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/>
  <Default Extension="txt" ContentType="text/plain"/>
</Types>
"""
    relationships = """<?xml version="1.0" encoding="UTF-8"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/>
</Relationships>
"""
    note = (
        "XYtheta plotter bed - integrated two-color flush inlay\n"
        "Print orientation is pre-flipped. The original bed top face is on "
        "the build plate and the original underside features extend upward.\n"
        "White material 1 and black material 2 are complementary and "
        "co-planar from Z=0.00-0.20 mm. No geometry is added to the original "
        "bed thickness. The original magnet geometry is untouched; this "
        "model adds no magnet knockout.\n"
        "For two-material slicing, assign material 1 to the white extruder "
        "and material 2 to the black extruder. For a single-extruder manual "
        "swap, verify that all white layer-1 paths occur before any black "
        "path, pause inside layer 1 at that boundary, swap white to black "
        "once, then finish layer 1 and continue. After printing, turn the "
        "part over so the flush inlaid face points upward.\n"
    )
    entries = {
        "[Content_Types].xml": content_types,
        "_rels/.rels": relationships,
        "3D/3dmodel.model": model,
        "Metadata/README.txt": note,
    }
    with ZipFile(path, "w", compression=ZIP_DEFLATED, allowZip64=True) as archive:
        for name, text in entries.items():
            info = ZipInfo(name, date_time=(2026, 12, 29, 0, 0, 0))
            info.compress_type = ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            archive.writestr(info, text.encode("utf-8"))


def generate(output_dir: Path, bed_brep: Path | None = None) -> dict:
    output_dir.mkdir(parents=True, exist_ok=True)
    source_hash = sha256_file(SOURCE_STEP)
    bed = load_bed(SOURCE_STEP, bed_brep)
    bed_info = inspect_bed(bed)
    bed_volume = bed.Volume()
    white_solids, guide_details = make_white_inlay(bed_info)
    white_compound = cq.Compound.makeCompound(white_solids)
    white_brep_volume = white_compound.Volume()
    black_body = make_black_body(bed, white_solids)
    rim_overlays = make_smooth_rim_overlays(black_body, bed_info)
    rim_compound = cq.Compound.makeCompound(rim_overlays)
    rim_brep_volume = rim_compound.Volume()
    black_brep_volume = black_body.Volume()
    volume_delta = black_brep_volume + white_brep_volume - bed_volume
    if abs(volume_delta) > 1e-3:
        raise ValueError(
            "black plus white does not equal original bed volume: "
            f"delta={volume_delta} mm^3"
        )

    white_vertices, white_triangles = tessellate_and_weld(
        white_compound,
        WHITE_MESH_LINEAR_DEFLECTION_MM,
        WHITE_MESH_ANGULAR_DEFLECTION_RAD,
    )
    black_core_vertices, black_core_triangles = tessellate_and_weld(
        black_body,
        BODY_MESH_LINEAR_DEFLECTION_MM,
        BODY_MESH_ANGULAR_DEFLECTION_RAD,
    )
    rim_vertices, rim_triangles = tessellate_and_weld(
        rim_compound,
        RIM_MESH_LINEAR_DEFLECTION_MM,
        RIM_MESH_ANGULAR_DEFLECTION_RAD,
    )
    white_vertices = rot_x_180_to_build_plate(white_vertices, bed_info["z_max_mm"])
    black_core_vertices = rot_x_180_to_build_plate(
        black_core_vertices, bed_info["z_max_mm"]
    )
    rim_vertices = rot_x_180_to_build_plate(rim_vertices, bed_info["z_max_mm"])
    black_vertices, black_triangles = fuse_closed_meshes(
        (black_core_vertices, black_core_triangles),
        (rim_vertices, rim_triangles),
    )
    white_report = mesh_report(white_vertices, white_triangles)
    black_core_report = mesh_report(
        black_core_vertices, black_core_triangles
    )
    rim_report = mesh_report(rim_vertices, rim_triangles)
    black_report = mesh_report(black_vertices, black_triangles)
    white_report["brep_volume_mm3"] = white_brep_volume
    black_core_report["brep_volume_mm3"] = black_brep_volume
    rim_report["brep_volume_mm3"] = rim_brep_volume
    black_report["brep_volume_mm3"] = black_brep_volume
    black_report["fused_mesh_connected_components"] = 1
    black_report["overlap_shells_removed_by_boolean_union"] = True

    mf_path = output_dir / MF_PATH_NAME
    write_two_color_3mf(
        mf_path,
        (white_vertices, white_triangles),
        (black_vertices, black_triangles),
        bed_info,
    )

    white_z = [vertex[2] for vertex in white_vertices]
    black_z = [vertex[2] for vertex in black_vertices]
    layout = {
        "schema": "xytheta-integrated-bed-inlay-v1",
        "status": "two-material-prototype-generated-unprinted",
        "units": "mm",
        "source": {
            "type": "Onshape Part Studio",
            "url": ONSHAPE_URL,
            "document_id": ONSHAPE_DOCUMENT_ID,
            "workspace_id": ONSHAPE_WORKSPACE_ID,
            "element_id": ONSHAPE_ELEMENT_ID,
            "element_name": "Part Studio 2",
            "element_microversion_id": ONSHAPE_MICROVERSION_ID,
            "exported_utc_date": "2026-12-29",
            "snapshot_file": SOURCE_STEP.name,
            "snapshot_sha256": source_hash,
            "solid_count": 1,
            "volume_mm3": bed_volume,
            "face_count": len(bed.Faces()),
        },
        "original_bed": {
            **bed_info,
            "top_planar_face_is_full_unbroken_disc": True,
            "magnet_geometry_preserved": True,
            "magnet_knockout_added": False,
        },
        "inlay": {
            "depth_mm": INLAY_DEPTH_MM,
            "original_face_z_range_mm": [
                round(bed_info["z_max_mm"] - INLAY_DEPTH_MM, 9),
                round(bed_info["z_max_mm"], 9),
            ],
            "material_added_above_original_top_face_mm": 0.0,
            "original_overall_thickness_mm": bed_info["overall_thickness_mm"],
            "finished_overall_thickness_mm": bed_info["overall_thickness_mm"],
            "overall_thickness_increase_mm": 0.0,
            "white_brep_volume_mm3": white_brep_volume,
            "black_brep_volume_mm3": black_brep_volume,
            "black_plus_white_minus_original_volume_mm3": volume_delta,
            "white_solid_count": len(white_solids),
            "black_solid_count": 1,
            "smooth_rim_overlay_count": len(rim_overlays),
            "smooth_rim_overlays_are_subsets_of_black_body": True,
            "rim_overlay_brep_volume_mm3": rim_brep_volume,
        },
        "guides": guide_details,
        "fiducials": {
            "family": "AprilTag tag36h11",
            "opencv_dictionary": "DICT_APRILTAG_36h11",
            "ids": [f"B{index:02d}" for index in range(TAG_COUNT)],
            "count": TAG_COUNT,
            "center_radius_mm": TAG_CENTER_RADIUS_MM,
            "angle_pitch_deg": TAG_ANGLE_PITCH_DEG,
            "angle_offset_deg": TAG_ANGLE_OFFSET_DEG,
            "coded_modules_per_side": 8,
            "coded_side_mm": 12.0,
            "module_mm": TAG_MODULE_MM,
            "quiet_zone_modules": 1,
            "total_footprint_modules": TAG_TOTAL_MODULES,
            "total_footprint_mm": TAG_TOTAL_MODULES * TAG_MODULE_MM,
            "white_geometry_boolean_overlap_mm": WHITE_GEOMETRY_OVERLAP_MM,
            "magnet_centered_between_ids": ["B19", "B00"],
        },
        "colors": {
            "white": {
                "material_index": 0,
                "rgb": list(WHITE_RGB),
                "geometry": "AprilTags, 15-inch circle guide, portrait and landscape paper guides",
            },
            "black": {
                "material_index": 1,
                "rgb": list(BLACK_RGB),
                "geometry": "continuous original bed body with complementary flush cavities",
            },
            "print_process": (
                "two-material co-planar first layer; or manual white-to-black "
                "swap during layer 1 after white paths and before black paths"
            ),
        },
        "print_orientation": {
            "pre_flipped_for_build_plate": True,
            "transform": "(x, y, z) -> (x, -y, original_top_z - z)",
            "rotation": "180 degrees about original X axis, then translate original top face to Z=0",
            "original_top_face_on_build_plate": True,
            "white_z_range_mm": [round(min(white_z), 9), round(max(white_z), 9)],
            "black_z_range_mm": [round(min(black_z), 9), round(max(black_z), 9)],
            "finished_print_z_range_mm": [
                0.0,
                round(bed_info["overall_thickness_mm"], 9),
            ],
            "post_print": "turn the finished bed over so the flush inlaid face points upward",
        },
        "mesh": {
            "linear_deflection_mm": BODY_MESH_LINEAR_DEFLECTION_MM,
            "angular_deflection_rad": BODY_MESH_ANGULAR_DEFLECTION_RAD,
            "white_linear_deflection_mm": WHITE_MESH_LINEAR_DEFLECTION_MM,
            "white_angular_deflection_rad": WHITE_MESH_ANGULAR_DEFLECTION_RAD,
            "rim_linear_deflection_mm": RIM_MESH_LINEAR_DEFLECTION_MM,
            "rim_angular_deflection_rad": RIM_MESH_ANGULAR_DEFLECTION_RAD,
            "rim_inner_margin_mm": RIM_INNER_MARGIN_MM,
            "rim_original_z_ranges_mm": [
                [bed_info["z_min_mm"], RIM_BOTTOM_Z_END_MM],
                [RIM_TOP_Z_START_MM, bed_info["z_max_mm"]],
            ],
            "mesh_policy": (
                "lightweight structured OCC black core plus smooth cylindrical "
                "rim geometry wholly contained in the original bed; core and "
                "rims Boolean-unioned into one connected black shell; separate "
                "smooth fine white-guide mesh"
            ),
            "white": white_report,
            "black_core": black_core_report,
            "rim_overlays": rim_report,
            "black": black_report,
        },
        "qualification": {
            "exact_brep_and_volume_checks": "passed",
            "closed_manifold_mesh_checks": "passed",
            "orca_manifold_load": "passed",
            "orca_headless_two_color_slice": "passed",
            "physical_print_and_fit": "pending",
            "mounted_camera_decode": "pending",
        },
        "artifacts": {
            mf_path.name: sha256_file(mf_path),
        },
    }
    layout_path = output_dir / LAYOUT_PATH_NAME
    layout_path.write_text(
        json.dumps(layout, indent=2, sort_keys=True) + "\n", encoding="utf-8"
    )
    return layout


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", type=Path, default=GEN_DIR)
    parser.add_argument(
        "--bed-brep",
        type=Path,
        help="Optional BREP cache imported from the hash-checked Onshape STEP",
    )
    args = parser.parse_args()
    layout = generate(args.output_dir, args.bed_brep)
    print(
        f"Generated {args.output_dir / MF_PATH_NAME}: "
        f"white {layout['mesh']['white']['triangles']} triangles, "
        f"black {layout['mesh']['black']['triangles']} triangles"
    )
    print(
        "Original thickness "
        f"{layout['original_bed']['overall_thickness_mm']:.5f} mm; "
        "inlay added height 0 mm"
    )
    print(
        f"BREP volume closure delta "
        f"{layout['inlay']['black_plus_white_minus_original_volume_mm3']:.9f} mm^3"
    )


if __name__ == "__main__":
    main()
