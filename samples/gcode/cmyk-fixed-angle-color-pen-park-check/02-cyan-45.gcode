(CMYK fixed-angle color-pen-change diagnostic 2/4: CYAN pen)
(install the actual 0.95 mm Cyan pen before this file; reuse the same registered sheet)
(do not retape or re-register; swap pens only after the previous file parks and ends)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: hollow equilateral triangle, 2.5 mm circumradius)
(stations offset +11.25 deg, halfway between existing plus crosses and squares)
(ring C with Cyan pen: bed 45.0 deg, motor A 541.4958 deg, paper radius 156.0 mm)
(8 triangles every 45deg; compare this color ring with both black-pen rings)
(expected: nonzero color-ring shift relative to same-angle black-pen rings measures actual tip offset)
(outer ink radius 158.970 mm < 177.8 mm 14-inch printable radius)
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
G1 X0 Y0 A541.4958 F3000 (travel)
(ring C station 1 at 11.25 deg)
G1 X84.9012 Y131.477 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X86.0219 Y127.2944 F1000 (draw)
G1 X89.0838 Y130.3563 F1000 (draw)
G1 X84.9012 Y131.477 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 2 at 56.25 deg)
G1 X-32.2019 Y154.7703 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-31.0811 Y150.5877 F1000 (draw)
G1 X-28.0193 Y153.6496 F1000 (draw)
G1 X-32.2019 Y154.7703 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 3 at 101.25 deg)
G1 X-131.477 Y88.4367 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-130.3563 Y84.2541 F1000 (draw)
G1 X-127.2944 Y87.316 F1000 (draw)
G1 X-131.477 Y88.4367 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 4 at 146.25 deg)
G1 X-154.7703 Y-28.6663 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-153.6496 Y-32.8489 F1000 (draw)
G1 X-150.5877 Y-29.787 F1000 (draw)
G1 X-154.7703 Y-28.6663 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 5 at 191.25 deg)
G1 X-88.4367 Y-127.9415 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-87.316 Y-132.1241 F1000 (draw)
G1 X-84.2541 Y-129.0622 F1000 (draw)
G1 X-88.4367 Y-127.9415 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 6 at 236.25 deg)
G1 X28.6663 Y-151.2347 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X29.787 Y-155.4173 F1000 (draw)
G1 X32.8489 Y-152.3555 F1000 (draw)
G1 X28.6663 Y-151.2347 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 7 at 281.25 deg)
G1 X127.9415 Y-84.9012 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X129.0622 Y-89.0838 F1000 (draw)
G1 X132.1241 Y-86.0219 F1000 (draw)
G1 X127.9415 Y-84.9012 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 8 at 326.25 deg)
G1 X151.2347 Y32.2019 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X152.3555 Y28.0193 F1000 (draw)
G1 X155.4173 Y31.0811 F1000 (draw)
G1 X151.2347 Y32.2019 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
