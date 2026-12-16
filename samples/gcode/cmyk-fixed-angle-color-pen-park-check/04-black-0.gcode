(CMYK fixed-angle color-pen-change diagnostic 4/4: BLACK pen)
(install the actual 0.95 mm Black pen before this file; reuse the same registered sheet)
(do not retape or re-register; swap pens only after the previous file parks and ends)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: hollow equilateral triangle, 2.5 mm circumradius)
(stations offset +11.25 deg, halfway between existing plus crosses and squares)
(ring K with Black pen: bed 0.0 deg, motor A 0.0000 deg, paper radius 130.0 mm)
(8 triangles every 45deg; compare this color ring with both black-pen rings)
(expected: nonzero color-ring shift relative to same-angle black-pen rings measures actual tip offset)
(outer ink radius 132.970 mm < 177.8 mm 14-inch printable radius)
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
(ring K station 1 at 11.25 deg)
G1 X127.5021 Y27.8617 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X125.337 Y24.1117 F1000 (draw)
G1 X129.6671 Y24.1117 F1000 (draw)
G1 X127.5021 Y27.8617 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 2 at 56.25 deg)
G1 X72.2241 Y110.591 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X70.0591 Y106.841 F1000 (draw)
G1 X74.3892 Y106.841 F1000 (draw)
G1 X72.2241 Y110.591 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 3 at 101.25 deg)
G1 X-25.3617 Y130.0021 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-27.5268 Y126.2521 F1000 (draw)
G1 X-23.1967 Y126.2521 F1000 (draw)
G1 X-25.3617 Y130.0021 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 4 at 146.25 deg)
G1 X-108.091 Y74.7241 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-110.2561 Y70.9741 F1000 (draw)
G1 X-105.926 Y70.9741 F1000 (draw)
G1 X-108.091 Y74.7241 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 5 at 191.25 deg)
G1 X-127.5021 Y-22.8617 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-129.6671 Y-26.6117 F1000 (draw)
G1 X-125.337 Y-26.6117 F1000 (draw)
G1 X-127.5021 Y-22.8617 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 6 at 236.25 deg)
G1 X-72.2241 Y-105.591 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-74.3892 Y-109.341 F1000 (draw)
G1 X-70.0591 Y-109.341 F1000 (draw)
G1 X-72.2241 Y-105.591 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 7 at 281.25 deg)
G1 X25.3617 Y-125.0021 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X23.1967 Y-128.7521 F1000 (draw)
G1 X27.5268 Y-128.7521 F1000 (draw)
G1 X25.3617 Y-125.0021 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 8 at 326.25 deg)
G1 X108.091 Y-69.7241 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X105.926 Y-73.4741 F1000 (draw)
G1 X110.2561 Y-73.4741 F1000 (draw)
G1 X108.091 Y-69.7241 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
