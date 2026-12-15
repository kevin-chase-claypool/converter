using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykWaveScreenTests
{
    [Theory]
    [InlineData(
        CmykWaveStyle.WavesEven,
        "waves_even",
        false,
        false,
        5.0,
        3.0)]
    [InlineData(
        CmykWaveStyle.WavesEven,
        "waves_even",
        true,
        false,
        5.0,
        3.0)]
    [InlineData(
        CmykWaveStyle.WavesFixed,
        "waves_fixed",
        false,
        false,
        5.0,
        3.0)]
    [InlineData(
        CmykWaveStyle.WavesFidelity,
        "waves_fidelity",
        false,
        false,
        5.0,
        3.0)]
    [InlineData(
        CmykWaveStyle.WavesFidelity,
        "waves_fidelity",
        false,
        false,
        2.0,
        1.98)]
    [InlineData(
        CmykWaveStyle.WavesZero,
        "waves_zero",
        false,
        true,
        5.0,
        3.0)]
    [InlineData(
        CmykWaveStyle.Waves,
        "waves",
        false,
        true,
        5.0,
        3.0)]
    public async Task Wave_styles_match_the_python_screen_oracle(
        CmykWaveStyle style,
        string pythonStyle,
        bool perRowToneSpacing,
        bool allowVariableWaveSpacing,
        double spacing,
        double clearance)
    {
        var fixture = CreateFixture();
        var depthSource =
            style == CmykWaveStyle.WavesFixed
                ? CmykWaveDepthSource.ChannelTone
                : CmykWaveDepthSource.SceneDepth;
        var options = new CmykWaveOptions
        {
            Style = style,
            SpacingMm = spacing,
            AngleDegrees = 22.5,
            DotScale = 0.9,
            Seed = 7,
            PathToleranceMm = 0.05,
            MinimumLengthMm = 0.8,
            PenDiameterMm =
                spacing < 3.0 ? 1.95 : 0.9,
            RowClearanceMm = clearance,
            AllowVariableWaveSpacing =
                allowVariableWaveSpacing,
            PerRowToneSpacing = perRowToneSpacing,
            RespectPaperMask = true,
            DepthSource = depthSource,
            WaveFrequencyVariation = 0.18,
            WavePeriodPitches = 2.5,
            WavePeriodVariation = 0.60,
            WaveDepthIntensity = 1.5,
            FidelityDensityGain = 1.4
        };
        var native = CmykWaveScreen.Generate(
            fixture.Prepared,
            CmykChannel.Magenta,
            options,
            TestContext.Current.CancellationToken);

        const string script = """
            import json
            import sys
            import numpy as np
            from converter_core.cmyk import screen_channel

            payload = json.load(sys.stdin)
            tone = np.asarray(
                payload["tone"],
                dtype=np.float32,
            ).reshape(payload["height"], payload["width"])
            depth = np.asarray(
                payload["depth"],
                dtype=np.float32,
            ).reshape(payload["height"], payload["width"])
            blank = np.asarray(
                payload["blank"],
                dtype=np.float32,
            ).reshape(payload["height"], payload["width"])
            # Native prepared rows are top-down; Python samples row zero at low Y.
            tone = np.flipud(tone)
            depth = np.flipud(depth)
            blank = np.flipud(blank)
            marks = screen_channel(
                tone,
                payload["geometry"],
                style=payload["style"],
                spacing_mm=payload["spacing"],
                dot_scale=payload["dot_scale"],
                angle_deg=payload["angle"],
                seed=payload["seed"],
                pen_diameter_mm=payload["pen_diameter"],
                path_tolerance_mm=payload["path_tolerance"],
                depth_tone=(
                    tone
                    if payload["depth_source"] == "channel"
                    else depth
                ),
                blank_tone=blank,
                row_clearance_mm=payload["clearance"],
                allow_variable_wave_spacing=(
                    payload["allow_variable_wave_spacing"]
                ),
                per_row_tone_spacing=payload["per_row_tone_spacing"],
                wave_frequency_variation=payload["frequency_variation"],
                wave_period_pitches=payload["period_pitches"],
                wave_period_variation=payload["period_variation"],
                wave_depth_intensity=payload["depth_intensity"],
                fidelity_density_gain=payload["density_gain"],
            )
            print(json.dumps(marks, sort_keys=True))
            """;
        var python = await RunPythonAsync(
            script,
            JsonSerializer.Serialize(
                new
                {
                    tone = fixture.Tone,
                    depth = fixture.Depth,
                    blank = fixture.Blank.Select(
                        value => (double)value).ToArray(),
                    width = fixture.Width,
                    height = fixture.Height,
                    style = pythonStyle,
                    spacing = options.SpacingMm,
                    dot_scale = options.DotScale,
                    angle = options.AngleDegrees,
                    seed = options.Seed,
                    pen_diameter = options.PenDiameterMm,
                    path_tolerance = options.PathToleranceMm,
                    depth_source =
                        depthSource ==
                        CmykWaveDepthSource.ChannelTone
                            ? "channel"
                            : "scene",
                    clearance = options.RowClearanceMm,
                    allow_variable_wave_spacing =
                        options.AllowVariableWaveSpacing,
                    per_row_tone_spacing =
                        options.PerRowToneSpacing,
                    frequency_variation =
                        options.WaveFrequencyVariation,
                    period_pitches =
                        options.WavePeriodPitches,
                    period_variation =
                        options.WavePeriodVariation,
                    depth_intensity =
                        options.WaveDepthIntensity,
                    density_gain =
                        options.FidelityDensityGain,
                    geometry = new
                    {
                        off_x = fixture.OffsetX,
                        off_y = fixture.OffsetY,
                        width_mm = fixture.WidthMm,
                        height_mm = fixture.HeightMm,
                        pixels_w = fixture.Width,
                        pixels_h = fixture.Height
                    }
                }),
            TestContext.Current.CancellationToken);
        using var oracle = JsonDocument.Parse(python);
        var expected = oracle.RootElement
            .EnumerateArray()
            .Select(
                mark => mark
                    .EnumerateArray()
                    .Select(
                        point => new Point2(
                            point[0].GetDouble(),
                            point[1].GetDouble()))
                    .ToArray())
            .ToArray();

        Assert.True(
            expected.Length == native.Marks.Count,
            $"expected {expected.Length} marks/{expected.Sum(mark => mark.Length)} points, " +
            $"actual {native.Marks.Count} marks/{native.Stats.Points} points, " +
            $"stats {native.Stats}");
        var maximumError = 0.0;
        for (var markIndex = 0;
             markIndex < expected.Length;
             markIndex++)
        {
            Assert.Equal(
                expected[markIndex].Length,
                native.Marks[markIndex].Length);
            for (var pointIndex = 0;
                 pointIndex < expected[markIndex].Length;
                 pointIndex++)
            {
                maximumError = Math.Max(
                    maximumError,
                    Math.Abs(
                        expected[markIndex][pointIndex].X -
                        native.Marks[markIndex][pointIndex].X));
                maximumError = Math.Max(
                    maximumError,
                    Math.Abs(
                        expected[markIndex][pointIndex].Y -
                        native.Marks[markIndex][pointIndex].Y));
            }
        }
        Assert.True(
            maximumError <= 1e-7,
            $"maximum Wave coordinate difference was {maximumError:0.########} mm");
    }

    [Fact]
    public void Legacy_wave_values_promote_to_even_spacing_by_default()
    {
        var fixture = CreateFixture();
        var options = new CmykWaveOptions
        {
            Style = CmykWaveStyle.WavesZero,
            SpacingMm = 5.0,
            PenDiameterMm = 0.9,
            RowClearanceMm = 3.0,
            PerRowToneSpacing = true,
            WavePeriodVariation = 0.5
        };

        var promoted = CmykWaveScreen.Generate(
            fixture.Prepared,
            CmykChannel.Cyan,
            options,
            TestContext.Current.CancellationToken);
        var even = CmykWaveScreen.Generate(
            fixture.Prepared,
            CmykChannel.Cyan,
            options with
            {
                Style = CmykWaveStyle.WavesEven
            },
            TestContext.Current.CancellationToken);

        Assert.True(promoted.Stats.PromotedToEvenSpacing);
        Assert.Equal("waves_even", promoted.Stats.Style);
        Assert.Equal(even.Marks.Count, promoted.Marks.Count);
        Assert.Equal(even.Stats.Points, promoted.Stats.Points);
        for (var markIndex = 0;
             markIndex < even.Marks.Count;
             markIndex++)
        {
            Assert.Equal(
                even.Marks[markIndex],
                promoted.Marks[markIndex]);
        }
    }

    [Fact]
    public void Fixed_baseline_rows_retain_uniform_baselines_and_row_metadata()
    {
        var fixture = CreateFixture();
        var result = CmykWaveScreen.Generate(
            fixture.Prepared,
            CmykChannel.Black,
            new CmykWaveOptions
            {
                Style = CmykWaveStyle.WavesFixed,
                SpacingMm = 5.0,
                PenDiameterMm = 0.9,
                RowClearanceMm = 3.0,
                WavePeriodPitches = 2.5,
                WavePeriodVariation = 0.6,
                WaveDepthIntensity = 1.5
            },
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.Rows);
        Assert.All(
            result.Rows,
            row =>
            {
                Assert.Equal("fixed_baselines", row.Policy);
                Assert.Equal(2.5, row.PeriodPitches);
                Assert.Equal(0.6, row.PeriodVariation);
                Assert.Equal(1.5, row.DepthIntensity);
                Assert.NotNull(row.ClearanceScale);
            });
        var baselines = result.Rows
            .Select(row => row.RowIndex)
            .Distinct()
            .Order()
            .Select(
                index => result.Rows
                    .First(row => row.RowIndex == index)
                    .BaselineMm)
            .ToArray();
        for (var index = 1;
             index < baselines.Length;
             index++)
        {
            Assert.Equal(
                5.0,
                baselines[index].DistanceTo(baselines[index - 1]),
                8);
        }
    }

    [Fact]
    public void Masked_white_paper_stays_out_of_every_wave()
    {
        const int size = 16;
        var tone = new float[size * size];
        var depth = new float[size * size];
        var blank = new byte[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var index = (y * size) + x;
                tone[index] = x < size / 2 ? 0.75f : 0.0f;
                depth[index] = x < size / 2 ? 0.75f : 0.0f;
                blank[index] = x < size / 2 ? (byte)0 : (byte)1;
            }
        }
        var prepared = Prepared(tone, depth, blank, size, size);

        var result = CmykWaveScreen.Generate(
            prepared,
            CmykChannel.Yellow,
            new CmykWaveOptions
            {
                Style = CmykWaveStyle.WavesFidelity,
                SpacingMm = 4.0,
                PenDiameterMm = 0.8,
                RowClearanceMm = 2.0,
                DepthSource = CmykWaveDepthSource.SceneDepth,
                RespectPaperMask = true,
                WaveFrequencyVariation = 0.18,
                WavePeriodPitches = 2.0,
                WavePeriodVariation = 0.4,
                WaveDepthIntensity = 1.0
            },
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(result.Marks);
        Assert.All(
            result.Marks.SelectMany(mark => mark),
            point => Assert.True(point.X <= 30.0 + 1e-6));
    }

    [Fact]
    public void Variable_depth_wave_rejects_a_pitch_inside_the_pen_envelope()
    {
        var fixture = CreateFixture();
        var exception =
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CmykWaveScreen.Generate(
                    fixture.Prepared,
                    CmykChannel.Cyan,
                    new CmykWaveOptions
                    {
                        Style = CmykWaveStyle.WavesFixed,
                        SpacingMm = 1.85,
                        PenDiameterMm = 1.5,
                        RowClearanceMm = 1.8
                    },
                    TestContext.Current.CancellationToken));

        Assert.Contains(
            "larger effective pitch",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Cancellation_stops_wave_generation()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        var fixture = CreateFixture();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykWaveScreen.Generate(
                fixture.Prepared,
                CmykChannel.Cyan,
                cancellationToken: cancellation.Token));
    }

    private static WaveFixture CreateFixture()
    {
        const int width = 24;
        const int height = 24;
        var tone = new float[width * height];
        var depth = new float[width * height];
        var blank = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = (y * width) + x;
                var surface =
                    0.42 +
                    (0.26 *
                     Math.Sin((x * 0.31) + (y * 0.17))) +
                    (0.18 *
                     Math.Cos((y * 0.29) - (x * 0.11)));
                tone[index] = (float)Math.Clamp(
                    surface,
                    0.08,
                    0.95);
                depth[index] = (float)Math.Clamp(
                    0.22 +
                    (0.66 *
                     ((x + (2.0 * y)) /
                      ((width - 1) + (2.0 * (height - 1))))),
                    0.0,
                    1.0);
                blank[index] =
                    x >= width - 4
                        ? (byte)1
                        : (byte)0;
            }
        }
        return new WaveFixture(
            tone,
            depth,
            blank,
            width,
            height,
            Prepared(
                tone,
                depth,
                blank,
                width,
                height));
    }

    private static CmykPreparedImage Prepared(
        float[] tone,
        float[] depth,
        byte[] blank,
        int width,
        int height)
    {
        var channels =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => (float[])tone.Clone());
        return new CmykPreparedImage(
            new CmykImageGeometry(
                4.0,
                3.0,
                52.0,
                46.0,
                width,
                height,
                (52.0 / width + 46.0 / height) / 2.0),
            new CmykRgbImage(
                width,
                height,
                Enumerable.Repeat(
                        1.0f,
                        width * height * 3)
                    .ToArray()),
            new CmykToneSet(
                width,
                height,
                channels),
            depth,
            blank);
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

    private sealed record WaveFixture(
        float[] Tone,
        float[] Depth,
        byte[] Blank,
        int Width,
        int Height,
        CmykPreparedImage Prepared)
    {
        public double OffsetX => 4.0;

        public double OffsetY => 3.0;

        public double WidthMm => 52.0;

        public double HeightMm => 46.0;
    }
}
