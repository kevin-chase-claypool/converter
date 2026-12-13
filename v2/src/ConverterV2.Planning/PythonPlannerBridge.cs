using System.Diagnostics;
using System.Text;

namespace ConverterV2.Planning;

public sealed class PythonPlannerBridge : IPlannerBackend
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(10);

    public PythonPlannerBridge(
        string pythonExecutablePath,
        string converterScriptPath,
        string workingDirectory)
    {
        PythonExecutablePath = RequireFile(pythonExecutablePath, nameof(pythonExecutablePath));
        ConverterScriptPath = RequireFile(converterScriptPath, nameof(converterScriptPath));
        WorkingDirectory = RequireDirectory(workingDirectory, nameof(workingDirectory));
    }

    public string Name => "Python 3.13 legacy converter bridge";

    public string PythonExecutablePath { get; }

    public string ConverterScriptPath { get; }

    public string WorkingDirectory { get; }

    public async Task<PlanningResult> PlanAsync(
        PlanningRequest request,
        CancellationToken cancellationToken,
        IProgress<PlanningProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        progress?.Report(new PlanningProgress("Preparing Python planner", 0, 1));

        var inputPath = RequireFile(request.InputPath, nameof(request.InputPath));
        var outputPath = Path.GetFullPath(request.OutputPath);
        var outputDirectory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new ArgumentException("The output path must include a directory.", nameof(request));
        }

        Directory.CreateDirectory(outputDirectory);
        ResolvedPythonPlannerSettings? resolvedSettings = null;
        string? settingsPath = null;
        if (request.SettingsProfile is not null)
        {
            resolvedSettings = PlannerSettingsProfiles.ResolveForPython(
                request.SettingsProfile);
            settingsPath = CreateTemporarySettingsFile(resolvedSettings.SettingsJson);
        }

        var startedAt = Stopwatch.GetTimestamp();
        var startInfo = new ProcessStartInfo
        {
            FileName = PythonExecutablePath,
            WorkingDirectory = WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add(ConverterScriptPath);
        startInfo.ArgumentList.Add(inputPath);
        startInfo.ArgumentList.Add(outputPath);
        if (settingsPath is not null)
        {
            startInfo.ArgumentList.Add("--settings-file");
            startInfo.ArgumentList.Add(settingsPath);
        }

        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                throw new InvalidOperationException("The legacy converter process did not start.");
            }

            var timeout = request.Timeout ?? DefaultTimeout;
            if (timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(request), "The planner timeout must be positive.");
            }

            using var timeoutSource = new CancellationTokenSource(timeout);
            using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutSource.Token);
            var standardOutputTask = process.StandardOutput.ReadToEndAsync(linkedSource.Token);
            var standardErrorTask = process.StandardError.ReadToEndAsync(linkedSource.Token);

            try
            {
                await process.WaitForExitAsync(linkedSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryKill(process);
                throw new TimeoutException($"The legacy planner exceeded the {timeout.TotalSeconds:F0} second timeout.");
            }
            catch
            {
                TryKill(process);
                throw;
            }

            var standardOutput = await standardOutputTask.ConfigureAwait(false);
            var standardError = await standardErrorTask.ConfigureAwait(false);
            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var outputExists = File.Exists(outputPath);
            var lineCount = outputExists ? File.ReadLines(outputPath).Count() : 0;
            var fileSize = outputExists ? new FileInfo(outputPath).Length : 0;
            var succeeded = process.ExitCode == 0 && outputExists && fileSize > 0;
            progress?.Report(new PlanningProgress(
                succeeded ? "Python planner complete" : "Python planner failed",
                1,
                1));

            return new PlanningResult(
                Name,
                inputPath,
                outputPath,
                succeeded,
                process.ExitCode,
                lineCount,
                fileSize,
                elapsed,
                standardOutput.Trim(),
                standardError.Trim(),
                resolvedSettings?.ProfileId,
                resolvedSettings?.Fingerprint);
        }
        finally
        {
            if (settingsPath is not null)
            {
                try
                {
                    File.Delete(settingsPath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private static string RequireFile(string path, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path, parameterName);
        var fullPath = Path.GetFullPath(path);
        return File.Exists(fullPath)
            ? fullPath
            : throw new FileNotFoundException("Required planner file was not found.", fullPath);
    }

    private static string RequireDirectory(string path, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path, parameterName);
        var fullPath = Path.GetFullPath(path);
        return Directory.Exists(fullPath)
            ? fullPath
            : throw new DirectoryNotFoundException($"Required planner directory was not found: {fullPath}");
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private static string CreateTemporarySettingsFile(string settingsJson)
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-settings-{Guid.NewGuid():N}.json");
        File.WriteAllText(
            path,
            settingsJson,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }
}
