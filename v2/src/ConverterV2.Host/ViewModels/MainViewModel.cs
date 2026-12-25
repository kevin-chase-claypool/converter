using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Domain.Scene;
using ConverterV2.Planning;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;
using ConverterV2.Workflow;

namespace ConverterV2.Host.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const double MaximumPenDiameterMm = 6.0;
    private static readonly TimeSpan CommissioningConfirmationLifetime =
        TimeSpan.FromSeconds(12);
    private static readonly Regex NativeArtworkMetricsPattern = new(
        @"Native\s+(?<motion>[A-Za-z][A-Za-z-]*)\s+artwork:\s*" +
        @"(?<contours>\d+)\s+contours,\s*" +
        @"(?<points>\d+)\s+points,\s*" +
        @"(?<draw>[0-9]+(?:\.[0-9]+)?)\s+mm draw,\s*" +
        @"(?<travel>[0-9]+(?:\.[0-9]+)?)\s+mm travel;\s*" +
        @"(?<simplified>\d+)\s+simplified points,\s*" +
        @"(?<joined>\d+)\s+joined,\s*" +
        @"(?<routed>\d+)\s+routed,\s*" +
        @"(?<reversed>\d+)\s+reversed;\s*" +
        @"(?<hatchSegments>\d+)\s+hatch segments,\s*" +
        @"(?<hatchLength>[0-9]+(?:\.[0-9]+)?)\s+mm hatch\.",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private PreparationToolChoice _selectedPreparationTool =
        PreparationToolCatalog.SingleArtwork;
    private PlannerSettingsProfile? _baseSettingsProfile;
    private bool _syncingPenWidthText;
    private ControllerCommissioningAction? _armedCommissioningAction;
    private DateTimeOffset? _commissioningConfirmationExpiresAt;
    private ControllerCommissioningAction? _runningCommissioningAction;
    private ControllerCommissioningAction? _remoteRunningCommissioningAction;

    public MainViewModel(
        string deviceUrl,
        string senderUrl,
        string senderProfileId,
        bool senderTokenConfigured)
    {
        _deviceUrl = deviceUrl;
        _senderUrl = senderUrl;
        SenderProfileId = senderProfileId;
        SenderTokenStatus = senderTokenConfigured
            ? "API token configured in the Windows user environment."
            : $"API token not configured. Set {SenderApiClientOptions.TokenEnvironmentVariable} for this Windows user.";
        Cmyk.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(CmykWorkspaceViewModel.HasImage) or
                nameof(CmykWorkspaceViewModel.IsBusy))
            {
                NotifyOutputCommandStates();
            }
            if (args.PropertyName is nameof(CmykWorkspaceViewModel.HasResult) or
                nameof(CmykWorkspaceViewModel.ManifestPath) or
                nameof(CmykWorkspaceViewModel.IsBusy))
            {
                NotifySenderCommandStates();
            }
        };
        ConvertSettings.ProfileChanged +=
            OnConvertSettingsProfileChanged;
        UpdateGate();
        RefreshPrintReadiness();
    }

    public event EventHandler? OpenSvgRequested;

    public event EventHandler? PreviewPlanRequested;

    public event EventHandler? CancelPreviewPlanRequested;

    public event EventHandler? ResetViewRequested;

    public event EventHandler? ExportGcodeRequested;

    public event EventHandler? SlicePlateRequested;

    public event EventHandler? NavigateDeviceRequested;

    public event EventHandler? CheckSenderRequested;

    public event EventHandler<DeviceSendRequestedEventArgs>?
        SendToDeviceRequested;

    public event EventHandler? StartPrintRequested;

    public event EventHandler? OperatorPackageActionRequested;

    public event EventHandler<ControllerCommissioningRequestedEventArgs>?
        CommissioningRequested;

    public event EventHandler? RefreshSenderDiagnosticsRequested;

    public event EventHandler? InspectSenderStorageRequested;

    public event EventHandler? DownloadSupportBundleRequested;

    public event EventHandler? TogglePlaybackRequested;

    public event EventHandler? RestartPlaybackRequested;

    public event Action<PlannerSettingsProfile>? SettingsProfileChanged;

    public IReadOnlyList<MigrationFeature> MigrationFeatures =>
        FeatureMigrationCatalog.Features;

    public IReadOnlyList<PreparationToolChoice> PreparationTools =>
        PreparationToolCatalog.Tools;

    public IReadOnlyList<PreparationToolChoice> AvailablePreparationTools { get; } =
        PreparationToolCatalog.Tools
            .Where(tool => tool.IsAvailable)
            .ToArray();

    public IReadOnlyList<DeviceSendChoice> SendChoices =>
        DeviceSendChoices.All;

    public CmykWorkspaceViewModel Cmyk { get; } = new();

    public ConvertSettingsViewModel ConvertSettings { get; } = new();

    public DeviceControllerSettingsViewModel ControllerSettings { get; } =
        new();

    public PreparationToolChoice SelectedPreparationTool
    {
        get => _selectedPreparationTool;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!value.IsAvailable ||
                !SetProperty(
                    ref _selectedPreparationTool,
                    value))
            {
                return;
            }
            NotifyPreparationNavigation();
            if (SelectedStage != WorkflowStage.Prepare)
            {
                SelectedStage = WorkflowStage.Prepare;
            }
        }
    }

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
    private bool _isPreviewPlanning;

    [ObservableProperty]
    private string _planStatus = "No planned job";

    [ObservableProperty]
    private string _planSummary =
        "Supported profiles use the native planner; unsupported profiles fall back to Python 3.13.";

    [ObservableProperty]
    private IReadOnlyList<PlanSummaryRow> _planSummaryRows =
    [
        new("Status", "No plan loaded")
    ];

    [ObservableProperty]
    private string _settingsProfileSummary =
        "Planner settings profile has not been initialized.";

    [ObservableProperty]
    private string _penWidthText =
        PlannerSettingsProfiles.ProductionPenDiameterMm
            .ToString("0.##", CultureInfo.InvariantCulture);

    [ObservableProperty]
    private string _settingsFingerprint = "Unavailable";

    [ObservableProperty]
    private string _registrationPlanSummary =
        "Registration requirements are unavailable.";

    [ObservableProperty]
    private bool _hasPlayback;

    [ObservableProperty]
    private bool _isPlaybackPlaying;

    [ObservableProperty]
    private double _playbackProgress;

    [ObservableProperty]
    private string _playbackSummary = "No planned motion loaded.";

    [ObservableProperty]
    private string _projectedPrintTime =
        "Projected print time: preview to calculate.";

    [ObservableProperty]
    private string _projectedPrintDetail =
        "V1-style projection scales modeled motion and leaves pen dwells unscaled.";

    public int? EstimatedDurationSeconds { get; private set; }

    [ObservableProperty]
    private bool _showPreviewDrawing = true;

    [ObservableProperty]
    private bool _showPreviewPath;

    [ObservableProperty]
    private string _playbackStatus = "Use Preview or Slice plate to enable playback.";

    [ObservableProperty]
    private string _playbackPosition = "X — | Y — | A —";

    [ObservableProperty]
    private string _gcodePath = string.Empty;

    [ObservableProperty]
    private bool _hasPlannedJob;

    [ObservableProperty]
    private bool _hasTransientSlice;

    private string? _preparedOutputFingerprint;

    [ObservableProperty]
    private bool _canUpload;

    [ObservableProperty]
    private bool _canStartPrint;

    [ObservableProperty]
    private bool _canRunCommissioningActions;

    private const string CommissioningUnavailableStatus =
        "Controller commissioning actions are unavailable.";
    private const string CommissioningBlockedStatus =
        "Commissioning requires hardware authority, the commissioning capability, and an Idle controller with no active job.";
    private const string CommissioningReadyStatus =
        "Controller is Idle. Refresh home/register and clear/park evidence before Preflight.";

    [ObservableProperty]
    private string _commissioningStatus = CommissioningUnavailableStatus;

    private SenderControllerState _senderControllerState =
        SenderControllerState.Disconnected;
    private string? _activeSenderJobId;

    [ObservableProperty]
    private string _gateSummary =
        "Device actions remain locked until a single authenticated motion supervisor is connected.";

    [ObservableProperty]
    private string _deviceUrl;

    [ObservableProperty]
    private string _deviceStatus =
        "Open the Device stage to initialize the embedded HMI.";

    [ObservableProperty]
    private string _senderUrl;

    [ObservableProperty]
    private string _senderTokenStatus;

    [ObservableProperty]
    private string _senderConnectionStatus =
        "Check the Pi sender to verify authentication and current authority.";

    [ObservableProperty]
    private string _senderJobStatus = "No sender job selected.";

    [ObservableProperty]
    private string _cmykPackageStatus = "No CMYK package uploaded.";

    [ObservableProperty]
    private bool _hasOperatorPackage;

    [ObservableProperty]
    private string _operatorPackageName = "No queued CMYK package.";

    [ObservableProperty]
    private string _operatorPackageStatus = string.Empty;

    [ObservableProperty]
    private string _operatorPackageActionLabel = "Start package print";

    [ObservableProperty]
    private string _operatorPackageReason =
        "Send a CMYK package to the printer first.";

    [ObservableProperty]
    private bool _canPrintOperatorPackage;

    public string? OperatorPackageId { get; private set; }

    private SenderMonitorSnapshot? _lastSenderMonitor;

    [ObservableProperty]
    private bool _requireCmykPenChange = true;

    [ObservableProperty]
    private DeviceSendChoice _selectedDeviceSendChoice =
        DeviceSendChoices.UploadOnly;

    [ObservableProperty]
    private string _senderDiagnosticsStatus = "No sender diagnostics loaded.";

    [ObservableProperty]
    private string _senderJobStoreStatus = "No job-store integrity inspection loaded.";

    [ObservableProperty]
    private bool _isSenderBusy;

    [ObservableProperty]
    private bool _hasAuthenticatedSender;

    [ObservableProperty]
    private bool _hasHardwareAuthority;

    [ObservableProperty]
    private bool _hasFreshSafeState;

    [ObservableProperty]
    private bool _hasFreshHomeAndRegistrationEvidence;

    [ObservableProperty]
    private bool _hasFreshPenClearEvidence;

    [ObservableProperty]
    private IReadOnlyList<PrintReadinessStep> _printReadinessSteps =
        Array.Empty<PrintReadinessStep>();

    [ObservableProperty]
    private string _printReadinessSummary =
        "Slice the artwork to begin the print sequence.";

    [ObservableProperty]
    private bool _hasMatchingJobProfile;

    [ObservableProperty]
    private string _senderJobId = string.Empty;

    [ObservableProperty]
    private WorkflowGate _currentGate = WorkflowGateEvaluator.Evaluate(
        hasPlannedJob: false,
        hasAuthenticatedSender: false);

    public string SenderProfileId { get; }

    public bool CanPlan =>
        HasSource &&
        !IsPlanning &&
        !IsPreviewPlanning;

    public bool CanPreviewPlan =>
        HasSource &&
        !IsPlanning &&
        !IsPreviewPlanning;

    public bool CanRunPreviewAction =>
        IsCmykWorkflow
            ? Cmyk.CanPreview
            : CanPreviewPlan;

    public bool CanRunSlicePlateAction =>
        IsCmykWorkflow
            ? Cmyk.CanGenerate
            : CanPlan;

    public bool CanExportGcode =>
        IsSingleArtworkWorkflow &&
        HasSource &&
        !IsPlanning &&
        !IsPreviewPlanning;

    public string SliceActionLabel =>
        IsCmykWorkflow
            ? "Generate CMYK"
            : "Slice plate";

    public string SliceActionToolTip =>
        IsCmykWorkflow
            ? "Generate the audited CMYK package."
            : "Slice the current artwork and show its motion preview without asking where to save G-code.";

    public bool CanCancelPreviewPlan =>
        IsPreviewPlanning;

    public bool IsSingleArtworkStage =>
        IsPrepareStage &&
        SelectedPreparationTool.Kind ==
            PreparationToolKind.SingleArtwork;

    public bool IsCmykStage =>
        IsPrepareStage &&
        SelectedPreparationTool.Kind ==
            PreparationToolKind.Cmyk;

    public bool IsCmykPreviewSurface =>
        IsCmykWorkflow && !IsDeviceStage;

    public bool IsSingleArtworkPreviewStage =>
        IsPreviewStage && IsSingleArtworkWorkflow;

    public string CmykProcessSectionLabel =>
        IsPrepareStage ? "PREPARE / PROCESS" : "PREVIEW / PROCESS";

    public string CmykFeatureSectionLabel =>
        IsPrepareStage ? "FEATURE / CMYK" : "PREVIEW / CMYK";

    public bool IsSingleArtworkWorkflow =>
        SelectedPreparationTool.Kind ==
            PreparationToolKind.SingleArtwork;

    public bool IsCmykWorkflow =>
        SelectedPreparationTool.Kind ==
            PreparationToolKind.Cmyk;

    public string DeviceGateSummary =>
        IsCmykWorkflow
            ? CreateCmykGateSummary()
            : GateSummary;

    public string WorkflowBreadcrumb =>
        IsCmykStage
            ? "WORKFLOW / Prepare / CMYK"
            : $"WORKFLOW / {SelectedStage}";

    public string MotionAuthorityLabel => HasHardwareAuthority
        ? "HARDWARE CONTROL / REPORTED"
        : "DEVICE MOTION / LOCKED";

    public bool HasArmedCommissioningAction =>
        _armedCommissioningAction is not null;

    public bool IsCommissioningActionInProgress =>
        _runningCommissioningAction is not null ||
        _remoteRunningCommissioningAction is not null;

    public bool HasActiveCommissioningAction =>
        HasArmedCommissioningAction || IsCommissioningActionInProgress;

    public bool CanCheckSender =>
        !IsSenderBusy && !HasActiveCommissioningAction;

    public bool CanUploadGcode =>
        IsSingleArtworkWorkflow &&
        CanUpload &&
        !IsSenderBusy &&
        !HasActiveCommissioningAction &&
        !IsPlanning &&
        !IsPreviewPlanning;

    public bool HasCurrentUploadableOutput =>
        (HasPlannedJob || HasTransientSlice) &&
        string.Equals(
            _preparedOutputFingerprint,
            SettingsFingerprint,
            StringComparison.Ordinal);

    public bool CanUploadCmykPackage =>
        IsCmykWorkflow &&
        HasAuthenticatedSender &&
        !IsSenderBusy &&
        !HasActiveCommissioningAction &&
        Cmyk.HasResult &&
        !string.IsNullOrWhiteSpace(Cmyk.ManifestPath);

    public bool CanUploadAndPrintCmykPackage =>
        CanUploadCmykPackage &&
        HasHardwareAuthority &&
        (HasFreshSafeState || HasFreshCommissioningEvidence);

    public bool IsUploadAndPrintSelected =>
        SelectedDeviceSendChoice.Intent ==
            DeviceSendIntent.UploadAndPrint;

    public bool CanSendToDevice =>
        IsCmykWorkflow
            ? IsUploadAndPrintSelected
                ? CanUploadAndPrintCmykPackage
                : CanUploadCmykPackage
            : IsUploadAndPrintSelected
                ? CanUploadAndStart
                : CanUploadGcode;

    public bool CanSendToPrinter =>
        IsCmykWorkflow
            ? CanUploadCmykPackage
            : CanUploadGcode;

    public bool CanSendAndPrint =>
        IsCmykWorkflow
            ? CanUploadAndPrintCmykPackage
            : CanUploadAndStart;

    public string DeviceSendButtonLabel =>
        IsCmykWorkflow
            ? IsUploadAndPrintSelected
                ? "Upload and print CMYK package"
                : "Upload CMYK package"
            : IsUploadAndPrintSelected
                ? "Upload and print single G-code"
                : "Upload single G-code";

    public bool CanStartPrintAction =>
        IsSingleArtworkWorkflow &&
        CanStartPrint &&
        !IsSenderBusy &&
        !HasActiveCommissioningAction &&
        !string.IsNullOrWhiteSpace(SenderJobId);

    public string OperatorStartBlockedReason
    {
        get
        {
            if (CanStartPrintAction)
            {
                return "Ready. All safety checks passed.";
            }

            if (IsCmykWorkflow)
            {
                return "CMYK packages start from their work-queue card so pen-change continuation stays armed.";
            }

            if (IsSenderBusy)
            {
                return "A Sender operation is already in progress.";
            }

            if (HasActiveCommissioningAction)
            {
                return "A controller operation is in progress.";
            }

            if (IsPlanning || IsPreviewPlanning)
            {
                return "Wait for the current planning operation to finish.";
            }

            if (string.IsNullOrWhiteSpace(SenderJobId))
            {
                return "No uploaded job. Slice the plate, then send it to the printer.";
            }

            if (!HasAuthenticatedSender)
            {
                return "Connect to the Pi Sender first.";
            }

            if (!HasHardwareAuthority)
            {
                return "The Sender has not reported hardware authority.";
            }

            if (!HasFreshSafeState && !HasFreshCommissioningEvidence)
            {
                return "Home & Register and fresh safety evidence are required.";
            }

            return CurrentGate.StartPrintReasons.FirstOrDefault()
                ?? "Start is not available from the current workflow state.";
        }
    }

    public bool HasFreshCommissioningEvidence =>
        HasFreshHomeAndRegistrationEvidence &&
        HasFreshPenClearEvidence;

    public bool CanUploadAndStart =>
        IsSingleArtworkWorkflow &&
        CanUpload &&
        HasHardwareAuthority &&
        (HasFreshSafeState || HasFreshCommissioningEvidence) &&
        !IsSenderBusy &&
        !HasActiveCommissioningAction &&
        !IsPlanning &&
        !IsPreviewPlanning;

    public bool CanUseSenderDiagnostics =>
        HasAuthenticatedSender &&
        !IsSenderBusy &&
        !HasActiveCommissioningAction;

    public bool CanRunCommissioning =>
        HasAuthenticatedSender &&
        HasHardwareAuthority &&
        CanRunCommissioningActions &&
        _senderControllerState == SenderControllerState.Idle &&
        string.IsNullOrWhiteSpace(_activeSenderJobId) &&
        !IsSenderBusy &&
        !IsCommissioningActionInProgress;

    public bool CanHomeAndRegister => CanRunCommissioning;

    public bool CanPenUpAndPark => CanRunCommissioning;

    public bool IsCommissioningActionRunning(
        ControllerCommissioningAction action) =>
        _runningCommissioningAction == action ||
        _remoteRunningCommissioningAction == action;

    public string PlaybackButtonLabel =>
        IsPlaybackPlaying ? "Pause preview" : "Play preview";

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
        HasTransientSlice = false;
        _preparedOutputFingerprint = null;
        HasFreshSafeState = false;
        HasMatchingJobProfile = false;
        SenderJobId = string.Empty;
        SenderJobStatus = "No sender job selected.";
        GcodePath = string.Empty;
        IsPreviewPlanning = false;
        PlanStatus = "Artwork loaded";
        PlanSummary = "Plan this artwork to create G-code from the native planner or its Python fallback.";
        PlanSummaryRows =
        [
            new("Status", "Artwork loaded"),
            new("Next", "Run Preview or Slice plate.")
        ];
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
        SelectedPreparationTool =
            PreparationToolCatalog.SingleArtwork;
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
        PlanSummaryRows =
        [
            new("Progress", status)
        ];
        UpdateGate();
    }

    public void SetSettingsProfile(PlannerSettingsProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _baseSettingsProfile = profile;
        ConvertSettings.LoadProfile(profile);
        _syncingPenWidthText = true;
        try
        {
            PenWidthText = profile.Settings.Pen.DiameterMm
                .ToString(
                    "0.##########",
                    CultureInfo.InvariantCulture);
        }
        finally
        {
            _syncingPenWidthText = false;
        }
        ApplySettingsProfile(profile);
    }

    public bool TryCreatePlanningProfile(
        out PlannerSettingsProfile? profile,
        out string error)
    {
        profile = null;
        if (_baseSettingsProfile is null)
        {
            error =
                "The production planner profile is unavailable.";
            return false;
        }
        if (!ConvertSettings.TryGetProfile(
                out var editedProfile,
                out error) ||
            editedProfile is null)
        {
            return false;
        }
        if (!TryParsePenWidth(
                PenWidthText,
                out var penDiameterMm))
        {
            error =
                $"Pen width must be greater than zero and no more than {MaximumPenDiameterMm:0.0} mm.";
            return false;
        }
        try
        {
            profile =
                PlannerSettingsProfiles.WithPenDiameter(
                    editedProfile,
                    penDiameterMm);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidDataException)
        {
            error = exception.Message;
            return false;
        }
        error = string.Empty;
        return true;
    }

    partial void OnPenWidthTextChanged(string value)
    {
        if (_syncingPenWidthText ||
            _baseSettingsProfile is null ||
            !TryParsePenWidth(value, out var penDiameterMm))
        {
            return;
        }
        try
        {
            var current = ConvertSettings.CurrentProfile ??
                          _baseSettingsProfile;
            var updated = PlannerSettingsProfiles.WithPenDiameter(
                current,
                penDiameterMm);
            _baseSettingsProfile = updated;
            ConvertSettings.ReplaceProfile(updated);
            ApplySettingsProfile(updated);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidDataException)
        {
            // Keep the last valid fingerprint while the field is edited.
        }
    }

    private void OnConvertSettingsProfileChanged(
        PlannerSettingsProfile profile)
    {
        _baseSettingsProfile = profile;
        _syncingPenWidthText = true;
        try
        {
            PenWidthText = profile.Settings.Pen.DiameterMm
                .ToString(
                    "0.##########",
                    CultureInfo.InvariantCulture);
        }
        finally
        {
            _syncingPenWidthText = false;
        }
        ApplySettingsProfile(profile);
    }

    private void ApplySettingsProfile(
        PlannerSettingsProfile profile)
    {
        var resolved = PlannerSettingsProfiles.ResolveForPython(profile);
        var registration = profile.Settings.ResolveRegistrationPlan();
        SettingsProfileSummary =
            $"{profile.DisplayName} | {profile.Settings.Theta.Mode} | " +
            $"{profile.Settings.Motion.FeedRateMmPerMinute:F0}/" +
            $"{profile.Settings.Motion.TravelRateMmPerMinute:F0} mm/min";
        SettingsFingerprint = resolved.Fingerprint;
        RegistrationPlanSummary =
            $"{registration.Kind}: {registration.MacroSequence}. {registration.Summary}";
        SettingsProfileChanged?.Invoke(profile);
    }

    private static bool TryParsePenWidth(
        string text,
        out double value)
    {
        return double.TryParse(
                   text,
                   NumberStyles.Float,
                   CultureInfo.InvariantCulture,
                   out value) &&
            double.IsFinite(value) &&
            value > 0.0 &&
            value <= MaximumPenDiameterMm;
    }

    public void SetPlaybackProgram(
        MotionProgram program,
        double speedMmPerSecond,
        PlannerSettings? printTimeSettings = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        var estimate = ProgramTimeEstimator.Estimate(
            program,
            printTimeSettings ?? new PlannerSettings());
        HasPlayback = true;
        IsPlaybackPlaying = false;
        PlaybackProgress = 0.0;
        PlaybackSummary =
            $"{program.ContourCount} contours | " +
            $"{program.DrawLengthMm:F1} mm draw | " +
            $"{program.TravelLengthMm:F1} mm travel | " +
            $"{speedMmPerSecond:F0} mm/s preview";
        ProjectedPrintTime =
            $"Projected print time: " +
            FormatDuration(estimate.ProjectedDuration);
        ProjectedPrintDetail =
            $"Model {FormatDuration(estimate.ModelDuration)}; " +
            $"motion x{estimate.MotionEstimateScale:F3}; " +
            $"draw {FormatDuration(estimate.DrawMotion)}, " +
            $"travel {FormatDuration(estimate.TravelMotion)}, " +
            $"pen dwells {FormatDuration(estimate.PenDwells)} " +
            "(exact G-code readback uses configured dwells; not scaled).";
        EstimatedDurationSeconds = ToUploadDurationSeconds(
            estimate.ProjectedDuration);
        PlaybackStatus = "Ready to preview generated motion.";
        PlaybackPosition = "X 0 | Y 0 | A 0";
        NotifyPlaybackCommandStates();
    }

    public void UpdatePlayback(
        bool isPlaying,
        bool isComplete,
        double progress,
        MachinePosition position,
        string command)
    {
        IsPlaybackPlaying = isPlaying;
        PlaybackProgress = Math.Clamp(progress, 0.0, 1.0);
        PlaybackPosition =
            $"X {position.X:F2} | Y {position.Y:F2} | A {position.ADegrees:F2}";
        PlaybackStatus = isComplete ? "Preview complete." : command;
        NotifyPlaybackCommandStates();
    }

    public void ClearPlayback()
    {
        HasPlayback = false;
        IsPlaybackPlaying = false;
        PlaybackProgress = 0.0;
        PlaybackSummary = "No planned motion loaded.";
        ProjectedPrintTime =
            "Projected print time: preview to calculate.";
        ProjectedPrintDetail =
            "V1-style projection scales modeled motion and leaves pen dwells unscaled.";
        EstimatedDurationSeconds = null;
        PlaybackStatus = "Use Preview or Slice plate to enable playback.";
        PlaybackPosition = "X — | Y — | A —";
        NotifyPlaybackCommandStates();
    }

    private static string FormatDuration(TimeSpan duration)
    {
        var seconds = Math.Max(
            0,
            (long)Math.Round(duration.TotalSeconds));
        var hours = seconds / 3600;
        var minutes = (seconds % 3600) / 60;
        var remainingSeconds = seconds % 60;
        return hours > 0
            ? $"{hours}h {minutes}m {remainingSeconds}s"
            : minutes > 0
                ? $"{minutes}m {remainingSeconds}s"
                : $"{remainingSeconds}s";
    }

    private static int? ToUploadDurationSeconds(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return null;
        }

        var seconds = Math.Max(
            1,
            (long)Math.Round(duration.TotalSeconds));
        return seconds <= 7 * 24 * 60 * 60 ? (int)seconds : null;
    }

    public void SetPlaybackFailure(string message)
    {
        ClearPlayback();
        PlaybackStatus = message;
    }

    public void SetPlanResult(
        PlanningResult result,
        int? m3CommandCount = null,
        int? m5CommandCount = null,
        string? settingsFingerprint = null)
    {
        IsPlanning = false;
        HasPlannedJob = result.Succeeded;
        HasTransientSlice = false;
        _preparedOutputFingerprint = result.Succeeded
            ? settingsFingerprint ?? SettingsFingerprint
            : null;
        PlanStatus = result.Succeeded ? "Plan ready" : "Planning failed";
        if (result.Succeeded)
        {
            PlanSummary = FormatPlanSummary(result);
            PlanSummaryRows =
                CreatePlanSummaryRows(
                    result,
                    isPreview: false,
                    m3CommandCount,
                    m5CommandCount);
        }
        else
        {
            var error = string.IsNullOrWhiteSpace(result.StandardError)
                ? $"Planner exited with code {result.ExitCode}."
                : result.StandardError;
            PlanSummary = error;
            PlanSummaryRows =
            [
                new("Error", error)
            ];
        }
        GcodePath = result.OutputPath;
        HasMatchingJobProfile =
            result.Succeeded &&
            !string.IsNullOrWhiteSpace(SenderProfileId);
        UpdateGate();
        if (result.Succeeded)
        {
            SetStage(WorkflowStage.Preview);
        }
    }

    public void SetTransientSliceResult(
        PlanningResult result,
        string expectedSettingsFingerprint,
        int? m3CommandCount = null,
        int? m5CommandCount = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            expectedSettingsFingerprint);
        IsPlanning = false;
        HasPlannedJob = false;
        var isCurrent =
            result.Succeeded &&
            string.Equals(
                expectedSettingsFingerprint,
                SettingsFingerprint,
                StringComparison.Ordinal);
        HasTransientSlice = isCurrent;
        _preparedOutputFingerprint = isCurrent
            ? expectedSettingsFingerprint
            : null;
        GcodePath = string.Empty;
        if (isCurrent)
        {
            HasFreshSafeState = false;
            HasMatchingJobProfile =
                !string.IsNullOrWhiteSpace(SenderProfileId);
            SenderJobId = string.Empty;
            SenderJobStatus =
                "No sender job selected for the current in-memory slice.";
            PlanStatus = "Slice ready";
            PlanSummary =
                "Held in memory for sending; no G-code file was saved. " +
                FormatPlanSummary(result);
            PlanSummaryRows =
                CreatePlanSummaryRows(
                    result,
                    isPreview: false,
                    m3CommandCount,
                    m5CommandCount,
                    isTransientSlice: true);
        }
        else
        {
            HasMatchingJobProfile = false;
            PlanStatus = result.Succeeded
                ? "Settings changed"
                : "Slicing failed";
            var error = result.Succeeded
                ? "The settings changed while slicing. Slice again before sending."
                : string.IsNullOrWhiteSpace(result.StandardError)
                    ? $"Planner exited with code {result.ExitCode}."
                    : result.StandardError;
            PlanSummary = error;
            PlanSummaryRows =
            [
                new("Error", error)
            ];
        }
        UpdateGate();
        if (isCurrent)
        {
            SetStage(WorkflowStage.Preview);
        }
    }

    public void DiscardPreparedOutput(string message)
    {
        HasPlannedJob = false;
        HasTransientSlice = false;
        _preparedOutputFingerprint = null;
        HasFreshSafeState = false;
        HasMatchingJobProfile = false;
        SenderJobId = string.Empty;
        SenderJobStatus = "No sender job selected.";
        GcodePath = string.Empty;
        PlanStatus = "Slice required";
        PlanSummary = message;
        PlanSummaryRows =
        [
            new("Status", "No current G-code is ready"),
            new("Next", "Slice plate again before sending.")
        ];
        UpdateGate();
    }

    public void SetPlanFailure(string message)
    {
        IsPlanning = false;
        HasPlannedJob = false;
        HasTransientSlice = false;
        _preparedOutputFingerprint = null;
        HasFreshSafeState = false;
        HasMatchingJobProfile = false;
        SenderJobId = string.Empty;
        SenderJobStatus = "No sender job selected.";
        GcodePath = string.Empty;
        PlanStatus = "Planning failed";
        PlanSummary = message;
        PlanSummaryRows =
        [
            new("Error", message)
        ];
        UpdateGate();
    }

    public void SetPreviewPlanningStatus(string status)
    {
        if (!IsPreviewPlanning)
        {
            return;
        }
        PlanStatus = "Building motion preview";
        PlanSummary = status;
        PlanSummaryRows =
        [
            new("Progress", status)
        ];
    }

    public void SetMotionPreviewReady(
        PlanningResult result,
        int? m3CommandCount = null,
        int? m5CommandCount = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        IsPreviewPlanning = false;
        PlanStatus = "Preview ready";
        PlanSummary =
            "Preview only; no G-code file was saved. " +
            FormatPlanSummary(result);
        PlanSummaryRows =
            CreatePlanSummaryRows(
                result,
                isPreview: true,
                m3CommandCount,
                m5CommandCount);
        UpdateGate();
        SetStage(WorkflowStage.Preview);
    }

    public void SetMotionPreviewFailure(string message)
    {
        IsPreviewPlanning = false;
        PlanStatus = "Preview failed";
        PlanSummary = message;
        PlanSummaryRows =
        [
            new("Error", message)
        ];
        UpdateGate();
    }

    private static IReadOnlyList<PlanSummaryRow>
        CreatePlanSummaryRows(
            PlanningResult result,
            bool isPreview,
            int? m3CommandCount,
            int? m5CommandCount,
            bool isTransientSlice = false)
    {
        var rows = new List<PlanSummaryRow>
        {
            new("M3 commands", FormatCommandCount(m3CommandCount)),
            new("M5 commands", FormatCommandCount(m5CommandCount))
        };
        var cached = result.StandardOutput.StartsWith(
            "Cached ",
            StringComparison.OrdinalIgnoreCase);
        if (isPreview)
        {
            rows.Add(new(
                "Result",
                "Preview only — no G-code file saved"));
            rows.Add(new("Backend", result.Backend));
            rows.Add(new("Mode", "In-memory motion"));
            rows.Add(new(
                "Elapsed",
                $"{result.Elapsed.TotalSeconds:F2} s" +
                (cached ? " (cached)" : string.Empty)));
            rows.Add(new("Output", "No G-code file was generated"));
            if (result.Backend.Contains(
                    "fast nominal preview",
                    StringComparison.OrdinalIgnoreCase))
            {
                rows.Add(new("Preview mode", "Fast nominal"));
                rows.Add(new(
                    "Compensation",
                    "Bed and pen-width compensation omitted"));
            }
            if (cached)
            {
                rows.Add(new(
                    "Cache",
                    "Reused in-memory result"));
            }
        }
        else
        {
            rows.Add(new(
                "Result",
                isTransientSlice
                    ? "Slice ready — held in memory"
                    : "G-code planned"));
            rows.Add(new("Backend", result.Backend));
            rows.Add(new(
                "Elapsed",
                $"{result.Elapsed.TotalSeconds:F1} s"));
            rows.Add(new(
                "G-code lines",
                result.LineCount.ToString(
                    "N0",
                    CultureInfo.InvariantCulture)));
            rows.Add(new(
                "File size",
                $"{result.FileSizeBytes / 1024.0:F1} KB"));
            if (isTransientSlice)
            {
                rows.Add(new(
                    "Output",
                    "No G-code file was saved"));
            }
            else if (!string.IsNullOrWhiteSpace(result.OutputPath))
            {
                rows.Add(new(
                    "File",
                    Path.GetFileName(result.OutputPath)));
            }
        }

        var metrics = NativeArtworkMetricsPattern.Match(
            result.StandardOutput);
        if (metrics.Success)
        {
            rows.Add(new(
                "Motion",
                $"{metrics.Groups["motion"].Value} artwork"));
            rows.Add(new(
                "Contours",
                int.Parse(
                        metrics.Groups["contours"].Value,
                        CultureInfo.InvariantCulture)
                    .ToString("N0", CultureInfo.InvariantCulture)));
            rows.Add(new(
                "Points",
                int.Parse(
                        metrics.Groups["points"].Value,
                        CultureInfo.InvariantCulture)
                    .ToString("N0", CultureInfo.InvariantCulture)));
            rows.Add(new(
                "Draw length",
                FormatMetricLength(metrics.Groups["draw"].Value)));
            rows.Add(new(
                "Travel length",
                FormatMetricLength(metrics.Groups["travel"].Value)));
            rows.Add(new(
                "Simplified",
                $"{int.Parse(
                    metrics.Groups["simplified"].Value,
                    CultureInfo.InvariantCulture):N0} points"));
            rows.Add(new(
                "Joined",
                int.Parse(
                        metrics.Groups["joined"].Value,
                        CultureInfo.InvariantCulture)
                    .ToString("N0", CultureInfo.InvariantCulture)));
            rows.Add(new(
                "Routed",
                int.Parse(
                        metrics.Groups["routed"].Value,
                        CultureInfo.InvariantCulture)
                    .ToString("N0", CultureInfo.InvariantCulture)));
            rows.Add(new(
                "Reversed",
                int.Parse(
                        metrics.Groups["reversed"].Value,
                        CultureInfo.InvariantCulture)
                    .ToString("N0", CultureInfo.InvariantCulture)));
            rows.Add(new(
                "Hatch segments",
                int.Parse(
                        metrics.Groups["hatchSegments"].Value,
                        CultureInfo.InvariantCulture)
                    .ToString("N0", CultureInfo.InvariantCulture)));
            rows.Add(new(
                "Hatch length",
                FormatMetricLength(
                    metrics.Groups["hatchLength"].Value)));
        }
        else if (!string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            rows.Add(new(
                "Planner output",
                result.StandardOutput.Trim()));
        }

        return rows;
    }

    private static string FormatCommandCount(int? count)
    {
        return count?.ToString(
                   "N0",
                   CultureInfo.InvariantCulture) ??
               "Unavailable";
    }

    private static string FormatMetricLength(string value)
    {
        return double.Parse(
                   value,
                   NumberStyles.Float,
                   CultureInfo.InvariantCulture)
               .ToString("N1", CultureInfo.InvariantCulture) +
               " mm";
    }

    private static string FormatPlanSummary(PlanningResult result)
    {
        var outputDetail = string.IsNullOrWhiteSpace(result.StandardOutput)
            ? string.Empty
            : $" | {result.StandardOutput}";
        if (result.Backend.Contains(
                "fast nominal preview",
                StringComparison.OrdinalIgnoreCase))
        {
            return
                $"{result.Backend} | in-memory motion | " +
                $"{result.Elapsed.TotalSeconds:F2} s{outputDetail}";
        }
        return
            $"{result.Backend} | {result.LineCount:N0} G-code lines | " +
            $"{result.FileSizeBytes / 1024.0:F1} KB | " +
            $"{result.Elapsed.TotalSeconds:F1} s{outputDetail}";
    }

    public void SetDeviceStatus(string message, string? url = null)
    {
        DeviceStatus = message;
        if (!string.IsNullOrWhiteSpace(url))
        {
            DeviceUrl = url;
        }
    }

    public void SetSenderBusy(bool value, string? status = null)
    {
        IsSenderBusy = value;
        if (!string.IsNullOrWhiteSpace(status))
        {
            SenderConnectionStatus = status;
        }
    }

    public void SetSenderConnection(SenderServiceStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        _armedCommissioningAction = null;
        _commissioningConfirmationExpiresAt = null;
        _remoteRunningCommissioningAction = null;
        var isNewConnection = !HasAuthenticatedSender;
        HasAuthenticatedSender = true;
        HasHardwareAuthority = status.HasHardwareAuthority;
        CanRunCommissioningActions =
            status.Capabilities?.CanRunCommissioningActions == true;
        _senderControllerState = status.ControllerState;
        _activeSenderJobId = status.ActiveJobId;
        HasFreshSafeState = false;
        if (isNewConnection)
        {
            HasFreshHomeAndRegistrationEvidence = false;
            HasFreshPenClearEvidence = false;
        }
        SenderTokenStatus =
            "API token accepted from the Windows user environment.";
        var authority = status.HasHardwareAuthority
            ? "hardware authority"
            : "no hardware authority";
        var activeJob = string.IsNullOrWhiteSpace(status.ActiveJobId)
            ? "no active job"
            : $"active job {status.ActiveJobId}";
        SenderConnectionStatus =
            $"{status.ServiceMode} | {status.ControllerState} | {authority} | {activeJob}";
        CommissioningStatus = CommissioningAvailabilityStatus();
        ControllerSettings.ApplyServiceStatus(status);
        UpdateGate();
    }

    public void SetSenderConnectionFailure(string message)
    {
        _armedCommissioningAction = null;
        _commissioningConfirmationExpiresAt = null;
        _remoteRunningCommissioningAction = null;
        HasAuthenticatedSender = false;
        HasHardwareAuthority = false;
        CanRunCommissioningActions = false;
        _senderControllerState = SenderControllerState.Disconnected;
        _activeSenderJobId = null;
        HasFreshSafeState = false;
        HasFreshHomeAndRegistrationEvidence = false;
        HasFreshPenClearEvidence = false;
        SenderConnectionStatus = message;
        CommissioningStatus = CommissioningUnavailableStatus;
        ControllerSettings.SetUnavailable(message);
        UpdateGate();
    }

    public void SetSenderJob(
        SenderJobSummary job,
        bool preflightPassed = false)
    {
        ArgumentNullException.ThrowIfNull(job);
        SenderJobId = job.Id;
        HasMatchingJobProfile = string.Equals(
            job.ProfileId,
            SenderProfileId,
            StringComparison.Ordinal);
        var preflightReady =
            preflightPassed &&
            job.State == SenderJobState.Ready;
        HasFreshSafeState = preflightReady;
        if (preflightReady)
        {
            SetHomeAndRegistrationEvidence();
            SetPenClearEvidence();
        }
        SenderJobStatus =
            $"{job.Name} | {job.State} | rev {job.Revision} | {job.ProfileId}";
        UpdateGate();
    }

    public void SetSenderPackage(SenderPackageSummary package)
    {
        ArgumentNullException.ThrowIfNull(package);
        var order = string.Join(" → ", package.Order);
        CmykPackageStatus =
            $"{package.Name} | {package.State} | {order} | " +
            $"{package.CompletedPrograms}/{package.TotalPrograms} complete | " +
            (package.PenChangeMode == SenderPackagePenChangeMode.Manual
                ? "manual pen change"
                : "automatic advance");
        SenderJobStatus =
            $"{package.Name} ({package.Id}) is {package.State}; " +
            $"queue order {order}.";
    }

    public void ApplySenderMonitor(SenderMonitorSnapshot? snapshot)
    {
        _lastSenderMonitor = snapshot;
        RefreshOperatorPackageState();
        if (snapshot is null)
        {
            return;
        }

        var status = snapshot.Status;
        var isNewConnection = !HasAuthenticatedSender;
        HasAuthenticatedSender = true;
        HasHardwareAuthority = status.HasHardwareAuthority;
        CanRunCommissioningActions =
            status.Capabilities?.CanRunCommissioningActions == true;
        _senderControllerState = status.ControllerState;
        _activeSenderJobId = status.ActiveJobId;
        if (isNewConnection)
        {
            HasFreshSafeState = false;
            HasFreshHomeAndRegistrationEvidence = false;
            HasFreshPenClearEvidence = false;
        }
        SenderTokenStatus =
            "API token accepted from the Windows user environment.";
        var authority = status.HasHardwareAuthority
            ? "hardware authority"
            : "no hardware authority";
        var activeJob = string.IsNullOrWhiteSpace(status.ActiveJobId)
            ? "no active job"
            : $"active job {status.ActiveJobId}";
        SenderConnectionStatus =
            $"{status.ServiceMode} | {status.ControllerState} | {authority} | {activeJob}";
        if (IsCommissioningAvailabilityStatus(CommissioningStatus))
        {
            CommissioningStatus = CommissioningAvailabilityStatus();
        }
        ControllerSettings.ApplyServiceStatus(new SenderServiceStatus(
            status.ServiceMode,
            status.HasHardwareAuthority,
            status.ControllerState,
            status.ActiveJobId,
            status.UpdatedAt,
            ControllerProbe: null,
            OwnerLease: null,
            status.Capabilities,
            status.RuntimeControls));
        UpdateGate();
    }

    public void RefreshOperatorPackageState()
    {
        var snapshot = _lastSenderMonitor;
        var package = snapshot?.WorkQueue?.Queue.FirstOrDefault();
        HasOperatorPackage = package is not null;
        if (package is null)
        {
            OperatorPackageId = null;
            OperatorPackageName = "No queued CMYK package.";
            OperatorPackageStatus = string.Empty;
            OperatorPackageActionLabel = "Start package print";
            OperatorPackageReason =
                "Send a CMYK package to the printer first.";
            CanPrintOperatorPackage = false;
            return;
        }

        OperatorPackageId = package.Id;
        OperatorPackageName = package.Name;
        OperatorPackageStatus =
            $"{package.State} · {package.CompletedPrograms}/{package.TotalPrograms} complete";
        var probe = snapshot?.ControllerProbe;
        var activeJob = snapshot?.ActiveJob is not null ||
            !string.IsNullOrWhiteSpace(probe?.ActiveOperation);
        var controllerReady =
            snapshot?.Status.HasHardwareAuthority == true &&
            snapshot.Status.Capabilities?.CanStartMotion == true &&
            probe?.ConnectionState ==
                ControllerProbeConnectionState.Connected &&
            probe.IsFresh &&
            probe.ControllerState == GrblHalControllerState.Idle;
        var packageStateSupported = package.State is
            WorkQueuePackageState.Queued or
            WorkQueuePackageState.InProgress or
            WorkQueuePackageState.Blocked or
            WorkQueuePackageState.AwaitingPenChange;
        var eligible =
            packageStateSupported &&
            controllerReady &&
            !activeJob &&
            !IsSenderBusy &&
            !HasActiveCommissioningAction;

        if (package.State == WorkQueuePackageState.AwaitingPenChange)
        {
            var channel = package.CurrentChannel ?? "next";
            var next = package.Programs.FirstOrDefault(program =>
                string.Equals(
                    program.Channel,
                    package.CurrentChannel,
                    StringComparison.Ordinal));
            var penLabel = next?.Label ??
                (SenderPrintPackageContract.IsKnownChannel(channel)
                    ? SenderPrintPackageContract.Label(channel)
                    : "next");
            OperatorPackageActionLabel =
                $"Confirm {penLabel} pen · Start {channel}";
            OperatorPackageReason = eligible
                ? $"Install the {penLabel} pen. The previous channel is complete, clear, and parked; Home & Register is not repeated."
                : OperatorPackageBlockedReason(
                    snapshot!,
                    package,
                    activeJob);
        }
        else
        {
            OperatorPackageActionLabel = package.State switch
            {
                WorkQueuePackageState.Queued => "Start package print",
                WorkQueuePackageState.Blocked => "Retry package print",
                WorkQueuePackageState.InProgress => "Resume package print",
                _ => "Package print unavailable"
            };
            OperatorPackageReason = eligible
                ? package.State switch
                {
                    WorkQueuePackageState.Queued =>
                        "Starts Yellow first; one Home & Register covers all four channels.",
                    WorkQueuePackageState.Blocked =>
                        "Resolve the block, then retry the FIFO-head package.",
                    WorkQueuePackageState.InProgress =>
                        "Resumes at the next incomplete channel.",
                    _ => "Package print is not available."
                }
                : OperatorPackageBlockedReason(
                    snapshot!,
                    package,
                    activeJob);
        }

        CanPrintOperatorPackage = eligible;
    }

    private string OperatorPackageBlockedReason(
        SenderMonitorSnapshot snapshot,
        SenderPackageSummary package,
        bool activeJob)
    {
        if (IsSenderBusy)
        {
            return "A Sender operation is already in progress.";
        }

        if (HasActiveCommissioningAction)
        {
            return "A controller operation is in progress.";
        }

        if (!snapshot.Status.HasHardwareAuthority)
        {
            return "The Sender has not reported hardware authority.";
        }

        if (activeJob)
        {
            return "Package actions unlock when the active job finishes.";
        }

        if (snapshot.ControllerProbe is not
            {
                ConnectionState: ControllerProbeConnectionState.Connected,
                IsFresh: true,
                ControllerState: GrblHalControllerState.Idle
            })
        {
            return "Connect Sender to a fresh, connected, Idle controller first.";
        }

        if (package.State == WorkQueuePackageState.Blocked &&
            !string.IsNullOrWhiteSpace(package.AutoPrintBlockedReason))
        {
            return package.AutoPrintBlockedReason;
        }

        return "This package cannot print from its current state.";
    }

    public void SetSenderPreflightBlocked(
        string message,
        IReadOnlyCollection<string>? reasons = null)
    {
        HasFreshSafeState = false;
        SenderJobStatus = message;
        if (reasons is { Count: > 0 })
        {
            ObservePreflightBlockedReasons(reasons);
        }
        UpdateGate();
    }

    public void MarkHomeAndRegistrationEvidence(
        DateTimeOffset observedAt)
    {
        SetHomeAndRegistrationEvidence();
        SetPenClearEvidence();
        NotifySenderCommandStates();
    }

    public void MarkPenClearEvidence(
        DateTimeOffset observedAt)
    {
        SetPenClearEvidence();
        NotifySenderCommandStates();
    }

    public void ObservePreflightBlockedReasons(
        IReadOnlyCollection<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        var homeConfirmed = !reasons.Any(
            reason =>
                reason.Contains(
                    "Machine home",
                    StringComparison.OrdinalIgnoreCase) ||
                reason.Contains(
                    "P100 frame registration",
                    StringComparison.OrdinalIgnoreCase) ||
                reason.Contains(
                    "P100 registration evidence",
                    StringComparison.OrdinalIgnoreCase));
        var penConfirmed = !reasons.Any(
            reason =>
                reason.Contains(
                    "Pen-clear",
                    StringComparison.OrdinalIgnoreCase) ||
                reason.Contains(
                    "Post-clear park",
                    StringComparison.OrdinalIgnoreCase) ||
                reason.Contains(
                    "Park evidence",
                    StringComparison.OrdinalIgnoreCase));
        if (homeConfirmed)
        {
            SetHomeAndRegistrationEvidence();
        }
        if (homeConfirmed && penConfirmed)
        {
            SetPenClearEvidence();
        }
        RefreshPrintReadiness();
    }

    public void RefreshSafetyEvidence(DateTimeOffset now)
    {
        var commissioningConfirmationChanged = false;
        if (_armedCommissioningAction is not null &&
            (!CanRunCommissioning ||
             _commissioningConfirmationExpiresAt is not { } confirmationExpiry ||
             confirmationExpiry <= now))
        {
            var message = CanRunCommissioning
                ? "Commissioning confirmation timed out. Click the action again to restart confirmation."
                : "Commissioning confirmation was cancelled because sender conditions changed.";
            _armedCommissioningAction = null;
            _commissioningConfirmationExpiresAt = null;
            CommissioningStatus = message;
            commissioningConfirmationChanged = true;
        }

        if (commissioningConfirmationChanged)
        {
            RefreshPrintReadiness(now);
        }
    }

    public bool ApplyRemoteCommissioningOperation(string? activeOperation)
    {
        var previousRemoteAction = _remoteRunningCommissioningAction;
        var action = activeOperation switch
        {
            "Home & Register (G65 P113)" =>
                ControllerCommissioningAction.HomeAndRegister,
            "Pen Up & Park (G65 P116)" =>
                ControllerCommissioningAction.PenUpAndPark,
            _ => (ControllerCommissioningAction?)null
        };
        var armedChanged = action is not null &&
            _armedCommissioningAction is not null;
        if (_remoteRunningCommissioningAction == action && !armedChanged)
        {
            return false;
        }

        _remoteRunningCommissioningAction = action;
        if (action is not null)
        {
            _armedCommissioningAction = null;
            _commissioningConfirmationExpiresAt = null;
            CommissioningStatus =
                $"{CommissioningActionTitle(action.Value)} is running through " +
                "another authorized operator surface. Waiting for completion.";
        }
        else if (previousRemoteAction is not null &&
                 !IsCommissioningActionInProgress)
        {
            CommissioningStatus = CommissioningAvailabilityStatus();
        }
        NotifySenderCommandStates();
        return true;
    }

    public bool CompleteCommissioningAction(
        ControllerCommissioningAction action)
    {
        if (_runningCommissioningAction != action)
        {
            return false;
        }
        _runningCommissioningAction = null;
        NotifySenderCommandStates();
        return true;
    }

    public bool ApplyRemoteCommissioningEvidence(
        ControllerSafetyEvidenceSnapshot? evidence)
    {
        var homeConfirmed =
            evidence?.Homed == true &&
            evidence.Registered == true;
        var penConfirmed = evidence?.PenClear == true;
        if (HasFreshHomeAndRegistrationEvidence == homeConfirmed &&
            HasFreshPenClearEvidence == penConfirmed)
        {
            return false;
        }

        HasFreshHomeAndRegistrationEvidence = homeConfirmed;
        HasFreshPenClearEvidence = penConfirmed;
        NotifySenderCommandStates();
        return true;
    }

    private void SetHomeAndRegistrationEvidence()
    {
        HasFreshHomeAndRegistrationEvidence = true;
    }

    private void SetPenClearEvidence()
    {
        HasFreshPenClearEvidence = true;
    }

    public void SetSenderOperationStatus(string message)
    {
        SenderJobStatus = message;
    }

    public void SetCommissioningStatus(string message)
    {
        CommissioningStatus = message;
    }

    public void SetSenderDiagnosticsStatus(string message)
    {
        SenderDiagnosticsStatus = message;
    }

    public void SetSenderJobStoreStatus(string message)
    {
        SenderJobStoreStatus = message;
    }

    partial void OnSelectedStageChanged(WorkflowStage value)
    {
        IsPrepareStage = value == WorkflowStage.Prepare;
        IsPreviewStage = value == WorkflowStage.Preview;
        IsDeviceStage = value == WorkflowStage.Device;
        NotifyPreparationNavigation();
    }

    partial void OnHasSourceChanged(bool value)
    {
        OnPropertyChanged(nameof(CanPlan));
        OnPropertyChanged(nameof(CanPreviewPlan));
        ExportGcodeCommand.NotifyCanExecuteChanged();
        PreviewPlanCommand.NotifyCanExecuteChanged();
        NotifyOutputCommandStates();
        NotifySenderCommandStates();
    }

    partial void OnIsPlanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanPlan));
        OnPropertyChanged(nameof(CanPreviewPlan));
        ExportGcodeCommand.NotifyCanExecuteChanged();
        PreviewPlanCommand.NotifyCanExecuteChanged();
        NotifyOutputCommandStates();
        NotifySenderCommandStates();
    }

    partial void OnIsPreviewPlanningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanPlan));
        OnPropertyChanged(nameof(CanPreviewPlan));
        OnPropertyChanged(nameof(CanCancelPreviewPlan));
        ExportGcodeCommand.NotifyCanExecuteChanged();
        PreviewPlanCommand.NotifyCanExecuteChanged();
        CancelPreviewPlanCommand.NotifyCanExecuteChanged();
        NotifyOutputCommandStates();
        NotifySenderCommandStates();
    }

    partial void OnIsSenderBusyChanged(bool value)
    {
        if (value && _armedCommissioningAction is not null)
        {
            _armedCommissioningAction = null;
            _commissioningConfirmationExpiresAt = null;
            CommissioningStatus =
                "Commissioning confirmation was cancelled because another sender operation started.";
        }
        if (!value &&
            _armedCommissioningAction is null &&
            _runningCommissioningAction is null &&
            _remoteRunningCommissioningAction is null &&
            IsCommissioningAvailabilityStatus(CommissioningStatus))
        {
            CommissioningStatus = CommissioningAvailabilityStatus();
        }
        NotifySenderCommandStates();
    }

    partial void OnHasPlaybackChanged(bool value)
    {
        NotifyPlaybackCommandStates();
    }

    partial void OnIsPlaybackPlayingChanged(bool value)
    {
        OnPropertyChanged(nameof(PlaybackButtonLabel));
        NotifyPlaybackCommandStates();
    }

    partial void OnCanUploadChanged(bool value)
    {
        NotifySenderCommandStates();
    }

    partial void OnCanStartPrintChanged(bool value)
    {
        NotifySenderCommandStates();
    }

    partial void OnCanPrintOperatorPackageChanged(bool value)
    {
        OperatorPackageActionCommand.NotifyCanExecuteChanged();
    }

    partial void OnHasAuthenticatedSenderChanged(bool value)
    {
        UpdateGate();
    }

    partial void OnHasHardwareAuthorityChanged(bool value)
    {
        OnPropertyChanged(nameof(MotionAuthorityLabel));
        UpdateGate();
    }

    partial void OnHasFreshSafeStateChanged(bool value)
    {
        UpdateGate();
    }

    partial void OnHasMatchingJobProfileChanged(bool value)
    {
        UpdateGate();
    }

    partial void OnSettingsFingerprintChanged(string value)
    {
        UpdateGate();
    }

    partial void OnSenderJobIdChanged(string value)
    {
        NotifySenderCommandStates();
    }

    partial void OnSenderUrlChanged(string value)
    {
        _armedCommissioningAction = null;
        _commissioningConfirmationExpiresAt = null;
        _remoteRunningCommissioningAction = null;
        HasAuthenticatedSender = false;
        HasHardwareAuthority = false;
        CanRunCommissioningActions = false;
        _senderControllerState = SenderControllerState.Disconnected;
        _activeSenderJobId = null;
        HasFreshSafeState = false;
        SenderConnectionStatus =
            "Sender URL changed. Check the sender again before device actions.";
        CommissioningStatus = CommissioningUnavailableStatus;
        NotifySenderCommandStates();
    }

    [RelayCommand]
    private void Prepare()
    {
        SetStage(WorkflowStage.Prepare);
    }

    [RelayCommand]
    private void OpenCmyk()
    {
        SelectedPreparationTool =
            PreparationToolCatalog.Cmyk;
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

    [RelayCommand(CanExecute = nameof(CanPreviewPlan))]
    private void PreviewPlan()
    {
        if (!CanPreviewPlan)
        {
            return;
        }
        IsPreviewPlanning = true;
        PlanStatus = "Building motion preview";
        PlanSummary =
            "Planning artwork for preview; no G-code file will be saved.";
        PlanSummaryRows =
        [
            new("Progress", PlanSummary)
        ];
        PreviewPlanRequested?.Invoke(
            this,
            EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanRunPreviewAction))]
    private void PreviewAction()
    {
        if (!CanRunPreviewAction)
        {
            return;
        }
        if (IsCmykWorkflow)
        {
            SetStage(WorkflowStage.Preview);
            if (Cmyk.PreviewCommand.CanExecute(null))
            {
                Cmyk.PreviewCommand.Execute(null);
            }
            return;
        }
        if (PreviewPlanCommand.CanExecute(null))
        {
            PreviewPlanCommand.Execute(null);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelPreviewPlan))]
    private void CancelPreviewPlan()
    {
        if (!CanCancelPreviewPlan)
        {
            return;
        }
        IsPreviewPlanning = false;
        PlanStatus = "Motion preview cancelled.";
        PlanSummary = "Preview cancelled; no G-code file was saved.";
        PlanSummaryRows =
        [
            new("Status", "Motion preview cancelled"),
            new("Output", "No G-code file was saved")
        ];
        CancelPreviewPlanRequested?.Invoke(
            this,
            EventArgs.Empty);
    }

    [RelayCommand]
    private void ResetView()
    {
        ResetViewRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanExportGcode))]
    private void ExportGcode()
    {
        ExportGcodeRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanRunSlicePlateAction))]
    private void SlicePlateAction()
    {
        if (!CanRunSlicePlateAction)
        {
            return;
        }
        if (IsCmykWorkflow)
        {
            if (Cmyk.GenerateCommand.CanExecute(null))
            {
                Cmyk.GenerateCommand.Execute(null);
            }
            return;
        }
        SlicePlateRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void NavigateDevice()
    {
        NavigateDeviceRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanCheckSender))]
    private void CheckSender()
    {
        CheckSenderRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanSendToDevice))]
    private void SendToDevice()
    {
        SendToDeviceRequested?.Invoke(
            this,
            new DeviceSendRequestedEventArgs(
                SelectedDeviceSendChoice.Intent));
    }

    [RelayCommand(CanExecute = nameof(CanSendToPrinter))]
    private void SendToPrinter()
    {
        if (!CanSendToPrinter)
        {
            return;
        }
        SelectedDeviceSendChoice = DeviceSendChoices.UploadOnly;
        if (SendToDeviceCommand.CanExecute(null))
        {
            SendToDeviceCommand.Execute(null);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSendAndPrint))]
    private void SendAndPrint()
    {
        if (!CanSendAndPrint)
        {
            return;
        }
        SelectedDeviceSendChoice = DeviceSendChoices.UploadAndPrint;
        if (SendToDeviceCommand.CanExecute(null))
        {
            SendToDeviceCommand.Execute(null);
        }
    }

    [RelayCommand(CanExecute = nameof(CanStartPrintAction))]
    private void StartPrint()
    {
        StartPrintRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanPrintOperatorPackage))]
    private void OperatorPackageAction()
    {
        OperatorPackageActionRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanHomeAndRegister))]
    private void HomeAndRegister()
    {
        RequestCommissioning(ControllerCommissioningAction.HomeAndRegister);
    }

    [RelayCommand(CanExecute = nameof(CanPenUpAndPark))]
    private void PenUpAndPark()
    {
        RequestCommissioning(ControllerCommissioningAction.PenUpAndPark);
    }

    private void RequestCommissioning(ControllerCommissioningAction action)
    {
        if (!CanRunCommissioning)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (_armedCommissioningAction == action &&
            _commissioningConfirmationExpiresAt is { } expiresAt &&
            expiresAt > now)
        {
            _armedCommissioningAction = null;
            _commissioningConfirmationExpiresAt = null;
            _runningCommissioningAction = action;
            CommissioningStatus =
                $"Running {CommissioningActionCode(action)} " +
                $"{CommissioningActionTitle(action)}...";
            NotifySenderCommandStates();
            CommissioningRequested?.Invoke(
                this,
                new ControllerCommissioningRequestedEventArgs(action));
            return;
        }

        _armedCommissioningAction = action;
        _commissioningConfirmationExpiresAt =
            now + CommissioningConfirmationLifetime;
        CommissioningStatus =
            $"Confirm {CommissioningActionTitle(action)}: click " +
            $"Confirm {CommissioningActionTitle(action)} again within " +
            $"{(int)CommissioningConfirmationLifetime.TotalSeconds} seconds. " +
            "No command has been sent yet.";
        RefreshPrintReadiness(now);
    }

    private static string CommissioningActionTitle(
        ControllerCommissioningAction action) =>
        action switch
        {
            ControllerCommissioningAction.HomeAndRegister => "Home & Register",
            ControllerCommissioningAction.PenUpAndPark => "Pen Up & Park",
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

    private static string CommissioningActionCode(
        ControllerCommissioningAction action) =>
        action switch
        {
            ControllerCommissioningAction.HomeAndRegister => "G65 P113",
            ControllerCommissioningAction.PenUpAndPark => "G65 P116",
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };

    [RelayCommand(CanExecute = nameof(CanUseSenderDiagnostics))]
    private void RefreshSenderDiagnostics()
    {
        RefreshSenderDiagnosticsRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(HasPlayback))]
    private void TogglePlayback()
    {
        TogglePlaybackRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(HasPlayback))]
    private void RestartPlayback()
    {
        RestartPlaybackRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanUseSenderDiagnostics))]
    private void InspectSenderStorage()
    {
        InspectSenderStorageRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanUseSenderDiagnostics))]
    private void DownloadSupportBundle()
    {
        DownloadSupportBundleRequested?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyPreparationNavigation()
    {
        OnPropertyChanged(nameof(IsSingleArtworkStage));
        OnPropertyChanged(nameof(IsCmykStage));
        OnPropertyChanged(nameof(IsCmykPreviewSurface));
        OnPropertyChanged(nameof(IsSingleArtworkPreviewStage));
        OnPropertyChanged(nameof(CmykProcessSectionLabel));
        OnPropertyChanged(nameof(CmykFeatureSectionLabel));
        OnPropertyChanged(nameof(IsSingleArtworkWorkflow));
        OnPropertyChanged(nameof(IsCmykWorkflow));
        OnPropertyChanged(nameof(WorkflowBreadcrumb));
        OnPropertyChanged(nameof(SliceActionLabel));
        OnPropertyChanged(nameof(SliceActionToolTip));
        NotifyOutputCommandStates();
        NotifySenderCommandStates();
    }

    partial void OnSelectedDeviceSendChoiceChanged(
        DeviceSendChoice value)
    {
        NotifySenderCommandStates();
        OnPropertyChanged(nameof(IsUploadAndPrintSelected));
        OnPropertyChanged(nameof(DeviceSendButtonLabel));
    }

    private string CreateCmykGateSummary()
    {
        var reasons = new List<string>();
        if (!Cmyk.HasResult ||
            string.IsNullOrWhiteSpace(Cmyk.ManifestPath))
        {
            reasons.Add("No passed CMYK export is ready to upload.");
        }

        if (!HasAuthenticatedSender)
        {
            reasons.Add(
                "No authenticated Pi sender is connected. Device upload remains locked.");
        }

        if (IsUploadAndPrintSelected && !HasHardwareAuthority)
        {
            reasons.Add(
                "The sender has not reported authoritative hardware control, so CMYK print cannot start.");
        }
        if (IsUploadAndPrintSelected &&
            !(HasFreshSafeState || HasFreshCommissioningEvidence))
        {
            reasons.Add(
                "Fresh Home & Register evidence is required before Send and print can start the CMYK package.");
        }

        if (IsSenderBusy)
        {
            reasons.Add("A sender operation is already in progress.");
        }

        if (reasons.Count > 0)
        {
            return string.Join(Environment.NewLine, reasons);
        }

        return IsUploadAndPrintSelected
            ? "Upload and print is available. The sender validates, preflights, and starts Y, then advances C → M → K only after verified completion and fresh safety checks."
            : "CMYK package upload is available. The four immutable programs enter the Y → C → M → K work queue without starting motion.";
    }

    private void UpdateGate()
    {
        var gate = WorkflowGateEvaluator.Evaluate(
            HasCurrentUploadableOutput,
            HasAuthenticatedSender,
            hasFreshSafeState: HasFreshSafeState,
            hasMatchingJobProfile: HasMatchingJobProfile,
            hasHardwareAuthority: HasHardwareAuthority);
        CurrentGate = gate;
        CanUpload = gate.UploadEnabled;
        CanStartPrint = gate.StartPrintEnabled;
        if (gate.StartPrintEnabled)
        {
            GateSummary = "Upload and Start Print are enabled by current motion-authority evidence.";
        }
        else if (gate.UploadEnabled)
        {
            GateSummary =
                "Upload is available. Start Print remains locked:" +
                Environment.NewLine +
                string.Join(Environment.NewLine, gate.StartPrintReasons);
        }
        else
        {
            GateSummary = string.Join(
                Environment.NewLine,
                gate.UploadReasons.Count == 0
                    ? gate.StartPrintReasons
                    : gate.UploadReasons);
        }

        NotifySenderCommandStates();
    }

    private void NotifySenderCommandStates()
    {
        OnPropertyChanged(nameof(CanCheckSender));
        OnPropertyChanged(nameof(CanUploadGcode));
        OnPropertyChanged(nameof(CanUploadCmykPackage));
        OnPropertyChanged(nameof(CanUploadAndPrintCmykPackage));
        OnPropertyChanged(nameof(CanSendToDevice));
        OnPropertyChanged(nameof(CanSendToPrinter));
        OnPropertyChanged(nameof(CanSendAndPrint));
        OnPropertyChanged(nameof(DeviceSendButtonLabel));
        OnPropertyChanged(nameof(DeviceGateSummary));
        OnPropertyChanged(nameof(CanStartPrintAction));
        OnPropertyChanged(nameof(OperatorStartBlockedReason));
        OnPropertyChanged(nameof(CanUploadAndStart));
        OnPropertyChanged(nameof(CanUseSenderDiagnostics));
        OnPropertyChanged(nameof(HasArmedCommissioningAction));
        OnPropertyChanged(nameof(IsCommissioningActionInProgress));
        OnPropertyChanged(nameof(HasActiveCommissioningAction));
        OnPropertyChanged(nameof(CanRunCommissioning));
        OnPropertyChanged(nameof(CanHomeAndRegister));
        OnPropertyChanged(nameof(CanPenUpAndPark));
        CheckSenderCommand.NotifyCanExecuteChanged();
        SendToDeviceCommand.NotifyCanExecuteChanged();
        SendToPrinterCommand.NotifyCanExecuteChanged();
        SendAndPrintCommand.NotifyCanExecuteChanged();
        StartPrintCommand.NotifyCanExecuteChanged();
        HomeAndRegisterCommand.NotifyCanExecuteChanged();
        PenUpAndParkCommand.NotifyCanExecuteChanged();
        RefreshSenderDiagnosticsCommand.NotifyCanExecuteChanged();
        InspectSenderStorageCommand.NotifyCanExecuteChanged();
        DownloadSupportBundleCommand.NotifyCanExecuteChanged();
        ControllerSettings.SetOperatorAvailability(
            CanStartPrintAction,
            OperatorStartBlockedReason);
        RefreshOperatorPackageState();
        RefreshPrintReadiness();
    }

    private void NotifyOutputCommandStates()
    {
        OnPropertyChanged(nameof(CanRunPreviewAction));
        OnPropertyChanged(nameof(CanRunSlicePlateAction));
        OnPropertyChanged(nameof(CanExportGcode));
        PreviewActionCommand.NotifyCanExecuteChanged();
        SlicePlateActionCommand.NotifyCanExecuteChanged();
        ExportGcodeCommand.NotifyCanExecuteChanged();
        RefreshPrintReadiness();
    }

    private void RefreshPrintReadiness(DateTimeOffset? observedAt = null)
    {
        if (!IsSingleArtworkWorkflow)
        {
            if (IsCmykWorkflow)
            {
                RefreshCmykPrintReadiness(observedAt);
            }
            else
            {
                PrintReadinessSteps = Array.Empty<PrintReadinessStep>();
                PrintReadinessSummary = string.Empty;
            }
            return;
        }

        var sliceComplete = HasCurrentUploadableOutput;
        var senderComplete =
            HasAuthenticatedSender &&
            HasHardwareAuthority;
        var homeComplete =
            HasFreshHomeAndRegistrationEvidence ||
            HasFreshSafeState;
        var penComplete =
            HasFreshPenClearEvidence ||
            HasFreshSafeState;
        var homeArmed =
            _armedCommissioningAction ==
            ControllerCommissioningAction.HomeAndRegister;
        var homeRunning = IsCommissioningActionRunning(
            ControllerCommissioningAction.HomeAndRegister);

        var sliceState = sliceComplete
            ? PrintReadinessStepState.Complete
            : IsPlanning || HasSource
                ? PrintReadinessStepState.Current
                : PrintReadinessStepState.Waiting;
        var sliceStatus = sliceComplete
            ? "Complete · held in memory"
            : IsPlanning
                ? "Slicing…"
                : HasSource
                    ? "Next · create exact G-code"
                    : "Load artwork to begin";

        var senderState = senderComplete
            ? PrintReadinessStepState.Complete
            : sliceComplete
                ? PrintReadinessStepState.Current
                : PrintReadinessStepState.Waiting;
        var senderStatus = senderComplete
            ? "Complete · hardware authority"
            : IsSenderBusy && !HasAuthenticatedSender
                ? "Connecting…"
                : HasAuthenticatedSender
                    ? "Connected · motion locked"
                    : sliceComplete
                        ? "Next · authenticate sender"
                        : "Waiting for slice";

        var homeState = homeRunning
            ? PrintReadinessStepState.Running
            : homeArmed
                ? PrintReadinessStepState.Confirming
                : homeComplete
                    ? PrintReadinessStepState.Complete
                    : sliceComplete && senderComplete
                        ? PrintReadinessStepState.Current
                        : PrintReadinessStepState.Waiting;
        var homeStatus = homeRunning
            ? "Running · wait for controller acknowledgement"
            : homeArmed
                ? $"Confirm · click again within {(int)CommissioningConfirmationLifetime.TotalSeconds} s"
                : homeComplete
                    ? "Confirmed (pen clear)"
                    : sliceComplete && senderComplete
                        ? "Next · bed clear, pen lifted"
                        : !senderComplete
                            ? "Waiting for sender"
                            : "Waiting for Slice plate";
        if (!homeComplete &&
            !homeArmed &&
            !homeRunning &&
            HasAuthenticatedSender &&
            HasHardwareAuthority &&
            !CanRunCommissioningActions)
        {
            homeStatus = "Blocked · sender capability unavailable";
            homeState = PrintReadinessStepState.Blocked;
        }

        var printReady =
            sliceComplete &&
            senderComplete &&
            homeComplete &&
            penComplete;
        var printState = printReady && !HasActiveCommissioningAction
            ? PrintReadinessStepState.Current
            : PrintReadinessStepState.Waiting;
        var printStatus = HasActiveCommissioningAction
            ? "Waiting for commissioning action"
            : printReady
            ? "Next · Send and print"
            : "Waiting for steps above";

        PrintReadinessSteps =
        [
            new(
                1,
                "Slice",
                sliceStatus,
                "Slice plate",
                SlicePlateActionCommand,
                sliceState),
            new(
                2,
                "Connect sender",
                senderStatus,
                "Check sender",
                CheckSenderCommand,
                senderState),
            new(
                3,
                "Home + register",
                homeStatus,
                homeRunning
                    ? "Running..."
                    : homeArmed
                        ? "Confirm Home & Register"
                        : "Home & Register",
                HomeAndRegisterCommand,
                homeState),
            new(
                4,
                "Print",
                printStatus,
                "Send & print",
                SendAndPrintCommand,
                printState)
        ];

        PrintReadinessSummary =
            ActiveCommissioningSummary() ??
            (!HasSource
                ? "Load artwork to begin."
                : IsPlanning
                    ? "Slicing the current artwork."
                    : !sliceComplete
                        ? "Next: Slice plate."
                        : !HasAuthenticatedSender
                            ? "Next: connect to the Pi sender."
                            : !HasHardwareAuthority
                                ? "Sender connected, but hardware control is unavailable."
                                : !homeComplete
                                    ? "Next: Home & Register with the bed clear and pen lifted."
                                    : !penComplete
                                        ? "Next: Home & Register to refresh pen-clear evidence."
                                        : "Ready. Choose Send and print.");
    }

    private void RefreshCmykPrintReadiness(DateTimeOffset? observedAt)
    {
        var packageComplete =
            Cmyk.HasResult &&
            !string.IsNullOrWhiteSpace(Cmyk.ManifestPath);
        var senderComplete =
            HasAuthenticatedSender &&
            HasHardwareAuthority;
        var homeComplete =
            HasFreshHomeAndRegistrationEvidence ||
            HasFreshSafeState;
        var penComplete =
            HasFreshPenClearEvidence ||
            HasFreshSafeState;
        var homeArmed =
            _armedCommissioningAction ==
            ControllerCommissioningAction.HomeAndRegister;
        var homeRunning = IsCommissioningActionRunning(
            ControllerCommissioningAction.HomeAndRegister);

        var generateState = packageComplete
            ? PrintReadinessStepState.Complete
            : Cmyk.HasImage || Cmyk.IsBusy
                ? PrintReadinessStepState.Current
                : PrintReadinessStepState.Waiting;
        var generateStatus = packageComplete
            ? "Complete · audited Y → C → M → K package"
            : Cmyk.IsBusy
                ? "Generating four CMYK programs…"
                : Cmyk.HasImage
                    ? "Next · generate audited package"
                    : "Choose a CMYK image to begin";

        var senderState = senderComplete
            ? PrintReadinessStepState.Complete
            : packageComplete
                ? PrintReadinessStepState.Current
                : PrintReadinessStepState.Waiting;
        var senderStatus = senderComplete
            ? "Complete · hardware authority"
            : IsSenderBusy && !HasAuthenticatedSender
                ? "Connecting…"
                : HasAuthenticatedSender
                    ? "Connected · motion locked"
                    : packageComplete
                        ? "Next · authenticate sender"
                        : "Waiting for CMYK package";

        var homeState = homeRunning
            ? PrintReadinessStepState.Running
            : homeArmed
                ? PrintReadinessStepState.Confirming
                : homeComplete
                    ? PrintReadinessStepState.Complete
                    : packageComplete && senderComplete
                        ? PrintReadinessStepState.Current
                        : PrintReadinessStepState.Waiting;
        var homeStatus = homeRunning
            ? "Running · wait for controller acknowledgement"
            : homeArmed
                ? $"Confirm · click again within {(int)CommissioningConfirmationLifetime.TotalSeconds} s"
                : homeComplete
                    ? "Confirmed (pen clear)"
                    : packageComplete && senderComplete
                        ? "Next · bed clear, pen lifted"
                        : !senderComplete
                            ? "Waiting for sender"
                            : "Waiting for CMYK package";
        if (!homeComplete &&
            !homeArmed &&
            !homeRunning &&
            HasAuthenticatedSender &&
            HasHardwareAuthority &&
            !CanRunCommissioningActions)
        {
            homeStatus = "Blocked · sender capability unavailable";
            homeState = PrintReadinessStepState.Blocked;
        }

        var printReady =
            packageComplete &&
            senderComplete &&
            homeComplete &&
            penComplete;
        var printState = printReady && !HasActiveCommissioningAction
            ? PrintReadinessStepState.Current
            : PrintReadinessStepState.Waiting;
        var printStatus = HasActiveCommissioningAction
            ? "Waiting for commissioning action"
            : printReady
                ? "Next · Send & print"
                : "Waiting for steps above";

        PrintReadinessSteps =
        [
            new(
                1,
                "Generate CMYK",
                generateStatus,
                "Generate CMYK",
                SlicePlateActionCommand,
                generateState),
            new(
                2,
                "Connect sender",
                senderStatus,
                "Check sender",
                CheckSenderCommand,
                senderState),
            new(
                3,
                "Home + register",
                homeStatus,
                homeRunning
                    ? "Running..."
                    : homeArmed
                        ? "Confirm Home & Register"
                        : "Home & Register",
                HomeAndRegisterCommand,
                homeState),
            new(
                4,
                "Print",
                printStatus,
                "Send & print",
                SendAndPrintCommand,
                printState)
        ];

        PrintReadinessSummary =
            ActiveCommissioningSummary() ??
            (!Cmyk.HasImage
                ? "Choose a CMYK image to begin."
                : Cmyk.IsBusy
                    ? "Generating the audited CMYK package."
                    : !packageComplete
                        ? "Next: Generate CMYK."
                        : !HasAuthenticatedSender
                            ? "Next: connect to the Pi sender."
                            : !HasHardwareAuthority
                                ? "Sender connected, but hardware control is unavailable."
                                : !homeComplete || !penComplete
                                    ? "Next: Home & Register with the bed clear and pen lifted."
                                    : "Ready. Choose Send to printer or Send & print.");
    }

    private string CommissioningAvailabilityStatus() =>
        CanRunCommissioning
            ? CommissioningReadyStatus
            : HasAuthenticatedSender
                ? CommissioningBlockedStatus
                : CommissioningUnavailableStatus;

    private static bool IsCommissioningAvailabilityStatus(string status) =>
        status is
            CommissioningUnavailableStatus or
            CommissioningBlockedStatus or
            CommissioningReadyStatus;

    private string? ActiveCommissioningSummary()
    {
        var runningAction =
            _runningCommissioningAction ??
            _remoteRunningCommissioningAction;
        if (runningAction is { } running)
        {
            return
                $"Running {CommissioningActionTitle(running)} " +
                $"({CommissioningActionCode(running)}) - waiting for " +
                "controller acknowledgement.";
        }
        if (_armedCommissioningAction is { } armed)
        {
            return
                $"Confirm {CommissioningActionTitle(armed)}: click " +
                $"Confirm {CommissioningActionTitle(armed)} again " +
                $"within {(int)CommissioningConfirmationLifetime.TotalSeconds} seconds.";
        }
        return null;
    }

    private void NotifyPlaybackCommandStates()
    {
        TogglePlaybackCommand.NotifyCanExecuteChanged();
        RestartPlaybackCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(PlaybackButtonLabel));
    }
}
