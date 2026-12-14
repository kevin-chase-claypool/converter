using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingPixelFormat =
    System.Drawing.Imaging.PixelFormat;
using WpfPixelFormat =
    System.Windows.Media.PixelFormat;
using WpfPixelFormats =
    System.Windows.Media.PixelFormats;

namespace ConverterV2.NativePlanning;

internal static class CmykColorManagement
{
    private const int MaximumProfileBytes =
        16 * 1024 * 1024;

    public static bool TryLoadAsSrgb(
        string path,
        CancellationToken cancellationToken,
        out Bitmap? bitmap)
    {
        bitmap = null;
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            var decoder = BitmapDecoder.Create(
                stream,
                BitmapCreateOptions.PreservePixelFormat |
                BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
            {
                return false;
            }
            var frame = decoder.Frames[0];
            var contexts = frame.ColorContexts;
            if (!IsOpaqueRgbFormat(frame.Format) ||
                contexts is null ||
                contexts.Count == 0)
            {
                return false;
            }
            foreach (var source in contexts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var profileBytes = TryReadProfile(
                        source,
                        cancellationToken);
                    if (profileBytes is not null &&
                        CmykIccMatrixProfile.TryParse(
                            profileBytes,
                            out var profile) &&
                        profile is not null)
                    {
                        bitmap = ConvertMatrixProfile(
                            frame,
                            profile,
                            cancellationToken);
                        return true;
                    }
                    bitmap = ConvertWithWic(
                        frame,
                        source,
                        cancellationToken);
                    if (bitmap is not null)
                    {
                        return true;
                    }
                }
                catch (Exception exception) when (
                    exception is ArgumentException or
                        InvalidOperationException or
                        NotSupportedException or
                        FileFormatException or
                        IOException or
                        ExternalException)
                {
                    // Try the next embedded context or fall back to raw RGB.
                }
            }
            return false;
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidOperationException or
                NotSupportedException or
                FileFormatException or
                IOException or
                ExternalException)
        {
            // Invalid or unavailable profiles fall back to raw RGB.
            return false;
        }
    }

    private static byte[]? TryReadProfile(
        ColorContext context,
        CancellationToken cancellationToken)
    {
        Stream? stream;
        try
        {
            stream = context.OpenProfileStream();
        }
        catch (NullReferenceException)
        {
            // WPF can throw for a malformed embedded profile.
            return null;
        }
        if (stream is null)
        {
            return null;
        }
        using var ownedStream = stream;
        if (ownedStream.CanSeek &&
            (ownedStream.Length <= 0 ||
             ownedStream.Length > MaximumProfileBytes))
        {
            return null;
        }
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = ownedStream.Read(
                chunk,
                0,
                chunk.Length);
            if (read == 0)
            {
                break;
            }
            if (buffer.Length + read > MaximumProfileBytes)
            {
                return null;
            }
            buffer.Write(chunk, 0, read);
        }
        return buffer.Length > 0
            ? buffer.ToArray()
            : null;
    }

    private static Bitmap ConvertMatrixProfile(
        BitmapSource frame,
        CmykIccMatrixProfile profile,
        CancellationToken cancellationToken)
    {
        var raw = frame.Format == WpfPixelFormats.Bgr24
            ? frame
            : new FormatConvertedBitmap(
                frame,
                WpfPixelFormats.Bgr24,
                null,
                0.0);
        var width = raw.PixelWidth;
        var height = raw.PixelHeight;
        var inputStride = checked(width * 3);
        var inputRow = new byte[inputStride];
        var bitmap = new Bitmap(
            width,
            height,
            DrawingPixelFormat.Format32bppArgb);
        try
        {
            var data = bitmap.LockBits(
                new Rectangle(
                    0,
                    0,
                    width,
                    height),
                ImageLockMode.WriteOnly,
                DrawingPixelFormat.Format32bppArgb);
            try
            {
                var outputStride =
                    Math.Abs(data.Stride);
                var outputRow = new byte[outputStride];
                for (var row = 0; row < height; row++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    raw.CopyPixels(
                        new Int32Rect(
                            0,
                            row,
                            width,
                            1),
                        inputRow,
                        inputStride,
                        0);
                    for (var column = 0;
                         column < width;
                         column++)
                    {
                        var sourceOffset = column * 3;
                        var targetOffset = column * 4;
                        profile.TransformBgr(
                            inputRow[sourceOffset],
                            inputRow[sourceOffset + 1],
                            inputRow[sourceOffset + 2],
                            out var outputBlue,
                            out var outputGreen,
                            out var outputRed);
                        outputRow[targetOffset] =
                            outputBlue;
                        outputRow[targetOffset + 1] =
                            outputGreen;
                        outputRow[targetOffset + 2] =
                            outputRed;
                        outputRow[targetOffset + 3] =
                            255;
                    }
                    var targetRow =
                        data.Stride >= 0
                            ? row
                            : height - 1 - row;
                    Marshal.Copy(
                        outputRow,
                        0,
                        IntPtr.Add(
                            data.Scan0,
                            targetRow * outputStride),
                        outputStride);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static Bitmap? ConvertWithWic(
        BitmapSource frame,
        ColorContext source,
        CancellationToken cancellationToken)
    {
        var destination =
            new ColorContext(WpfPixelFormats.Bgra32);
        var converted =
            new ColorConvertedBitmap(
                frame,
                source,
                destination,
                WpfPixelFormats.Rgba64);
        converted.Freeze();
        var width = converted.PixelWidth;
        var height = converted.PixelHeight;
        var inputStride = checked(width * 8);
        var inputRow = new byte[inputStride];
        var bitmap = new Bitmap(
            width,
            height,
            DrawingPixelFormat.Format32bppArgb);
        try
        {
            var data = bitmap.LockBits(
                new Rectangle(
                    0,
                    0,
                    width,
                    height),
                ImageLockMode.WriteOnly,
                DrawingPixelFormat.Format32bppArgb);
            try
            {
                var outputStride =
                    Math.Abs(data.Stride);
                var outputRow = new byte[outputStride];
                for (var row = 0; row < height; row++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    converted.CopyPixels(
                        new Int32Rect(
                            0,
                            row,
                            width,
                            1),
                        inputRow,
                        inputStride,
                        0);
                    for (var column = 0;
                         column < width;
                         column++)
                    {
                        var sourceOffset = column * 8;
                        var targetOffset = column * 4;
                        outputRow[targetOffset] =
                            FromSixteenBit(
                                inputRow[sourceOffset + 4],
                                inputRow[sourceOffset + 5]);
                        outputRow[targetOffset + 1] =
                            FromSixteenBit(
                                inputRow[sourceOffset + 2],
                                inputRow[sourceOffset + 3]);
                        outputRow[targetOffset + 2] =
                            FromSixteenBit(
                                inputRow[sourceOffset],
                                inputRow[sourceOffset + 1]);
                        outputRow[targetOffset + 3] =
                            255;
                    }
                    var targetRow =
                        data.Stride >= 0
                            ? row
                            : height - 1 - row;
                    Marshal.Copy(
                        outputRow,
                        0,
                        IntPtr.Add(
                            data.Scan0,
                            targetRow * outputStride),
                        outputStride);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static byte FromSixteenBit(
        byte low,
        byte high)
    {
        var value = low | (high << 8);
        return (byte)(
            ((value * 255) + 32_768) /
            65_535);
    }

    private static bool IsOpaqueRgbFormat(
        WpfPixelFormat format)
    {
        return format == WpfPixelFormats.Bgr24 ||
            format == WpfPixelFormats.Rgb24 ||
            format == WpfPixelFormats.Bgr32 ||
            format == WpfPixelFormats.Rgb48 ||
            format == WpfPixelFormats.Rgb128Float;
    }
}
