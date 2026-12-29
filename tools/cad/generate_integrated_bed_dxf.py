#!/usr/bin/env python3
"""Generate a 1:1 millimetre DXF for the integrated plotter-bed white inlay.

The DXF is in the desired face-up CAD coordinate system, centered on the bed
axis, with +X pointing toward the east index magnet.  It is intentionally a
2D interchange deliverable: the authoritative 0.20 mm-deep solids remain in
the integrated-bed 3MF, layout JSON and Onshape source snapshot.
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

import ezdxf
from ezdxf.enums import TextEntityAlignment
from shapely.geometry import Polygon, box
from shapely.ops import unary_union


ROOT = Path(__file__).resolve().parents[2]
GEN_DIR = ROOT / "camera-inspection" / "fiducial-ring" / "integrated-bed"
RING_LAYOUT = (
    ROOT / "camera-inspection" / "fiducial-ring" / "fiducial-ring-layout.json"
)
INTEGRATED_LAYOUT = GEN_DIR / "plotter-bed-apriltag-two-color-layout.json"
OUTPUT = GEN_DIR / "plotter-bed-apriltag-guides-white-inlay.dxf"


def _loop(points) -> list[tuple[float, float]]:
    return [(float(x), float(y)) for x, y in points]


def _tag_white_polygons(ring_layout: dict) -> list[Polygon]:
    fiducials = ring_layout["fiducials"]
    module = fiducials["module_mm"]
    total = fiducials["total_footprint_modules"]
    center_radius = fiducials["center_radius_mm"]
    polygons = []
    for tag in fiducials["tags"]:
        angle = math.radians(tag["angle_deg"])
        cosine, sine = math.cos(angle), math.sin(angle)
        rows = tag["rows"]
        for row_index, row in enumerate(rows):
            radial_high = (total / 2.0 - row_index) * module
            radial_low = (total / 2.0 - row_index - 1.0) * module
            for column_index, cell in enumerate(row):
                if cell != "W":
                    continue
                tangent_low = (column_index - total / 2.0) * module
                tangent_high = (column_index + 1.0 - total / 2.0) * module
                local = (
                    (tangent_low, radial_low),
                    (tangent_high, radial_low),
                    (tangent_high, radial_high),
                    (tangent_low, radial_high),
                )
                points = [
                    (
                        (center_radius + radial) * cosine + tangent * sine,
                        (center_radius + radial) * sine - tangent * cosine,
                    )
                    for tangent, radial in local
                ]
                polygons.append(Polygon(points))
    return polygons


def _paper_box_network(layout: dict) -> Polygon:
    guides = layout["guides"]
    stroke = guides["stroke_mm"]
    portrait_w = guides["portrait_width_mm"]
    portrait_h = guides["portrait_height_mm"]

    def frame(width: float, height: float) -> Polygon:
        outer = box(
            -width / 2.0 - stroke / 2.0,
            -height / 2.0 - stroke / 2.0,
            width / 2.0 + stroke / 2.0,
            height / 2.0 + stroke / 2.0,
        )
        inner = box(
            -width / 2.0 + stroke / 2.0,
            -height / 2.0 + stroke / 2.0,
            width / 2.0 - stroke / 2.0,
            height / 2.0 - stroke / 2.0,
        )
        return outer.difference(inner)

    network = unary_union(
        [
            frame(portrait_w, portrait_h),
            frame(portrait_h, portrait_w),
        ]
    )
    if network.geom_type != "Polygon":
        raise ValueError("paper-box strokes no longer form one connected network")
    return network


def _add_closed_polyline(modelspace, points, layer: str) -> None:
    modelspace.add_lwpolyline(
        _loop(points),
        format="xy",
        close=True,
        dxfattribs={"layer": layer},
    )


def _add_polygon(
    modelspace,
    polygon: Polygon,
    boundary_layer: str,
) -> None:
    _add_closed_polyline(modelspace, polygon.exterior.coords, boundary_layer)
    for interior in polygon.interiors:
        _add_closed_polyline(modelspace, interior.coords, boundary_layer)


def _add_arc_loop(
    modelspace,
    radius: float,
    layer: str,
    *,
    counter_clockwise: bool,
) -> None:
    bulge = 1.0 if counter_clockwise else -1.0
    modelspace.add_lwpolyline(
        [
            (radius, 0.0, 0.0, 0.0, bulge),
            (-radius, 0.0, 0.0, 0.0, bulge),
        ],
        format="xyseb",
        close=True,
        dxfattribs={"layer": layer},
    )


def generate(output: Path = OUTPUT) -> dict:
    layout = json.loads(INTEGRATED_LAYOUT.read_text(encoding="utf-8"))
    ring_layout = json.loads(RING_LAYOUT.read_text(encoding="utf-8"))
    guides = layout["guides"]
    fiducials = layout["fiducials"]

    # Only continuous layers are used, so omit ezdxf's optional standard
    # linetype table (whose dotted-shape descriptions contain trailing spaces).
    doc = ezdxf.new("R2010", setup=False)
    doc.units = ezdxf.units.MM
    doc.header["$INSUNITS"] = 4
    doc.header["$MEASUREMENT"] = 1
    doc.header["$LUNITS"] = 2
    doc.header["$LUPREC"] = 6

    layer_specs = {
        "BED_OUTER_REFERENCE": 8,
        "TAG_FOOTPRINT_REFERENCE": 8,
        "WHITE_BOUNDARIES": 7,
        "CENTERLINE_CIRCLE": 4,
        "CENTERLINE_PORTRAIT": 6,
        "CENTERLINE_LANDSCAPE": 2,
        "REFERENCE_POINTS": 30,
    }
    for name, color in layer_specs.items():
        doc.layers.add(name=name, color=color)

    modelspace = doc.modelspace()
    modelspace.add_circle(
        (0.0, 0.0),
        layout["original_bed"]["radius_mm"],
        dxfattribs={"layer": "BED_OUTER_REFERENCE"},
    )

    footprint = fiducials["total_footprint_mm"]
    for tag in ring_layout["fiducials"]["tags"]:
        angle = math.radians(tag["angle_deg"])
        cosine, sine = math.cos(angle), math.sin(angle)
        radius = fiducials["center_radius_mm"]
        points = []
        for tangent, radial in (
            (-footprint / 2.0, -footprint / 2.0),
            (footprint / 2.0, -footprint / 2.0),
            (footprint / 2.0, footprint / 2.0),
            (-footprint / 2.0, footprint / 2.0),
        ):
            points.append(
                (
                    (radius + radial) * cosine + tangent * sine,
                    (radius + radial) * sine - tangent * cosine,
                )
            )
        _add_closed_polyline(
            modelspace, points, "TAG_FOOTPRINT_REFERENCE"
        )

    tag_union = unary_union(_tag_white_polygons(ring_layout))
    tag_polygons = list(tag_union.geoms)
    for polygon in tag_polygons:
        _add_polygon(
            modelspace,
            polygon,
            "WHITE_BOUNDARIES",
        )

    paper_network = _paper_box_network(layout)
    _add_polygon(
        modelspace,
        paper_network,
        "WHITE_BOUNDARIES",
    )

    outer_circle = guides["circle_outer_radius_mm"]
    inner_circle = guides["circle_inner_radius_mm"]
    _add_arc_loop(
        modelspace,
        outer_circle,
        "WHITE_BOUNDARIES",
        counter_clockwise=True,
    )
    _add_arc_loop(
        modelspace,
        inner_circle,
        "WHITE_BOUNDARIES",
        counter_clockwise=False,
    )

    modelspace.add_circle(
        (0.0, 0.0),
        guides["circle_centerline_radius_mm"],
        dxfattribs={"layer": "CENTERLINE_CIRCLE"},
    )
    for layer, width, height in (
        (
            "CENTERLINE_PORTRAIT",
            guides["portrait_width_mm"],
            guides["portrait_height_mm"],
        ),
        (
            "CENTERLINE_LANDSCAPE",
            guides["landscape_width_mm"],
            guides["landscape_height_mm"],
        ),
    ):
        _add_closed_polyline(
            modelspace,
            (
                (-width / 2.0, -height / 2.0),
                (width / 2.0, -height / 2.0),
                (width / 2.0, height / 2.0),
                (-width / 2.0, height / 2.0),
            ),
            layer,
        )

    modelspace.add_point(
        (0.0, 0.0), dxfattribs={"layer": "REFERENCE_POINTS"}
    )
    modelspace.add_point(
        (
            ring_layout["magnet_index"]["center_x_mm"],
            ring_layout["magnet_index"]["center_y_mm"],
        ),
        dxfattribs={"layer": "REFERENCE_POINTS"},
    )

    # Small non-geometric text outside the active bed radius.
    modelspace.add_text(
        "XYtheta integrated bed white inlay - units mm - face-up view",
        dxfattribs={
            "layer": "REFERENCE_POINTS",
            "height": 5.0,
        },
    ).set_placement((-140.0, -255.0), align=TextEntityAlignment.LEFT)

    auditor = doc.audit()
    if auditor.has_errors:
        raise ValueError(f"DXF audit errors: {auditor.errors}")
    output.parent.mkdir(parents=True, exist_ok=True)
    doc.saveas(output)

    white_loops = [
        entity
        for entity in modelspace
        if entity.dxf.layer == "WHITE_BOUNDARIES"
    ]
    return {
        "output": str(output),
        "dxf_version": doc.dxfversion,
        "units": "mm",
        "coordinate_system": "face-up, bed-centered, +X toward east index magnet",
        "tag_white_polygons": len(tag_polygons),
        "tag_white_holes": sum(
            len(polygon.interiors) for polygon in tag_polygons
        ),
        "paper_box_polygons": 1,
        "paper_box_holes": len(paper_network.interiors),
        "circle_annulus_boundaries": 2,
        "white_boundary_loops": len(white_loops),
        "tag_footprint_references": len(ring_layout["fiducials"]["tags"]),
    }


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = generate(args.output)
    print(json.dumps(result, indent=2, sort_keys=True))


if __name__ == "__main__":
    main()
