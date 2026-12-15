using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public sealed record CmykImagePreparationOptions
{
    public double PageWidthMm { get; init; }

    public double PageHeightMm { get; init; }

    public double MarginMm { get; init; } = 6.0;

    public PlannerFitMode FitMode { get; init; } =
        PlannerFitMode.Inside;

    public double ArtworkScale { get; init; } = 1.0;

    public int ResolutionPixels { get; init; } = 700;

    public bool AutoLevels { get; init; } = true;

    public double LevelClipPercent { get; init; } = 1.0;

    public double Saturation { get; init; } = 1.0;

    public double Contrast { get; init; } = 1.0;

    public double BrightnessPercent { get; init; } = 100.0;

    public double WhitePaperThreshold { get; init; } =
        CmykImagePreparer.DefaultWhitePaperThreshold;

    public double SharpenAmountPercent { get; init; }

    public double SharpenRadiusMm { get; init; } = 1.5;

    public bool KOnlyShadows { get; init; }

    public double KOnlyShadowThresholdPercent { get; init; } = 70.0;

    public double KOnlyColorTolerancePercent { get; init; } = 12.0;

    public double KOnlyRadiusMm { get; init; } = 0.475;

    public CmykSeparationOptions Separation { get; init; } = new();
}

public sealed record CmykImageGeometry(
    double OffsetXmm,
    double OffsetYmm,
    double WidthMm,
    double HeightMm,
    int PixelWidth,
    int PixelHeight,
    double MmPerPixel);

public sealed class CmykPreparedImage
{
    public CmykPreparedImage(
        CmykImageGeometry geometry,
        CmykRgbImage rgb,
        CmykToneSet tones,
        float[] depth,
        byte[] paperMask,
        bool embeddedIccProfileConverted = false)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(rgb);
        ArgumentNullException.ThrowIfNull(tones);
        ArgumentNullException.ThrowIfNull(depth);
        ArgumentNullException.ThrowIfNull(paperMask);
        var count = checked(geometry.PixelWidth * geometry.PixelHeight);
        if (rgb.Width != geometry.PixelWidth ||
            rgb.Height != geometry.PixelHeight ||
            tones.Width != geometry.PixelWidth ||
            tones.Height != geometry.PixelHeight ||
            depth.Length != count ||
            paperMask.Length != count)
        {
            throw new ArgumentException(
                "Prepared CMYK image arrays and geometry dimensions disagree.");
        }
        Geometry = geometry;
        Rgb = rgb;
        Tones = tones;
        Depth = depth;
        PaperMask = paperMask;
        EmbeddedIccProfileConverted =
            embeddedIccProfileConverted;
    }

    public CmykImageGeometry Geometry { get; }

    public CmykRgbImage Rgb { get; }

    public CmykToneSet Tones { get; }

    public ReadOnlyMemory<float> Depth { get; }

    public ReadOnlyMemory<byte> PaperMask { get; }

    public bool EmbeddedIccProfileConverted { get; }
}

public static class CmykImagePreparer
{
    public const int MaximumResolutionPixels = 4096;
    public const int MaximumPreparedPixels = 16_777_216;
    public const double MinimumWhitePaperThreshold = 0.50;
    public const double MaximumWhitePaperThreshold = 1.00;
    public const double DefaultWhitePaperThreshold = 0.98;
    public const double WhitePaperThreshold = DefaultWhitePaperThreshold;

    private static readonly double[] LuminanceWeights =
        [0.299, 0.587, 0.114];

