using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykHalftoneScreenTests
{
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public async Task Halftone_marks_match_the_python_screen_oracle(
        bool solidDots,
        int overdraw)
    {
        var (tone, prepared) = CreateFixture();
        var native = CmykHalftoneScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            new CmykHalftoneOptions
            {
                SpacingMm = 4.0,
                AngleDegrees = 15.0,
                SolidDots = solidDots,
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
                style="halftone",
                spacing_mm=payload["spacing"],
                angle_deg=payload["angle"],
                solid=payload["solid"],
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
                    spacing = 4.0,
                    angle = 15.0,
                    solid = solidDots,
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
    public void Circle_and_solid_dot_shapes_use_the_established_steps()
    {
        var prepared = Prepared(
            Enumerable.Repeat(
                    0.6f,
                    32 * 32)
                .ToArray(),
            32,
            32);

        var circles = CmykHalftoneScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykHalftoneOptions
            {
                SpacingMm = 4.0,
                SolidDots = false
            },
            TestContext.Current.CancellationToken);
        var solid = CmykHalftoneScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykHalftoneOptions
            {
                SpacingMm = 4.0,
                SolidDots = true
            },
            TestContext.Current.CancellationToken);

        Assert.True(circles.Marks.Count > 100);
        Assert.Equal(circles.Marks.Count, solid.Marks.Count);
        Assert.Equal(9, circles.Marks[0].Length);
        Assert.Equal(15, solid.Marks[0].Length);
    }

    [Fact]
    public void Maximum_marks_inflates_pitch_instead_of_dropping_dots()
    {
        var prepared = Prepared(
            Enumerable.Repeat(
                    0.6f,
                    32 * 32)
                .ToArray(),
            32,
            32);

        var result = CmykHalftoneScreen.Generate(
            prepared,
            CmykChannel.Yellow,
            new CmykHalftoneOptions
            {
                SpacingMm = 1.0,
                MaximumMarks = 16
            },
            TestContext.Current.CancellationToken);

        Assert.True(result.Stats.EffectiveSpacingMm > 1.0);
        Assert.NotEmpty(result.Marks);
    }

    [Fact]
    public void White_tone_produces_no_halftone_dots()
    {
        var prepared = Prepared(
            new float[16 * 16],
            16,
            16);

        var result = CmykHalftoneScreen.Generate(
            prepared,
            CmykChannel.Magenta,
            cancellationToken:
                TestContext.Current.CancellationToken);

        Assert.Empty(result.Marks);
        Assert.Equal(0, result.Stats.BaseDots);
    }

    [Fact]
    public void Cancellation_stops_halftone_generation()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        var (_, prepared) = CreateFixture();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykHalftoneScreen.Generate(
                prepared,
                CmykChannel.Cyan,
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
                        (0.6 *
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
