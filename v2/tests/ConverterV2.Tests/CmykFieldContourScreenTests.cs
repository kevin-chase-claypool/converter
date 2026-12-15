using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.Domain.Primitives;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykFieldContourScreenTests
{
    [Theory]
    [InlineData(CmykFieldContourStyle.Gyroid, "gyroid")]
    [InlineData(CmykFieldContourStyle.Contours, "contours")]
    public async Task Field_contours_match_the_python_screen_oracle(
        CmykFieldContourStyle style,
        string pythonStyle)
    {
        var (tone, prepared) =
            CreateFixture(style);
        var native = CmykFieldContourScreen.Generate(
            prepared,
            CmykChannel.Black,
            new CmykFieldContourOptions
            {
                Style = style,
                SpacingMm = 4.0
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

        Assert.True(
            expected.Length == native.Marks.Count,
            $"expected {expected.Length} marks/{expected.Sum(mark => mark.Length)} points, " +
            $"actual {native.Marks.Count} marks/{native.Stats.Points} points, " +
            $"stats {native.Stats}");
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
                    7);
                Assert.Equal(
                    expected[markIndex][pointIndex].Y,
                    native.Marks[markIndex][pointIndex].Y,
                    7);
            }
        }
    }

    [Fact]
    public void Flat_tone_has_no_contours()
    {
        var prepared = Prepared(
            Enumerable.Repeat(
                    0.5f,
                    16 * 16)
                .ToArray(),
            16,
            16);

        var result = CmykFieldContourScreen.Generate(
            prepared,
            CmykChannel.Yellow,
            new CmykFieldContourOptions
            {
                Style = CmykFieldContourStyle.Contours,
                SpacingMm = 4.0
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Marks);
        Assert.Equal(0, result.Stats.Levels);
    }

    [Fact]
    public void White_tone_has_no_gyroid_relief()
    {
        var prepared = Prepared(
            new float[16 * 16],
            16,
            16);

        var result = CmykFieldContourScreen.Generate(
            prepared,
            CmykChannel.Magenta,
            new CmykFieldContourOptions
            {
                Style = CmykFieldContourStyle.Gyroid,
                SpacingMm = 4.0
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(result.Marks);
    }

    [Fact]
    public void Cancellation_stops_field_sampling()
    {
        using var cancellation =
            new CancellationTokenSource();
        cancellation.Cancel();
        var (_, prepared) =
            CreateFixture(
                CmykFieldContourStyle.Gyroid);

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykFieldContourScreen.Generate(
                prepared,
                CmykChannel.Cyan,
                cancellationToken: cancellation.Token));
    }

    [Fact]
    public void Field_grid_requires_at_least_four_sample_cells()
    {
        var (_, prepared) =
            CreateFixture(
                CmykFieldContourStyle.Contours);

        var exception =
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CmykFieldContourScreen.Generate(
                    prepared,
                    CmykChannel.Black,
                    new CmykFieldContourOptions
                    {
                        MaximumCells = 3
                    },
                    TestContext.Current.CancellationToken));

        Assert.Contains(
            "at least 4",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    private static (float[] Tone, CmykPreparedImage Prepared)
        CreateFixture(CmykFieldContourStyle style)
    {
        const int size = 32;
        var tone = new float[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                tone[(y * size) + x] =
                    style == CmykFieldContourStyle.Contours
                        ? (float)x / (size - 1)
                        : 0.72f;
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
