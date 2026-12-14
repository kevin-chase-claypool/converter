namespace ConverterV2.NativePlanning;

internal static class CmykImageFilters
{
    private const int GaussianPasses = 3;

    private static readonly double[] LuminanceWeights =
        [0.299, 0.587, 0.114];

    public static void SharpenLuminance(
        float[] rgb,
        int width,
        int height,
        double amountPercent,
        double radiusMm,
        double mmPerPixel,
        CancellationToken cancellationToken)
    {
        var amount = Math.Max(0.0, amountPercent) / 100.0;
        if (amount <= 0.0)
        {
            return;
        }
        var pixelCount = checked(width * height);
        if (rgb.Length != checked(pixelCount * 3))
        {
            throw new ArgumentException(
                "RGB samples do not match image dimensions.",
                nameof(rgb));
        }
        var gray = new byte[pixelCount];
        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            if ((pixel & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var offset = pixel * 3;
            var luminance = (float)Math.Clamp(
                (LuminanceWeights[0] * rgb[offset]) +
                (LuminanceWeights[1] * rgb[offset + 1]) +
                (LuminanceWeights[2] * rgb[offset + 2]),
                0.0,
                1.0);
            gray[pixel] = (byte)MathF.Round(
                luminance * 255.0f,
                MidpointRounding.ToEven);
        }

        var radiusPx = (float)Math.Max(
            0.5,
            radiusMm / Math.Max(mmPerPixel, 1e-6));
        var blurred = PillowGaussianBlur(
            gray,
            width,
            height,
            radiusPx,
            cancellationToken);
        var amountFloat = (float)amount;
        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            if ((pixel & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var detail =
                (((float)gray[pixel]) - blurred[pixel]) /
                255.0f;
            var delta = detail * amountFloat;
            var offset = pixel * 3;
            rgb[offset] = Math.Clamp(
                rgb[offset] + delta,
                0.0f,
                1.0f);
            rgb[offset + 1] = Math.Clamp(
                rgb[offset + 1] + delta,
                0.0f,
                1.0f);
            rgb[offset + 2] = Math.Clamp(
                rgb[offset + 2] + delta,
                0.0f,
                1.0f);
        }
    }

    public static CmykToneSet ApplyKOnlyNeutralShadows(
        CmykRgbImage rgb,
        CmykToneSet tones,
        CmykSeparationOptions separation,
        double shadowThreshold,
        double colorTolerance,
        double radiusMm,
        double mmPerPixel,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rgb);
        ArgumentNullException.ThrowIfNull(tones);
        ArgumentNullException.ThrowIfNull(separation);
        if (rgb.Width != tones.Width ||
            rgb.Height != tones.Height)
        {
            throw new ArgumentException(
                "CMYK tones must match the RGB image dimensions.");
        }

        var width = rgb.Width;
        var height = rgb.Height;
        var pixelCount = checked(width * height);
        var rendered = CmykColorSeparator.Composite(
            tones,
            separation.Transmittances);
        var renderedLuminance =
            Luminance(rendered.Pixels);
        var transmission =
            CmykColorSeparator.TransmittanceMatrix(
                separation.Transmittances);
        var blackLuminance =
            (transmission[3][0] * LuminanceWeights[0]) +
            (transmission[3][1] * LuminanceWeights[1]) +
            (transmission[3][2] * LuminanceWeights[2]);
        var blackAbsorptance =
            Math.Max(1e-6, 1.0 - blackLuminance);

        var equivalentBlack =
            new float[pixelCount];
        var sourceLuminance =
            new float[pixelCount];
        var darkness =
            new float[pixelCount];
        var chroma =
            new float[pixelCount];
        var commonCmy =
            new float[pixelCount];
        var source = rgb.Pixels;
        var cyan = tones[CmykChannel.Cyan];
        var magenta = tones[CmykChannel.Magenta];
        var yellow = tones[CmykChannel.Yellow];
        for (var pixel = 0; pixel < pixelCount;
             pixel++)
        {
            if ((pixel & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            equivalentBlack[pixel] = (float)Math.Clamp(
                (1.0 - renderedLuminance[pixel]) /
                blackAbsorptance,
                0.0,
                1.0);
            var offset = pixel * 3;
            sourceLuminance[pixel] = (float)Math.Clamp(
                (LuminanceWeights[0] * source[offset]) +
                (LuminanceWeights[1] * source[offset + 1]) +
                (LuminanceWeights[2] * source[offset + 2]),
                0.0,
                1.0);
            darkness[pixel] =
                1.0f - sourceLuminance[pixel];
            var maximum = Math.Max(
                source[offset],
                Math.Max(
                    source[offset + 1],
                    source[offset + 2]));
            var minimum = Math.Min(
                source[offset],
                Math.Min(
                    source[offset + 1],
                    source[offset + 2]));
            chroma[pixel] = maximum - minimum;
            commonCmy[pixel] = Math.Min(
                cyan[pixel],
                Math.Min(
                    magenta[pixel],
                    yellow[pixel]));
        }

        var radiusPx = (float)Math.Max(
            0.5,
            Math.Max(0.0, radiusMm) /
                Math.Max(mmPerPixel, 1e-6));
        darkness = BlurUnitMap(
            darkness,
            width,
            height,
            radiusPx,
            cancellationToken);
        chroma = BlurUnitMap(
            chroma,
            width,
            height,
            radiusPx,
            cancellationToken);
        commonCmy = BlurUnitMap(
            commonCmy,
            width,
            height,
            radiusPx,
            cancellationToken);

        var threshold = Math.Clamp(
            shadowThreshold,
            0.0,
            0.98);
        var tolerance = Math.Clamp(
            colorTolerance,
            0.0,
            0.50);
        var maskInput = new float[pixelCount];
        for (var pixel = 0; pixel < pixelCount;
             pixel++)
        {
            if ((pixel & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var shadowGate = SmoothStep(
                threshold,
                Math.Min(1.0, threshold + 0.10),
                darkness[pixel]);
            var neutralGate =
                1.0 - SmoothStep(
                    tolerance * 0.65,
                    Math.Max(
                        tolerance * 1.45,
                        (tolerance * 0.65) + 1e-3),
                    chroma[pixel]);
            var overlapGate = SmoothStep(
                0.04,
                0.22,
                commonCmy[pixel]);
            maskInput[pixel] = (float)(
                shadowGate *
                neutralGate *
                overlapGate);
        }
        var mask = BlurUnitMap(
            maskInput,
            width,
            height,
            radiusPx * 0.5f,
            cancellationToken);

        var resultCyan = new float[pixelCount];
        var resultMagenta = new float[pixelCount];
        var resultYellow = new float[pixelCount];
        var resultBlack = new float[pixelCount];
        for (var pixel = 0; pixel < pixelCount;
             pixel++)
        {
            if ((pixel & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var remaining = 1.0f - mask[pixel];
            resultCyan[pixel] = Math.Clamp(
                cyan[pixel] * remaining,
                0.0f,
                1.0f);
            resultMagenta[pixel] = Math.Clamp(
                magenta[pixel] * remaining,
                0.0f,
                1.0f);
            resultYellow[pixel] = Math.Clamp(
                yellow[pixel] * remaining,
                0.0f,
                1.0f);
            resultBlack[pixel] = Math.Clamp(
                (tones[CmykChannel.Black][pixel] * remaining) +
                (equivalentBlack[pixel] * mask[pixel]),
                0.0f,
                1.0f);
        }
        return new CmykToneSet(
            width,
            height,
            new Dictionary<CmykChannel, float[]>
            {
                [CmykChannel.Cyan] = resultCyan,
                [CmykChannel.Magenta] = resultMagenta,
                [CmykChannel.Yellow] = resultYellow,
                [CmykChannel.Black] = resultBlack
            });
    }

    private static float[] Luminance(
        ReadOnlySpan<float> rgb)
    {
        var pixelCount = rgb.Length / 3;
        var result = new float[pixelCount];
        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            var offset = pixel * 3;
            result[pixel] = (float)(
                (LuminanceWeights[0] * rgb[offset]) +
                (LuminanceWeights[1] * rgb[offset + 1]) +
                (LuminanceWeights[2] * rgb[offset + 2]));
        }
        return result;
    }

    private static float[] BlurUnitMap(
        float[] values,
        int width,
        int height,
        float radiusPx,
        CancellationToken cancellationToken)
    {
        var pixels = new byte[values.Length];
        for (var index = 0; index < values.Length;
             index++)
        {
            if ((index & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var clamped =
                Math.Clamp(values[index], 0.0f, 1.0f);
            pixels[index] = (byte)MathF.Round(
                clamped * 255.0f,
                MidpointRounding.ToEven);
        }
        var blurred = PillowGaussianBlur(
            pixels,
            width,
            height,
            Math.Max(0.0f, radiusPx),
            cancellationToken);
        var result = new float[blurred.Length];
        for (var index = 0; index < result.Length;
             index++)
        {
            result[index] = blurred[index] / 255.0f;
        }
        return result;
    }

    private static double SmoothStep(
        double edge0,
        double edge1,
        double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }
        var position = Math.Clamp(
            (value - edge0) / (edge1 - edge0),
            0.0,
            1.0);
        return
            position *
            position *
            (3.0 - (2.0 * position));
    }

    private static byte[] PillowGaussianBlur(
        byte[] input,
        int width,
        int height,
        float radius,
        CancellationToken cancellationToken)
    {
        if (radius <= 0.0f)
        {
            return (byte[])input.Clone();
        }
        var boxRadius = GaussianBoxRadius(
            radius,
            GaussianPasses);
        var current = (byte[])input.Clone();
        var scratch = new byte[current.Length];
        for (var pass = 0;
             pass < GaussianPasses;
             pass++)
        {
            HorizontalBoxBlur(
                current,
                scratch,
                width,
                height,
                boxRadius);
            (current, scratch) = (scratch, current);
        }

        var transposed = new byte[current.Length];
        for (var row = 0; row < height; row++)
        {
            if ((row & 63) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            for (var column = 0; column < width;
                 column++)
            {
                transposed[
                    (column * height) + row] =
                    current[(row * width) + column];
            }
        }
        var transposedScratch =
            new byte[current.Length];
        for (var pass = 0;
             pass < GaussianPasses;
             pass++)
        {
            HorizontalBoxBlur(
                transposed,
                transposedScratch,
                height,
                width,
                boxRadius);
            (transposed, transposedScratch) =
                (transposedScratch, transposed);
        }

        var result = new byte[current.Length];
        for (var row = 0; row < height; row++)
        {
            if ((row & 63) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            for (var column = 0; column < width;
                 column++)
            {
                result[(row * width) + column] =
                    transposed[
                        (column * height) + row];
            }
        }
        return result;
    }

    private static float GaussianBoxRadius(
        float radius,
        int passes)
    {
        var sigma2 =
            (double)radius * radius / passes;
        var length =
            Math.Sqrt((12.0 * sigma2) + 1.0);
        var integer =
            Math.Floor((length - 1.0) / 2.0);
        var fractional =
            ((2.0 * integer) + 1.0) *
            ((integer * (integer + 1.0)) -
             (3.0 * sigma2));
        fractional /=
            6.0 *
            (sigma2 -
             ((integer + 1.0) * (integer + 1.0)));
        return (float)(integer + fractional);
    }

    private static void HorizontalBoxBlur(
        byte[] source,
        byte[] destination,
        int lineLength,
        int lineCount,
        float floatRadius)
    {
        var radius = (int)floatRadius;
        var weight =
            (uint)((1 << 24) /
                   ((floatRadius * 2.0f) + 1.0f));
        var fringe =
            ((uint)(1 << 24) -
             (((uint)((radius * 2) + 1)) * weight)) /
            2u;
        var edgeA = Math.Min(
            radius + 1,
            lineLength);
        var edgeB = Math.Max(
            lineLength - radius - 1,
            0);
        var lastX = lineLength - 1;

        for (var line = 0; line < lineCount;
             line++)
        {
            var offset = line * lineLength;
            var accumulator = unchecked(
                (uint)source[offset] *
                (uint)(radius + 1));
            for (var x = 0;
                 x < edgeA - 1;
                 x++)
            {
                accumulator = unchecked(
                    accumulator + source[offset + x]);
            }
            accumulator = unchecked(
                accumulator +
                ((uint)source[offset + lastX] *
                 (uint)(radius - edgeA + 1)));

            if (edgeA <= edgeB)
            {
                for (var x = 0; x < edgeA; x++)
                {
                    accumulator = Move(
                        accumulator,
                        source[offset],
                        source[offset + x + radius]);
                    destination[offset + x] =
                        Finish(
                            accumulator,
                            source[offset],
                            source[
                                offset + x + radius + 1],
                            weight,
                            fringe);
                }
                for (var x = edgeA; x < edgeB; x++)
                {
                    accumulator = Move(
                        accumulator,
                        source[
                            offset + x - radius - 1],
                        source[offset + x + radius]);
                    destination[offset + x] =
                        Finish(
                            accumulator,
                            source[
                                offset + x - radius - 1],
                            source[
                                offset + x + radius + 1],
                            weight,
                            fringe);
                }
                for (var x = edgeB; x <= lastX; x++)
                {
                    accumulator = Move(
                        accumulator,
                        source[
                            offset + x - radius - 1],
                        source[offset + lastX]);
                    destination[offset + x] =
                        Finish(
                            accumulator,
                            source[
                                offset + x - radius - 1],
                            source[offset + lastX],
                            weight,
                            fringe);
                }
            }
            else
            {
                for (var x = 0; x < edgeB; x++)
                {
                    accumulator = Move(
                        accumulator,
                        source[offset],
                        source[offset + x + radius]);
                    destination[offset + x] =
                        Finish(
                            accumulator,
                            source[offset],
                            source[
                                offset + x + radius + 1],
                            weight,
                            fringe);
                }
                for (var x = edgeB; x < edgeA; x++)
                {
                    accumulator = Move(
                        accumulator,
                        source[offset],
                        source[offset + lastX]);
                    destination[offset + x] =
                        Finish(
                            accumulator,
                            source[offset],
                            source[offset + lastX],
                            weight,
                            fringe);
                }
                for (var x = edgeA; x <= lastX; x++)
                {
                    accumulator = Move(
                        accumulator,
                        source[
                            offset + x - radius - 1],
                        source[offset + lastX]);
                    destination[offset + x] =
                        Finish(
                            accumulator,
                            source[
                                offset + x - radius - 1],
                            source[offset + lastX],
                            weight,
                            fringe);
                }
            }
        }
    }

    private static uint Move(
        uint accumulator,
        byte subtract,
        byte add)
    {
        return unchecked(
            accumulator + add - subtract);
    }

    private static byte Finish(
        uint accumulator,
        byte left,
        byte right,
        uint weight,
        uint fringe)
    {
        var bulk = unchecked(
            (accumulator * weight) +
            (((uint)left + right) * fringe));
        return (byte)(
            (bulk + (1u << 23)) >> 24);
    }
}
