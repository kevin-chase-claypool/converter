"""Generate the printable camera fiducial-ring prototype.

Requires Python 3.12 with CadQuery, OpenCV contrib, NumPy and Pillow.
The generated geometry is a prototype for optical qualification, not a claim
that the tag size has been resolved at the real camera working distance.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
from xml.sax.saxutils import escape
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

import cadquery as cq
import cv2
import numpy as np
from PIL import Image, ImageDraw


SCHEMA = "xytheta-fiducial-ring-layout-v1"
GEN_DIR = Path(__file__).resolve().parents[2] / "camera-inspection" / "fiducial-ring"
STEM = "fiducial-ring-18in-outer-1in"

MM_PER_IN = 25.4
RING_OUTER_DIAMETER_IN = 18.196236
RING_OUTER_DIAMETER_MM = RING_OUTER_DIAMETER_IN * MM_PER_IN
RING_OUTER_RADIUS_MM = RING_OUTER_DIAMETER_MM / 2.0
RING_INNER_DIAMETER_IN = 16.0
RING_INNER_DIAMETER_MM = RING_INNER_DIAMETER_IN * MM_PER_IN
RING_INNER_RADIUS_MM = RING_INNER_DIAMETER_MM / 2.0
RING_RADIAL_WIDTH_MM = RING_OUTER_RADIUS_MM - RING_INNER_RADIUS_MM
TAG_COUNT = 20
# Preserve the original optical orbit while widening only the outside rim.
TAG_CENTER_RADIUS_MM = 215.9
MAGNET_CENTER_RADIUS_MM = 223.675804
MAGNET_CENTER_X_MM = MAGNET_CENTER_RADIUS_MM
MAGNET_CENTER_Y_MM = 0.0
MAGNET_ANGLE_DEG = 0.0
MAGNET_NOMINAL_DIAMETER_MM = 6.0
MAGNET_DIAMETER_TOLERANCE_IN = 0.005
MAGNET_DIAMETER_TOLERANCE_MM = MAGNET_DIAMETER_TOLERANCE_IN * 25.4
MAGNET_HOLE_DIAMETER_MM = (
    MAGNET_NOMINAL_DIAMETER_MM + MAGNET_DIAMETER_TOLERANCE_MM
)
MAGNET_HOLE_RADIUS_MM = MAGNET_HOLE_DIAMETER_MM / 2.0
TAG_ANGLE_PITCH_DEG = 360.0 / TAG_COUNT
TAG_ANGLE_OFFSET_DEG = TAG_ANGLE_PITCH_DEG / 2.0

TAG_FAMILY = "AprilTag tag36h11"
TAG_COUNT_CODED_MODULES = 8
TAG_CODED_SIDE_MM = 12.0
TAG_MODULE_MM = TAG_CODED_SIDE_MM / TAG_COUNT_CODED_MODULES
TAG_QUIET_ZONE_MODULES = 1
TAG_TOTAL_MODULES = TAG_COUNT_CODED_MODULES + 2 * TAG_QUIET_ZONE_MODULES
TAG_TOTAL_SIDE_MM = TAG_TOTAL_MODULES * TAG_MODULE_MM

BASE_THICKNESS_MM = 1.2
WHITE_RELIEF_MM = 0.2
TOTAL_THICKNESS_MM = BASE_THICKNESS_MM + WHITE_RELIEF_MM
SWAP_Z_MM = BASE_THICKNESS_MM
RECOMMENDED_LAYER_HEIGHT_MM = 0.2
# A one-micron Boolean overlap makes diagonal white-cell contacts a valid
# manifold union in OpenCascade without changing the visible module geometry.
WHITE_GEOMETRY_OVERLAP_MM = 0.001
BLACK = (20, 20, 20)
WHITE = (245, 245, 245)


def build_marker_masks() -> list[np.ndarray]:
    """Return 20 unique 10x10 white masks for standard 36h11 tags."""
    dictionary = cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_APRILTAG_36h11)
    masks = []
    for tag_id in range(TAG_COUNT):
        marker = cv2.aruco.generateImageMarker(
            dictionary, tag_id, TAG_COUNT_CODED_MODULES
        )
        if marker.shape != (8, 8):
            raise ValueError("OpenCV returned an unexpected 36h11 marker size")
        full = np.full((TAG_TOTAL_MODULES, TAG_TOTAL_MODULES), 255, dtype=np.uint8)
        full[
            TAG_QUIET_ZONE_MODULES : TAG_QUIET_ZONE_MODULES
            + TAG_COUNT_CODED_MODULES,
            TAG_QUIET_ZONE_MODULES : TAG_QUIET_ZONE_MODULES
            + TAG_COUNT_CODED_MODULES,
        ] = marker
        masks.append(full == 255)
    return masks


def transform_ring_point(
    module_x: float,
    module_y: float,
    angle_deg: float,
    *,
    center_radius_mm: float = TAG_CENTER_RADIUS_MM,
    module_mm: float = TAG_MODULE_MM,
) -> tuple[float, float]:
    """Map 0..10 top-left module coordinates to tangent/radial ring geometry."""
    half = TAG_TOTAL_MODULES / 2.0
    tangential = (module_x - half) * module_mm
    radial = (module_y - half) * module_mm
    angle = math.radians(angle_deg)
    cosine = math.cos(angle)
    sine = math.sin(angle)
    return (
        # At B00 (+X), tag-right points toward -Y and tag-up points toward +X.
        # This is a proper rotation; it does not mirror the encoded marker.
        (center_radius_mm + radial) * cosine + tangential * sine,
        (center_radius_mm + radial) * sine - tangential * cosine,
    )


def make_white_relief(masks: list[np.ndarray]) -> tuple[list[cq.Solid], dict]:
    solids: list[cq.Solid] = []
    tag_records = []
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
                box = cq.Solid.makeBox(
                    run_length * TAG_MODULE_MM
                    + 2.0 * WHITE_GEOMETRY_OVERLAP_MM,
                    TAG_MODULE_MM + 2.0 * WHITE_GEOMETRY_OVERLAP_MM,
                    WHITE_RELIEF_MM + WHITE_GEOMETRY_OVERLAP_MM,
                    cq.Vector(
                        (run_start - TAG_TOTAL_MODULES / 2.0) * TAG_MODULE_MM
                        - WHITE_GEOMETRY_OVERLAP_MM,
                        (TAG_TOTAL_MODULES / 2.0 - row - 1.0) * TAG_MODULE_MM
                        - WHITE_GEOMETRY_OVERLAP_MM,
                        0.0,
                    ),
                )
                if not box.isValid():
                    raise ValueError(f"white relief for B{tag_id:02d} is not valid")
                boxes.append(box)
        fused = boxes[0].fuse(*boxes[1:]).clean()
        if not fused.isValid():
            raise ValueError(f"white relief for B{tag_id:02d} is not valid")
        center_x = TAG_CENTER_RADIUS_MM * math.cos(math.radians(angle_deg))
        center_y = TAG_CENTER_RADIUS_MM * math.sin(math.radians(angle_deg))
        for solid in fused.Solids():
            moved = (
                solid.rotate(
                    cq.Vector(0.0, 0.0, 0.0),
                    cq.Vector(0.0, 0.0, 1.0),
                    angle_deg - 90.0,
                )
                .translate(
                    (
                        center_x,
                        center_y,
                        BASE_THICKNESS_MM - WHITE_GEOMETRY_OVERLAP_MM,
                    )
                )
            )
            if not moved.isValid():
                raise ValueError(f"placed relief for B{tag_id:02d} is not valid")
            solids.append(moved)
        tag_records.append(
            {
                "id": f"B{tag_id:02d}",
                "opencv_id": tag_id,
                "angle_deg": angle_deg,
                "center_x_mm": TAG_CENTER_RADIUS_MM
                * math.cos(math.radians(angle_deg)),
                "center_y_mm": TAG_CENTER_RADIUS_MM
                * math.sin(math.radians(angle_deg)),
                "rows": [
                    "".join("W" if value else "B" for value in row) for row in mask
                ],
            }
        )
    maximum_radius = math.hypot(
        TAG_CENTER_RADIUS_MM
        + TAG_TOTAL_SIDE_MM / 2.0
        + WHITE_GEOMETRY_OVERLAP_MM,
        TAG_TOTAL_SIDE_MM / 2.0 + WHITE_GEOMETRY_OVERLAP_MM,
    )
    minimum_radius = (
        TAG_CENTER_RADIUS_MM
        - TAG_TOTAL_SIDE_MM / 2.0
        - WHITE_GEOMETRY_OVERLAP_MM
    )
    return solids, {
        "minimum_white_radius_mm": minimum_radius,
        "maximum_white_radius_mm": maximum_radius,
        "inner_radial_clearance_mm": minimum_radius - RING_INNER_RADIUS_MM,
        "outer_radial_clearance_mm": RING_OUTER_RADIUS_MM - maximum_radius,
        "tags": tag_records,
    }


def make_first_layer_inlay_white_solids(masks: list[np.ndarray]) -> list[cq.Solid]:
    """Return flipped white volumes occupying only the bottom 0.20 mm."""
    print_solids: list[cq.Solid] = []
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
                        WHITE_RELIEF_MM,
                        cq.Vector(
                            (run_start - TAG_TOTAL_MODULES / 2.0) * TAG_MODULE_MM
                            - WHITE_GEOMETRY_OVERLAP_MM,
                            (TAG_TOTAL_MODULES / 2.0 - row - 1.0) * TAG_MODULE_MM
                            - WHITE_GEOMETRY_OVERLAP_MM,
                            0.0,
                        ),
                    )
                )
        fused = boxes[0].fuse(*boxes[1:]).clean()
        if not fused.isValid():
            raise ValueError(f"inlay relief for B{tag_id:02d} is not valid")
        center_x = TAG_CENTER_RADIUS_MM * math.cos(math.radians(angle_deg))
        center_y = TAG_CENTER_RADIUS_MM * math.sin(math.radians(angle_deg))
        for solid in fused.Solids():
            visible = (
                solid.rotate(
                    cq.Vector(0.0, 0.0, 0.0),
                    cq.Vector(0.0, 0.0, 1.0),
                    angle_deg - 90.0,
                )
                .translate((center_x, center_y, BASE_THICKNESS_MM))
            )
            printed = (
                visible.rotate(
                    cq.Vector(0.0, 0.0, 0.0),
                    cq.Vector(1.0, 0.0, 0.0),
                    180.0,
                )
                .translate((0.0, 0.0, TOTAL_THICKNESS_MM))
                .clean()
            )
            if not printed.isValid():
                raise ValueError(f"printed inlay for B{tag_id:02d} is not valid")
            print_solids.append(printed)
    return print_solids


def magnet_hole_solid(height_mm: float) -> cq.Solid:
    return cq.Solid.makeCylinder(
        MAGNET_HOLE_RADIUS_MM,
        height_mm + 2.0,
        cq.Vector(MAGNET_CENTER_X_MM, MAGNET_CENTER_Y_MM, -1.0),
        cq.Vector(0.0, 0.0, 1.0),
    )


def make_base_ring():
    ring = (
        cq.Workplane("XY")
        .circle(RING_OUTER_RADIUS_MM)
        .circle(RING_INNER_RADIUS_MM)
        .extrude(BASE_THICKNESS_MM)
        .val()
        .cut(magnet_hole_solid(BASE_THICKNESS_MM))
        .clean()
    )
    return cq.Workplane("XY").newObject([ring])


def tessellate(shape) -> tuple[list[tuple[float, float, float]], list[tuple[int, int, int]]]:
    vertices, triangles = shape.tessellate(0.005, 0.01)
    welded_vertices = []
    welded_triangles = []
    vertex_map = {}
    coordinate_to_index = {}
    for vertex in vertices:
        key = (round(vertex.x, 6), round(vertex.y, 6), round(vertex.z, 6))
        if key not in coordinate_to_index:
            coordinate_to_index[key] = len(welded_vertices)
            welded_vertices.append((vertex.x, vertex.y, vertex.z))
        vertex_map[len(vertex_map)] = coordinate_to_index[key]
    for a, b, c in triangles:
        welded_triangles.append(
            (vertex_map[int(a)], vertex_map[int(b)], vertex_map[int(c)])
        )
    return (
        welded_vertices,
        welded_triangles,
    )


def mesh_xml(
    mesh_id: int,
    vertices: list[tuple[float, float, float]],
    triangles: list[tuple[int, int, int]],
    *,
    material_index: int,
    name: str,
) -> str:
    vertex_lines = "\n".join(
        f'          <vertex x="{x:.6f}" y="{y:.6f}" z="{z:.6f}"/>'
        for x, y, z in vertices
    )
    triangle_lines = "\n".join(
        f'          <triangle v1="{a}" v2="{b}" v3="{c}"/>' for a, b, c in triangles
    )
    return f"""    <object id="{mesh_id}" name="{escape(name)}" type="model" pid="1" pindex="{material_index}">
      <mesh>
        <vertices>
{vertex_lines}
        </vertices>
        <triangles>
{triangle_lines}
        </triangles>
      </mesh>
    </object>"""


def write_3mf(
    path: Path,
    print_mesh: tuple[
        list[tuple[float, float, float]], list[tuple[int, int, int]]
    ],
    *,
    material_name: str,
    display_color: str,
    description: str,
    note: str,
) -> None:
    model = f"""<?xml version="1.0" encoding="UTF-8"?>
