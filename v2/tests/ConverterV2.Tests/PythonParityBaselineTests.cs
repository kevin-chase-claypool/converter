using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace ConverterV2.Tests;

public sealed class PythonParityBaselineTests
{
    [Fact]
    public async Task Python_parity_baseline_is_current()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = RepositoryPaths.Python313Executable,
            WorkingDirectory = RepositoryPaths.Root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(
            Path.Combine(
                RepositoryPaths.Root,
                "v2",
                "tools",
                "build_python_parity_baseline.py"));
        startInfo.ArgumentList.Add("--check");

        using var process = Process.Start(startInfo);
        Assert.NotNull(process);
        var cancellationToken = TestContext.Current.CancellationToken;
        var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var standardError = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        var output = await standardOutput;
        var error = await standardError;

        Assert.True(
            process.ExitCode == 0,
            $"Parity baseline check exited {process.ExitCode}.{Environment.NewLine}{output}{error}");
        Assert.Contains("Python parity baseline is current", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Baseline_inventories_every_scope_and_parity_surface()
    {
        using var baseline = JsonDocument.Parse(
            File.ReadAllText(
                Path.Combine(
                    FixturePaths.Directory,
                    "python-parity-baseline.json")));
        var root = baseline.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(23, root.GetProperty("scopeSurfaces").GetArrayLength());

        var generators = root.GetProperty("generatorCatalog");
        Assert.Equal(20, generators.GetArrayLength());
        Assert.All(
            generators.EnumerateArray(),
            generator =>
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(
                        generator.GetProperty("sourceSha256").GetString()));
                Assert.Equal(
                    "inventory-only",
                    generator.GetProperty("parityStatus").GetString());
            });

        Assert.Equal(
            13,
            root.GetProperty("plannerScenarios").GetArrayLength());
        Assert.NotEmpty(root.GetProperty("layerSets").EnumerateArray());
        Assert.Equal(2, root.GetProperty("imageFixtures").GetArrayLength());

        var embedded = root
            .GetProperty("sourceFingerprints")
            .GetProperty("embeddedWebAssets");
        Assert.Equal(2, embedded.GetArrayLength());
        Assert.Contains(
            embedded.EnumerateArray(),
            item => item.GetProperty("surfaceId").GetString() == "plotterfun");
        Assert.Contains(
            embedded.EnumerateArray(),
            item => item.GetProperty("surfaceId").GetString() == "maps");
    }

    [Fact]
    public void Baseline_contains_gcode_and_shared_layer_set_identity()
    {
        using var baseline = JsonDocument.Parse(
            File.ReadAllText(
                Path.Combine(
                    FixturePaths.Directory,
                    "python-parity-baseline.json")));
        var root = baseline.RootElement;
        var scenarios = root.GetProperty("plannerScenarios").EnumerateArray().ToArray();

        Assert.All(
            scenarios,
            scenario =>
            {
                var gcode = scenario.GetProperty("gcode");
                Assert.Equal(64, gcode.GetProperty("sha256").GetString()!.Length);
                Assert.True(gcode.GetProperty("lineCount").GetInt32() > 10);
                Assert.True(gcode.GetProperty("commands").TryGetProperty("G21", out _));
                Assert.True(gcode.GetProperty("commands").TryGetProperty("M3", out _));
                Assert.True(gcode.GetProperty("commands").TryGetProperty("M5", out _));
            });

        var layerSet = root.GetProperty("layerSets").EnumerateArray().Single();
        Assert.StartsWith(
            "shared-a-",
            layerSet.GetProperty("aScheduleIdentity").GetString(),
            StringComparison.Ordinal);
        Assert.Equal(4, layerSet.GetProperty("channels").EnumerateObject().Count());
    }
}
