using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykLineScreenTests
{
    [Theory]
    [InlineData(CmykLineScreenStyle.Lines, "lines")]
    [InlineData(CmykLineScreenStyle.Crosshatch, "crosshatch")]
    public async Task Line_styles_match_the_python_screen_oracle(
        CmykLineScreenStyle style,
        string pythonStyle)
    {
        var (tone, prepared) =
            CreateFixture();
        var native = CmykLineScreen.Generate(
            prepared,
            CmykChannel.Yellow,
            new CmykLineScreenOptions
            {
                Style = style,
                SpacingMm = 4.0,
                AngleDegrees = 15.0,
                CrosshatchLevels = 4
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
                angle_deg=payload["angle"],
                levels=payload["levels"],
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
                    spacing = 4.0,
                    angle = 15.0,
                    levels = 4,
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
    public void Crosshatch_levels_stack_additional_directions()
    {
        var (_, prepared) = CreateFixture();
        var two = CmykLineScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykLineScreenOptions
            {
                Style = CmykLineScreenStyle.Crosshatch,
                SpacingMm = 4.0,
                CrosshatchLevels = 2
            },
            TestContext.Current.CancellationToken);
        var four = CmykLineScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykLineScreenOptions
            {
                Style = CmykLineScreenStyle.Crosshatch,
                SpacingMm = 4.0,
                CrosshatchLevels = 4
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(1, two.Stats.Passes);
        Assert.Equal(3, four.Stats.Passes);
        Assert.True(four.Marks.Count > two.Marks.Count);
        Assert.Equal("crosshatch", four.Stats.Style);
    }

    [Fact]
    public void Adaptive_lines_are_emitted_in_serpentine_order()
    {
        var tone = Enumerable.Repeat(0.7f, 32 * 32).ToArray();
        var result = CmykLineScreen.Generate(
            Prepared(tone, 32, 32),
            CmykChannel.Yellow,
            new CmykLineScreenOptions
            {
                Style = CmykLineScreenStyle.Lines,
                SpacingMm = 4.0,
                AngleDegrees = 0.0
            },
            TestContext.Current.CancellationToken);
        var marks = result.Marks;

        Assert.True(marks.Count >= 4);
        for (var index = 0; index < marks.Count; index++)
        {
            var leftToRight = marks[index][0].X < marks[index][^1].X;
            Assert.Equal(index % 2 == 0, leftToRight);
        }

        var rowSpan = marks.Average(mark =>
            Math.Abs(mark[^1].X - mark[0].X));
        Assert.All(
            marks.Zip(
                marks.Skip(1),
                (first, second) => first[^1].DistanceTo(second[0])),
            distance => Assert.True(
                distance < rowSpan * 0.1,
                $"Inter-row travel {distance:0.###} mm was not local to the {rowSpan:0.###} mm row."));
    }

    [Fact]
    public void White_tone_produces_no_line_marks()
    {
        var prepared = Prepared(
            new float[16 * 16],
            16,
            16);

        var lines = CmykLineScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            new CmykLineScreenOptions
            {
                Style = CmykLineScreenStyle.Lines
            },
            TestContext.Current.CancellationToken);
        var crosshatch = CmykLineScreen.Generate(
            prepared,
            CmykChannel.Cyan,
            new CmykLineScreenOptions
            {
                Style = CmykLineScreenStyle.Crosshatch
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(lines.Marks);
        Assert.Empty(crosshatch.Marks);
    }

    [Fact]
    public void Cancellation_stops_line_screening()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        var (_, prepared) = CreateFixture();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykLineScreen.Generate(
                prepared,
                CmykChannel.Magenta,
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
