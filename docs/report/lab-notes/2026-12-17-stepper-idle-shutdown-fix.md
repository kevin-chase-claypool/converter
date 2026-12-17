# Lab Note: 2026-12-17 - Stepper idle shutdown caused repeatable cyan drift

## Objective

Verify the deep-swarm hypothesis that disabling X/Y stepper holding torque
during loaded M3/M5/P115 waits caused the repeatable cyan-versus-yellow
registration displacement in the CMYK portrait sets.

## Evidence before the change

- Original fam5 optical-density unmix: paper displacement
  `(-3.37,-3.73) mm` (`5.03 mm`), equivalent to machine
  `(+0.25,-5.02) mm` at cyan's parked 45 degrees.
- Prior fam4 analysis independently produced machine `(+0.09,-4.97) mm`—the
  same repeatable negative-machine-Y vector.
- Production cyan G-code: 73,163 draw segments, 50.3 m travel, 2,066 M3/M5
  cycles; every pen-down drawing movement advances machine Y positively only.
- Saved controller dump: `$1=25`, `$4=15`, `$37=0`.

Mechanism: `$1=25` deasserted the drivers roughly 25 ms after each contour
stopped. The next command spent seconds in `M3` + `G65 P115` while the
toolhead pressed/sought the pen with X/Y unpowered. Any repeatable mechanical
creep in that interval was invisible to open-loop coordinates and accumulated
across thousands of cycles. Positive-Y command loss appears on paper as
negative machine Y, matching the measured vector.

## Change and physical result

The operator changed only:

```text
$1=255    (was $1=25)
```

`$37` remained `0`; no G-code or other controller motion setting was changed
for this test. `$1=255` is the grblHAL sentinel that keeps the X/Y/Z/A stepper
drivers continuously enabled.

During the live yellow/cyan print, the operator observed that **cyan now draws
directly over the yellow registration**. The previously repeatable
approximately 5 mm negative-machine-Y displacement disappeared immediately
when the unpowered interval was removed.

## Interpretation

This is causal confirmation of unpowered loaded carriage creep during stepper
idle shutdown. It also explains why every short diagnostic passed: those
programs had only 8-32 loaded cycles, while production cyan repeated 2,066.
The G-code coordinate pipeline was never the source.

## Risks and follow-up

`$1=255` keeps all four axes energized continuously and increases holding heat
and idle power. Monitor X/Y/Z/A motor and driver temperature, especially A.
If thermal margin becomes limiting, a future test may compare the targeted
`$1=25` + `$37=3` mask, which keeps Y/A enabled while letting X/Z idle.
That targeted alternative is unqualified and should not be changed during a
production job.

Acceptance still requires the current four-color portrait to complete with
magenta and black also registered. Yellow-to-cyan was the failing pass and is
now physically confirmed.
