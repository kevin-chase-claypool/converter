using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ConverterV2.Domain.Primitives;
using ConverterV2.Domain.Scene;
using Svg;

namespace ConverterV2.Svg;

public static class SvgToneSurfaceReader
{
    public const int MaximumDimension = 2400;

    private static readonly HashSet<string> RasterExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".bmp",
            ".gif",
            ".jpeg",
            ".jpg",
            ".png",
            ".tif",
            ".tiff"
        };

    public static ToneSurface ReadFile(
        string path,
        double pixelsPerUnit,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!double.IsFinite(pixelsPerUnit) || pixelsPerUnit <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pixelsPerUnit),
                "Tone sampling resolution must be finite and positive.");
        }

        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "Tone source file was not found.",
                fullPath);
        }

        var extension = Path.GetExtension(fullPath);
        if (string.Equals(
                extension,
                ".svg",
                StringComparison.OrdinalIgnoreCase))
        {
            return ReadSvgText(
                File.ReadAllText(fullPath),
                pixelsPerUnit,
                cancellationToken);
        }
        if (RasterExtensions.Contains(extension))
        {
            return ReadRaster(
                fullPath,
                cancellationToken);
        }

        throw new NotSupportedException(
            $"Native tone sampling does not support '{extension}' input.");
    }

    public static ToneSurface ReadSvgText(
        string svgText,
        double pixelsPerUnit,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(svgText);
        if (!double.IsFinite(pixelsPerUnit) || pixelsPerUnit <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pixelsPerUnit),
                "Tone sampling resolution must be finite and positive.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var document = SvgDocument.FromSvg<SvgDocument>(svgText);
        var bounds = SourceBounds(document);
        var (width, height) = RasterSize(
            bounds,
            pixelsPerUnit);
        using var rendered = document.Draw(
            width,
            height);
        cancellationToken.ThrowIfCancellationRequested();
        using var bitmap = new Bitmap(
            width,
            height,
            PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Transparent);
            graphics.CompositingMode =
                CompositingMode.SourceCopy;
            graphics.DrawImageUnscaled(
                rendered,
                0,
                0);
        }
        return ExtractSurface(
            bitmap,
            bounds,
            cancellationToken);
    }

    public static bool IsSupportedRaster(string path)
    {
        return RasterExtensions.Contains(
            Path.GetExtension(path));
    }

    private static ToneSurface ReadRaster(
        string path,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var source = Image.FromFile(path);
        var bounds = new GeometryBounds(
            0.0,
            0.0,
            source.Width,
            source.Height);
        var scaleDown = Math.Max(
            source.Width / (double)MaximumDimension,
            source.Height / (double)MaximumDimension);
        scaleDown = Math.Max(scaleDown, 1.0);
        var width = Math.Max(
            1,
            (int)Math.Ceiling(source.Width / scaleDown));
        var height = Math.Max(
            1,
            (int)Math.Ceiling(source.Height / scaleDown));
        using var bitmap = new Bitmap(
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
        graphics.DrawImage(
            source,
            new Rectangle(0, 0, width, height),
            new Rectangle(
                0,
                0,
                source.Width,
                source.Height),
            GraphicsUnit.Pixel);
        cancellationToken.ThrowIfCancellationRequested();
        return ExtractSurface(
            bitmap,
            bounds,
            cancellationToken);
    }

    private static GeometryBounds SourceBounds(
        SvgDocument document)
    {
        var viewBox = document.ViewBox;
        if (viewBox.Width > 0.0 &&
            viewBox.Height > 0.0)
        {
            return new GeometryBounds(
                viewBox.MinX,
                viewBox.MinY,
                viewBox.MinX + viewBox.Width,
                viewBox.MinY + viewBox.Height);
        }

        var width = document.Width.Value;
        var height = document.Height.Value;
        if (width <= 0.0 || height <= 0.0)
        {
            throw new InvalidDataException(
                "SVG tone source has no positive viewBox or page size.");
        }
        return new GeometryBounds(
            0.0,
            0.0,
            width,
            height);
    }

    private static (int Width, int Height) RasterSize(
        GeometryBounds bounds,
        double pixelsPerUnit)
    {
        var width = Math.Max(
            1,
            (int)Math.Ceiling(
                bounds.Width * pixelsPerUnit));
        var height = Math.Max(
            1,
            (int)Math.Ceiling(
                bounds.Height * pixelsPerUnit));
        if (width <= MaximumDimension &&
            height <= MaximumDimension)
        {
            return (width, height);
        }

        var scaleDown = Math.Max(
            width / (double)MaximumDimension,
            height / (double)MaximumDimension);
        return (
            Math.Max(
                1,
                (int)Math.Floor(width / scaleDown)),
            Math.Max(
                1,
                (int)Math.Floor(height / scaleDown)));
    }

    private static ToneSurface ExtractSurface(
        Bitmap bitmap,
        GeometryBounds bounds,
        CancellationToken cancellationToken)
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
            var darkness = new byte[
                checked(bitmap.Width * bitmap.Height)];
            for (var row = 0; row < bitmap.Height; row++)
            {
                if ((row & 63) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                var sourceRow = data.Stride >= 0
                    ? row
                    : bitmap.Height - 1 - row;
                var offset = sourceRow * stride;
                for (var column = 0;
                     column < bitmap.Width;
                     column++)
                {
                    var pixel = offset + (column * 4);
                    var blue = bytes[pixel];
                    var green = bytes[pixel + 1];
                    var red = bytes[pixel + 2];
                    var alpha = bytes[pixel + 3] / 255.0;
                    var luminance =
                        ((0.2126 * red) +
                         (0.7152 * green) +
                         (0.0722 * blue)) /
                        255.0;
                    darkness[(row * bitmap.Width) + column] =
                        (byte)Math.Round(
                            Math.Clamp(
                                (1.0 - luminance) * alpha,
                                0.0,
                                1.0) *
                            255.0);
                }
            }
            return new ToneSurface(
                bounds,
                bitmap.Width,
                bitmap.Height,
                darkness);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }
}