    public static CmykPreparedImage PrepareFile(
        string path,
        CmykImagePreparationOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(options);
        cancellationToken.ThrowIfCancellationRequested();
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "CMYK source image was not found.",
                fullPath);
        }

        using var source = LoadOrientedBitmap(
            fullPath,
            out var embeddedIccProfileConverted,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var drawWidth = Math.Max(
            5.0,
            options.PageWidthMm -
            (2.0 * options.MarginMm));
        var drawHeight = Math.Max(
            5.0,
            options.PageHeightMm -
            (2.0 * options.MarginMm));
        var fillPage =
            options.FitMode == PlannerFitMode.Fill;
        var renderedWidth = 0.0;
        var renderedHeight = 0.0;
        var offsetX = 0.0;
        var offsetY = 0.0;
        var samplingWidth = (double)source.Width;
        var samplingHeight = (double)source.Height;
        RectangleF? cropRectangle = null;
        if (fillPage)
        {
            var drawAspect = drawWidth / drawHeight;
            var sourceAspect =
                source.Width / (double)source.Height;
            double cropWidth;
            double cropHeight;
            double cropLeft;
            double cropTop;
            if (sourceAspect > drawAspect)
            {
                cropHeight = source.Height;
                cropWidth = cropHeight * drawAspect;
                cropLeft = (source.Width - cropWidth) / 2.0;
                cropTop = 0.0;
            }
            else
            {
                cropWidth = source.Width;
                cropHeight = cropWidth / drawAspect;
                cropLeft = 0.0;
                cropTop = (source.Height - cropHeight) / 2.0;
            }
            cropRectangle = new RectangleF(
                (float)cropLeft,
                (float)cropTop,
                (float)cropWidth,
                (float)cropHeight);
            renderedWidth = drawWidth;
            renderedHeight = drawHeight;
            offsetX =
                (options.PageWidthMm - renderedWidth) / 2.0;
            offsetY =
                (options.PageHeightMm - renderedHeight) / 2.0;
            samplingWidth = cropWidth;
            samplingHeight = cropHeight;
        }
        else
        {
            var fitScale = Math.Min(
                drawWidth / source.Width,
                drawHeight / source.Height);
            renderedWidth = Math.Max(
                1.0,
                source.Width * fitScale);
            renderedHeight = Math.Max(
                1.0,
                source.Height * fitScale);
            offsetX =
                (options.PageWidthMm - renderedWidth) / 2.0;
            offsetY =
                (options.PageHeightMm - renderedHeight) / 2.0;
        }

        var resolution = Math.Max(
            16,
            options.ResolutionPixels);
        var longestSide = Math.Max(
            samplingWidth,
            samplingHeight);
        var pixelScale = Math.Min(
            1.0,
            resolution / longestSide);
        var pixelWidth = Math.Max(
            8,
            (int)Math.Round(samplingWidth * pixelScale));
        var pixelHeight = Math.Max(
            8,
            (int)Math.Round(samplingHeight * pixelScale));
        var pixelCount = checked(pixelWidth * pixelHeight);
        if (pixelCount > MaximumPreparedPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"Prepared image has {pixelCount} pixels, above the {MaximumPreparedPixels} native limit.");
        }

        using var prepared =
            cropRectangle is null &&
            source.Width == pixelWidth &&
            source.Height == pixelHeight
                ? (Bitmap)source.Clone()
                : ResizeForSampling(
                    source,
                    pixelWidth,
                    pixelHeight,
                    cropRectangle);
        cancellationToken.ThrowIfCancellationRequested();
        var rgb = ReadRgb(prepared);
        var adjusted = (float[])rgb.Pixels.ToArray().Clone();
        var sourceLuminance =
            Luminance(adjusted);

        if (options.AutoLevels)
        {
            ApplyAutoLevels(
                adjusted,
                sourceLuminance,
                options.LevelClipPercent,
                cancellationToken);
        }
        var mmPerPixel =
            ((renderedWidth / pixelWidth) +
             (renderedHeight / pixelHeight)) /
            2.0;
        var filterScale =
            CmykArtworkPlacement.EffectiveScale(
                options.FitMode,
                options.ArtworkScale);
        CmykImageFilters.SharpenLuminance(
            adjusted,
            pixelWidth,
            pixelHeight,
            options.SharpenAmountPercent,
            options.SharpenRadiusMm / filterScale,
            mmPerPixel,
            cancellationToken);
        var depthLuminance =
            Luminance(adjusted);
        var depth = depthLuminance
            .Select(value => 1.0f - value)
            .ToArray();
        ApplySaturation(
            adjusted,
            options.Saturation,
            cancellationToken);
        ApplyContrast(
            adjusted,
            options.Contrast,
            cancellationToken);
        ApplyBrightness(
            adjusted,
            options.BrightnessPercent,
            cancellationToken);
        var finalLuminance = Luminance(adjusted);
        var paperMask = new byte[pixelCount];
        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            paperMask[pixel] =
                finalLuminance[pixel] >=
                options.WhitePaperThreshold - 1e-7
                    ? (byte)1
                    : (byte)0;
        }
        var adjustedImage = new CmykRgbImage(
            pixelWidth,
            pixelHeight,
            adjusted);
        var tones = CmykColorSeparator.Separate(
            adjustedImage,
            options.Separation,
            cancellationToken);
        if (options.KOnlyShadows)
        {
            tones =
                CmykImageFilters.ApplyKOnlyNeutralShadows(
                    adjustedImage,
                    tones,
                    options.Separation,
                    options.KOnlyShadowThresholdPercent /
                        100.0,
                    options.KOnlyColorTolerancePercent /
                        100.0,
                    options.KOnlyRadiusMm / filterScale,
                    mmPerPixel,
                    cancellationToken);
        }
        return new CmykPreparedImage(
            new CmykImageGeometry(
                offsetX,
                offsetY,
                renderedWidth,
                renderedHeight,
                pixelWidth,
                pixelHeight,
                mmPerPixel),
            adjustedImage,
            tones,
            depth,
            paperMask,
            embeddedIccProfileConverted);
    }

    private static void ValidateOptions(
        CmykImagePreparationOptions options)
    {
        RequirePositive(
            options.PageWidthMm,
            nameof(options.PageWidthMm));
        RequirePositive(
            options.PageHeightMm,
            nameof(options.PageHeightMm));
        if (!double.IsFinite(options.MarginMm) ||
            options.MarginMm < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Image margin must be finite and non-negative.");
        }
        CmykArtworkPlacement.Validate(
            options.FitMode,
            options.ArtworkScale,
            0.0,
            0.0);
        if (options.ResolutionPixels is < 16 or
            > MaximumResolutionPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"Native CMYK image resolution must be between 16 and {MaximumResolutionPixels} pixels.");
        }
        if (!double.IsFinite(options.LevelClipPercent) ||
            options.LevelClipPercent is < 0.0 or > 20.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Auto-level clip must be between 0 and 20 percent.");
        }
        if (!double.IsFinite(options.Saturation) ||
            !double.IsFinite(options.Contrast) ||
            !double.IsFinite(options.BrightnessPercent) ||
            options.BrightnessPercent <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Image tone controls must be finite and brightness must be positive.");
        }
        if (!double.IsFinite(options.WhitePaperThreshold) ||
            options.WhitePaperThreshold <
                MinimumWhitePaperThreshold ||
            options.WhitePaperThreshold >
                MaximumWhitePaperThreshold)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options.WhitePaperThreshold),
                $"White threshold must be between {MinimumWhitePaperThreshold:0.00} and {MaximumWhitePaperThreshold:0.00}.");
        }
        if (!double.IsFinite(options.SharpenAmountPercent) ||
            options.SharpenAmountPercent is < 0.0 or > 200.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Sharpen amount must be between 0 and 200 percent.");
        }
        if (!double.IsFinite(options.SharpenRadiusMm) ||
            options.SharpenRadiusMm is < 0.2 or > 5.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "Sharpen radius must be between 0.2 and 5.0 mm.");
        }
        if (!double.IsFinite(options.KOnlyShadowThresholdPercent) ||
            options.KOnlyShadowThresholdPercent is < 40.0 or > 95.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "K-only shadow threshold must be between 40 and 95 percent.");
        }
        if (!double.IsFinite(options.KOnlyColorTolerancePercent) ||
            options.KOnlyColorTolerancePercent is < 2.0 or > 30.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "K-only color tolerance must be between 2 and 30 percent.");
        }
        if (!double.IsFinite(options.KOnlyRadiusMm) ||
            options.KOnlyRadiusMm is < 0.0 or > 10.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                "K-only cleanup radius must be between 0 and 10 mm.");
        }
    }

    private static Bitmap LoadOrientedBitmap(
        string path,
        out bool embeddedIccProfileConverted,
        CancellationToken cancellationToken)
    {
        using var source = new Bitmap(path);
        var orientation = ReadExifOrientation(source);
        cancellationToken.ThrowIfCancellationRequested();
        var bitmap =
            CmykColorManagement.TryLoadAsSrgb(
                path,
                cancellationToken,
                out var converted) &&
            converted is not null
                ? converted
                : source.Clone(
                    new Rectangle(
                        0,
                        0,
                        source.Width,
                        source.Height),
                    PixelFormat.Format32bppArgb);
        embeddedIccProfileConverted =
            ReferenceEquals(bitmap, converted);
        try
        {
            bitmap.RotateFlip(orientation switch
            {
                2 => RotateFlipType.RotateNoneFlipX,
                3 => RotateFlipType.Rotate180FlipNone,
                4 => RotateFlipType.RotateNoneFlipY,
                5 => RotateFlipType.Rotate90FlipX,
                6 => RotateFlipType.Rotate90FlipNone,
                7 => RotateFlipType.Rotate270FlipX,
                8 => RotateFlipType.Rotate270FlipNone,
                _ => RotateFlipType.RotateNoneFlipNone
            });
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static Bitmap ResizeForSampling(
        Image source,
        int width,
        int height,
        RectangleF? cropRectangle = null)
    {
        var bitmap = new Bitmap(
            width,
            height,
            PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.CompositingQuality =
            CompositingQuality.HighQuality;
        graphics.InterpolationMode =
            InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode =
            PixelOffsetMode.HighQuality;
        graphics.SmoothingMode =
            SmoothingMode.HighQuality;
        if (cropRectangle is { } crop)
        {
            graphics.DrawImage(
                source,
                new Rectangle(0, 0, width, height),
                crop,
                GraphicsUnit.Pixel);
        }
        else
        {
            graphics.DrawImage(
                source,
                new Rectangle(0, 0, width, height));
        }
        return bitmap;
    }

    private static int ReadExifOrientation(Image image)
    {
        try
        {
            var property = image.GetPropertyItem(0x0112);
            return property?.Value is { Length: >= 2 } value
                ? BitConverter.ToUInt16(value, 0)
                : 1;
        }
        catch (ArgumentException)
        {
            return 1;
        }
    }

    private static CmykRgbImage ReadRgb(Bitmap bitmap)
    {
        var rectangle = new Rectangle(
            0,
            0,
            bitmap.Width,
            bitmap.Height);
        var data = bitmap.LockBits(
            rectangle,
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            var stride = Math.Abs(data.Stride);
            var bytes = new byte[stride * bitmap.Height];
            Marshal.Copy(
                data.Scan0,
                bytes,
                0,
                bytes.Length);
            var rgb = new float[
                checked(bitmap.Width * bitmap.Height * 3)];
            for (var row = 0; row < bitmap.Height; row++)
            {
                var sourceRow = data.Stride >= 0
                    ? row
                    : bitmap.Height - 1 - row;
                var sourceOffset = sourceRow * stride;
                var targetOffset = row * bitmap.Width * 3;
                for (var column = 0;
                     column < bitmap.Width;
                     column++)
                {
                    var pixel =
                        sourceOffset + (column * 4);
                    var target =
                        targetOffset + (column * 3);
                    var alpha = bytes[pixel + 3] / 255.0f;
                    rgb[target] = CompositeOverWhite(
                        bytes[pixel + 2],
                        alpha);
                    rgb[target + 1] = CompositeOverWhite(
                        bytes[pixel + 1],
                        alpha);
                    rgb[target + 2] = CompositeOverWhite(
                        bytes[pixel],
                        alpha);
                }
            }
            return new CmykRgbImage(
                bitmap.Width,
                bitmap.Height,
                rgb);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static float[] Luminance(
        IReadOnlyList<float> rgb)
    {
        var pixelCount = rgb.Count / 3;
        var result = new float[pixelCount];
        for (var pixel = 0; pixel < pixelCount; pixel++)
        {
            var offset = pixel * 3;
            result[pixel] =
                (float)(
                    (LuminanceWeights[0] * rgb[offset]) +
                    (LuminanceWeights[1] * rgb[offset + 1]) +
                    (LuminanceWeights[2] * rgb[offset + 2]));
        }
        return result;
    }

    private static float CompositeOverWhite(
        byte component,
        float alpha)
    {
        return
            ((component * alpha) +
             (255.0f * (1.0f - alpha))) /
            255.0f;
    }

    private static void ApplyAutoLevels(
        float[] rgb,
        IReadOnlyList<float> luminance,
        double clipPercent,
        CancellationToken cancellationToken)
    {
        var sorted = luminance.ToArray();
        Array.Sort(sorted);
        var low = Percentile(sorted, clipPercent);
        var high = Percentile(
            sorted,
            100.0 - clipPercent);
        var spread = high - low;
        if (spread <= 1e-3)
        {
            return;
        }
        for (var index = 0; index < rgb.Length; index++)
        {
            if ((index & 16_383) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            rgb[index] = (float)Math.Clamp(
                (rgb[index] - low) / spread,
                0.0,
                1.0);
        }
    }

    private static double Percentile(
        IReadOnlyList<float> sorted,
        double percentile)
    {
        if (sorted.Count == 0)
        {
            return 0.0;
        }
        var position =
            (sorted.Count - 1) *
            Math.Clamp(percentile, 0.0, 100.0) /
            100.0;
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(
            lower + 1,
            sorted.Count - 1);
        var fraction = position - lower;
        return
            (sorted[lower] * (1.0 - fraction)) +
            (sorted[upper] * fraction);
    }

    private static void ApplySaturation(
        float[] rgb,
        double saturation,
        CancellationToken cancellationToken)
    {
        if (Math.Abs(saturation - 1.0) <= 1e-9)
        {
            return;
        }
        for (var offset = 0; offset < rgb.Length; offset += 3)
        {
            if ((offset & 16_383) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var gray =
                (LuminanceWeights[0] * rgb[offset]) +
                (LuminanceWeights[1] * rgb[offset + 1]) +
                (LuminanceWeights[2] * rgb[offset + 2]);
            rgb[offset] = (float)Math.Clamp(
                gray + ((rgb[offset] - gray) * saturation),
                0.0,
                1.0);
            rgb[offset + 1] = (float)Math.Clamp(
                gray + ((rgb[offset + 1] - gray) * saturation),
                0.0,
                1.0);
            rgb[offset + 2] = (float)Math.Clamp(
                gray + ((rgb[offset + 2] - gray) * saturation),
                0.0,
                1.0);
        }
    }

    private static void ApplyContrast(
        float[] rgb,
        double contrast,
        CancellationToken cancellationToken)
    {
        if (Math.Abs(contrast - 1.0) <= 1e-9)
        {
            return;
        }
        var amount = contrast <= 2.0
            ? contrast - 1.0
            : 1.0;
        var curveK = contrast <= 2.0
            ? 3.0
            : 3.0 +
              (3.0 * Math.Min(contrast - 2.0, 1.0));
        var denominator = Math.Tanh(curveK / 2.0);
        for (var index = 0; index < rgb.Length; index++)
        {
            if ((index & 16_383) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            var value = rgb[index];
            if (contrast < 1.0)
            {
                rgb[index] = (float)Math.Clamp(
                    ((value - 0.5) * contrast) + 0.5,
                    0.0,
                    1.0);
                continue;
            }
            var curved =
                0.5 +
                (0.5 *
                 Math.Tanh((value - 0.5) * curveK) /
                 denominator);
            rgb[index] = (float)Math.Clamp(
                value + ((curved - value) * amount),
                0.0,
                1.0);
        }
    }

    private static void ApplyBrightness(
        float[] rgb,
        double brightnessPercent,
        CancellationToken cancellationToken)
    {
        if (Math.Abs(brightnessPercent - 100.0) <= 1e-9)
        {
            return;
        }
        var exponent =
            100.0 /
            Math.Max(1.0, brightnessPercent);
        for (var index = 0; index < rgb.Length; index++)
        {
            if ((index & 16_383) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            rgb[index] = (float)Math.Pow(
                Math.Clamp(rgb[index], 0.0, 1.0),
                exponent);
        }
    }

    private static void RequirePositive(
        double value,
        string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"{name} must be finite and positive.");
        }
    }
}
