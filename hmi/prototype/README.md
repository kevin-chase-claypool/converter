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

Use the floating arrows or keyboard left/right to switch variants. The surface
button switches between the 16:9 desktop console and the 720×1280 touch console.
