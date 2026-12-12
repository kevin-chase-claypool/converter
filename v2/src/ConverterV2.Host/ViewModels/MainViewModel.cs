using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Domain.Scene;
using ConverterV2.Planning;
using ConverterV2.Workflow;

namespace ConverterV2.Host.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(string deviceUrl)
    {
        _deviceUrl = deviceUrl;
        UpdateGate();
    }

    public event EventHandler? OpenSvgRequested;

    public event EventHandler? ResetViewRequested;

    public event EventHandler? PlanWithPythonRequested;

    public event EventHandler? NavigateDeviceRequested;

    public IReadOnlyList<MigrationFeature> MigrationFeatures =>
        FeatureMigrationCatalog.Features;

    [ObservableProperty]
    private WorkflowStage _selectedStage = WorkflowStage.Prepare;

    [ObservableProperty]
    private bool _isPrepareStage = true;

    [ObservableProperty]
    private bool _isPreviewStage;

    [ObservableProperty]
    private bool _isDeviceStage;

    [ObservableProperty]
    private string _sourceName = "No SVG loaded";

    [ObservableProperty]
    private string _sourcePath = string.Empty;

    [ObservableProperty]
    private bool _hasSource;

    [ObservableProperty]
    private string _pathSummary = "0 paths | 0 vertices";

    [ObservableProperty]
    private string _gpuSummary = "OpenGL context initializing...";

    [ObservableProperty]
    private string _viewportSummary = "Pan 0.0, 0.0 mm | Zoom 100%";

    [ObservableProperty]
    private string _diagnostics = "No parser diagnostics.";

    [ObservableProperty]
    private bool _isPlanning;

    [ObservableProperty]
    private string _planStatus = "No planned job";

    [ObservableProperty]
    private string _planSummary =
        "The Python 3.13 converter remains the authoritative planner in this migration phase.";

    [ObservableProperty]
    private string _gcodePath = string.Empty;

    [ObservableProperty]
    private bool _hasPlannedJob;

    [ObservableProperty]
    private bool _canUpload;

    [ObservableProperty]
    private bool _canStartPrint;

    [ObservableProperty]
    private string _gateSummary =
        "Device actions remain locked until a single authenticated motion supervisor is connected.";

    [ObservableProperty]
    private string _deviceUrl;

    [ObservableProperty]
    private string _deviceStatus =
        "Open the Device stage to initialize the embedded HMI.";

    public bool CanPlan => HasSource && !IsPlanning;

    public void SetStage(WorkflowStage stage)
    {
        SelectedStage = stage;
    }

    public void SetScene(SvgScene scene, string sourcePath, int gpuPathCount, int vertexCount)
    {
        SourceName = scene.SourceName;
        SourcePath = sourcePath;
        HasSource = true;
        HasPlannedJob = false;
        GcodePath = string.Empty;
        PlanStatus = "Artwork loaded";
        PlanSummary = "Plan this artwork to create an authoritative Python-planner G-code file.";
        PathSummary = $"{gpuPathCount} GPU paths | {vertexCount:N0} vertices";
        Diagnostics = scene.Diagnostics.Count == 0
            ? "No parser diagnostics."
            : string.Join(
                Environment.NewLine,
                scene.Diagnostics.Select(diagnostic =>
                    $"{diagnostic.ElementType}" +
                    (string.IsNullOrWhiteSpace(diagnostic.ElementId) ? string.Empty : $" #{diagnostic.ElementId}") +
                    $": {diagnostic.Reason}"));
        UpdateGate();
        SetStage(WorkflowStage.Prepare);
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

    public void SetPlanning(string status)
    {
        IsPlanning = true;
        PlanStatus = "Planning";
        PlanSummary = status;
        UpdateGate();
    }

    public void SetPlanResult(PlanningResult result)
    {
        IsPlanning = false;
        HasPlannedJob = result.Succeeded;
        PlanStatus = result.Succeeded ? "Plan ready" : "Planning failed";
        PlanSummary = result.Succeeded
            ? $"{result.LineCount:N0} G-code lines | {result.FileSizeBytes / 1024.0:F1} KB | {result.Elapsed.TotalSeconds:F1} s"
            : string.IsNullOrWhiteSpace(result.StandardError)
                ? $"Planner exited with code {result.ExitCode}."
                : result.StandardError;
        GcodePath = result.OutputPath;
        UpdateGate();
        if (result.Succeeded)
        {
            SetStage(WorkflowStage.Preview);
        }
    }

    public void SetPlanFailure(string message)
    {
        IsPlanning = false;
        HasPlannedJob = false;
        PlanStatus = "Planning failed";
        PlanSummary = message;
        UpdateGate();
    }

    public void SetDeviceStatus(string message, string? url = null)
    {
        DeviceStatus = message;
        if (!string.IsNullOrWhiteSpace(url))
        {
            DeviceUrl = url;
        }
    }

    partial void OnSelectedStageChanged(WorkflowStage value)
    {
        IsPrepareStage = value == WorkflowStage.Prepare;
        IsPreviewStage = value == WorkflowStage.Preview;
        IsDeviceStage = value == WorkflowStage.Device;
    }

    partial void OnHasSourceChanged(bool value)
    {
        OnPropertyChanged(nameof(CanPlan));
        PlanWithPythonCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsPlanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanPlan));
        PlanWithPythonCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Prepare()
    {
        SetStage(WorkflowStage.Prepare);
    }

    [RelayCommand]
    private void Preview()
    {
        SetStage(WorkflowStage.Preview);
    }

    [RelayCommand]
    private void Device()
    {
        SetStage(WorkflowStage.Device);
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

    [RelayCommand(CanExecute = nameof(CanPlan))]
    private void PlanWithPython()
    {
        PlanWithPythonRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void NavigateDevice()
    {
        NavigateDeviceRequested?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateGate()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            HasPlannedJob,
            hasAuthenticatedMotionSupervisor: false);
        CanUpload = gate.UploadEnabled;
        CanStartPrint = gate.StartPrintEnabled;
        GateSummary = gate.Reasons.Count == 0
            ? "Device actions are enabled."
            : string.Join(Environment.NewLine, gate.Reasons);
    }
}
