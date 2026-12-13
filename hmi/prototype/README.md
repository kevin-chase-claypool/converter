# Dark/Futuristic UI Prototype

This is a throwaway design prototype. It is not packaged by the HMI OTA and
must not be treated as production behavior.

Question: which dark/futuristic visual language should replace the current touch
and browser consoles?

Serve it locally:

```powershell
python -m http.server 8090 --directory hmi\prototype
```

Open:

```text
http://127.0.0.1:8090/ui-directions.html?variant=A&surface=desktop
```

Variants:

- `A` Command Deck — cockpit/HUD, cyan instrument language, rotary field.
- `B` Industrial Terminal — dense monochrome terminal, amber/green status rails.
- `C` Holographic Studio — deep violet glass, large artwork stage.
- `D` Neon Forge — high-energy magenta/orange instrumentation and oversized
  progress field.
- `E` Orbital Command — clean blue aerospace-console layout and radar-style
  rotary view.
- `F` Grid Zero — sharp edge-to-edge grid, giant angle typography, and minimal
  lime/cyan linework.
- `G` Mission Timeline — time-first layout with registration, path, and park
  lanes across the print timeline.
- `H` Blueprint Frame — technical drawing surface with annotated rotary-bed
  geometry and a precise data frame.
- `I` Cyber Cabinet — physical rack/console language with segmented displays,
  beveled hardware modules, and safety-orange controls.
- `S` Aegis Synthesis — proposed combined direction based on KlipperScreen,
  StarStack, RatOS, Mainsail/Fluidd, and the complete active HMI feature set.
- `T` Ashen Covenant — a separate Diablo II-inspired fork of `S`, using an
  original black medieval visual language and the SIL OFL `Cinzel` display font.
  It uses an original procedural stone-frame SVG and does not bundle Diablo
  artwork, logos, or the proprietary Exocet font.

`S` and `T` are interactive synthesis candidates. They keep a 720×1280
touch-specific hierarchy and a wide RatOS/Mainsail-style browser hierarchy,
while preserving the active UI's monitoring, registration, camera, inspection,
tools, profiles, diagnostics, network, settings, and power workflows. Use the
prototype-only IDLE/RUNNING/HELD/FAULT controls to inspect state behavior. Their
current visual direction is pure `#000000`; safety actions retain filled danger
treatments rather than relying on hue alone.

Variant `T` reuses the complete `S` information architecture while changing the
typography, terminology, borders, status marks, and tactical tone. The local
Cinzel font and OFL license are under `assets/`.

The synthesis touch views use operator-sized type for the 7-inch, 720×1280
panel: supporting labels are at least 12 px, operational body/data copy is
15–17 px, controls are 14–16 px, and primary headings are 22–33 px. Content
scrolls vertically inside the fixed monitor while the transport controls and
six-destination navigation remain visible. `Home`, `Run`, `Register`, `Inspect`,
`Tools`, and `Settings` are directly reachable; the camera remains a Home tile.

At browser widths of 720 CSS pixels or wider, the touch frame is shown at its
native 1:1 size and the page scrolls instead of shrinking the HMI. Narrower
windows scale the frame down to avoid horizontal cropping. This keeps laptop
review honest about physical text size.

Variant `T` applies `assets/stone-frame.svg` as a CSS border image. The 12 px
outer frame and 6 px card/tile borders use chipped ashlar blocks, dark mortar,
an inset bronze seam, and small corner studs. The vector's centre is
transparent, so it adds a carved frame without replacing the pure-black panels
or reducing legibility inside the content area.

Use the floating arrows or keyboard left/right to switch variants. The surface
button switches between the 16:9 desktop console and the 720×1280 touch console.
