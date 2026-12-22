# Lab Note: 2026-12-21 - Apply staged OTA and reduce Y/A acceleration

## Objective

After the operator confirmed that `plotropolis-1908.gcode` had finished and
the plotter was ready, apply the staged Sender/HMI releases and reduce Y and A
acceleration without changing X acceleration.

## Configuration

- Windows Converter V2 worktree: `v2/csharp-desktop`, deployed artifact source
  commit `097e7618`.
- Pi Sender transport: `grblHAL Telnet`, `10.10.10.2:23`, configured
  desktop-ready authority and exact `ZA` input baseline.
- Staged Sender: `097e7618-dirty-20261222004726`.
- Staged HMI: `097e7618-dirty-20261222004744`.
- Approved controller changes: `$121=255`, `$123=4500`; `$120` unchanged at
  `420`.

## Procedure and evidence

1. The live gate reported controller `Idle`, `Connected`, fresh telemetry, no
   active job, and no owner lease.
2. Local SHA-256 values matched the staged manifest for both archives.
3. The Sender installer activated the staged archive, preserved
   `/etc/converter-v2/sender.env`, passed health, retained rollback
   `5a6d3599-dirty-20261221225203`, and removed temporary upload files.
4. The HMI installer verified every bundled SHA-256 entry, activated the
   staged release, retained rollback `78468286-dirty-20261221230542`, and
   confirmed the web, settings, camera, display-power, battery-guard, kiosk,
   and Sender services active.
5. Live touch and desktop routes returned HTTP `200`. The live CSS contained
   the `600px` phone breakpoint, the desktop JavaScript contained the
   Operator summary, and `live-preview.js` contained the plasma view.
6. Sender was stopped briefly for exclusive controller access. Before any
   write, `$$` reported:

   ```text
   $120=420.0 $121=300.0 $123=6000.0
   ```

7. Writes `$121=255` and `$123=4500` each returned `ok`. A post-write `$$`
   query reported:

   ```text
   $120=420.0 $121=255.0 $123=4500.0
   ```

8. The exit trap restarted Sender. Its health endpoint returned
   `grblhal-telnet`, `hasHardwareAuthority=true`, `Connected`, fresh `Idle`,
   and no active job or error.

## Interpretation

The software bundles and controller motion limits are live. The completed
reference plot ran under the prior limits, so the next plot is the first
loaded test of `$121=255` and `$123=4500`.

## Decisions and next action

Run a controlled loaded plot and compare tooth-skip behavior, registration,
finish time, and motion quality. Confirm new G-code headers state
`(A limits assumed 30000 motor deg/min, 4500 motor deg/s^2)`.
