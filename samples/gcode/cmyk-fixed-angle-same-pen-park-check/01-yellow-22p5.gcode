(CMYK fixed-angle inter-file-park geometry diagnostic 1/4)
(single 0.95 mm black pen; run four files in numeric order after one G65 P113)
(do not re-register between files; identity bed compensation is intentional)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: 4 mm hollow square, distinct from the existing plus crosses)
(stations offset +22.5 deg from the old plus-cross rays; reuse same sheet)
(ring Y: bed 22.5 deg, motor A 270.7479 deg, paper radius 169.0 mm)
(8 squares every 45deg; each square is 4 mm in the paper frame)
(expected: all four separately printed rings share one centre in one photo)
(outer ink radius 172.092 mm < 177.8 mm 14-inch printable radius)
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
(ring Y station 1 at 22.5 deg)
G1 X118.4187 Y116.8879 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X122.1142 Y118.4187 F1000 (draw)
G1 X120.5834 Y122.1142 F1000 (draw)
G1 X116.8879 Y120.5834 F1000 (draw)
G1 X118.4187 Y116.8879 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 2 at 67.5 deg)
G1 X-1.0824 Y166.3869 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X2.6131 Y167.9176 F1000 (draw)
G1 X1.0824 Y171.6131 F1000 (draw)
G1 X-2.6131 Y170.0824 F1000 (draw)
G1 X-1.0824 Y166.3869 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 3 at 112.5 deg)
G1 X-120.5834 Y116.8879 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-116.8879 Y118.4187 F1000 (draw)
G1 X-118.4187 Y122.1142 F1000 (draw)
G1 X-122.1142 Y120.5834 F1000 (draw)
G1 X-120.5834 Y116.8879 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 4 at 157.5 deg)
G1 X-170.0824 Y-2.6131 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-166.3869 Y-1.0824 F1000 (draw)
G1 X-167.9176 Y2.6131 F1000 (draw)
G1 X-171.6131 Y1.0824 F1000 (draw)
G1 X-170.0824 Y-2.6131 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 5 at 202.5 deg)
G1 X-120.5834 Y-122.1142 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-116.8879 Y-120.5834 F1000 (draw)
G1 X-118.4187 Y-116.8879 F1000 (draw)
G1 X-122.1142 Y-118.4187 F1000 (draw)
G1 X-120.5834 Y-122.1142 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 6 at 247.5 deg)
G1 X-1.0824 Y-171.6131 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X2.6131 Y-170.0824 F1000 (draw)
G1 X1.0824 Y-166.3869 F1000 (draw)
G1 X-2.6131 Y-167.9176 F1000 (draw)
G1 X-1.0824 Y-171.6131 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 7 at 292.5 deg)
G1 X118.4187 Y-122.1142 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X122.1142 Y-120.5834 F1000 (draw)
G1 X120.5834 Y-116.8879 F1000 (draw)
G1 X116.8879 Y-118.4187 F1000 (draw)
G1 X118.4187 Y-122.1142 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring Y station 8 at 337.5 deg)
G1 X167.9176 Y-2.6131 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X171.6131 Y-1.0824 F1000 (draw)
G1 X170.0824 Y2.6131 F1000 (draw)
G1 X166.3869 Y1.0824 F1000 (draw)
G1 X167.9176 Y-2.6131 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
