using System.IO;

namespace ConverterV2.Planning;

public sealed record MotionPreviewPlan(
    MotionProgram Program,
    PlanningResult Result);

/// <summary>
/// Plans motion for review without creating a saved Planned job. The planner
/// still writes executable G-code because some backends require a file output;
/// that file is read back into the motion model and removed before returning.
/// </summary>
public sealed class MotionPreviewPlanner
{
    private readonly IPlannerBackend _backend;

    public MotionPreviewPlanner(IPlannerBackend backend)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
    }

    public async Task<MotionPreviewPlan> PlanAsync(
        string inputPath,
        PlannerSettingsProfile settingsProfile,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null,
        IProgress<PlanningProgress>? progress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentNullException.ThrowIfNull(settingsProfile);

        var previewDirectory = Path.Combine(
            Path.GetTempPath(),
            "ConverterV2",
            $"motion-preview-{Guid.NewGuid():N}");
        var outputPath = Path.Combine(previewDirectory, "preview.gcode");
        Directory.CreateDirectory(previewDirectory);
        try
        {
            var result = await _backend.PlanAsync(
                new PlanningRequest(
                    inputPath,
                    outputPath,
                    timeout,
                    settingsProfile),
                cancellationToken,
                progress).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                var detail = string.IsNullOrWhiteSpace(
                    result.StandardError)
                    ? $"Planner exited with code {result.ExitCode}."
                    : result.StandardError;
                throw new InvalidOperationException(
                    $"Motion preview failed: {detail}");
            }

            var program = GCodeMotionReader.ReadFile(
                outputPath,
                settingsProfile);
            return new MotionPreviewPlan(
                program,
                result with
                {
                    OutputPath = string.Empty,
                    StandardOutput = result.StandardOutput.Replace(
                        outputPath,
                        "temporary preview G-code (removed)",
                        StringComparison.OrdinalIgnoreCase)
                });
        }
        finally
        {
            TryDeleteDirectory(previewDirectory);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
