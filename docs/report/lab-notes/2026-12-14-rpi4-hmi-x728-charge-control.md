# Lab Note: 2026-12-14 - RPI4-HMI X728 V2.5 charge control

## Objective

Identify the installed Pi HMI UPS, verify its I²C fuel gauge and GPIO16
charge-control polarity, and confirm that the 80% charge guard survives a
full system reboot without allowing charging above the configured cap.

## Configuration

- Hardware revisions: Raspberry Pi 4 Model B Rev 1.5, 2 GB, with a Geekworm
  X728 V2.5 two-cell 18650 UPS; no battery cell model or mAh marking was
  recorded.
- Wiring/pin map: Pi 40-pin header GPIO2/GPIO3 = I²C1 SDA/SCL, GPIO16 = X728
  `CHG Ctrl`; MAX17043 at `0x36`; DS1307 RTC at `0x68`. `Auto ON` position A
  NW(1)–NE(2) remains fitted; `CHG Ctrl` position B SW(3)–SE(4) is open.
- OS/kernel: Debian 13 (Trixie) arm64, Linux `6.18.60+rpt-rpi-v8`.
- Guard: `hmi/pi/xytheta-battery-guard.py`, SHA-256
  `81ce52491b29b0295d85e56b641957e54bf5f3af88ad59c544ec60be3f9fdf80`,
  installed at `/home/rpi/xytheta-hmi/xytheta-battery-guard.py`.
- Instruments: MAX17043 VCELL/SOC reads and `pinctrl get 16`; no external
  multimeter or current shunt was attached during this remote session.

## Code, commands, and configuration used

The persistent boot configuration was produced by
`sudo raspi-config nonint do_i2c 0`:

```text
dtparam=i2c_arm=on
```

The module-load file `/etc/modules-load.d/xytheta-battery.conf` contains:

```text
i2c-dev
```

The deployed unit and key service settings were:

```text
ExecStart=/usr/bin/python3 /home/rpi/xytheta-hmi/xytheta-battery-guard.py
WorkingDirectory=/run/xytheta-battery
StateDirectory=xytheta-battery
RuntimeDirectory=xytheta-battery
```

The controlled GPIO polarity sequence, with the guard stopped, used the
following logic through `lgpio` and the same MAX17043 reader:

```python
g = Max17043FuelGauge()
for _ in range(4):
    g.read()
    time.sleep(3)
h = lgpio.gpiochip_open(0)
lgpio.gpio_claim_output(h, 16, 1, 0)  # high = charging enabled
for _ in range(5):
    g.read()
    time.sleep(2)
lgpio.gpio_write(h, 16, 0)            # low = charging disabled
for _ in range(5):
    g.read()
    time.sleep(2)
lgpio.gpio_free(h, 16)
lgpio.gpiochip_close(h)
```

`Max17043FuelGauge` is the class in the installed guard file; its observed
register decode unit test matches `0xcfc0`/`0x603c` to `4.155 V` / `96.234%`.

## Procedure

1. Power down the Pi/X728, remove only the south `CHG Ctrl` jumper (pins 3–4),
   and allow RPI4-HMI to boot.
2. Enable I²C1 persistently with `raspi-config nonint do_i2c 0`, apply the
   runtime `i2c1` overlay for the current boot, load `i2c-dev`, and scan
   `/dev/i2c-1`.
3. Read MAX17043 VCELL/SOC and VERSION/CONFIG registers.
4. Install and enable `xytheta-battery-guard.service`; verify GPIO16 is driven
   output-low and charging is reported disabled above 80%.
5. Stop the guard, record four low samples, drive GPIO16 high for 10 seconds,
   record five samples, drive it low for 10 seconds, record five samples, then
   restart the guard.
6. Reboot, wait for SSH, and verify persistent `/dev/i2c-1`, service state,
   status JSON, and GPIO16 output-low state.
7. With the Pi running and the guard active, remove external 5 V from the X728
   input without powering down the Pi. Confirm power-loss detection (`GPIO6`
   high) and track the discharge through the 80% and 75% thresholds.
8. After the guard logs the resume transition at or below 75%, restore external
   power and track the charge through the stop transition at or above 80%.

## Results

I²C scan found only `0x36` and `0x68`. MAX17043 VCELL was `0xcfc0`
(`4.155 V`), SOC was `0x603c` (`96.23%`), VERSION was `0x0002`, and CONFIG was
`0x9700` before the guard was installed.

| GPIO16 state | Samples (cell voltage) | Observed result |
|---|---|---|
| Released/low | `4.1538, 4.1538, 4.1538, 4.1538 V` | Charging disabled baseline; SOC `95.92%` |
| Driven high | `4.1538, 4.2275, 4.2287, 4.2287, 4.2275 V` | Charger enabled; cell terminal rose about `73 mV` |
| Driven low | `4.2275, 4.1600, 4.1588, 4.1575, 4.1575 V` | Charger disabled; cell fell about `70 mV` |

