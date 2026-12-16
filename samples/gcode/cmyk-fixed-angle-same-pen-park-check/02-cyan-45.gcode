(CMYK fixed-angle inter-file-park geometry diagnostic 2/4)
(single 0.95 mm black pen; run four files in numeric order after one G65 P113)
(do not re-register between files; identity bed compensation is intentional)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: 4 mm hollow square, distinct from the existing plus crosses)
(stations offset +22.5 deg from the old plus-cross rays; reuse same sheet)
(ring C: bed 45.0 deg, motor A 541.4958 deg, paper radius 156.0 mm)
(8 squares every 45deg; each square is 4 mm in the paper frame)
(expected: all four separately printed rings share one centre in one photo)
(outer ink radius 159.092 mm < 177.8 mm 14-inch printable radius)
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
(ring C station 1 at 22.5 deg)
G1 X59.6986 Y141.2968 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X62.527 Y144.1252 F1000 (draw)
G1 X59.6986 Y146.9536 F1000 (draw)
G1 X56.8702 Y144.1252 F1000 (draw)
G1 X59.6986 Y141.2968 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 2 at 67.5 deg)
G1 X-59.6986 Y141.2968 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-56.8702 Y144.1252 F1000 (draw)
G1 X-59.6986 Y146.9536 F1000 (draw)
G1 X-62.527 Y144.1252 F1000 (draw)
G1 X-59.6986 Y141.2968 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 3 at 112.5 deg)
G1 X-144.1252 Y56.8702 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-141.2968 Y59.6986 F1000 (draw)
G1 X-144.1252 Y62.527 F1000 (draw)
G1 X-146.9536 Y59.6986 F1000 (draw)
G1 X-144.1252 Y56.8702 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 4 at 157.5 deg)
G1 X-144.1252 Y-62.527 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-141.2968 Y-59.6986 F1000 (draw)
G1 X-144.1252 Y-56.8702 F1000 (draw)
G1 X-146.9536 Y-59.6986 F1000 (draw)
G1 X-144.1252 Y-62.527 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 5 at 202.5 deg)
G1 X-59.6986 Y-146.9536 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-56.8702 Y-144.1252 F1000 (draw)
G1 X-59.6986 Y-141.2968 F1000 (draw)
G1 X-62.527 Y-144.1252 F1000 (draw)
G1 X-59.6986 Y-146.9536 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 6 at 247.5 deg)
G1 X59.6986 Y-146.9536 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X62.527 Y-144.1252 F1000 (draw)
G1 X59.6986 Y-141.2968 F1000 (draw)
G1 X56.8702 Y-144.1252 F1000 (draw)
G1 X59.6986 Y-146.9536 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 7 at 292.5 deg)
G1 X144.1252 Y-62.527 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X146.9536 Y-59.6986 F1000 (draw)
G1 X144.1252 Y-56.8702 F1000 (draw)
G1 X141.2968 Y-59.6986 F1000 (draw)
G1 X144.1252 Y-62.527 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring C station 8 at 337.5 deg)
G1 X144.1252 Y56.8702 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X146.9536 Y59.6986 F1000 (draw)
G1 X144.1252 Y62.527 F1000 (draw)
G1 X141.2968 Y59.6986 F1000 (draw)
G1 X144.1252 Y56.8702 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
