using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.Json;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

[Collection("SystemDrawingRaster")]
public sealed class CmykImagePreparationTests
{
    [Fact]
    public void Page_fit_records_the_shared_millimetre_frame()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "wide.png");
            SaveImage(
                path,
                20,
                10,
                (_, _) => Color.FromArgb(210, 120, 90));

            var prepared = CmykImagePreparer.PrepareFile(
                path,
                new CmykImagePreparationOptions
                {
                    PageWidthMm = 100.0,
                    PageHeightMm = 100.0,
                    MarginMm = 10.0,
                    ResolutionPixels = 32,
                    AutoLevels = false,
                    Separation = EqualSeparation()
                },
                TestContext.Current.CancellationToken);

            Assert.Equal(80.0, prepared.Geometry.WidthMm, 6);
            Assert.Equal(40.0, prepared.Geometry.HeightMm, 6);
            Assert.Equal(10.0, prepared.Geometry.OffsetXmm, 6);
            Assert.Equal(30.0, prepared.Geometry.OffsetYmm, 6);
            Assert.Equal(20, prepared.Geometry.PixelWidth);
            Assert.Equal(10, prepared.Geometry.PixelHeight);
            Assert.Equal(
                4.0,
                prepared.Geometry.MmPerPixel,
                6);
            Assert.True(
                prepared.Tones[CmykChannel.Black][0] > 0.0);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Transparent_pixels_composite_over_paper_without_ink()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "alpha.png");
            using (var bitmap = new Bitmap(
                       16,
                       16,
                       PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var brush = new SolidBrush(
                       Color.FromArgb(220, 130, 100)))
            {
                graphics.Clear(Color.Transparent);
                graphics.FillRectangle(
                    brush,
                    new Rectangle(4, 4, 8, 8));
                bitmap.Save(path, ImageFormat.Png);
            }

            var prepared = CmykImagePreparer.PrepareFile(
                path,
                new CmykImagePreparationOptions
                {
                    PageWidthMm = 40.0,
                    PageHeightMm = 40.0,
                    MarginMm = 0.0,
                    ResolutionPixels = 16,
                    AutoLevels = false,
                    Separation = new CmykSeparationOptions
                    {
                        Gcr = 0.6,
                        Weights = EqualWeights()
                    }
                },
                TestContext.Current.CancellationToken);

            Assert.Equal(1, prepared.PaperMask.Span[0]);
            Assert.Equal(
                1,
                prepared.PaperMask.Span[15]);
            Assert.Equal(
                0,
                prepared.PaperMask.Span[(8 * 16) + 8]);
            foreach (var channel in CmykSetContract.Channels)
            {
                Assert.True(
                    prepared.Tones[channel][0] < 1e-6);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Auto_levels_expands_a_low_key_gradient()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "low-key.png");
            SaveImage(
                path,
                32,
                32,
                (x, _) =>
                {
                    var value = 90 + ((x * 40) / 31);
                    return Color.FromArgb(value, value, value);
                });
            CmykPreparedImage Prepare(bool autoLevels)
            {
                return CmykImagePreparer.PrepareFile(
                    path,
                    new CmykImagePreparationOptions
                    {
                        PageWidthMm = 80.0,
                        PageHeightMm = 80.0,
                        MarginMm = 4.0,
                        ResolutionPixels = 32,
                        AutoLevels = autoLevels,
                        Separation = EqualSeparation()
                    },
                    TestContext.Current.CancellationToken);
            }

            var plain = Prepare(false);
            var stretched = Prepare(true);
            var plainRange = Range(plain.Tones[CmykChannel.Black]);
            var stretchedRange = Range(
                stretched.Tones[CmykChannel.Black]);

            Assert.True(
                stretchedRange > plainRange + 0.20,
                $"plain {plainRange:F3}, stretched {stretchedRange:F3}");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Depth_uses_scene_luminance_before_ink_controls()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "ramp.png");
            SaveImage(
                path,
                16,
                16,
                (x, _) =>
                {
                    var value = 32 + (x * 12);
                    return Color.FromArgb(value, 128, 64);
                });
            CmykPreparedImage Prepare(
                CmykSeparationOptions separation,
                double saturation = 1.0,
                double contrast = 1.0,
                double brightness = 100.0)
            {
                return CmykImagePreparer.PrepareFile(
                    path,
                    new CmykImagePreparationOptions
                    {
                        PageWidthMm = 80.0,
                        PageHeightMm = 80.0,
                        MarginMm = 4.0,
                        ResolutionPixels = 16,
                        AutoLevels = false,
                        Saturation = saturation,
                        Contrast = contrast,
                        BrightnessPercent = brightness,
                        Separation = separation
                    },
                    TestContext.Current.CancellationToken);
            }

            var neutral = Prepare(EqualSeparation());
            var processed = Prepare(
                new CmykSeparationOptions
                {
                    Gcr = 0.99,
                    Weights = EqualWeights(),
                    Gamma = 3.0
                },
                saturation: 1.25,
                contrast: 2.5,
                brightness: 40.0);

            Assert.Equal(
                neutral.Depth.ToArray(),
                processed.Depth.ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Prepared_tones_match_the_python_image_pipeline()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "parity.png");
            var colors = new[]
            {
                Color.White,
                Color.Black,
                Color.FromArgb(220, 130, 100),
                Color.FromArgb(30, 80, 170),
                Color.FromArgb(240, 220, 80),
                Color.FromArgb(40, 160, 90),
                Color.FromArgb(120, 120, 120),
                Color.FromArgb(200, 60, 90),
                Color.FromArgb(10, 20, 30),
                Color.FromArgb(250, 240, 230),
                Color.FromArgb(80, 200, 220),
                Color.FromArgb(190, 160, 120)
            };
            SaveImage(
                path,
                8,
                8,
                (x, y) => colors[(y * 8 + x) % colors.Length]);
            var options = new CmykImagePreparationOptions
            {
                PageWidthMm = 40.0,
                PageHeightMm = 30.0,
                MarginMm = 0.0,
                ResolutionPixels = 16,
                AutoLevels = false,
                Separation = new CmykSeparationOptions
                {
                    Gcr = 0.6,
                    Weights = EqualWeights(),
                    Gamma = 1.0
                }
            };
            var native = CmykImagePreparer.PrepareFile(
                path,
                options,
                TestContext.Current.CancellationToken);

            const string script = """
                import json
                import sys
                import numpy as np
                from converter_core.cmyk import (
                    _load_color_managed_image,
                    prepare_image_tones,
                )

                payload = json.load(sys.stdin)
                source_rgb = (
                    np.asarray(
                        _load_color_managed_image(payload["path"]),
                        dtype=np.float32,
                    ) / 255.0
                )
                tones, geometry = prepare_image_tones(
                    payload["path"],
                    payload["pageWidth"],
                    payload["pageHeight"],
                    margin_mm=payload["margin"],
                    resolution_px=payload["resolution"],
                    auto_levels=False,
                    gcr=0.6,
                    weights=(1.0, 1.0, 1.0, 1.0),
                    gamma=1.0,
                )
                print(json.dumps({
                    "geometry": geometry,
                    "tones": {
                        channel: tones[channel].ravel().tolist()
                        for channel in ("c", "m", "y", "k")
                    },
                    "depth": tones["depth"].ravel().tolist(),
                    "paper_mask": tones["paper_mask"].ravel().tolist(),
                    "source_rgb": source_rgb.ravel().tolist(),
                }, sort_keys=True))
                """;
            var python = await RunPythonAsync(
                script,
                JsonSerializer.Serialize(
                    new
                    {
                        path,
                        pageWidth = options.PageWidthMm,
                        pageHeight = options.PageHeightMm,
                        margin = options.MarginMm,
                        resolution = options.ResolutionPixels
                    }),
                TestContext.Current.CancellationToken);
            using var oracle = JsonDocument.Parse(python);
            var geometry = oracle.RootElement.GetProperty("geometry");
            Assert.Equal(
                native.Geometry.PixelWidth,
                geometry.GetProperty("pixels_w").GetInt32());
            Assert.Equal(
                native.Geometry.PixelHeight,
                geometry.GetProperty("pixels_h").GetInt32());
            Assert.Equal(
                native.Geometry.OffsetXmm,
                geometry.GetProperty("off_x").GetDouble(),
                6);
            Assert.Equal(
                native.Geometry.OffsetYmm,
                geometry.GetProperty("off_y").GetDouble(),
                6);
            var expectedRgb = oracle.RootElement
                .GetProperty("source_rgb")
                .EnumerateArray()
                .Select(value => value.GetSingle())
                .ToArray();
            var nativeRgb = native.Rgb.Pixels;
            for (var index = 0;
                 index < expectedRgb.Length;
                 index++)
            {
                Assert.True(
                    Math.Abs(expectedRgb[index] - nativeRgb[index]) <=
                    1e-6,
                    $"RGB[{index}] expected {expectedRgb[index]:F6}, " +
                    $"actual {nativeRgb[index]:F6}");
            }
            foreach (var channel in CmykSetContract.Channels)
            {
                var expected = oracle.RootElement
                    .GetProperty("tones")
                    .GetProperty(
                        CmykSetContract.ShortName(channel))
                    .EnumerateArray()
                    .Select(value => value.GetSingle())
                    .ToArray();
                var actual = native.Tones[channel].ToArray();
                for (var index = 0;
                     index < expected.Length;
                     index++)
                {
                    var difference = Math.Abs(
                        expected[index] - actual[index]);
                    Assert.True(
                        difference <= 5e-5,
                        $"{channel}[{index}] expected {expected[index]:F6}, " +
                        $"actual {actual[index]:F6}, difference {difference:F6}");
                }
            }
            var expectedDepth = oracle.RootElement
                .GetProperty("depth")
                .EnumerateArray()
                .Select(value => value.GetSingle())
                .ToArray();
            var nativeDepth = native.Depth.Span;
            for (var index = 0;
                 index < expectedDepth.Length;
                 index++)
            {
                Assert.InRange(
                    Math.Abs(
                        expectedDepth[index] -
                        nativeDepth[index]),
                    0.0,
                    2e-6);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Sharpening_matches_python_luminance_unsharp_mask()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(
                directory,
                "edges.png");
            SaveImage(
                path,
                32,
                24,
                (x, y) =>
                {
                    var stripe =
                        ((x + (2 * y)) % 7) < 3;
                    var baseValue =
                        stripe
                            ? 35 + (y * 5)
                            : 220 - (x * 2);
                    return Color.FromArgb(
                        Math.Clamp(baseValue, 0, 255),
                        Math.Clamp(baseValue + 18, 0, 255),
                        Math.Clamp(baseValue - 12, 0, 255));
                });
            var options = new CmykImagePreparationOptions
            {
                PageWidthMm = 40.0,
                PageHeightMm = 30.0,
                MarginMm = 0.0,
                ResolutionPixels = 32,
                AutoLevels = false,
                SharpenAmountPercent = 70.0,
                SharpenRadiusMm = 1.5,
                Separation = EqualSeparation()
            };

            var native = CmykImagePreparer.PrepareFile(
                path,
                options,
                TestContext.Current.CancellationToken);
            await AssertPreparedTonesMatchPythonAsync(
                path,
                options,
                toneTolerance: 5e-5,
                TestContext.Current.CancellationToken);

            var unsharpened =
                CmykImagePreparer.PrepareFile(
                    path,
                    options with
                    {
                        SharpenAmountPercent = 0.0
                    },
                    TestContext.Current.CancellationToken);
            Assert.False(
                unsharpened.Tones[CmykChannel.Black]
                    .SequenceEqual(
                        native.Tones[CmykChannel.Black]));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task K_only_cleanup_matches_python_neutral_shadow_model()
    {
        var directory = NewTemporaryDirectory();
        try
        {
            var path = Path.Combine(
                directory,
                "shadows.png");
            SaveImage(
                path,
                32,
                24,
                (x, _) =>
                {
                    if (x < 10)
                    {
                        return Color.FromArgb(85, 85, 88);
                    }
                    if (x < 20)
                    {
                        return Color.FromArgb(42, 42, 45);
                    }
                    if (x < 26)
                    {
                        return Color.FromArgb(35, 85, 45);
                    }
                    return Color.FromArgb(215, 215, 215);
                });
            var options = new CmykImagePreparationOptions
            {
                PageWidthMm = 40.0,
                PageHeightMm = 30.0,
                MarginMm = 0.0,
                ResolutionPixels = 32,
                AutoLevels = false,
                KOnlyShadows = true,
                KOnlyShadowThresholdPercent = 70.0,
                KOnlyColorTolerancePercent = 12.0,
                KOnlyRadiusMm = 0.475,
                Separation = EqualSeparation()
            };

            var native = CmykImagePreparer.PrepareFile(
                path,
                options,
                TestContext.Current.CancellationToken);
            await AssertPreparedTonesMatchPythonAsync(
                path,
                options,
                toneTolerance: 5e-5,
                TestContext.Current.CancellationToken);

            var withoutCleanup =
                CmykImagePreparer.PrepareFile(
                    path,
                    options with
                    {
                        KOnlyShadows = false
                    },
                    TestContext.Current.CancellationToken);
            Assert.False(
                withoutCleanup.Tones[CmykChannel.Black]
                    .SequenceEqual(
                        native.Tones[CmykChannel.Black]));
            Assert.False(
                withoutCleanup.Tones[CmykChannel.Magenta]
                    .SequenceEqual(
                        native.Tones[CmykChannel.Magenta]));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Cancellation_stops_preparation()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykImagePreparer.PrepareFile(
                "unused.png",
                new CmykImagePreparationOptions
                {
                    PageWidthMm = 10.0,
                    PageHeightMm = 10.0
                },
                cancellation.Token));
    }

    private static CmykSeparationOptions EqualSeparation()
    {
        return new CmykSeparationOptions
        {
            Gcr = 0.6,
            Weights = EqualWeights(),
            Gamma = 1.0
        };
    }

    private static Dictionary<CmykChannel, double> EqualWeights()
    {
        return CmykSetContract.Channels.ToDictionary(
            channel => channel,
            _ => 1.0);
    }

    private static double Range(IReadOnlyList<float> values)
    {
        return values.Max() - values.Min();
    }

    private static void SaveImage(
        string path,
        int width,
        int height,
        Func<int, int, Color> color)
    {
        using var bitmap = new Bitmap(
            width,
            height,
            PixelFormat.Format32bppArgb);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, color(x, y));
            }
        }
        bitmap.Save(path, ImageFormat.Png);
    }

    private static string NewTemporaryDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-cmyk-image-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static async Task AssertPreparedTonesMatchPythonAsync(
        string path,
        CmykImagePreparationOptions options,
        double toneTolerance,
        CancellationToken cancellationToken)
    {
        var native = CmykImagePreparer.PrepareFile(
            path,
            options,
            cancellationToken);
        const string script = """
            import json
            import sys
            from converter_core.cmyk import prepare_image_tones

            payload = json.load(sys.stdin)
            tones, _geometry = prepare_image_tones(
                payload["path"],
                payload["pageWidth"],
                payload["pageHeight"],
                margin_mm=payload["margin"],
                resolution_px=payload["resolution"],
                auto_levels=False,
                gcr=0.6,
                weights=(1.0, 1.0, 1.0, 1.0),
                gamma=1.0,
                sharpen_pct=payload["sharpenAmount"],
                sharpen_radius_mm=payload["sharpenRadius"],
                k_only_shadows=payload["kOnly"],
                k_only_shadow_threshold_pct=payload["kOnlyThreshold"],
                k_only_color_tolerance_pct=payload["kOnlyTolerance"],
                k_only_radius_mm=payload["kOnlyRadius"],
            )
            print(json.dumps({
                "tones": {
                    channel: tones[channel].ravel().tolist()
                    for channel in ("c", "m", "y", "k")
                },
                "depth": tones["depth"].ravel().tolist(),
            }))
            """;
        var python = await RunPythonAsync(
            script,
            JsonSerializer.Serialize(
                new
                {
                    path,
                    pageWidth = options.PageWidthMm,
                    pageHeight = options.PageHeightMm,
                    margin = options.MarginMm,
                    resolution = options.ResolutionPixels,
                    sharpenAmount =
                        options.SharpenAmountPercent,
                    sharpenRadius =
                        options.SharpenRadiusMm,
                    kOnly = options.KOnlyShadows,
                    kOnlyThreshold =
                        options.KOnlyShadowThresholdPercent,
                    kOnlyTolerance =
                        options.KOnlyColorTolerancePercent,
                    kOnlyRadius = options.KOnlyRadiusMm
                }),
            cancellationToken);
        using var oracle = JsonDocument.Parse(python);
        foreach (var channel in CmykSetContract.Channels)
        {
            var expected = oracle.RootElement
                .GetProperty("tones")
                .GetProperty(
                    CmykSetContract.ShortName(channel))
                .EnumerateArray()
                .Select(value => value.GetSingle())
                .ToArray();
            var actual = native.Tones[channel].ToArray();
            Assert.Equal(expected.Length, actual.Length);
            for (var index = 0;
                 index < expected.Length;
                 index++)
            {
                var difference = Math.Abs(
                    expected[index] - actual[index]);
                Assert.True(
                    difference <= toneTolerance,
                    $"{channel}[{index}] expected {expected[index]:F6}, " +
                    $"actual {actual[index]:F6}, difference {difference:F6}");
            }
        }
        var expectedDepth = oracle.RootElement
            .GetProperty("depth")
            .EnumerateArray()
            .Select(value => value.GetSingle())
            .ToArray();
        var nativeDepth = native.Depth.Span;
        Assert.Equal(expectedDepth.Length, nativeDepth.Length);
        for (var index = 0;
             index < expectedDepth.Length;
             index++)
        {
            Assert.InRange(
                Math.Abs(
                    expectedDepth[index] -
                    nativeDepth[index]),
                0.0,
                2e-6);
        }
    }

    private static async Task<string> RunPythonAsync(
        string script,
        string payload,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = RepositoryPaths.Python313Executable,
            WorkingDirectory = RepositoryPaths.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add(script);
        startInfo.Environment["PYTHONPATH"] =
            Path.Combine(
                RepositoryPaths.Root,
                "software");
        using var process = Process.Start(startInfo);
        Assert.NotNull(process);
        await process.StandardInput.WriteAsync(payload);
        process.StandardInput.Close();
        var output =
            process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error =
            process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var standardOutput = await output;
        var standardError = await error;
        Assert.True(
            process.ExitCode == 0,
            standardError + Environment.NewLine + standardOutput);
        return standardOutput;
    }
}
