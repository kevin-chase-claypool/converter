# Theta Pen Plotter

The project converts paper-space vector artwork into a machine program for an
XY gantry and rotating bed while keeping the controller as the motion authority.

## Language

**Artwork**:
The operator-selected source vector file before converter placement or motion
planning.
_Avoid_: Model, object, geometry file

**Bed point**:
A point in the registered rotating-bed coordinate frame, in millimetres.
_Avoid_: Canvas point, paper pixel

**Geometry post-processing**:
The bounded preparation between flattened artwork contours and motion planning:
simplification, open-endpoint joining, intersection routing, and travel ordering.
_Avoid_: Fill, planner cleanup

**Joined contour**:
An open contour formed by connecting compatible endpoints within the configured
join tolerance.
_Avoid_: Merged shape

**Routed contour**:
A traversal through a connected set of open-contour edges, including
intersection nodes and any required retracing.
_Avoid_: TSP path, optimized contour

**Fill region**:
A closed contour set whose even-odd crossings with a scanline produce one or
more ink intervals while preserving nested holes.
_Avoid_: Bounding box, image mask

**Hatch scanline**:
One straight sampling line in a rotated fill frame that is clipped to fill-region
intervals and converted back into a two-point drawing move.
_Avoid_: Fill row, raster line

**Machine position**:
The emitted X/Y millimetres and A motor-shaft degrees sent to grblHAL.
_Avoid_: Bed angle for the raw A value

**Motion event**:
One ordered travel, pen transition, or drawing action with its start and end
machine positions and associated bed point.
_Avoid_: Move command only, preview move

**Motion program**:
The complete ordered motion events, diagnostics, estimated duration, and
registration plan produced for one artwork.
_Avoid_: Preview data, G-code

**Planned job**:
The saved G-code file and its immutable planning/profile identity.
_Avoid_: Motion program, controller job

**G-code readback**:
Reconstruction of a motion program from saved G-code, used to verify that preview
and output are based on the same executable commands.
_Avoid_: Replanning

**Planned-motion playback**:
A non-authoritative visual projection of a motion program that can animate,
pause, restart, and report position without controlling the machine.
_Avoid_: Live machine view, controller playback

**Registration plan**:
The controller-owned P1XX sequence required by the selected bed-motion mode.
The converter describes it but does not execute it.
_Avoid_: Registration command in every program

**Native planner capability**:
The explicit subset of typed artwork, geometry, fill, machine, and theta
settings that a native planner adapter can handle without approximation.
_Avoid_: Supported mode

**Python fallback**:
The authoritative legacy converter adapter used when the native capability
does not cover the selected artwork or settings.
_Avoid_: Temporary converter
