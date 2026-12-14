using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using ConverterV2.Domain.Primitives;
using ConverterV2.Svg;

namespace ConverterV2.Tests;

[Collection("SystemDrawingRaster")]
public sealed class SvgToneSurfaceReaderTests
{
    [Fact]
    public void Svg_gradient_is_rendered_into_darkness_samples()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="40" height="20" viewBox="0 0 40 20">
              <defs>
                <linearGradient id="fade" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="40" y2="0">
                  <stop offset="0" stop-color="#000000"/>
                  <stop offset="1" stop-color="#ffffff"/>
                </linearGradient>
              </defs>
              <rect width="40" height="20" fill="url(#fade)"/>
            </svg>
            """;

        var surface = SvgToneSurfaceReader.ReadSvgText(
            svg,
            pixelsPerUnit: 2.0,
            TestContext.Current.CancellationToken);

        Assert.Equal(new GeometryBounds(0.0, 0.0, 40.0, 20.0), surface.Bounds);
        Assert.Equal(80, surface.Width);
        Assert.Equal(40, surface.Height);
        var left = surface.DarknessAt(new Point2(2.0, 10.0));
        var right = surface.DarknessAt(new Point2(38.0, 10.0));
        Assert.True(left > 0.85, $"left darkness was {left:F3}");
        Assert.True(right < 0.10, $"right darkness was {right:F3}");
        Assert.Equal(0.0, surface.DarknessAt(new Point2(-1.0, 10.0)));
    }

    [Fact]
    public void Raster_tone_uses_luminance_and_keeps_transparent_pixels_blank()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-tone-{Guid.NewGuid():N}.png");
        try
        {
            using (var bitmap = new Bitmap(
                       20,
                       10,
                       PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.FillRectangle(
                    Brushes.Black,
                    new Rectangle(0, 0, 10, 10));
                graphics.FillRectangle(
                    Brushes.White,
                    new Rectangle(10, 0, 10, 10));
                bitmap.Save(path, ImageFormat.Png);
            }

            var surface = SvgToneSurfaceReader.ReadFile(
                path,
                pixelsPerUnit: 1.0,
                TestContext.Current.CancellationToken);

            Assert.True(surface.DarknessAt(new Point2(2.0, 5.0)) > 0.95);
            Assert.True(surface.DarknessAt(new Point2(17.0, 5.0)) < 0.05);
            Assert.Equal(new GeometryBounds(0.0, 0.0, 20.0, 10.0), surface.Bounds);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Svg_tone_preserves_the_source_vertical_axis()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="20" height="20" viewBox="0 0 20 20">
              <rect y="0" width="20" height="10" fill="#000000"/>
              <rect y="10" width="20" height="10" fill="#ffffff"/>
            </svg>
            """;

        var surface = SvgToneSurfaceReader.ReadSvgText(
            svg,
            pixelsPerUnit: 1.0,
            TestContext.Current.CancellationToken);

        Assert.True(
            surface.DarknessAt(new Point2(10.0, 2.0)) > 0.95);
        Assert.True(
            surface.DarknessAt(new Point2(10.0, 18.0)) < 0.05);
    }

    [Fact]
    public void Cancellation_prevents_tone_rendering()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => SvgToneSurfaceReader.ReadSvgText(
                """<svg xmlns="http://www.w3.org/2000/svg" width="10" height="10"><rect width="10" height="10"/></svg>""",
                pixelsPerUnit: 1.0,
                cancellationToken: cancellation.Token));
    }
}
