(CMYK fixed-angle color-pen-change diagnostic 1/4: YELLOW pen)
(install the actual 0.95 mm Yellow pen before this file; reuse the same registered sheet)
(do not retape or re-register; swap pens only after the previous file parks and ends)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: hollow equilateral triangle, 2.5 mm circumradius)
(stations offset +11.25 deg, halfway between existing plus crosses and squares)
(ring Y with Yellow pen: bed 22.5 deg, motor A 270.7479 deg, paper radius 169.0 mm)
(8 triangles every 45deg; compare this color ring with both black-pen rings)
(expected: nonzero color-ring shift relative to same-angle black-pen rings measures actual tip offset)
(outer ink radius 171.970 mm < 177.8 mm 14-inch printable radius)
(theta ratio 12.03324 motor deg per bed deg, registered G54 A0)
G21
G90
G94
G17
G54
G0 F3000
M5
G65 P115 Q0 A1 W2
(common origin)
G1 X0 Y0 A0 F3000 (travel)
(initial tilt)
G1 X0 Y0 A270.7479 F3000 (travel)
(ring Y station 1 at 11.25 deg)
G1 X139.5617 Y96.2011 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X138.9965 Y91.908 F1000 (draw)
G1 X142.997 Y93.5651 F1000 (draw)
G1 X139.5617 Y96.2011 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 2 at 56.25 deg)
G1 X32.0136 Y168.0624 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X31.4484 Y163.7693 F1000 (draw)
G1 X35.4489 Y165.4264 F1000 (draw)
G1 X32.0136 Y168.0624 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 3 at 101.25 deg)
G1 X-94.8481 Y142.8281 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-95.4133 Y138.535 F1000 (draw)
G1 X-91.4128 Y140.192 F1000 (draw)
G1 X-94.8481 Y142.8281 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 4 at 146.25 deg)
G1 X-166.7094 Y35.28 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-167.2746 Y30.9869 F1000 (draw)
G1 X-163.2741 Y32.6439 F1000 (draw)
G1 X-166.7094 Y35.28 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 5 at 191.25 deg)
G1 X-141.4751 Y-91.5817 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-142.0403 Y-95.8748 F1000 (draw)
G1 X-138.0398 Y-94.2177 F1000 (draw)
G1 X-141.4751 Y-91.5817 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 6 at 236.25 deg)
G1 X-33.927 Y-163.443 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-34.4922 Y-167.7361 F1000 (draw)
G1 X-30.4917 Y-166.079 F1000 (draw)
G1 X-33.927 Y-163.443 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 7 at 281.25 deg)
G1 X92.9347 Y-138.2087 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X92.3695 Y-142.5017 F1000 (draw)
G1 X96.37 Y-140.8447 F1000 (draw)
G1 X92.9347 Y-138.2087 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 8 at 326.25 deg)
G1 X164.796 Y-30.6606 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X164.2308 Y-34.9536 F1000 (draw)
G1 X168.2313 Y-33.2966 F1000 (draw)
G1 X164.796 Y-30.6606 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
