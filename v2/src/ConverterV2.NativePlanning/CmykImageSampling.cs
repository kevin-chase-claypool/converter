namespace ConverterV2.NativePlanning;

internal static class CmykImageSampling
{
    public static double SampleTone(
        IReadOnlyList<float> tone,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var index = PixelIndex(geometry, x, y);
        return index < 0 ? 0.0 : tone[index];
    }

    public static double SampleTone(
        ReadOnlyMemory<float> tone,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var index = PixelIndex(geometry, x, y);
        return index < 0 ? 0.0 : tone.Span[index];
    }

    public static double SampleMask(
        ReadOnlySpan<byte> mask,
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var index = PixelIndex(geometry, x, y);
        return index < 0 ? 0.0 : mask[index];
    }

    private static int PixelIndex(
        CmykImageGeometry geometry,
        double x,
        double y)
    {
        var right =
            geometry.OffsetXmm + geometry.WidthMm;
        var top =
            geometry.OffsetYmm + geometry.HeightMm;
        if (x < geometry.OffsetXmm ||
            x > right ||
            y < geometry.OffsetYmm ||
            y > top)
        {
            return -1;
        }
        var column = Math.Clamp(
            (int)((x - geometry.OffsetXmm) /
                  geometry.WidthMm *
                  geometry.PixelWidth),
            0,
            geometry.PixelWidth - 1);
        var rowFromBottom = Math.Clamp(
            (int)((y - geometry.OffsetYmm) /
                  geometry.HeightMm *
                  geometry.PixelHeight),
            0,
            geometry.PixelHeight - 1);
        var sourceRow =
            geometry.PixelHeight -
            1 -
            rowFromBottom;
        return (sourceRow * geometry.PixelWidth) + column;
    }
}
