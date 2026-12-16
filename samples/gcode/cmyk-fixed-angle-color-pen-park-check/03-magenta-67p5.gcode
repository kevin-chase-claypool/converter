(CMYK fixed-angle color-pen-change diagnostic 3/4: MAGENTA pen)
(install the actual 0.95 mm Magenta pen before this file; reuse the same registered sheet)
(do not retape or re-register; swap pens only after the previous file parks and ends)
(each file reproduces the production epilogue: full retract, G53 park, M2)
(new marker: hollow equilateral triangle, 2.5 mm circumradius)
(stations offset +11.25 deg, halfway between existing plus crosses and squares)
(ring M with Magenta pen: bed 67.5 deg, motor A 812.2437 deg, paper radius 143.0 mm)
(8 triangles every 45deg; compare this color ring with both black-pen rings)
(expected: nonzero color-ring shift relative to same-angle black-pen rings measures actual tip offset)
(outer ink radius 145.970 mm < 177.8 mm 14-inch printable radius)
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
(ring M station 1 at 11.25 deg)
G1 X25.5882 Y141.209 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X28.2242 Y137.7737 F1000 (draw)
G1 X29.8813 Y141.7742 F1000 (draw)
G1 X25.5882 Y141.209 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 2 at 56.25 deg)
G1 X-81.7562 Y119.8569 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-79.1202 Y116.4215 F1000 (draw)
G1 X-77.4632 Y120.4221 F1000 (draw)
G1 X-81.7562 Y119.8569 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 3 at 101.25 deg)
G1 X-142.562 Y28.8546 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-139.926 Y25.4193 F1000 (draw)
G1 X-138.2689 Y29.4198 F1000 (draw)
G1 X-142.562 Y28.8546 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 4 at 146.25 deg)
G1 X-121.2099 Y-78.4898 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-118.5738 Y-81.9252 F1000 (draw)
G1 X-116.9168 Y-77.9246 F1000 (draw)
G1 X-121.2099 Y-78.4898 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 5 at 191.25 deg)
G1 X-30.2076 Y-139.2956 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X-27.5716 Y-142.7309 F1000 (draw)
G1 X-25.9145 Y-138.7304 F1000 (draw)
G1 X-30.2076 Y-139.2956 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 6 at 236.25 deg)
G1 X77.1368 Y-117.9434 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X79.7729 Y-121.3788 F1000 (draw)
G1 X81.4299 Y-117.3783 F1000 (draw)
G1 X77.1368 Y-117.9434 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 7 at 281.25 deg)
G1 X137.9426 Y-26.9412 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X140.5786 Y-30.3765 F1000 (draw)
G1 X142.2357 Y-26.376 F1000 (draw)
G1 X137.9426 Y-26.9412 F1000 (draw)
M5
G65 P115 Q1 A1 W2
(ring M station 8 at 326.25 deg)
G1 X116.5905 Y80.4033 F3000 (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F1000
G1 X119.2265 Y76.9679 F1000 (draw)
G1 X120.8835 Y80.9684 F1000 (draw)
G1 X116.5905 Y80.4033 F1000 (draw)
M5
G65 P115 Q1 A1 W2
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X-10 Y-436 F3000 (park home)
M2
