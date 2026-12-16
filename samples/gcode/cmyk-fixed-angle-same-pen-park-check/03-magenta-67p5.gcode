(CMYK fixed-angle inter-file-park geometry diagnostic 3/4)
(single 0.95 mm black pen; run four files in numeric order after one G65 P113)
(do not re-register between files; identity bed compensation is intentional)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: 4 mm hollow square, distinct from the existing plus crosses)
(stations offset +22.5 deg from the old plus-cross rays; reuse same sheet)
(ring M: bed 67.5 deg, motor A 812.2437 deg, paper radius 143.0 mm)
(8 squares every 45deg; each square is 4 mm in the paper frame)
(expected: all four separately printed rings share one centre in one photo)
(outer ink radius 146.092 mm < 177.8 mm 14-inch printable radius)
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
G1 X0 Y0 A812.2437 F3000 (travel)
(ring M station 1 at 22.5 deg)
G1 X1.0824 Y140.3869 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X2.6131 Y144.0824 F1000 (draw)
G1 X-1.0824 Y145.6131 F1000 (draw)
G1 X-2.6131 Y141.9176 F1000 (draw)
G1 X1.0824 Y140.3869 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 2 at 67.5 deg)
G1 X-100.0339 Y98.5031 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-98.5031 Y102.1987 F1000 (draw)
G1 X-102.1987 Y103.7294 F1000 (draw)
G1 X-103.7294 Y100.0339 F1000 (draw)
G1 X-100.0339 Y98.5031 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 3 at 112.5 deg)
G1 X-141.9176 Y-2.6131 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-140.3869 Y1.0824 F1000 (draw)
G1 X-144.0824 Y2.6131 F1000 (draw)
G1 X-145.6131 Y-1.0824 F1000 (draw)
G1 X-141.9176 Y-2.6131 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 4 at 157.5 deg)
G1 X-100.0339 Y-103.7294 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-98.5031 Y-100.0339 F1000 (draw)
G1 X-102.1987 Y-98.5031 F1000 (draw)
G1 X-103.7294 Y-102.1987 F1000 (draw)
G1 X-100.0339 Y-103.7294 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 5 at 202.5 deg)
G1 X1.0824 Y-145.6131 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X2.6131 Y-141.9176 F1000 (draw)
G1 X-1.0824 Y-140.3869 F1000 (draw)
G1 X-2.6131 Y-144.0824 F1000 (draw)
G1 X1.0824 Y-145.6131 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 6 at 247.5 deg)
G1 X102.1987 Y-103.7294 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X103.7294 Y-100.0339 F1000 (draw)
G1 X100.0339 Y-98.5031 F1000 (draw)
G1 X98.5031 Y-102.1987 F1000 (draw)
G1 X102.1987 Y-103.7294 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 7 at 292.5 deg)
G1 X144.0824 Y-2.6131 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X145.6131 Y1.0824 F1000 (draw)
G1 X141.9176 Y2.6131 F1000 (draw)
G1 X140.3869 Y-1.0824 F1000 (draw)
G1 X144.0824 Y-2.6131 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 8 at 337.5 deg)
G1 X102.1987 Y98.5031 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X103.7294 Y102.1987 F1000 (draw)
G1 X100.0339 Y103.7294 F1000 (draw)
G1 X98.5031 Y100.0339 F1000 (draw)
G1 X102.1987 Y98.5031 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
