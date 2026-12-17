(center-magnet eccentricity check - fixed western perimeter tape measurement)
(keep pen clear/full-retracted at the normal G53 home park for the whole test)
(do not change X/Y or move/retape the sheet between measurements)
(at every M0: tape-measure magnet to the fixed WESTERN bed/paper perimeter in mm)
(record raw reading, then press Cycle Start to make the next 22.5 degree turn)
(M0 is the controller's verified program pause; axes stay powered and stationary)
(0.0 deg baseline, then 22.5 deg steps through 360.0 deg; final M0 takes 360 reading)
(constant distance = magnet centered; sinusoidal variation = embedded magnet off-axis)
(theta ratio 12.03324 motor deg per bed deg; A moves only; no drawing)
G21
G90
G94
G17
G54
G0 F3000
M5
G65 P115 Q0 A1 W2
(full retract before parking; remains retracted through the complete measurement series)
M65 P0
G65 P115 Q0 A3 W1
M64 P0
(normal production park; XY now remain fixed for every A turn)
G53 G1 X-10 Y-436 F3000 (park home)
G4 P1

(MEASUREMENT 01/17: bed 0.0 deg = motor A 0.0000 deg)
(return only A to registered zero before baseline)
(A-only rotation; X/Y stay parked)
G1 A0 F3000 (travel)
G4 P1
M0 (MEASURE 0.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 02/17: bed 22.5 deg = motor A 270.7479 deg)
(A-only rotation; X/Y stay parked)
G1 A270.7479 F3000 (travel)
G4 P1
M0 (MEASURE 22.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 03/17: bed 45.0 deg = motor A 541.4958 deg)
(A-only rotation; X/Y stay parked)
G1 A541.4958 F3000 (travel)
G4 P1
M0 (MEASURE 45.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 04/17: bed 67.5 deg = motor A 812.2437 deg)
(A-only rotation; X/Y stay parked)
G1 A812.2437 F3000 (travel)
G4 P1
M0 (MEASURE 67.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 05/17: bed 90.0 deg = motor A 1082.9916 deg)
(A-only rotation; X/Y stay parked)
G1 A1082.9916 F3000 (travel)
G4 P1
M0 (MEASURE 90.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 06/17: bed 112.5 deg = motor A 1353.7395 deg)
(A-only rotation; X/Y stay parked)
G1 A1353.7395 F3000 (travel)
G4 P1
M0 (MEASURE 112.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 07/17: bed 135.0 deg = motor A 1624.4874 deg)
(A-only rotation; X/Y stay parked)
G1 A1624.4874 F3000 (travel)
G4 P1
M0 (MEASURE 135.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 08/17: bed 157.5 deg = motor A 1895.2353 deg)
(A-only rotation; X/Y stay parked)
G1 A1895.2353 F3000 (travel)
G4 P1
M0 (MEASURE 157.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 09/17: bed 180.0 deg = motor A 2165.9832 deg)
(A-only rotation; X/Y stay parked)
G1 A2165.9832 F3000 (travel)
G4 P1
M0 (MEASURE 180.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 10/17: bed 202.5 deg = motor A 2436.7311 deg)
(A-only rotation; X/Y stay parked)
G1 A2436.7311 F3000 (travel)
G4 P1
M0 (MEASURE 202.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 11/17: bed 225.0 deg = motor A 2707.4790 deg)
(A-only rotation; X/Y stay parked)
G1 A2707.479 F3000 (travel)
G4 P1
M0 (MEASURE 225.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 12/17: bed 247.5 deg = motor A 2978.2269 deg)
(A-only rotation; X/Y stay parked)
G1 A2978.2269 F3000 (travel)
G4 P1
M0 (MEASURE 247.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 13/17: bed 270.0 deg = motor A 3248.9748 deg)
(A-only rotation; X/Y stay parked)
G1 A3248.9748 F3000 (travel)
G4 P1
M0 (MEASURE 270.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 14/17: bed 292.5 deg = motor A 3519.7227 deg)
(A-only rotation; X/Y stay parked)
G1 A3519.7227 F3000 (travel)
G4 P1
M0 (MEASURE 292.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 15/17: bed 315.0 deg = motor A 3790.4706 deg)
(A-only rotation; X/Y stay parked)
G1 A3790.4706 F3000 (travel)
G4 P1
M0 (MEASURE 315.0 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 16/17: bed 337.5 deg = motor A 4061.2185 deg)
(A-only rotation; X/Y stay parked)
G1 A4061.2185 F3000 (travel)
G4 P1
M0 (MEASURE 337.5 deg: magnet to WEST perimeter mm; Cycle Start next)

(MEASUREMENT 17/17: bed 360.0 deg = motor A 4331.9664 deg)
(A-only rotation; X/Y stay parked)
G1 A4331.9664 F3000 (travel)
G4 P1
M0 (MEASURE 360.0 deg return control: magnet to WEST perimeter mm; Cycle Start finishes)

(measurement complete; pen stayed parked and clear throughout)
M5
G65 P115 Q0 A1 W2
G4 P1
M2
