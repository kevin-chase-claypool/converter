# Parallel HMI Mockup

This directory is a maintained, local-only UI mockup for evaluating HMI
workflow and layout changes without deploying to RPI4-HMI or touching the
sender. It is intentionally independent from production `hmi/app.js`.

## Run

```powershell
python hmi\mockup\serve_mockup.py
```

Open:

```text
http://127.0.0.1:8877/index.html?variant=A
```

The floating bar switches between three structurally different variants and
selects reusable mock scenarios:

- `A` — Coverflow Carousel
- `B` — Filmstrip + Command Dock
- `C` — Rolodex Folder Stack

Use the left/right arrow keys to cycle variants. The nested flow is clickable:
Home → Packages / Run explorer → single program or package carousel → selected
channel controls. Every non-Home screen has a top-left back button.

The mockup has no persistence, hardware connection, or sender access. Start,
Pause, Stop, and **Finish channel** only mutate in-memory mock state so the
layout can be exercised through active, held, stopped, and completed states.