The immediate first high sample retained the previous reading; the subsequent
samples settled at the higher charger voltage. After the guard was restarted,
it drove GPIO16 output-low (`pinctrl`: `16: op -- pd | lo`) and reported
`95.92%` / `4.154 V`, `charging_enabled:false`.

After a full system reboot:

- `raspi-config nonint get_i2c` returned `0`.
- `/dev/i2c-1` existed.
- `xytheta-battery-guard.service` was enabled and active.
- GPIO16 was `op -- pd | lo` (output low).
- `/run/xytheta-battery/status.json` reported `ok:true`, `percent:96.08`,
  `voltage_volts:4.155`, `charging_enabled:false`,
  `reason:at-or-above-stop-threshold`.
- The service continued refreshing the status file after its 30-second poll
  interval.
- After `systemctl kill -s KILL`, systemd restarted the guard five seconds
  later (PID 645 → 1603); GPIO16 stayed output low and the restarted process
  reported `96.08%` / `4.155 V`, charging disabled.

### Physical 75/80 cycle

After the owner removed external power from the X728 input, `GPIO6` read high
(power loss) and the pack discharged under the Pi's load. Live samples were:

| Time (CST) | SOC | GPIO16 / guard state |
|---|---:|---|
| 12:24:01 | `96.08%` | Output low; charging disabled |
| 12:39:54 | `94.81%` | On battery; charging disabled |
| 12:52:50 | `90.22%` | On battery; charging disabled |
| 13:10:16 | `84.91%` | On battery; charging disabled |
| 13:33:17 | `79.93%` | On battery; charging disabled inside the dead band |
| 13:55:01 | `74.88%` | **Charging enabled**; guard logged resume at `3.922 V` |
| 14:50:02 | `80.26%` | **Charging disabled**; guard logged stop at `4.144 V` |
| 15:08:34 | `81.73%` | External power present; GPIO16 still output low at `4.050 V` |

The `79.93%` reading confirmed that the guard held the prior disabled state
through the 75–80% dead band. At `74.88%` it drove GPIO16 high and logged:

```text
Dec 14 13:55:01 RPI4-HMI python3[1603]: battery-guard: SoC=74.88% cell=3.922 V charging=enabled reason=at-or-below-resume-threshold
Dec 14 14:50:02 RPI4-HMI python3[1603]: battery-guard: SoC=80.26% cell=4.144 V charging=disabled reason=at-or-above-stop-threshold
```

External power was restored between those two transitions. After the stop
transition, GPIO16 remained output low and the persisted state remained
disabled. The MAX17043 percentage estimate later settled upward to `81.73%`
even as cell voltage fell from `4.144 V` to `4.050 V`; no charging transition
occurred. The guard will keep charging disabled until a subsequent reading is
at or below 75%.

The local unit suite passed all 8 tests in
`hmi/tests/test_battery_guard.py`, including the 75% resume, 80% stop, dead-band
hold, persisted-state restore, corrupt-state fail-closed, and I²C-error cases.

## Difficulties and corrective actions

- The first systemd run failed with `xCreatePipe` / `.lgd-nfy-3` missing.
  The Python `lgpio` module creates its notification FIFO in the process
  working directory, and the hardened unit had a read-only `/` working
  directory. Setting `WorkingDirectory=/run/xytheta-battery` fixed it; an
  explicit restart and the later system reboot both logged a valid battery
  decision with no `lgpio` error.
- Geekworm's official X728 V2.5 script page says GPIO16 high enables charging
  and low disables it, while a third-party X120x community driver lists the
  opposite convention. The direct low/high/low terminal-voltage test above
  confirmed the official convention on this board.
- A diagnostic import initially omitted `sys.modules` registration before
  loading the hyphenated script as a module and hit dataclass processing.
  Adding the module registration fixed the harness; it did not change the
  installed service or hardware behavior.

## Interpretation

The X728 V2.5 is controllable as installed. With the `CHG Ctrl` jumper open,
GPIO16 high causes the charger to raise the cell terminal toward its full
voltage, and GPIO16 low removes that charging voltage. The deployed guard
therefore has real control authority.

The physical cycle passed: the guard held through the dead band, enabled
charging at `74.88%`, raised the pack to the stop point, and disabled charging
at `80.26%`. The post-cutoff upward SOC estimate was not charging current:
GPIO16 stayed low and cell voltage fell. It does mean the displayed MAX17043
percentage after cutoff can sit one to two points above the control threshold,
so the 80% figure is the service's stop decision rather than a claim that the
gauge can never read above 80%.

## Decisions and next action

Keep `CHG Ctrl` open and leave the guard enabled; do not fit the south jumper
while relying on the cap. The physical 75/80 cycle is complete. Remaining
follow-up is limited to characterizing MAX17043 post-cutoff SOC settling,
recording the 18650 cell model/capacity, and measuring loaded runtime and
enclosure thermal margin. A read-only HMI battery-status indicator remains
optional future work.

See `RPSW-20261214-001` and
[`WIRING_TABLE.md`](../../hardware/WIRING_TABLE.md) rows `HPI-001`–`HPI-005`.
