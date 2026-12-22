using System.IO;
using System.Text;

namespace ConverterV2.Planning;

public sealed record TransientGcodePlan(
    string Name,
    string GCode,
    MotionProgram Program,
    PlanningResult Result);

/// <summary>
/// Produces one authoritative G-code result for in-app use. Backends that
/// require a file output receive an isolated temporary path; the executable
/// text and motion model are read back before that path is removed.
/// </summary>
public sealed class TransientGcodePlanner
{
    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    private readonly IPlannerBackend _backend;

    public TransientGcodePlanner(IPlannerBackend backend)
    {
        _backend = backend ??
            throw new ArgumentNullException(nameof(backend));
    }

    public Task<TransientGcodePlan> PlanAsync(
        string inputPath,
        PlannerSettingsProfile settingsProfile,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null,
        IProgress<PlanningProgress>? progress = null)
    {
        return PlanTransientAsync(
            _backend,
            inputPath,
            settingsProfile,
            cancellationToken,
            Path.GetFileNameWithoutExtension(inputPath) + ".gcode",
            "transient in-memory G-code (removed)",
            "Slicing failed",
            timeout,
            progress);
    }

    internal static async Task<TransientGcodePlan> PlanTransientAsync(
        IPlannerBackend backend,
        string inputPath,
        PlannerSettingsProfile settingsProfile,
        CancellationToken cancellationToken,
        string outputName,
        string removedOutputLabel,
        string failurePrefix,
        TimeSpan? timeout,
        IProgress<PlanningProgress>? progress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentNullException.ThrowIfNull(settingsProfile);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputName);
        ArgumentException.ThrowIfNullOrWhiteSpace(removedOutputLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(failurePrefix);

        var resolvedName = Path.GetFileName(outputName);
        if (string.IsNullOrWhiteSpace(resolvedName))
        {
            throw new ArgumentException(
                "The transient G-code output name is invalid.",
                nameof(outputName));
        }

        var transientDirectory = Path.Combine(
            Path.GetTempPath(),
            "ConverterV2",
            $"transient-plan-{Guid.NewGuid():N}");
        var outputPath = Path.Combine(transientDirectory, resolvedName);
        Directory.CreateDirectory(transientDirectory);
        try
        {
            var result = await backend.PlanAsync(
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
                    $"{failurePrefix}: {detail}");
            }

            var bytes = await File.ReadAllBytesAsync(
                outputPath,
                cancellationToken).ConfigureAwait(false);
            if (bytes.Length == 0)
            {
                throw new InvalidDataException(
                    $"{failurePrefix}: the planner created an empty G-code output.");
            }

            var gcode = StrictUtf8.GetString(bytes);
            var program = GCodeMotionReader.ReadText(
                gcode,
                outputPath,
                settingsProfile);
            return new TransientGcodePlan(
                resolvedName,
                gcode,
                program,
                result with
                {
                    OutputPath = string.Empty,
                    StandardOutput = result.StandardOutput.Replace(
                        outputPath,
                        removedOutputLabel,
                        StringComparison.OrdinalIgnoreCase)
                });
        }
        finally
        {
            TryDeleteDirectory(transientDirectory);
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
