using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykStippleScreenTests
{
    [Theory]
    [InlineData(CmykStippleStyle.Stipple, "stipple", 1)]
    [InlineData(CmykStippleStyle.Stipple, "stipple", 2)]
    [InlineData(CmykStippleStyle.Tsp, "tsp", 1)]
    [InlineData(CmykStippleStyle.Tsp, "tsp", 2)]
    public async Task Stipple_and_tsp_marks_match_the_python_oracle(
        CmykStippleStyle style,
        string pythonStyle,
        int overdraw)
    {
        var (tone, prepared) = CreateFixture();
        var native = CmykStippleScreen.Generate(
            prepared,
            CmykChannel.Magenta,
            new CmykStippleOptions
            {
                Style = style,
                SpacingMm = 7.0,
                DotScale = 0.8,
                Seed = 3,
                PenDiameterMm = 0.3,
                MaximumMarks = 80,
                Overdraw = overdraw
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
                style=payload["style"],
                spacing_mm=payload["spacing"],
                dot_scale=payload["dot_scale"],
                seed=payload["seed"],
                max_marks=payload["max_marks"],
                pen_diameter_mm=payload["pen_diameter"],
                overdraw=payload["overdraw"],
            )
            print(json.dumps(marks, sort_keys=True))
            """;
        var python = await RunPythonAsync(
            script,
            JsonSerializer.Serialize(
                new
                {
                    tone,
                    width = 32,
                    height = 32,
                    style = pythonStyle,
                    spacing = 7.0,
                    dot_scale = 0.8,
                    seed = 3,
                    max_marks = 80,
                    pen_diameter = 0.3,
                    overdraw,
                    geometry = new
                    {
                        off_x = 0.0,
                        off_y = 0.0,
                        width_mm = 100.0,
                        height_mm = 100.0,
                        pixels_w = 32,
                        pixels_h = 32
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

        Assert.Equal(expected.Length, native.Marks.Count);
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
                Assert.Equal(
                    expected[markIndex][pointIndex].X,
                    native.Marks[markIndex][pointIndex].X,
                    8);
                Assert.Equal(
                    expected[markIndex][pointIndex].Y,
                    native.Marks[markIndex][pointIndex].Y,
                    8);
            }
        }
    }

    [Fact]
    public void Tsp_uses_the_shared_stipple_points_as_one_route()
    {
        var (_, prepared) = CreateFixture();
        var options = new CmykStippleOptions
        {
            SpacingMm = 7.0,
            MaximumMarks = 80,
            Seed = 3
        };

        var dots = CmykStippleScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            options,
            TestContext.Current.CancellationToken);
        var route = CmykStippleScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            options with
            {
                Style = CmykStippleStyle.Tsp
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(
            dots.Stats.StipplePoints,
            route.Stats.StipplePoints);
        Assert.Equal(
            dots.Stats.Attempts,
            route.Stats.Attempts);
        Assert.Single(route.Marks);
        Assert.Equal(
            route.Stats.StipplePoints,
            route.Marks[0].Length);
    }

    [Theory]
    [InlineData(CmykStippleStyle.Stipple)]
    [InlineData(CmykStippleStyle.Tsp)]
    public void Blank_tone_produces_no_stipple_marks(
        CmykStippleStyle style)
    {
        var prepared = Prepared(
            new float[16 * 16],
            16,
            16);

        var result = CmykStippleScreen.Generate(
            prepared,
            CmykChannel.Yellow,
            new CmykStippleOptions
            {
                Style = style,
                MaximumMarks = 16
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Marks);
        Assert.Equal(0, result.Stats.StipplePoints);
    }

    [Fact]
    public void Maximum_marks_caps_the_stipple_point_budget()
    {
        var prepared = Prepared(
            Enumerable.Repeat(
                    1.0f,
                    32 * 32)
                .ToArray(),
            32,
            32);

        var result = CmykStippleScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykStippleOptions
            {
                SpacingMm = 1.0,
                MaximumMarks = 16
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(16, result.Stats.StipplePoints);
        Assert.InRange(result.Stats.Attempts, 16, 479);
    }

    [Fact]
    public void Cancellation_stops_stipple_generation()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        var (_, prepared) = CreateFixture();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykStippleScreen.Generate(
                prepared,
                CmykChannel.Black,
                cancellationToken: cancellation.Token));
    }

    private static (float[] Tone, CmykPreparedImage Prepared)
        CreateFixture()
    {
        const int size = 32;
        var tone = new float[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                tone[(y * size) + x] =
                    (float)(
                        0.15 +
                        (0.65 *
                         (((Math.Sin(x / 5.0) *
                            Math.Cos(y / 7.0)) *
                           0.5) +
                          0.5)));
            }
        }
        return (
            tone,
            Prepared(
                tone,
                size,
                size));
    }

    private static CmykPreparedImage Prepared(
        float[] tone,
        int width,
        int height)
    {
        var channels =
            CmykSetContract.Channels.ToDictionary(
                channel => channel,
                _ => (float[])tone.Clone());
        return new CmykPreparedImage(
            new CmykImageGeometry(
                0.0,
                0.0,
                100.0,
                100.0,
                width,
                height,
                100.0 / width),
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
