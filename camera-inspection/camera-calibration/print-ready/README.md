# Camera qualification targets — print-ready US Letter PDFs

These PDFs reproduce the generated temporary targets at their intended
physical scale on US Letter portrait paper. They are temporary qualification
targets, not permanent calibration profiles.

## Files

- `checkerboard-letter.pdf` — 10 × 7 square checkerboard, 20 mm square pitch,
  giving 9 × 6 inner corners.
- `ruler-letter.pdf` — 200 mm line with 10 mm ticks and labelled 20 mm
  intervals.
- `tags-letter.pdf` — temporary `tag36h11` IDs B00–B19, 12 mm coded squares
  and 1.5 mm modules.
- Matching `.html` and `.svg` files preserve the exact-size print source for
  the first two sheets; the tag PDF renders the canonical source SVG directly.
- `print-manifest.json` records hashes and digital verification.

## Printing

Print each PDF on matte white paper using **US Letter portrait**, **100% /
Actual Size**, black/white or grayscale, and one page per sheet. Disable
fit-to-page, shrink-to-fit, borderless scaling and poster/tiling.

The Canon TS6300 was offline during packaging, and the exact scaling behavior
through its Windows driver could not be verified. No physical sheet was
printed or measured.

After printing, measure before capture:

1. Checkerboard: measure across several adjacent 20 mm squares in both axes;
   record the mean pitch and any horizontal/vertical scale difference.
2. Ruler: measure the end marks from 0 to 200 mm with a steel rule/calipers.
   At 100% the printed span should be within paper/printer tolerance of
   200 mm; record the actual value.
3. Tags: check that the coded square is 12 mm and one module is 1.5 mm; do not
   substitute the temporary sheet for the permanent ring map.

## Digital verification

Each PDF has one 612 × 792 pt US Letter page. Rasterizing at 100 dpi gave
checkerboard square widths of 19.812–20.066 mm (one raster pixel is 0.254 mm)
and a ruler line of 200.152 mm. At 200 dpi, OpenCV decoded all twenty AprilTag
IDs 0–19 from `tags-letter.pdf`. These checks verify the generated PDF
geometry, not printer scaling or paper dimensions.
