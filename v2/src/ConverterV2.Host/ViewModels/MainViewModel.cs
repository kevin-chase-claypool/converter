using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Domain.Scene;

namespace ConverterV2.Host.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public event EventHandler? OpenSvgRequested;

    public event EventHandler? ResetViewRequested;

    [ObservableProperty]
    private string _sourceName = "No SVG loaded";

    [ObservableProperty]
    private string _pathSummary = "0 paths | 0 vertices";

    [ObservableProperty]
    private string _gpuSummary = "OpenGL context initializing...";

    [ObservableProperty]
    private string _viewportSummary = "Pan 0.0, 0.0 mm | Zoom 100%";

    [ObservableProperty]
    private string _diagnostics = "No parser diagnostics.";

    public void SetScene(SvgScene scene, int gpuPathCount, int vertexCount)
    {
        SourceName = scene.SourceName;
        PathSummary = $"{gpuPathCount} GPU paths | {vertexCount:N0} vertices";
        Diagnostics = scene.Diagnostics.Count == 0
            ? "No parser diagnostics."
            : string.Join(
                Environment.NewLine,
                scene.Diagnostics.Select(diagnostic =>
                    $"{diagnostic.ElementType}" +
                    (string.IsNullOrWhiteSpace(diagnostic.ElementId) ? string.Empty : $" #{diagnostic.ElementId}") +
                    $": {diagnostic.Reason}"));
    }

    public void SetGpuSummary(string value)
    {
        GpuSummary = value;
    }

    public void SetViewport(double centerX, double centerY, double scale)
    {
        ViewportSummary =
            $"Center {centerX:F1}, {centerY:F1} mm | Zoom {scale * 100.0:F0}%";
    }

    public void SetStatus(string value)
    {
        PathSummary = value;
    }

    [RelayCommand]
    private void OpenSvg()
    {
        OpenSvgRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ResetView()
    {
        ResetViewRequested?.Invoke(this, EventArgs.Empty);
    }
}
