using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Host.Services;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;

namespace ConverterV2.Host.ViewModels;

public sealed record CmykScreenChoice(
    CmykFixedAngleScreenStyle Style,
    string Label,
    bool RequiresFixedAngle);

public sealed record CmykFitModeChoice(
    PlannerFitMode Mode,
    string Label,
    bool UsesScale);

public sealed record CmykMotionChoice(
    CmykWorkspaceMotionMode Mode,
    string Label);

public sealed record CmykPreviewRequestedEventArgs(
    bool RegenerateGeometry);

public sealed partial class CmykWorkspaceViewModel :
    ObservableObject
{
    public CmykWorkspaceViewModel()
    {
        ScreenChoices =
        [
            new(
                CmykFixedAngleScreenStyle.Rectilinear,
                "Rectilinear fill",
                false),
            new(
                CmykFixedAngleScreenStyle.Lines,
                "Adaptive line screen",
                false),
            new(
                CmykFixedAngleScreenStyle.Crosshatch,
                "Crosshatch",
                false),
            new(
                CmykFixedAngleScreenStyle.Halftone,
                "Halftone dots",
                false),
            new(
                CmykFixedAngleScreenStyle.Gyroid,
                "Gyroid field",
                false),
            new(
                CmykFixedAngleScreenStyle.Contours,
                "Topographic contours",
                false),
            new(
                CmykFixedAngleScreenStyle.Tsp,
                "Single-line TSP",
                false),
            new(
                CmykFixedAngleScreenStyle.WavesEven,
                "Wave - equidistant rows",
                true),
            new(
                CmykFixedAngleScreenStyle.WavesFixed,
                "Wave - fixed baselines",
                true),
            new(
                CmykFixedAngleScreenStyle.WavesFidelity,
                "Wave - fidelity density",
                true),
            new(
                CmykFixedAngleScreenStyle.WavesColor,
                "Wave - equidistant color match",
                true)
        ];
        MotionChoices =
        [
            new(
                CmykWorkspaceMotionMode.FixedAngle,
                "Fixed parked angles")
        ];
        FitModeChoices =
        [
            new(
                PlannerFitMode.Inside,
                "Fit inside page",
                false),
            new(
                PlannerFitMode.Fill,
                "Fill page (center crop)",
                false),
            new(
                PlannerFitMode.Manual,
                "Manual scale",
                true)
        ];
        _selectedScreenChoice =
            ScreenChoices.Single(
                choice =>
                    choice.Style ==
                    CmykFixedAngleScreenStyle.WavesColor);
        _selectedMotionChoice =
            MotionChoices.Single(
                choice =>
                    choice.Mode ==
                    CmykWorkspaceMotionMode.FixedAngle);
        _selectedFitModeChoice = FitModeChoices[0];
        RowLockedCompensation = true;
    }

    public event EventHandler? ChooseImageRequested;

    public event EventHandler? GenerateRequested;

    public event EventHandler? CancelExportRequested;

    public event EventHandler? CancelPreviewRequested;

    public event EventHandler? OpenOutputFolderRequested;

    public event EventHandler<CmykPreviewRequestedEventArgs>?
        PreviewRequested;

    public IReadOnlyList<CmykScreenChoice> ScreenChoices { get; }

    public IReadOnlyList<CmykMotionChoice> MotionChoices { get; }

    public IReadOnlyList<CmykFitModeChoice> FitModeChoices { get; }

    [ObservableProperty]
    private CmykScreenChoice _selectedScreenChoice;

    [ObservableProperty]
    private CmykMotionChoice _selectedMotionChoice;

    [ObservableProperty]
    private CmykFitModeChoice _selectedFitModeChoice;

    [ObservableProperty]
    private string _imageName = "No image selected";

    [ObservableProperty]
    private string _imagePath = string.Empty;

    [ObservableProperty]
    private bool _hasImage;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isCancellingExport;

    [ObservableProperty]
    private double _exportProgress;

    [ObservableProperty]
    private string _statusText =
        "Choose an image, review the native screen settings, then publish four G-code programs.";

    [ObservableProperty]
    private string _resultSummary = string.Empty;

    [ObservableProperty]
    private string _manifestPath = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<string> _generatedFiles = [];

    [ObservableProperty]
    private bool _hasResult;

    [ObservableProperty]
    private string _previewStatus =
        "Choose an image to build the four-ink screen preview.";

    [ObservableProperty]
    private bool _isPreviewing;

    [ObservableProperty]
    private bool _hasScreenedPreview;

    [ObservableProperty]
    private bool _showSourceImage;

    [ObservableProperty]
    private bool _inkSimulationEnabled = true;

    [ObservableProperty]
    private bool _showPenMotion;

    [ObservableProperty]
    private bool _showCyan = true;

    [ObservableProperty]
    private bool _showMagenta = true;

    [ObservableProperty]
    private bool _showYellow = true;

    [ObservableProperty]
    private bool _showBlack = true;

    [ObservableProperty]
    private string _pageWidthText = "200";

    [ObservableProperty]
    private string _pageHeightText = "200";

    [ObservableProperty]
    private string _marginText = "6";

    [ObservableProperty]
    private string _screenSpacingText = "4.0";

    [ObservableProperty]
    private string _penWidthText = "0.95";

    [ObservableProperty]
    private string _resolutionText = "700";

    [ObservableProperty]
    private string _seedText = "0";

    [ObservableProperty]
    private string _artworkScalePercentText = "100";

    [ObservableProperty]
    private string _placementOffsetXText = "0";

    [ObservableProperty]
    private string _placementOffsetYText = "0";

    [ObservableProperty]
    private bool _rowLockedCompensation;

    [ObservableProperty]
    private bool _registrationMarksEnabled;

    [ObservableProperty]
    private string _crosshatchLevelsText = "4";

    [ObservableProperty]
    private string _dotScaleText = "1.0";

    [ObservableProperty]
    private bool _solidDots = true;

    [ObservableProperty]
    private string _overdrawText = "1";

    [ObservableProperty]
    private string _maximumMarksText = "5000";

    [ObservableProperty]
    private string _pathToleranceText = "0.05";

    [ObservableProperty]
    private string _fieldMaximumCellsText = "60000";

    [ObservableProperty]
    private string _waveFrequencyVariationPercentText = "18";

    [ObservableProperty]
    private string _wavePeriodPitchesText = "2.0";

    [ObservableProperty]
    private string _wavePeriodVariationPercentText = "35";

    [ObservableProperty]
    private string _waveDepthIntensityPercentText = "100";

    [ObservableProperty]
    private string _fidelityDensityGainPercentText = "100";

    public bool IsMotionModeEnabled => false;

    public bool CanSelectRowLocked =>
        IsWaveStyleSelected;

    public bool IsArtworkScaleEnabled =>
        SelectedFitModeChoice.UsesScale;

    public string FitModeHint =>
        SelectedFitModeChoice.Mode switch
        {
            PlannerFitMode.Fill =>
                "Fill page crops the image centrally to cover the page margins. Placement offsets still apply.",
            PlannerFitMode.Manual =>
                "Manual scale enlarges the fitted image past its page box. Screen pitch stays in paper millimetres and does not grow with the artwork. Ink clips at the safe edge inside the green drawable circle; pen offsets remain separate.",
            _ =>
                "Fit inside page keeps the full image inside the margins at aspect ratio. Placement offsets still apply."
        };

    public bool ShowImagePreview =>
        !HasScreenedPreview || ShowSourceImage;

    public bool ShowScreenedGpuPreview =>
        HasScreenedPreview && !ShowSourceImage;

    public bool IsCrosshatchSelected =>
        SelectedScreenChoice.Style ==
        CmykFixedAngleScreenStyle.Crosshatch;

    public bool IsDotStyleSelected =>
        SelectedScreenChoice.Style is
            CmykFixedAngleScreenStyle.Halftone or
            CmykFixedAngleScreenStyle.Tsp;

    public bool IsHalftoneSelected =>
        SelectedScreenChoice.Style ==
        CmykFixedAngleScreenStyle.Halftone;

    public bool IsOverdrawStyleSelected =>
        SelectedScreenChoice.Style is
            CmykFixedAngleScreenStyle.Halftone or
            CmykFixedAngleScreenStyle.Tsp;

    public bool IsWaveStyleSelected =>
        SelectedScreenChoice.RequiresFixedAngle;

    public bool IsFidelityWaveSelected =>
        SelectedScreenChoice.Style is
            CmykFixedAngleScreenStyle.WavesFidelity or
            CmykFixedAngleScreenStyle.WavesColor;

    public bool IsFieldStyleSelected =>
        SelectedScreenChoice.Style is
            CmykFixedAngleScreenStyle.Gyroid or
            CmykFixedAngleScreenStyle.Contours;

    public bool HasAdvancedScreenControls =>
        SelectedScreenChoice.Style is not
            (CmykFixedAngleScreenStyle.Rectilinear or
             CmykFixedAngleScreenStyle.Lines);

    public string MotionHint
        => "Every CMYK program starts at X0 Y0 A0, tilts once in place to C45 / M67.5 / Y22.5 / K0, then moves only X/Y. Machine Y carries wave travel and X carries sinusoid amplitude. Wave styles use row-locked compensation so P100 keeps ownership of centering.";

    public bool CanChooseImage => !IsBusy;

    public bool CanGenerate => HasImage && !IsBusy;

    public bool CanPreview => HasImage && !IsBusy;

    public bool CanCancelPreview => IsPreviewing;

    public bool CanCancelExport =>
        IsBusy && !IsCancellingExport;

    public string CancelExportLabel =>
        IsCancellingExport
            ? "Cancelling..."
            : "Cancel export";

    public bool CanOpenOutputFolder => HasResult && !IsBusy;

    public void SetImage(
        string path,
        CmykWorkspacePreset? imageDefaults = null,
        string? imageDefaultsDiagnostic = null)
    {
        var fullPath = Path.GetFullPath(path);
        CmykWorkspacePreset? appliedDefaults = null;
        string? defaultsFailure = null;
        if (imageDefaults is not null)
        {
            if (TryApplyPresetSettings(
                    imageDefaults,
                    out var presetError))
            {
                appliedDefaults = imageDefaults;
            }
            else
            {
                defaultsFailure =
                    $"Saved defaults for this image are unavailable: {presetError}";
            }
        }

        ImagePath = fullPath;
        ImageName = Path.GetFileName(ImagePath);
        HasImage = true;
        HasScreenedPreview = false;
        IsPreviewing = true;
        PreviewStatus = "Building four-ink screen preview...";
        ClearResult(
            appliedDefaults is not null
                ? $"Applied saved defaults '{appliedDefaults.Name}' for {ImageName}. Review the settings, then generate the CMYK set."
                : imageDefaultsDiagnostic ??
                  defaultsFailure ??
                  "Image selected. Review the page and screen settings, then generate the CMYK set.");
        RequestPreview(regenerateGeometry: true);
    }

    public void SetPreviewReady(string summary)
    {
        IsPreviewing = false;
        HasScreenedPreview = true;
        PreviewStatus = summary;
        NotifyPreviewMode();
    }

    public void SetPreviewFailure(string message)
    {
        IsPreviewing = false;
        HasScreenedPreview = false;
        PreviewStatus = message;
        NotifyPreviewMode();
    }

    public void SetPreviewGenerating()
    {
        IsPreviewing = true;
        PreviewStatus = "Building four-ink screen preview...";
    }

    public void SetGenerating(string message)
    {
        IsCancellingExport = false;
        IsBusy = true;
        ExportProgress = 0.0;
        HasResult = false;
        ResultSummary = message;
        StatusText = "Starting CMYK export...";
        GeneratedFiles = [];
        ManifestPath = string.Empty;
    }

    public void SetExportProgress(
        CmykWorkspaceExportProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            progress.Stage);
        if (!IsBusy)
        {
            return;
        }
        ExportProgress = Math.Clamp(
            progress.Fraction,
            0.0,
            1.0);
        if (!IsCancellingExport)
        {
            StatusText = progress.Stage;
        }
    }

    public void SetResult(
        CmykWorkspaceExportResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        IsBusy = false;
        IsCancellingExport = false;
        ExportProgress = 1.0;
        HasResult = true;
        StatusText =
            $"{result.ProgramCount} programs published and audited.";
        var motion =
            result.MotionMode ==
            CmykWorkspaceMotionMode.SharedRotatingA
                ? "Shared rotating A"
                : "Fixed parked angles";
        ResultSummary =
            $"{motion} | {result.TotalMarks:N0} marks | " +
            $"{result.TotalPoints:N0} points | " +
            $"{result.AScheduleIdentity}";
        ManifestPath = result.ManifestPath;
        GeneratedFiles = result.ProgramPaths;
    }

    public void SetFailure(string message)
    {
        IsBusy = false;
        IsCancellingExport = false;
        ExportProgress = 0.0;
        HasResult = false;
        StatusText = "CMYK generation failed.";
        ResultSummary = message;
        GeneratedFiles = [];
        ManifestPath = string.Empty;
    }

    public void SetCancelled(string message)
    {
        IsBusy = false;
        IsCancellingExport = false;
        ExportProgress = 0.0;
        HasResult = false;
        StatusText = "CMYK generation cancelled.";
        ResultSummary = message;
        GeneratedFiles = [];
        ManifestPath = string.Empty;
    }

    public bool TryCreateSettings(
        out CmykWorkspaceSettings? settings,
        out string error)
    {
        return TryCreateSettingsCore(
            requireImage: true,
            out settings,
            out error);
    }

    private bool TryCreateSettingsCore(
        bool requireImage,
        out CmykWorkspaceSettings? settings,
        out string error)
    {
        settings = null;
        if (requireImage &&
            (!HasImage ||
             string.IsNullOrWhiteSpace(ImagePath)))
        {
            error = "Choose a source image first.";
            return false;
        }
        if (!TryCreateImageSettings(
                out var image,
                out error) ||
            image is null)
        {
            return false;
        }
        if (!TryCreateRegistrationSettings(
                out var registration,
                out error) ||
            registration is null)
        {
            return false;
        }
        if (!TryNumber(
                PageWidthText,
                out var pageWidth) ||
            !TryNumber(
                PageHeightText,
                out var pageHeight) ||
            !TryNumber(
                MarginText,
                out var margin) ||
            !TryNumber(
                ScreenSpacingText,
                out var spacing) ||
            !TryNumber(
                PenWidthText,
                out var penWidth) ||
            !TryNumber(
                DotScaleText,
                out var dotScale) ||
            !TryNumber(
                PathToleranceText,
                out var pathTolerance) ||
            !TryNumber(
                WaveFrequencyVariationPercentText,
                out var frequencyPercent) ||
            !TryNumber(
                WavePeriodPitchesText,
                out var periodPitches) ||
            !TryNumber(
                WavePeriodVariationPercentText,
                out var periodVariationPercent) ||
            !TryNumber(
                WaveDepthIntensityPercentText,
                out var depthPercent) ||
            !TryNumber(
                FidelityDensityGainPercentText,
                out var densityGainPercent) ||
            !int.TryParse(
                ResolutionText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var resolution) ||
            !int.TryParse(
                CrosshatchLevelsText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var crosshatchLevels) ||
            !int.TryParse(
                OverdrawText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var overdraw) ||
            !int.TryParse(
                MaximumMarksText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var maximumMarks) ||
            !int.TryParse(
                FieldMaximumCellsText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var fieldCells) ||
            !long.TryParse(
                SeedText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var seed))
        {
            error =
                "Numeric fields must contain valid numbers; resolution, levels, overdraw, mark cap, field cells, and seed must be whole numbers.";
            return false;
        }
        var artworkScalePercent = 100.0;
        if ((IsArtworkScaleEnabled &&
             !TryNumber(
                 ArtworkScalePercentText,
                 out artworkScalePercent)) ||
            !TryNumber(
                PlacementOffsetXText,
                out var placementOffsetX) ||
            !TryNumber(
                PlacementOffsetYText,
                out var placementOffsetY))
        {
            error =
                "Artwork scale and placement offsets must be valid numbers.";
            return false;
        }
        if (pageWidth < 20.0 ||
            pageHeight < 20.0 ||
            margin < 0.0 ||
            (margin * 2.0) >= Math.Min(pageWidth, pageHeight))
        {
            error =
                "Page dimensions must be at least 20 mm and the margin must fit inside both edges.";
            return false;
        }
        if (spacing < 0.2 || spacing > 20.0)
        {
            error = "Screen spacing must be between 0.2 and 20.0 mm.";
            return false;
        }
        if (penWidth <= 0.0 || penWidth > 6.0)
        {
            error = "Pen width must be greater than zero and no more than 6.0 mm.";
            return false;
        }
        if (resolution is < 16 or > 4096)
        {
            error = "Resolution must be between 16 and 4096 pixels.";
            return false;
        }
        if (crosshatchLevels is < 2 or > 16)
        {
            error = "Crosshatch levels must be between 2 and 16.";
            return false;
        }
        if (dotScale <= 0.0 || dotScale > 2.0)
        {
            error =
                "Dot or Wave scale must be greater than zero and no more than 2.0.";
            return false;
        }
        if (overdraw is < 1 or > 3)
        {
            error = "Overdraw must be between one and three passes.";
            return false;
        }
        if (maximumMarks is < 16 or > 60_000)
        {
            error = "Maximum marks must be between 16 and 60,000.";
            return false;
        }
        if (pathTolerance is < 0.005 or > 5.0)
        {
            error = "Path tolerance must be between 0.005 and 5.0 mm.";
            return false;
        }
        if (fieldCells is < 4 or > 2_000_000)
        {
            error = "Field cells must be between 4 and 2,000,000.";
            return false;
        }
        if (frequencyPercent is < 0.0 or > 45.0)
        {
            error = "Wave frequency variation must be between 0 and 45 percent.";
            return false;
        }
        if (periodPitches is < 0.5 or > 12.0)
        {
            error = "Wave period must be between 0.5 and 12.0 pitches.";
            return false;
        }
        if (periodVariationPercent is < 0.0 or > 150.0)
        {
            error = "Wave period variation must be between 0 and 150 percent.";
            return false;
        }
        if (depthPercent is < 0.0 or > 300.0)
        {
            error = "Wave depth intensity must be between 0 and 300 percent.";
            return false;
        }
        if (densityGainPercent is < 25.0 or > 300.0)
        {
            error = "Fidelity density gain must be between 25 and 300 percent.";
            return false;
        }
        try
        {
            CmykArtworkPlacement.Validate(
                SelectedFitModeChoice.Mode,
                artworkScalePercent / 100.0,
                placementOffsetX,
                placementOffsetY);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            error = exception.Message;
            return false;
        }
        var motionMode =
            CmykWorkspaceMotionMode.FixedAngle;
        settings = new CmykWorkspaceSettings(
            motionMode,
            SelectedScreenChoice.Style,
            pageWidth,
            pageHeight,
            margin,
            spacing,
            penWidth,
            resolution,
            seed,
            IsWaveStyleSelected &&
                RowLockedCompensation,
            crosshatchLevels,
            dotScale,
            SolidDots,
            overdraw,
            maximumMarks,
            pathTolerance,
            fieldCells,
            frequencyPercent / 100.0,
            periodPitches,
            periodVariationPercent / 100.0,
            depthPercent / 100.0,
            densityGainPercent / 100.0)
        {
            Image = image,
            Registration = registration,
            RegistrationMarksEnabled = RegistrationMarksEnabled,
            ArtworkFitMode = SelectedFitModeChoice.Mode,
            ArtworkScalePercent = artworkScalePercent,
            PlacementOffsetXmm = placementOffsetX,
            PlacementOffsetYmm = placementOffsetY
        };
        error = string.Empty;
        return true;
    }

    public bool TryCreateRequest(
        string baseOutputPath,
        out CmykWorkspaceExportRequest? request,
        out string error)
    {
        request = null;
        if (string.IsNullOrWhiteSpace(baseOutputPath))
        {
            error = "Choose an output file.";
            return false;
        }
        if (!TryCreateSettings(
                out var settings,
                out error) ||
            settings is null)
        {
            return false;
        }
        request = new CmykWorkspaceExportRequest(
            ImagePath,
            baseOutputPath,
            settings);
        return true;
    }

    partial void OnSelectedScreenChoiceChanged(
        CmykScreenChoice value)
    {
        if (SelectedMotionChoice.Mode !=
            CmykWorkspaceMotionMode.FixedAngle)
        {
            SelectedMotionChoice =
                MotionChoices.Single(
                    choice =>
                        choice.Mode ==
                        CmykWorkspaceMotionMode.FixedAngle);
        }
        RowLockedCompensation =
            value.RequiresFixedAngle;
        NotifyMotionState();
        NotifyAdvancedControlState();
        RequestPreview(regenerateGeometry: true);
    }

    partial void OnSelectedMotionChoiceChanged(
        CmykMotionChoice value)
    {
        if (value.Mode !=
            CmykWorkspaceMotionMode.FixedAngle)
        {
            SelectedMotionChoice =
                MotionChoices.Single(
                    choice =>
                        choice.Mode ==
                        CmykWorkspaceMotionMode.FixedAngle);
            return;
        }
        if (!CanSelectRowLocked)
        {
            RowLockedCompensation = false;
        }
        NotifyMotionState();
        RequestPreview(regenerateGeometry: true);
    }

    partial void OnSelectedFitModeChoiceChanged(
        CmykFitModeChoice value)
    {
        OnPropertyChanged(nameof(IsArtworkScaleEnabled));
        OnPropertyChanged(nameof(FitModeHint));
        RequestPreview(regenerateGeometry: true);
    }

    partial void OnIsBusyChanged(bool value)
    {
        NotifyCommandStates();
    }

    partial void OnIsCancellingExportChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCancelExport));
        OnPropertyChanged(nameof(CancelExportLabel));
        CancelExportCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsPreviewingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCancelPreview));
        CancelPreviewCommand.NotifyCanExecuteChanged();
    }

    partial void OnHasImageChanged(bool value)
    {
        NotifyCommandStates();
    }

    partial void OnHasResultChanged(bool value)
    {
        NotifyCommandStates();
    }

    partial void OnHasScreenedPreviewChanged(bool value)
    {
        NotifyPreviewMode();
    }

    partial void OnShowSourceImageChanged(bool value)
    {
        NotifyPreviewMode();
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnInkSimulationEnabledChanged(bool value)
    {
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnShowPenMotionChanged(bool value)
    {
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnShowCyanChanged(bool value)
    {
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnShowMagentaChanged(bool value)
    {
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnShowYellowChanged(bool value)
    {
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnShowBlackChanged(bool value)
    {
        RequestPreview(regenerateGeometry: false);
    }

    partial void OnRowLockedCompensationChanged(bool value)
    {
        if (value && !IsWaveStyleSelected)
        {
            RowLockedCompensation = false;
        }
    }

    partial void OnRegistrationMarksEnabledChanged(bool value)
    {
        RequestPreview(regenerateGeometry: true);
    }

    partial void OnPageWidthTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnPageHeightTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnMarginTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnScreenSpacingTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnPenWidthTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnResolutionTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnSeedTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnArtworkScalePercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnPlacementOffsetXTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnPlacementOffsetYTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnCrosshatchLevelsTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnDotScaleTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnSolidDotsChanged(bool value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnOverdrawTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnMaximumMarksTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnPathToleranceTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnFieldMaximumCellsTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnWaveFrequencyVariationPercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnWavePeriodPitchesTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnWavePeriodVariationPercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnWaveDepthIntensityPercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnFidelityDensityGainPercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    [RelayCommand(CanExecute = nameof(CanChooseImage))]
    private void ChooseImage()
    {
        ChooseImageRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private void Generate()
    {
        GenerateRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanPreview))]
    private void Preview()
    {
        if (!CanPreview)
        {
            return;
        }
        IsPreviewing = true;
        PreviewStatus = "Building four-ink screen preview...";
        PreviewRequested?.Invoke(
            this,
            new CmykPreviewRequestedEventArgs(
                RegenerateGeometry: true));
    }

    [RelayCommand(CanExecute = nameof(CanCancelPreview))]
    private void CancelPreview()
    {
        if (!CanCancelPreview)
        {
            return;
        }
        IsPreviewing = false;
        PreviewStatus = "Preview cancelled.";
        CancelPreviewRequested?.Invoke(
            this,
            EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanCancelExport))]
    private void CancelExport()
    {
        if (!CanCancelExport)
        {
            return;
        }
        IsCancellingExport = true;
        StatusText = "Cancelling CMYK export...";
        ResultSummary =
            "Stopping at the next safe cancellation checkpoint. Existing output files remain unchanged.";
        CancelExportRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanOpenOutputFolder))]
    private void OpenOutputFolder()
    {
        OpenOutputFolderRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ClearResult(string status)
    {
        HasResult = false;
        ResultSummary = string.Empty;
        GeneratedFiles = [];
        ManifestPath = string.Empty;
        StatusText = status;
    }

    private void RequestPreview(bool regenerateGeometry)
    {
        if (HasImage && !_suppressPreview)
        {
            if (regenerateGeometry)
            {
                IsPreviewing = true;
                PreviewStatus = "Building four-ink screen preview...";
            }
            PreviewRequested?.Invoke(
                this,
                new CmykPreviewRequestedEventArgs(
                    regenerateGeometry));
        }
    }

    private void NotifyMotionState()
    {
        OnPropertyChanged(nameof(IsMotionModeEnabled));
        OnPropertyChanged(nameof(CanSelectRowLocked));
        OnPropertyChanged(nameof(MotionHint));
    }

    private void NotifyAdvancedControlState()
    {
        OnPropertyChanged(nameof(IsCrosshatchSelected));
        OnPropertyChanged(nameof(IsDotStyleSelected));
        OnPropertyChanged(nameof(IsHalftoneSelected));
        OnPropertyChanged(nameof(IsOverdrawStyleSelected));
        OnPropertyChanged(nameof(IsWaveStyleSelected));
        OnPropertyChanged(nameof(IsFidelityWaveSelected));
        OnPropertyChanged(nameof(IsFieldStyleSelected));
        OnPropertyChanged(nameof(HasAdvancedScreenControls));
    }

    private void NotifyPreviewMode()
    {
        OnPropertyChanged(nameof(ShowImagePreview));
        OnPropertyChanged(nameof(ShowScreenedGpuPreview));
    }

    private void NotifyCommandStates()
    {
        OnPropertyChanged(nameof(CanChooseImage));
        OnPropertyChanged(nameof(CanGenerate));
        OnPropertyChanged(nameof(CanPreview));
        OnPropertyChanged(nameof(CanCancelPreview));
        OnPropertyChanged(nameof(CanCancelExport));
        OnPropertyChanged(nameof(CanOpenOutputFolder));
        OnPropertyChanged(nameof(CanSavePreset));
        OnPropertyChanged(nameof(CanLoadPreset));
        OnPropertyChanged(nameof(CanSaveImageDefaults));
        OnPropertyChanged(nameof(CanImportMeasuredOffsets));
        OnPropertyChanged(nameof(CanLoadInkProfile));
        OnPropertyChanged(nameof(CanClearInkProfile));
        ChooseImageCommand.NotifyCanExecuteChanged();
        GenerateCommand.NotifyCanExecuteChanged();
        PreviewCommand.NotifyCanExecuteChanged();
        CancelPreviewCommand.NotifyCanExecuteChanged();
        CancelExportCommand.NotifyCanExecuteChanged();
        OpenOutputFolderCommand.NotifyCanExecuteChanged();
        SavePresetCommand.NotifyCanExecuteChanged();
        LoadPresetCommand.NotifyCanExecuteChanged();
        SaveImageDefaultsCommand.NotifyCanExecuteChanged();
        ImportMeasuredOffsetsCommand.NotifyCanExecuteChanged();
        LoadInkProfileCommand.NotifyCanExecuteChanged();
        ClearInkProfileCommand.NotifyCanExecuteChanged();
    }

    private static bool TryNumber(
        string text,
        out double value)
    {
        if (!double.TryParse(
                text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value) ||
            !double.IsFinite(value))
        {
            value = 0.0;
            return false;
        }
        return true;
    }
}
