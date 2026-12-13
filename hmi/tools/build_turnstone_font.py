#!/usr/bin/env python3
"""Build the OFL Turnstone Cinzel font with crossed O and o glyphs."""

from __future__ import annotations

from pathlib import Path

from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "assets" / "Cinzel-VariableFont_wght.ttf"
OUTPUT = ROOT / "assets" / "TurnstoneCinzel-Regular.ttf"
INSTANCE_WEIGHT = 700


def rectangle(x0: float, y0: float, x1: float, y1: float) -> tuple[tuple[float, float], ...]:
    return ((x0, y0), (x1, y0), (x1, y1), (x0, y1))


def add_crossbars(
    font: TTFont,
    character: str,
    *,
    inset_x: float,
    inset_top: float,
    inset_bottom: float,
    thickness: float,
) -> None:
    cmap = font.getBestCmap()
    glyph_name = cmap[ord(character)]
    glyph_set = font.getGlyphSet()
    source_glyph = glyph_set[glyph_name]

    bounds_pen = BoundsPen(glyph_set)
    source_glyph.draw(bounds_pen)
    if bounds_pen.bounds is None:
        raise ValueError(f"{character} glyph has no bounds")

    x_min, y_min, x_max, y_max = bounds_pen.bounds
    width = x_max - x_min
    height = y_max - y_min
    center_x = (x_min + x_max) / 2
    center_y = (y_min + y_max) / 2
    half_thickness = thickness / 2

    horizontal = rectangle(
        x_min + (width * inset_x),
        center_y - half_thickness,
        x_max - (width * inset_x),
        center_y + half_thickness,
    )
    vertical = rectangle(
        center_x - half_thickness,
        y_min + (height * inset_bottom),
        center_x + half_thickness,
        y_max - (height * inset_top),
    )

    pen = TTGlyphPen(glyph_set)
    source_glyph.draw(pen)
    for contour in (horizontal, vertical):
        pen.moveTo(contour[0])
        for point in contour[1:]:
            pen.lineTo(point)
        pen.closePath()
    font["glyf"][glyph_name] = pen.glyph()


def rename_font(font: TTFont) -> None:
    replacements = {
        1: "Turnstone Cinzel",  # Family
        2: "Regular",  # Subfamily
        4: "Turnstone Cinzel Regular",  # Full name
        6: "TurnstoneCinzel-Regular",  # PostScript name
        16: "Turnstone Cinzel",  # Typographic family
        17: "Regular",  # Typographic subfamily
    }
    for name_id, value in replacements.items():
        font["name"].setName(value, name_id, 3, 1, 0x409)
        font["name"].setName(value, name_id, 1, 0, 0)

    font["name"].setName(
        "Derived from Cinzel for the Theta Turnstone plotter interface. "
        "The original and modified font are licensed under the SIL Open Font "
        "License 1.1.",
        10,
        3,
        1,
        0x409,
    )
    font["OS/2"].usWeightClass = INSTANCE_WEIGHT


def main() -> None:
    source = TTFont(SOURCE)
    static = instantiateVariableFont(
        source,
        {"wght": INSTANCE_WEIGHT},
        inplace=False,
        optimize=False,
    )

    add_crossbars(
        static,
        "O",
        inset_x=0.27,
        inset_top=0.22,
        inset_bottom=0.22,
        thickness=68,
    )
    add_crossbars(
        static,
        "o",
        inset_x=0.27,
        inset_top=0.22,
        inset_bottom=0.26,
        thickness=50,
    )
    rename_font(static)
    static["head"].modified = static["head"].created
    static.recalcBBoxes = True
    static.recalcTimestamp = False
    static.save(OUTPUT)
    print(f"Wrote {OUTPUT}")


if __name__ == "__main__":
    main()
