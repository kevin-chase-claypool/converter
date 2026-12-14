namespace ConverterV2.NativePlanning;

public sealed class CmykRgbImage
{
    private readonly float[] _pixels;

    public CmykRgbImage(
        int width,
        int height,
        IEnumerable<float> pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "RGB image dimensions must be positive.");
        }
        Width = width;
        Height = height;
        _pixels = pixels.ToArray();
        var expected = checked(width * height * 3);
        if (_pixels.Length != expected)
        {
            throw new ArgumentException(
                $"RGB image must contain exactly {expected} samples.",
                nameof(pixels));
        }
        if (_pixels.Any(value => !float.IsFinite(value)))
        {
            throw new ArgumentException(
                "RGB image samples must be finite.",
                nameof(pixels));
        }
    }

    public int Width { get; }

    public int Height { get; }

    public ReadOnlySpan<float> Pixels => _pixels;
}

public sealed class CmykToneSet
{
    private readonly IReadOnlyDictionary<CmykChannel, float[]> _tones;

    public CmykToneSet(
        int width,
        int height,
        IReadOnlyDictionary<CmykChannel, float[]> tones)
    {
        ArgumentNullException.ThrowIfNull(tones);
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                "Tone dimensions must be positive.");
        }
        var expected = checked(width * height);
        var copy =
            new Dictionary<CmykChannel, float[]>();
        foreach (var channel in CmykSetContract.Channels)
        {
            if (!tones.TryGetValue(channel, out var values) ||
                values.Length != expected)
            {
                throw new ArgumentException(
                    $"{CmykSetContract.Label(channel)} tone array must contain {expected} values.",
                    nameof(tones));
            }
            if (values.Any(value => !float.IsFinite(value)))
            {
                throw new ArgumentException(
                    "CMYK tone values must be finite.",
                    nameof(tones));
            }
            copy[channel] = (float[])values.Clone();
        }
        Width = width;
        Height = height;
        _tones = copy;
    }

    public int Width { get; }

    public int Height { get; }

    public IReadOnlyList<float> this[CmykChannel channel] =>
        _tones[channel];
}

public sealed record CmykSeparationOptions
{
    public double Gcr { get; init; } = 1.0;

    public IReadOnlyDictionary<CmykChannel, double>? Weights { get; init; }

    public double Gamma { get; init; } = 1.0;

    public IReadOnlyDictionary<CmykChannel, double[]>? Transmittances
    {
        get;
        init;
    }

    public double InkLimit { get; init; } = 3.2;

    public int Iterations { get; init; } = 8;
}

public static class CmykColorSeparator
{
    private static readonly double[] LuminanceWeights =
        [0.299, 0.587, 0.114];

    private static readonly IReadOnlyDictionary<CmykChannel, double[]>
        NominalTransmittances =
            new Dictionary<CmykChannel, double[]>
            {
                [CmykChannel.Cyan] =
                    [0x00 / 255.0, 0xae / 255.0, 0xef / 255.0],
                [CmykChannel.Magenta] =
                    [0xec / 255.0, 0x00 / 255.0, 0x8c / 255.0],
                [CmykChannel.Yellow] =
                    [0xff / 255.0, 0xff / 255.0, 0x00 / 255.0],
                [CmykChannel.Black] =
                    [0x23 / 255.0, 0x1f / 255.0, 0x20 / 255.0]
            };

    private static readonly IReadOnlyDictionary<CmykChannel, double>
        DefaultWeights =
            new Dictionary<CmykChannel, double>
            {
                [CmykChannel.Cyan] = 1.0,
                [CmykChannel.Magenta] = 1.0,
                [CmykChannel.Yellow] = 1.0,
                [CmykChannel.Black] = 0.8
            };

