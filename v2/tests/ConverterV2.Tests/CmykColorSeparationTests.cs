using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykColorSeparationTests
{
    private static readonly float[] PatchPixels =
    [
        1.0f, 1.0f, 1.0f,
        0.5f, 0.5f, 0.5f,
        0.0f, 0.0f, 0.0f,
        0.8f, 0.1f, 0.1f,
        0.85f, 0.65f, 0.55f,
        0.15f, 0.12f, 0.10f,
        0.0f, 174.0f / 255.0f, 239.0f / 255.0f,
        236.0f / 255.0f, 0.0f, 140.0f / 255.0f
    ];

    [Fact]
    public async Task Separation_matches_the_python_composite_oracle()
    {
        var image = new CmykRgbImage(
            4,
            2,
            PatchPixels);
        var cases = new[]
        {
            new
            {
                Id = "default",
                Options = new CmykSeparationOptions()
            },
            new
            {
                Id = "fidelity",
                Options = new CmykSeparationOptions
                {
                    Gcr = 0.6,
                    Weights = EqualWeights(),
                    Gamma = 1.0
                }
            },
            new
            {
                Id = "shaped",
                Options = new CmykSeparationOptions
                {
                    Gcr = 0.9,
                    Weights = new Dictionary<CmykChannel, double>
                    {
                        [CmykChannel.Cyan] = 1.15,
                        [CmykChannel.Magenta] = 0.5,
                        [CmykChannel.Yellow] = 0.5,
                        [CmykChannel.Black] = 0.55
                    },
                    Gamma = 1.8,
                    InkLimit = 3.0,
                    Iterations = 10
                }
            }
        };
        foreach (var item in cases)
        {
            var actual = CmykColorSeparator.Separate(
                image,
                item.Options,
                TestContext.Current.CancellationToken);
            Assert.Equal(image.Width, actual.Width);
            Assert.Equal(image.Height, actual.Height);
        }

        const string script = """
            import json
            import sys
            import numpy as np
            from converter_core.cmyk import separate_cmyk_composite

            payload = json.load(sys.stdin)
            result = {}
            for item in payload["cases"]:
                rgb = np.asarray(
                    payload["rgb"],
                    dtype=np.float32,
                ).reshape(payload["height"], payload["width"], 3)
                tones = separate_cmyk_composite(
                    rgb,
                    gcr=item["gcr"],
                    weights=item["weights"],
                    gamma=item["gamma"],
                    ink_limit=item["inkLimit"],
                    iterations=item["iterations"],
                )
                result[item["id"]] = {
                    channel: np.asarray(values, dtype=np.float32).ravel().tolist()
                    for channel, values in tones.items()
                }
            print(json.dumps(result, sort_keys=True))
            """;
        var payload = JsonSerializer.Serialize(
            new
            {
                width = image.Width,
                height = image.Height,
                rgb = PatchPixels,
                cases = cases.Select(
                    item => new
                    {
                        id = item.Id,
                        gcr = item.Options.Gcr,
                        weights = (item.Options.Weights ??
                                    DefaultWeights()).ToDictionary(
                            pair => CmykSetContract.ShortName(pair.Key),
                            pair => pair.Value),
                        gamma = item.Options.Gamma,
                        inkLimit = item.Options.InkLimit,
                        iterations = item.Options.Iterations
                    })
            });
        var python = await RunPythonAsync(
            script,
            payload,
            TestContext.Current.CancellationToken);
        using var oracle = JsonDocument.Parse(python);
        foreach (var item in cases)
        {
            var actual = CmykColorSeparator.Separate(
                image,
                item.Options,
                TestContext.Current.CancellationToken);
            foreach (var channel in CmykSetContract.Channels)
            {
                var expected = oracle.RootElement
                    .GetProperty(item.Id)
                    .GetProperty(
                        CmykSetContract.ShortName(channel))
                    .EnumerateArray()
                    .Select(value => value.GetSingle())
                    .ToArray();
                var native = actual[channel].ToArray();
                Assert.Equal(expected.Length, native.Length);
                for (var index = 0;
                     index < expected.Length;
                     index++)
                {
                    Assert.InRange(
                        Math.Abs(expected[index] - native[index]),
                        0.0,
                        2e-5);
                }
            }
        }
    }

    [Fact]
    public void Composite_reproduces_in_gamut_patches()
    {
        var patches = new[]
        {
            new[] { 1.0f, 1.0f, 1.0f },
            new[] { 0.25f, 0.25f, 0.25f },
            new[] { 0.5f, 0.5f, 0.5f },
            new[] { 0.75f, 0.75f, 0.75f },
            new[] { 0.85f, 0.65f, 0.55f },
            new[] { 0.15f, 0.12f, 0.10f }
        };
        foreach (var patch in patches)
        {
            var source = new CmykRgbImage(
                1,
                1,
                patch);
            var tones = CmykColorSeparator.Separate(
                source,
                new CmykSeparationOptions
                {
                    Gcr = 0.6,
                    Weights = EqualWeights()
                },
                TestContext.Current.CancellationToken);
            var rendered = CmykColorSeparator.Composite(tones);
            var meanAbsoluteError =
                Math.Abs(rendered.Pixels[0] - source.Pixels[0]) +
                Math.Abs(rendered.Pixels[1] - source.Pixels[1]) +
                Math.Abs(rendered.Pixels[2] - source.Pixels[2]);
            Assert.True(
                meanAbsoluteError / 3.0 < 0.03,
                $"RGB error {meanAbsoluteError / 3.0:F4} for {string.Join(',', patch)}");
        }
    }

    [Fact]
    public void Gamma_weights_and_total_ink_limit_shape_the_plates()
    {
        var gray = new CmykRgbImage(
            1,
            1,
            [0.5f, 0.5f, 0.5f]);
        var neutral = CmykColorSeparator.Separate(
            gray,
            new CmykSeparationOptions
            {
                Gcr = 0.0,
                Weights = EqualWeights(),
                Gamma = 1.0
            },
            TestContext.Current.CancellationToken);
        var dark = CmykColorSeparator.Separate(
            gray,
            new CmykSeparationOptions
            {
                Gcr = 0.0,
                Weights = EqualWeights(),
                Gamma = 1.8
            },
            TestContext.Current.CancellationToken);
        var weighted = CmykColorSeparator.Separate(
            gray,
            new CmykSeparationOptions
            {
                Gcr = 0.0,
                Weights = new Dictionary<CmykChannel, double>
                {
                    [CmykChannel.Cyan] = 0.5,
                    [CmykChannel.Magenta] = 1.0,
                    [CmykChannel.Yellow] = 1.0,
                    [CmykChannel.Black] = 1.0
                },
                Gamma = 1.0
            },
            TestContext.Current.CancellationToken);

        Assert.True(Luminance(dark) < Luminance(neutral));
        Assert.Equal(
            0.5 * neutral[CmykChannel.Cyan][0],
            weighted[CmykChannel.Cyan][0],
            5);

        var black = new CmykRgbImage(
            1,
            1,
            [0.05f, 0.05f, 0.05f]);
        var limited = CmykColorSeparator.Separate(
            black,
            new CmykSeparationOptions
            {
                Gcr = 1.0,
                Weights = EqualWeights(),
                InkLimit = 3.0
            },
            TestContext.Current.CancellationToken);
        Assert.True(
            limited[CmykChannel.Cyan][0] +
            limited[CmykChannel.Magenta][0] +
            limited[CmykChannel.Yellow][0] +
            limited[CmykChannel.Black][0] <=
            3.0 + 1e-5);
    }

    [Fact]
    public void Cancellation_stops_separation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(
            () => CmykColorSeparator.Separate(
                new CmykRgbImage(
                    1,
                    1,
                    [0.5f, 0.5f, 0.5f]),
                cancellationToken: cancellation.Token));
    }

    private static double Luminance(CmykToneSet tones)
    {
        var rendered = CmykColorSeparator.Composite(tones);
        return
            (0.299 * rendered.Pixels[0]) +
            (0.587 * rendered.Pixels[1]) +
            (0.114 * rendered.Pixels[2]);
    }

    private static Dictionary<CmykChannel, double> EqualWeights()
    {
        return CmykSetContract.Channels.ToDictionary(
            channel => channel,
            _ => 1.0);
    }

    private static Dictionary<CmykChannel, double> DefaultWeights()
    {
        return new Dictionary<CmykChannel, double>
        {
            [CmykChannel.Cyan] = 1.0,
            [CmykChannel.Magenta] = 1.0,
            [CmykChannel.Yellow] = 1.0,
            [CmykChannel.Black] = 0.8
        };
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
