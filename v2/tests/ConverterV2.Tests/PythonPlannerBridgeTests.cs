using System.IO;
using ConverterV2.Planning;

namespace ConverterV2.Tests;

public sealed class PythonPlannerBridgeTests
{
    [Fact]
    public async Task Bridge_runs_the_authoritative_python_planner()
    {
        var temporaryDirectory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-planning-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);

        try
        {
            var bridge = new PythonPlannerBridge(
                RepositoryPaths.Python313Executable,
                Path.Combine(RepositoryPaths.Root, "software", "svg_to_gcode.pyw"),
                Path.Combine(RepositoryPaths.Root, "software"));
            var outputPath = Path.Combine(temporaryDirectory, "sample.gcode");

            var result = await bridge.PlanAsync(
                new PlanningRequest(
                    FixturePaths.Svg("sample.svg"),
                    outputPath,
                    Timeout: TimeSpan.FromMinutes(2)),
                TestContext.Current.CancellationToken);

            Assert.True(result.Succeeded, result.StandardError);
            Assert.True(File.Exists(outputPath));
            Assert.True(result.LineCount > 10);
            var output = File.ReadAllText(outputPath);
            Assert.Contains("G21", output, StringComparison.Ordinal);
            Assert.Contains("G90", output, StringComparison.Ordinal);
            Assert.Contains("G94", output, StringComparison.Ordinal);
            Assert.Contains("G17", output, StringComparison.Ordinal);
            Assert.Contains("G54", output, StringComparison.Ordinal);
            Assert.Contains("M3", output, StringComparison.Ordinal);
            Assert.Contains("M5", output, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, recursive: true);
            }
        }
    }
}
