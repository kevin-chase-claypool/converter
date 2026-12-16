(CMYK fixed-angle inter-file-park geometry diagnostic 4/4)
(single 0.95 mm black pen; run four files in numeric order after one G65 P113)
(do not re-register between files; identity bed compensation is intentional)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: 4 mm hollow square, distinct from the existing plus crosses)
(stations offset +22.5 deg from the old plus-cross rays; reuse same sheet)
(ring K: bed 0.0 deg, motor A 0.0000 deg, paper radius 130.0 mm)
(8 squares every 45deg; each square is 4 mm in the paper frame)
(expected: all four separately printed rings share one centre in one photo)
(outer ink radius 133.093 mm < 177.8 mm 14-inch printable radius)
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
(ring K station 1 at 22.5 deg)
G1 X118.1043 Y47.7488 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X122.1043 Y47.7488 F1000 (draw)
G1 X122.1043 Y51.7488 F1000 (draw)
G1 X118.1043 Y51.7488 F1000 (draw)
G1 X118.1043 Y47.7488 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 2 at 67.5 deg)
G1 X47.7488 Y118.1043 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X51.7488 Y118.1043 F1000 (draw)
G1 X51.7488 Y122.1043 F1000 (draw)
G1 X47.7488 Y122.1043 F1000 (draw)
G1 X47.7488 Y118.1043 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 3 at 112.5 deg)
G1 X-51.7488 Y118.1043 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-47.7488 Y118.1043 F1000 (draw)
G1 X-47.7488 Y122.1043 F1000 (draw)
G1 X-51.7488 Y122.1043 F1000 (draw)
G1 X-51.7488 Y118.1043 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 4 at 157.5 deg)
G1 X-122.1043 Y47.7488 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-118.1043 Y47.7488 F1000 (draw)
G1 X-118.1043 Y51.7488 F1000 (draw)
G1 X-122.1043 Y51.7488 F1000 (draw)
G1 X-122.1043 Y47.7488 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 5 at 202.5 deg)
G1 X-122.1043 Y-51.7488 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-118.1043 Y-51.7488 F1000 (draw)
G1 X-118.1043 Y-47.7488 F1000 (draw)
G1 X-122.1043 Y-47.7488 F1000 (draw)
G1 X-122.1043 Y-51.7488 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 6 at 247.5 deg)
G1 X-51.7488 Y-122.1043 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-47.7488 Y-122.1043 F1000 (draw)
G1 X-47.7488 Y-118.1043 F1000 (draw)
G1 X-51.7488 Y-118.1043 F1000 (draw)
G1 X-51.7488 Y-122.1043 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 7 at 292.5 deg)
G1 X47.7488 Y-122.1043 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X51.7488 Y-122.1043 F1000 (draw)
G1 X51.7488 Y-118.1043 F1000 (draw)
G1 X47.7488 Y-118.1043 F1000 (draw)
G1 X47.7488 Y-122.1043 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring K station 8 at 337.5 deg)
G1 X118.1043 Y-51.7488 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X122.1043 Y-51.7488 F1000 (draw)
G1 X122.1043 Y-47.7488 F1000 (draw)
G1 X118.1043 Y-47.7488 F1000 (draw)
G1 X118.1043 Y-51.7488 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