    public static CmykToneSet Separate(
        CmykRgbImage image,
        CmykSeparationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        options ??= new CmykSeparationOptions();
        var transmission =
            TransmittanceMatrix(options.Transmittances);
        var weights = WeightMap(options.Weights);
        var gamma = Math.Max(1e-3, options.Gamma);
        var gcr = Math.Clamp(options.Gcr, 0.0, 1.0);
        var iterations = Math.Max(1, options.Iterations);
        var inkLimit = Math.Max(0.0, options.InkLimit);
        var pixelCount = checked(image.Width * image.Height);
        var tones =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => new float[pixelCount]);
        var pixels = image.Pixels;
        var absorptance = transmission
            .Select(
                row => row
                    .Select(value => Math.Clamp(
                        1.0 - value,
                        1e-6,
                        1.0))
                    .ToArray())
            .ToArray();
        Span<double> inks = stackalloc double[4];
        Span<double> target = stackalloc double[3];
        Span<double> targetDensity = stackalloc double[3];
        Span<double> residual = stackalloc double[3];
        Span<double> rendered = stackalloc double[3];
        Span<double> gradient = stackalloc double[3];

        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            if ((pixel & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var offset = pixel * 3;
            var red = Math.Clamp(pixels[offset], 0.0f, 1.0f);
            var green = Math.Clamp(pixels[offset + 1], 0.0f, 1.0f);
            var blue = Math.Clamp(pixels[offset + 2], 0.0f, 1.0f);
            if (Math.Abs(gamma - 1.0) > 1e-9)
            {
                var luminance =
                    (LuminanceWeights[0] * red) +
                    (LuminanceWeights[1] * green) +
                    (LuminanceWeights[2] * blue);
                var shaped =
                    Math.Pow(
                        Math.Clamp(luminance, 0.0, 1.0),
                        gamma);
                var ratio = luminance > 1e-6
                    ? shaped / luminance
                    : 1.0;
                red = (float)Math.Clamp(red * ratio, 0.0, 1.0);
                green = (float)Math.Clamp(green * ratio, 0.0, 1.0);
                blue = (float)Math.Clamp(blue * ratio, 0.0, 1.0);
            }

            var cyan = 1.0 - red;
            var magenta = 1.0 - green;
            var yellow = 1.0 - blue;
            var black =
                Math.Min(
                    Math.Min(cyan, magenta),
                    yellow) *
                gcr;
            black = Math.Clamp(black, 0.0, 1.0);
            var denominator = Math.Max(1.0 - black, 1e-6);
            cyan = black > 0.0
                ? (cyan - black) / denominator
                : cyan;
            magenta = black > 0.0
                ? (magenta - black) / denominator
                : magenta;
            yellow = black > 0.0
                ? (yellow - black) / denominator
                : yellow;
            inks[0] = Math.Clamp(cyan, 0.0, 1.0);
            inks[1] = Math.Clamp(magenta, 0.0, 1.0);
            inks[2] = Math.Clamp(yellow, 0.0, 1.0);
            inks[3] = black;
            target[0] = red;
            target[1] = green;
            target[2] = blue;
            for (var component = 0; component < 3; component++)
            {
                targetDensity[component] =
                    -Math.Log(
                        Math.Clamp(
                            target[component],
                            1e-6,
                            1.0));
            }

            for (var iteration = 0;
                 iteration < iterations;
                 iteration++)
            {
                rendered[0] = 1.0;
                rendered[1] = 1.0;
                rendered[2] = 1.0;
                for (var channel = 0; channel < 4; channel++)
                {
                    for (var component = 0;
                         component < 3;
                         component++)
                    {
                        rendered[component] *=
                            1.0 -
                            (inks[channel] *
                             (1.0 -
                              transmission[channel][component]));
                    }
                }
                for (var component = 0;
                     component < 3;
                     component++)
                {
                    rendered[component] =
                        Math.Clamp(
                            rendered[component],
                            1e-6,
                            1.0);
                    residual[component] =
                        targetDensity[component] +
                        Math.Log(rendered[component]);
                }

                for (var channel = 0; channel < 4; channel++)
                {
                    var numerator = 0.0;
                    var norm = 1e-9;
                    for (var component = 0;
                         component < 3;
                         component++)
                    {
                        var amount = inks[channel];
                        var channelDenominator =
                            Math.Max(
                                1.0 -
                                (amount *
                                 absorptance[channel][component]),
                                1e-6);
                        gradient[component] =
                            absorptance[channel][component] /
                            channelDenominator;
                        numerator +=
                            residual[component] *
                            gradient[component];
                        norm +=
                            gradient[component] *
                            gradient[component];
                    }
                    var updated = Math.Clamp(
                        inks[channel] +
                        (numerator / norm),
                        0.0,
                        1.0);
                    var delta = updated - inks[channel];
                    inks[channel] = updated;
                    for (var component = 0;
                         component < 3;
                         component++)
                    {
                        residual[component] -=
                            delta * gradient[component];
                    }
                }
            }

            var total =
                inks[0] +
                inks[1] +
                inks[2] +
                inks[3];
            if (total > inkLimit)
            {
                var scale = inkLimit / Math.Max(total, 1e-6);
                for (var channel = 0; channel < 4; channel++)
                {
                    inks[channel] *= scale;
                }
            }
            for (var channelIndex = 0;
                 channelIndex < 4;
                 channelIndex++)
            {
                var channel =
                    CmykSetContract.Channels[channelIndex];
                tones[channel][pixel] =
                    (float)Math.Clamp(
                        inks[channelIndex] *
                        weights[channel],
                        0.0,
                        1.0);
            }
        }
        return new CmykToneSet(
            image.Width,
            image.Height,
            tones);
    }

