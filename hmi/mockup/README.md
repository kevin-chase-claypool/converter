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

The default `compare` scenario places one individual G-code and one CMYK
package in the same newest-first **Packages / Run** list. Each row displays a
large completion percentage so the two program types can be compared. In the
ETA panel, percentage complete is the largest metric, followed by remaining
time, projected finish, and moving rate.

Use the left/right arrow keys to cycle variants. The nested flow is clickable:
Home → Packages / Run explorer → single program or package carousel → selected
channel controls. Every non-Home screen has a top-left back button.

The mockup has no persistence, hardware connection, or sender access. Start,
Pause, Stop, and **Finish channel** only mutate in-memory mock state so the
layout can be exercised through active, held, stopped, and completed states.

## Individual G-code ETA

ETA is deliberately scoped to one running G-code program:

- a single-file job shows its own ETA;
- a package shows ETA only for the currently selected/running Y, C, M, or K
  program;
- there is no package-level ETA or sum across remaining channels.

Start a single program or eligible package channel to animate active elapsed
time, executed blocks, block rate, remaining time, projected finish clock, and
the 30-second moving-average estimate. The simulated block rate varies over
time so the moving average can be evaluated. Pause freezes the ETA, Resume
continues it, and advancing to another channel resets the estimator for that
new individual G-code.
