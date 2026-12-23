# Lab Note: 2026-12-23 - ESP32-P4 production PoE and PI4 path

## Objective

Move the ESP32-P4 from its direct laptop-hub Ethernet bench connection to the
three-port plotter switch and verify power-up without laptop USB, production
network reachability from the PI4, and the real PI4-triggered signed-manifest
check. A camera was physically connected for later bring-up.

## Configuration

- ESP32: UeeKKoo ESP32-P4-POE-ETH, MAC `e8:f6:0a:e8:00:6a`, firmware 0.1.1 on
  `ota_0`, microSD empty, no laptop USB connection.
- PI4: `eth0` static `10.10.10.1/24`; release service enabled on port 8080.
- RP23CNC: `10.10.10.2/24` on the same switch.
- ESP32: `10.10.10.3/24` on the same switch.
- Camera: user reports a camera physically connected to the ESP32 MIPI-CSI
  connector. Exact module identity was not independently queried in this
  session. Firmware 0.1.1 has no camera initialization.

## Results

The laptop-side physical checks were:

```text
CH343 / COM7:        not present
laptop Ethernet 3:   Disconnected, 0 bps
serial ports:        none
```

Therefore the ESP32 was neither powered nor networked through the laptop USB
hub during the following PI4 checks. It was operating from the switch PoE
connection.

From RPI4-HMI over its wired `eth0` interface:

```text
PI4 eth0:           10.10.10.1/24, link up, 1000 Mbps
ESP32 ping:         3/3 replies, 0% loss
RTT:                 min 0.182 ms, avg 0.237 ms, max 0.307 ms
neighbor:            10.10.10.3 -> e8:f6:0a:e8:00:6a REACHABLE
```

The ESP32 `/health` response reported:

```json
{
  "schema": 1,
  "service": "xytheta-esp32p4-eth",
  "version": "0.1.1",
  "ethernet": {
    "link_up": true,
    "speed_mbps": 100,
    "duplex": "full",
    "mac": "e8:f6:0a:e8:00:6a",
    "ipv4": "10.10.10.3",
    "netmask": "255.255.255.0",
    "gateway": "10.10.10.1"
  },
  "ota": {
    "state": "idle",
    "detail": "ready",
    "running_partition": "ota_0"
  }
}
```

The PI4 then issued the real production trigger:

```text
POST http://10.10.10.3/ota/check -> HTTP 202 accepted
```

The first poll returned:

```json
{
  "ota": {
    "state": "up-to-date",
    "detail": "no newer signed release",
    "running_partition": "ota_0",
    "bytes_written": 0,
    "total_bytes": 0
  }
}
```

The PI4 release server logged `GET /xytheta-esp32p4/manifest.json HTTP/1.1
200` from `10.10.10.3`. This proves the board reached the actual PI4 release
service through the production switch path and accepted the signed manifest
comparison; it correctly made no slot change because the published and running
versions were both 0.1.1.

## Camera status and limits

The camera is physically attached, but version 0.1.1 does not configure the
MIPI-CSI peripheral, camera clock/I2C bus, sensor driver or image pipeline.
Consequently there is no camera status, frame or image available yet. A
successful network response is not evidence that the camera connector, cable,
sensor or optics work.

The next camera implementation should use the board's OV5647 target only after
confirming the attached module, then expose a bounded still-image endpoint,
preserve the original frame, obtain one image through the PI4, and inspect
image dimensions, exposure, focus and orientation before claiming camera
bring-up.

## Remaining acceptance

- Publish a signed version newer than 0.1.1 on the PI4, trigger it from the PI4,
  and verify the actual downloaded image reboots from the inactive slot.
- Deliberately publish a bad newer image to exercise automatic rollback.
- Sustain camera capture and image transfer under production PoE load and
  record rail/thermal behavior when the camera driver is available.