    public static CmykRgbImage Composite(
        CmykToneSet tones,
        IReadOnlyDictionary<CmykChannel, double[]>?
            transmittances = null)
    {
        ArgumentNullException.ThrowIfNull(tones);
        var transmission =
            TransmittanceMatrix(transmittances);
        var pixels =
            new float[checked(tones.Width * tones.Height * 3)];
        for (var pixel = 0;
             pixel < tones.Width * tones.Height;
             pixel++)
        {
            var offset = pixel * 3;
            pixels[offset] = 1.0f;
            pixels[offset + 1] = 1.0f;
            pixels[offset + 2] = 1.0f;
            for (var channelIndex = 0;
                 channelIndex < 4;
                 channelIndex++)
            {
                var channel =
                    CmykSetContract.Channels[channelIndex];
                var amount = Math.Clamp(
                    tones[channel][pixel],
                    0.0,
                    1.0);
                for (var component = 0;
                     component < 3;
                     component++)
                {
                    pixels[offset + component] *=
                        (float)(
                            1.0 -
                            (amount *
                             (1.0 -
                              transmission[channelIndex][component])));
                }
            }
        }
        return new CmykRgbImage(
            tones.Width,
            tones.Height,
            pixels);
    }

    internal static double[][] TransmittanceMatrix(
        IReadOnlyDictionary<CmykChannel, double[]>? overrides)
    {
        return CmykSetContract.Channels
            .Select(
                channel =>
                {
                    var value = overrides is not null &&
                                overrides.TryGetValue(
                                    channel,
                                    out var custom)
                        ? custom
                        : NominalTransmittances[channel];
                    if (value.Length != 3 ||
                        value.Any(component => !double.IsFinite(component)))
                    {
                        throw new ArgumentException(
                            $"{CmykSetContract.Label(channel)} transmittance must contain three finite values.");
                    }
                    return value
                        .Select(component => Math.Clamp(
                            component,
                            1e-4,
                            1.0))
                        .ToArray();
                })
            .ToArray();
    }

    private static IReadOnlyDictionary<CmykChannel, double> WeightMap(
        IReadOnlyDictionary<CmykChannel, double>? weights)
    {
        var result =
            new Dictionary<CmykChannel, double>();
        foreach (var channel in CmykSetContract.Channels)
        {
            var value = weights is not null &&
                        weights.TryGetValue(
                            channel,
                            out var custom)
                ? custom
                : DefaultWeights[channel];
            if (!double.IsFinite(value))
            {
                throw new ArgumentException(
                    "CMYK channel weights must be finite.");
            }
            result[channel] = value;
        }
        return result;
    }
}
