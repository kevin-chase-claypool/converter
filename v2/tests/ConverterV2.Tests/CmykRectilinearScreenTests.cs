using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykRectilinearScreenTests
{
    [Fact]
    public void Dark_field_forms_one_continuous_serpentine()
    {
        var prepared = Prepared(
            Enumerable.Repeat(
                    0.8f,
                    32 * 32)
                .ToArray(),
            32,
            32,
            100.0,
            100.0);

        var result = CmykRectilinearScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykRectilinearOptions
            {
                SpacingMm = 4.0
            },
            TestContext.Current.CancellationToken);

        Assert.Single(result.Marks);
        Assert.True(result.Marks[0].Length > 100);
        Assert.True(result.Stats.Rows > 5);
        Assert.Equal(1, result.Stats.ConnectedMarks);
        Assert.True(result.Stats.RowRuns > 1);
    }

    [Fact]
    public void Blank_band_breaks_the_serpentine()
    {
        var tone = Enumerable.Repeat(
                0.8f,
                32 * 32)
            .ToArray();
        for (var y = 12;
             y < 20;
             y++)
        {
            for (var x = 0; x < 32; x++)
            {
                tone[(y * 32) + x] = 0.0f;
            }
        }
        var prepared = Prepared(
            tone,
            32,
            32,
            100.0,
            100.0);

        var result = CmykRectilinearScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            new CmykRectilinearOptions
            {
                SpacingMm = 4.0
            },
            TestContext.Current.CancellationToken);

        Assert.True(result.Marks.Count >= 2);
        Assert.All(
            result.Marks,
            mark =>
            {
                var minimumY =
                    mark.Min(point => point.Y);
                var maximumY =
                    mark.Max(point => point.Y);
                Assert.True(
                    maximumY < 37.5 + 1e-6 ||
                    minimumY > 62.5 - 1e-6);
            });
    }

    [Fact]
    public void Light_tone_opens_the_row_pitch()
    {
        var dark = Prepared(
            Enumerable.Repeat(
                    0.8f,
                    32 * 32)
                .ToArray(),
            32,
            32,
            100.0,
            100.0);
        var light = Prepared(
            Enumerable.Repeat(
                    0.2f,
                    32 * 32)
                .ToArray(),
            32,
            32,
            100.0,
            100.0);

        var darkRows =
            Baselines(dark, 4.0);
        var lightRows =
            Baselines(light, 4.0);
        var darkGap = MedianGap(darkRows);
        var lightGap = MedianGap(lightRows);

        Assert.True(
            lightGap > darkGap * 2.0,
            $"dark {darkGap:F3}, light {lightGap:F3}");
    }

    [Fact]
    public void Tone_edge_eases_the_adaptive_pitch()
    {
        var tone = new float[64 * 64];
        for (var y = 0; y < 64; y++)
        {
            for (var x = 0; x < 64; x++)
            {
                tone[(y * 64) + x] =
                    y < 32 ? 0.0f : 0.35f;
            }
        }
        var prepared = Prepared(
            tone,
            64,
            64,
            120.0,
            120.0);
        var rows = Baselines(
            prepared,
            1.0,
            angleDegrees: 0.0);
        var gaps = rows
            .Zip(
                rows.Skip(1),
                (first, second) => second - first)
            .Where(gap => gap > 0.01)
            .ToArray();
        Assert.True(gaps.Length >= 5);
        var jumps = gaps
            .Zip(
                gaps.Skip(1),
                (first, second) =>
                    Math.Max(first, second) /
                    Math.Max(
                        Math.Min(first, second),
                        1e-6))
            .ToArray();
        Assert.True(jumps.Max() < 1.25);
    }

    [Fact]
    public async Task Rectilinear_marks_match_the_python_screen_oracle()
    {
        const int width = 32;
        const int height = 32;
        var tone = new float[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                tone[(y * width) + x] =
                    (float)(
                        0.15 +
                        (0.6 *
                         (((Math.Sin(x / 5.0) *
                            Math.Cos(y / 7.0)) *
                           0.5) +
                          0.5)));
            }
        }
        var prepared = Prepared(
            tone,
            width,
            height,
            100.0,
            100.0);
        var native = CmykRectilinearScreen.Generate(
            prepared,
            CmykChannel.Magenta,
            new CmykRectilinearOptions
            {
                SpacingMm = 4.0,
                AngleDegrees = 15.0
            },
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
            # Native prepared rows are top-down; Python samples row zero at low Y.
            tone = np.flipud(tone)
            marks = screen_channel(
                tone,
                payload["geometry"],
                style="rectilinear",
                spacing_mm=payload["spacing"],
                angle_deg=payload["angle"],
            )
            print(json.dumps(marks, sort_keys=True))
            """;
        var python = await RunPythonAsync(
            script,
            JsonSerializer.Serialize(
                new
                {
                    tone,
                    width,
                    height,
                    spacing = 4.0,
                    angle = 15.0,
                    geometry = new
                    {
                        off_x = 0.0,
                        off_y = 0.0,
                        width_mm = 100.0,
                        height_mm = 100.0,
                        pixels_w = width,
                        pixels_h = height
                    }
                }),
            TestContext.Current.CancellationToken);
        using var oracle = JsonDocument.Parse(python);
        var expectedMarks = oracle.RootElement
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
        Assert.Equal(
            expectedMarks.Length,
            native.Marks.Count);
        for (var markIndex = 0;
             markIndex < expectedMarks.Length;
             markIndex++)
        {
            Assert.Equal(
                expectedMarks[markIndex].Length,
                native.Marks[markIndex].Length);
            for (var pointIndex = 0;
                 pointIndex < expectedMarks[markIndex].Length;
                 pointIndex++)
            {
                Assert.Equal(
                    expectedMarks[markIndex][pointIndex].X,
                    native.Marks[markIndex][pointIndex].X,
                    8);
                Assert.Equal(
                    expectedMarks[markIndex][pointIndex].Y,
                    native.Marks[markIndex][pointIndex].Y,
                    8);
            }
        }
    }

    [Fact]
    public void Blank_tone_produces_no_marks()
    {
        var prepared = Prepared(
            new float[16 * 16],
            16,
            16,
            80.0,
            80.0);

        var result = CmykRectilinearScreen.Generate(
            prepared,
            CmykChannel.Yellow,
            cancellationToken:
                TestContext.Current.CancellationToken);

        Assert.Empty(result.Marks);
        Assert.Equal(0, result.Stats.RowRuns);
    }

    [Fact]
    public void Cancellation_stops_before_screening()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykRectilinearScreen.Generate(
                Prepared(
                    Enumerable.Repeat(
                            0.5f,
                            8 * 8)
                        .ToArray(),
                    8,
                    8,
                    20.0,
                    20.0),
                CmykChannel.Black,
                cancellationToken: cancellation.Token));
    }

    private static IReadOnlyList<double> Baselines(
        CmykPreparedImage prepared,
        double spacing,
        double angleDegrees = 0.0)
    {
        var result = CmykRectilinearScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            new CmykRectilinearOptions
            {
                SpacingMm = spacing,
                AngleDegrees = angleDegrees
            },
            TestContext.Current.CancellationToken);
        return result.Marks
            .SelectMany(mark => mark)
            .Select(
                point => Math.Round(
                    point.Y,
                    3))
            .Distinct()
            .OrderBy(value => value)
            .ToArray();
    }

    private static double MedianGap(
        IReadOnlyList<double> rows)
    {
        var gaps = rows
            .Zip(
                rows.Skip(1),
                (first, second) => second - first)
            .Where(gap => gap > 0.01)
            .OrderBy(value => value)
            .ToArray();
        return gaps[gaps.Length / 2];
    }

    private static CmykPreparedImage Prepared(
        float[] tone,
        int width,
        int height,
        double widthMm,
        double heightMm)
    {
        var channels =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => (float[])tone.Clone());
        var tones = new CmykToneSet(
            width,
            height,
            channels);
        var rgb = new CmykRgbImage(
            width,
            height,
            Enumerable.Repeat(
                    1.0f,
                    width * height * 3)
                .ToArray());
        return new CmykPreparedImage(
            new CmykImageGeometry(
                0.0,
                0.0,
                widthMm,
                heightMm,
                width,
                height,
                widthMm / width),
            rgb,
            tones,
            new float[width * height],
            new byte[width * height]);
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
