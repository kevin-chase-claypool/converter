# Converter V2 CMYK Composite Separation

## Status

Converter V2 now has a native in-memory CMYK separator. It ports the Python
composite-aware multiply-ink inversion used by CMYK Photo before channel
screening.

Image file decoding, EXIF/ICC preparation, auto levels, sharpening,
k-only-shadow cleanup, depth/paper masks, and screen-mark generation remain
future work.

## Inputs

`CmykRgbImage` stores finite normalized RGB samples as a row-major float array.
`CmykToneSet` returns one float coverage array per C/M/Y/K channel at the same
dimensions.

`CmykSeparationOptions` controls:

- gray-component replacement;
- per-channel coverage weights;
- target-luminance gamma;
- optional per-ink RGB transmittance overrides;
- total-ink limit;
- coordinate-descent iterations.

Default nominal process transmittances are:

```text
C  #00AEEF
M  #EC008C
Y  #FFFF00
K  #231F20
```

The default channel weights are `1,1,1,0.8`; total ink is limited to `3.2`.

## Algorithm

For every pixel:

1. clamp RGB to `0..1`;
2. optionally shape target luminance with gamma while preserving hue;
3. seed GCR from the minimum CMY complement;
4. remove black from the CMY seed and normalize the remaining channels;
5. invert the forward multiply model
   `paper * product(1 - coverage * (1 - transmittance))`;
6. run the configured coordinate-descent iterations in log-density space;
7. scale all four channels if total coverage exceeds the ink limit;
8. apply per-channel weights and clamp back to `0..1`.

This is not a naive `1-RGB` separation. The forward composite can be evaluated
with `CmykColorSeparator.Composite`, which lets tests verify that the separated
plates reproduce source RGB.

## Safety and bounds

- Width, height, and sample count are validated before allocation.
- Non-finite RGB samples, weights, transmittances, and tone outputs reject.
- Transmittances are clamped to `1e-4..1.0`.
- Cancellation is checked every 4096 pixels.
- The operation is CPU-only and has no file, controller, sender, or motion
  authority.

## Verification

- RGB patches and several control combinations match Python
  `separate_cmyk_composite` within `2e-5`.
- In-gamut white, neutral, skin, and shadow patches recomposite within `0.03`
  mean RGB error.
- Gamma above one darkens the composite.
- Channel weights scale plate coverage.
- Total ink respects the configured limit.
- Pre-cancelled conversion creates no tone result.
- The existing Python composite-separation fidelity suite passes `10/10`.

The complete .NET suite passes `177/177`.