<model unit="millimeter" xml:lang="en-US" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02">
  <metadata name="Title">XYtheta 18.196236-inch OD fiducial ring prototype</metadata>
  <metadata name="Description">{escape(description)}</metadata>
  <resources>
    <basematerials id="1">
      <base name="{escape(material_name)}" displaycolor="{display_color}"/>
    </basematerials>
{mesh_xml(2, *print_mesh, material_index=0, name="fiducial_ring_18_196236in_od_16in_id")}
  </resources>
  <build>
    <item objectid="2"/>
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
    entries = {
        "[Content_Types].xml": content_types,
        "_rels/.rels": relationships,
        "3D/3dmodel.model": model,
        "Metadata/README.txt": note,
    }
    with ZipFile(path, "w", compression=ZIP_DEFLATED) as archive:
        for name, text in entries.items():
            info = ZipInfo(name, date_time=(2026, 12, 23, 0, 0, 0))
            info.compress_type = ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            archive.writestr(info, text.encode("utf-8"))


def write_inlay_3mf(
    path: Path,
    white_mesh: tuple[
        list[tuple[float, float, float]], list[tuple[int, int, int]]
    ],
    black_mesh: tuple[
        list[tuple[float, float, float]], list[tuple[int, int, int]]
    ],
) -> None:
    """Write a two-material co-planar first-layer inlay as one grouped object."""
    model = f"""<?xml version="1.0" encoding="UTF-8"?>
<model unit="millimeter" xml:lang="en-US" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02">
  <metadata name="Title">XYtheta fiducial-ring flush first-layer inlay</metadata>
  <metadata name="Description">Pre-flipped two-material inlay; white fiducial islands and complementary black background are co-planar at Z=0.00 mm; black body continues through Z=1.40 mm; no support overhang</metadata>
  <resources>
    <basematerials id="1">
      <base name="White fiducial inlay" displaycolor="#F5F5F5FF"/>
      <base name="Black embedded body" displaycolor="#141414FF"/>
    </basematerials>
{mesh_xml(2, *white_mesh, material_index=0, name="white_fiducial_inlay")}
{mesh_xml(3, *black_mesh, material_index=1, name="black_body_with_flush_cavities")}
    <object id="4" name="fiducial_ring_flush_first_layer_inlay" type="model">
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
        "XYtheta fiducial-ring prototype - flush first-layer inlay\n"
        "Pre-flipped print orientation. White fiducials (material 1) and "
        "black body (material 2) are co-planar on Z=0.00-0.20 mm. The black "
        "body is continuous from Z=0.20-1.40 mm, so there is no overhang.\n"
        "For manual single-extruder printing: slice material 1 first on "
        "layer 1, pause after all white layer-1 paths and before any black "
        "path, swap white to black once, finish layer 1 and print the rest. "
        "Turn the finished ring over so the flush fiducial face is outward.\n"
        "This is not AMS-free automatic slicing: the mid-layer pause/order "
        "must be present in the generated toolpath.\n"
    )
    entries = {
        "[Content_Types].xml": content_types,
        "_rels/.rels": relationships,
        "3D/3dmodel.model": model,
        "Metadata/README.txt": note,
    }
    with ZipFile(path, "w", compression=ZIP_DEFLATED) as archive:
        for name, text in entries.items():
            info = ZipInfo(name, date_time=(2026, 12, 23, 0, 0, 0))
            info.compress_type = ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            archive.writestr(info, text.encode("utf-8"))


def render_preview(path: Path, masks: list[np.ndarray]) -> None:
    size = 1600
    margin_px = 36.0
    scale = (size / 2.0 - margin_px) / RING_OUTER_RADIUS_MM
    image = Image.new("RGB", (size, size), (47, 52, 61))
    draw = ImageDraw.Draw(image)
    center = size / 2.0

    def pixel(x_mm: float, y_mm: float) -> tuple[float, float]:
        return center + x_mm * scale, center - y_mm * scale

    outer = RING_OUTER_RADIUS_MM * scale
    inner = RING_INNER_RADIUS_MM * scale
    draw.ellipse(
        (center - outer, center - outer, center + outer, center + outer),
        fill=BLACK,
        outline=(125, 130, 138),
        width=2,
    )
    draw.ellipse(
        (center - inner, center - inner, center + inner, center + inner),
        fill=(47, 52, 61),
        outline=(125, 130, 138),
        width=2,
    )
    magnet_x, magnet_y = pixel(MAGNET_CENTER_X_MM, MAGNET_CENTER_Y_MM)
    hole_radius = MAGNET_HOLE_RADIUS_MM * scale
    draw.ellipse(
        (
            magnet_x - hole_radius,
            magnet_y - hole_radius,
            magnet_x + hole_radius,
            magnet_y + hole_radius,
        ),
        fill=(47, 52, 61),
        outline=(255, 190, 80),
        width=2,
    )
    draw.text(
        (magnet_x - 18.0, magnet_y + hole_radius + 8.0),
        "MAG 0 deg",
        fill=(255, 190, 80),
    )
    for tag_id, mask in enumerate(masks):
        angle = TAG_ANGLE_OFFSET_DEG + tag_id * TAG_ANGLE_PITCH_DEG
        rows, columns = mask.shape
        for row in range(rows):
            for column in range(columns):
                if not mask[row, column]:
                    continue
                module_polygon = (
                    (float(column), float(rows - row - 1)),
                    (float(column + 1), float(rows - row - 1)),
                    (float(column + 1), float(rows - row)),
                    (float(column), float(rows - row)),
                )
                points = [
                    pixel(*transform_ring_point(x_mm, y_mm, angle))
                    for x_mm, y_mm in module_polygon
                ]
                draw.polygon(points, fill=WHITE)
    draw.text(
        (18, 16),
        "MAG at east 0 deg; B00 at +9 deg; IDs increase counter-clockwise at 18 deg pitch",
        fill=WHITE,
    )
    draw.text(
        (18, size - 30),
        "18.196236 in OD / 16 in ID / 20 x tag36h11 / top-view prototype",
        fill=WHITE,
    )
    image.save(path)


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def generate(output_dir: Path = GEN_DIR) -> dict:
    output_dir.mkdir(parents=True, exist_ok=True)
    if (
        MAGNET_CENTER_RADIUS_MM + MAGNET_HOLE_RADIUS_MM
        >= RING_OUTER_RADIUS_MM
    ):
        raise ValueError("magnet clearance hole breaks through the outer ring rim")
    if (
        MAGNET_CENTER_RADIUS_MM - MAGNET_HOLE_RADIUS_MM
        <= RING_INNER_RADIUS_MM
    ):
        raise ValueError("magnet clearance hole breaks through the inner ring edge")
    masks = build_marker_masks()
    white_solids, geometry = make_white_relief(masks)
    base = make_base_ring()
    white_compound = cq.Compound.makeCompound(white_solids)

    stem = output_dir / STEM
    step_path = stem.with_suffix(".step")
    mf_path = stem.with_suffix(".3mf")
    first_layer_mf_path = output_dir / f"{STEM}-first-layer-inlay.3mf"
    preview_path = output_dir / "fiducial-ring-preview.png"
    layout_path = output_dir / "fiducial-ring-layout.json"

    assembly = cq.Assembly(name="fiducial_ring_18in_outer_1in")
    assembly.add(
        base,
        name="black_background",
        color=cq.Color(BLACK[0] / 255.0, BLACK[1] / 255.0, BLACK[2] / 255.0),
    )
    assembly.add(
        white_compound,
        name="white_fiducial_relief",
        color=cq.Color(WHITE[0] / 255.0, WHITE[1] / 255.0, WHITE[2] / 255.0),
    )
    assembly.save(str(step_path), exportType="STEP", mode="default")

    black_mesh = tessellate(base.val())
    print_union = base.val().fuse(*white_solids).clean()
    if not print_union.isValid():
        raise ValueError("combined black/white print mesh is not a valid solid")
    print_mesh = tessellate(print_union)
    inlay_white_solids = make_first_layer_inlay_white_solids(masks)
    inlay_white_compound = cq.Compound.makeCompound(inlay_white_solids)
    full_inlay_ring = (
        cq.Workplane("XY")
        .circle(RING_OUTER_RADIUS_MM)
        .circle(RING_INNER_RADIUS_MM)
        .extrude(TOTAL_THICKNESS_MM)
        .val()
        .cut(magnet_hole_solid(TOTAL_THICKNESS_MM))
        .clean()
    )
    black_inlay_body = full_inlay_ring.cut(*inlay_white_solids).clean()
    if not black_inlay_body.isValid():
        raise ValueError("black first-layer inlay body is not valid")
    if len(black_inlay_body.Solids()) != 1:
        raise ValueError("black first-layer inlay body must be one solid")
    white_inlay_mesh = tessellate(inlay_white_compound)
    black_inlay_mesh = tessellate(black_inlay_body)
    combined_volume = (
        black_inlay_body.Volume() + inlay_white_compound.Volume()
    )
    if abs(combined_volume - full_inlay_ring.Volume()) > 1e-4:
        raise ValueError("first-layer inlay colors do not fill the ring volume")
    white_mesh = tessellate(white_compound)
    write_3mf(
        mf_path,
        print_mesh,
        material_name="Black background then white relief after one swap",
        display_color="#141414FF",
        description=(
            "Single manifold print mesh; black filament through "
            f"Z={SWAP_Z_MM:.2f} mm, then one swap to white for raised "
            "tag36h11 foreground"
        ),
        note=(
            "XYtheta fiducial-ring prototype - top-relief orientation\n"
            "The 3MF is one manifold print mesh. Use black for layers through "
            f"Z={SWAP_Z_MM:.2f} mm and switch once to white for the final "
            f"{WHITE_RELIEF_MM:.2f} mm.\n"
            "This model is not optically qualified until the printed IDs are "
            "decoded with the actual mounted camera and lighting.\n"
        ),
    )
    write_inlay_3mf(
        first_layer_mf_path,
        white_inlay_mesh,
        black_inlay_mesh,
    )
    render_preview(preview_path, masks)

    base_box = base.val().BoundingBox()
    white_box = white_compound.BoundingBox()
    layout = {
        "schema": SCHEMA,
        "status": "prototype-printable-optically-unqualified",
        "units": "mm",
        "ring": {
            "outer_diameter_in": RING_OUTER_DIAMETER_IN,
            "outer_diameter_mm": RING_OUTER_DIAMETER_MM,
            "outer_radius_mm": RING_OUTER_RADIUS_MM,
            "inner_diameter_in": RING_INNER_DIAMETER_IN,
            "inner_diameter_mm": RING_INNER_DIAMETER_MM,
            "inner_radius_mm": RING_INNER_RADIUS_MM,
            "radial_width_mm": RING_RADIAL_WIDTH_MM,
            "base_thickness_mm": BASE_THICKNESS_MM,
            "white_relief_mm": WHITE_RELIEF_MM,
            "total_thickness_mm": TOTAL_THICKNESS_MM,
            "swap_z_mm": SWAP_Z_MM,
            "recommended_layer_height_mm": RECOMMENDED_LAYER_HEIGHT_MM,
            "base_z_mm": [0.0, BASE_THICKNESS_MM],
            "white_z_mm": [BASE_THICKNESS_MM, TOTAL_THICKNESS_MM],
        },
        "magnet_index": {
            "purpose": (
                "clearance through-opening over the already embedded east "
                "perimeter index magnet; ring does not contain a magnet"
            ),
            "angle_deg": MAGNET_ANGLE_DEG,
            "center_radius_mm": MAGNET_CENTER_RADIUS_MM,
            "center_x_mm": MAGNET_CENTER_X_MM,
            "center_y_mm": MAGNET_CENTER_Y_MM,
            "nominal_magnet_diameter_mm": MAGNET_NOMINAL_DIAMETER_MM,
            "diameter_tolerance_in": MAGNET_DIAMETER_TOLERANCE_IN,
            "diameter_tolerance_mm": MAGNET_DIAMETER_TOLERANCE_MM,
            "tolerance_basis": "diametral",
            "hole_diameter_mm": MAGNET_HOLE_DIAMETER_MM,
            "hole_radius_mm": MAGNET_HOLE_RADIUS_MM,
            "through_hole": True,
            "hole_inner_radius_mm": (
                MAGNET_CENTER_RADIUS_MM - MAGNET_HOLE_RADIUS_MM
            ),
            "hole_outer_radius_mm": (
                MAGNET_CENTER_RADIUS_MM + MAGNET_HOLE_RADIUS_MM
            ),
            "inner_ring_clearance_mm": (
                MAGNET_CENTER_RADIUS_MM
                - MAGNET_HOLE_RADIUS_MM
                - RING_INNER_RADIUS_MM
            ),
            "outer_ring_clearance_mm": (
                RING_OUTER_RADIUS_MM
                - MAGNET_CENTER_RADIUS_MM
                - MAGNET_HOLE_RADIUS_MM
            ),
            "source": "firmware/grblhal/macros/P112.macro measured radius",
        },
        "fiducials": {
            "family": TAG_FAMILY,
            "opencv_dictionary": "DICT_APRILTAG_36h11",
            "count": TAG_COUNT,
            "angular_station_count": TAG_COUNT,
            "ids": [record["id"] for record in geometry["tags"]],
            "coded_modules_per_side": TAG_COUNT_CODED_MODULES,
            "coded_side_mm": TAG_CODED_SIDE_MM,
            "module_mm": TAG_MODULE_MM,
            "quiet_zone_modules": TAG_QUIET_ZONE_MODULES,
            "total_footprint_modules": TAG_TOTAL_MODULES,
            "total_footprint_mm": TAG_TOTAL_SIDE_MM,
            "white_geometry_overlap_mm": WHITE_GEOMETRY_OVERLAP_MM,
            "center_radius_mm": TAG_CENTER_RADIUS_MM,
            "angle_pitch_deg": TAG_ANGLE_PITCH_DEG,
            "angle_offset_deg": TAG_ANGLE_OFFSET_DEG,
            "magnet_centered_between_ids": ["B19", "B00"],
            "local_axes": {
                "positive_u": "clockwise tangent (tag right when top points outward)",
                "positive_v": "radially outward",
                "B00": (
                    "+9 deg from east magnet placement datum; "
                    "row top points radially outward"
                ),
            },
            "minimum_white_radius_mm": geometry["minimum_white_radius_mm"],
            "maximum_white_radius_mm": geometry["maximum_white_radius_mm"],
            "inner_radial_clearance_mm": geometry[
                "inner_radial_clearance_mm"
            ],
            "outer_radial_clearance_mm": geometry[
                "outer_radial_clearance_mm"
            ],
            "tags": geometry["tags"],
        },
        "colors": {
            "background": {"name": "black", "rgb": list(BLACK)},
            "foreground": {"name": "white", "rgb": list(WHITE)},
            "process": (
                "normal relief: swap at Z=1.20 mm; flush inlay: both colors "
                "co-planar on layer 1 with manual mid-layer change"
            ),
        },
        "geometry_check": {
            "cadquery_version": cq.__version__,
            "opencv_version": cv2.__version__,
            "base_bounds_mm": {
                "x": [base_box.xmin, base_box.xmax],
                "y": [base_box.ymin, base_box.ymax],
                "z": [base_box.zmin, base_box.zmax],
            },
            "white_bounds_mm": {
                "x": [white_box.xmin, white_box.xmax],
                "y": [white_box.ymin, white_box.ymax],
                "z": [white_box.zmin, white_box.zmax],
            },
            "black_mesh_vertices": len(black_mesh[0]),
            "black_mesh_triangles": len(black_mesh[1]),
            "white_mesh_vertices": len(white_mesh[0]),
            "white_mesh_triangles": len(white_mesh[1]),
            "print_mesh_vertices": len(print_mesh[0]),
            "print_mesh_triangles": len(print_mesh[1]),
            "inlay_white_vertices": len(white_inlay_mesh[0]),
            "inlay_white_triangles": len(white_inlay_mesh[1]),
            "inlay_black_vertices": len(black_inlay_mesh[0]),
            "inlay_black_triangles": len(black_inlay_mesh[1]),
            "inlay_black_volume_mm3": black_inlay_body.Volume(),
            "inlay_white_volume_mm3": inlay_white_compound.Volume(),
            "inlay_full_ring_volume_mm3": full_inlay_ring.Volume(),
        },
        "qualification": {
            "tag_family_encoded_by_opencv": True,
            "physical_decode_at_mounted_camera_scale": "pending",
            "mounted_ov5647_fov_and_focus": "pending",
            "fastening_and_first_article_dimensions": "pending",
        },
        "print_variants": {
            "top_relief": {
                "file": mf_path.name,
                "first_filament": "black",
                "swap_to": "white",
                "swap_before_layer": 7,
                "swap_z_mm": 1.2,
                "layer_height_mm": 0.2,
                "post_print": "use printed top face as fiducial face",
            },
            "first_layer_inlay": {
                "file": first_layer_mf_path.name,
                "pre_flipped": True,
                "materials": ["white", "black"],
                "co_planar_first_layer_z_mm": [0.0, 0.2],
                "first_layer_is_complementary_black_and_white": True,
                "overhang_relief_mm": 0.0,
                "layer_height_mm": 0.2,
                "manual_single_extruder_sequence": (
                    "print all white layer-1 paths first, pause/swap once to "
                    "black during layer 1, print remaining black layer-1 paths "
                    "and all upper layers"
                ),
                "post_print": "turn ring over so flush inlaid fiducial face is outward",
            },
        },
        "artifacts": {
            step_path.name: sha256_file(step_path),
            mf_path.name: sha256_file(mf_path),
            first_layer_mf_path.name: sha256_file(first_layer_mf_path),
            preview_path.name: sha256_file(preview_path),
        },
    }
    layout_path.write_text(
        json.dumps(layout, indent=2, sort_keys=True) + "\n", encoding="utf-8"
    )
    return layout


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output-dir", type=Path, default=GEN_DIR)
    args = parser.parse_args()
    layout = generate(args.output_dir)
    print(
        f"Generated {args.output_dir}: "
        f"OD {RING_OUTER_DIAMETER_IN:.6f} in / {RING_OUTER_DIAMETER_MM:.7f} mm, "
        f"ID {RING_INNER_DIAMETER_IN:g} in / {RING_INNER_DIAMETER_MM:.1f} mm, "
        f"{TAG_COUNT} {TAG_FAMILY} tags at {TAG_ANGLE_PITCH_DEG:.6f} deg pitch, "
        f"{MAGNET_HOLE_DIAMETER_MM:.3f} mm east magnet hole"
    )
    print(
        "Nominal radial clearance: "
        f"inner {layout['fiducials']['inner_radial_clearance_mm']:.3f} mm, "
        f"outer {layout['fiducials']['outer_radial_clearance_mm']:.3f} mm"
    )


if __name__ == "__main__":
    main()
