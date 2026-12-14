using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Host.Services;
using ConverterV2.NativePlanning;

namespace ConverterV2.Host.ViewModels;

public sealed record CmykScreenChoice(
    CmykFixedAngleScreenStyle Style,
    string Label,
    bool RequiresFixedAngle);

public sealed record CmykMotionChoice(
    CmykWorkspaceMotionMode Mode,
    string Label);

public sealed partial class CmykWorkspaceViewModel :
    ObservableObject
{
    private bool _motionForcedByWave;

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
                CmykFixedAngleScreenStyle.Stipple,
                "Stipple dots",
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
                true)
        ];
        MotionChoices =
        [
            new(
                CmykWorkspaceMotionMode.SharedRotatingA,
                "Shared rotating A"),
            new(
                CmykWorkspaceMotionMode.FixedAngle,
                "Fixed parked angles")
        ];
        _selectedScreenChoice = ScreenChoices[0];
        _selectedMotionChoice = MotionChoices[0];
    }

    public event EventHandler? ChooseImageRequested;

    public event EventHandler? GenerateRequested;

    public event EventHandler? OpenOutputFolderRequested;

    public IReadOnlyList<CmykScreenChoice> ScreenChoices { get; }

    public IReadOnlyList<CmykMotionChoice> MotionChoices { get; }

    [ObservableProperty]
    private CmykScreenChoice _selectedScreenChoice;

    [ObservableProperty]
    private CmykMotionChoice _selectedMotionChoice;

    [ObservableProperty]
    private string _imageName = "No image selected";

    [ObservableProperty]
    private string _imagePath = string.Empty;

    [ObservableProperty]
    private bool _hasImage;

    [ObservableProperty]
    private bool _isBusy;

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
    private string _pageWidthText = "200";

    [ObservableProperty]
    private string _pageHeightText = "200";

    [ObservableProperty]
    private string _marginText = "6";

    [ObservableProperty]
    private string _screenSpacingText = "3.0";

    [ObservableProperty]
    private string _penWidthText = "0.8";

    [ObservableProperty]
    private string _resolutionText = "700";

    [ObservableProperty]
    private string _seedText = "0";

    [ObservableProperty]
    private bool _rowLockedCompensation;

    public bool IsMotionModeEnabled =>
        !SelectedScreenChoice.RequiresFixedAngle;

    public bool CanSelectRowLocked =>
        IsMotionModeEnabled &&
        SelectedMotionChoice.Mode ==
        CmykWorkspaceMotionMode.SharedRotatingA;

    public string MotionHint
    {
        get
        {
            if (!IsMotionModeEnabled)
            {
                return "Production Wave screens use fixed parked bed angles: C45 / M67.5 / Y22.5 / K0 degrees.";
            }

            return SelectedMotionChoice.Mode ==
                   CmykWorkspaceMotionMode.SharedRotatingA
                ? "One theta(paper X) trajectory is shared by all four inks before each channel applies its screen angle and compensation."
                : "Each ink uses one parked bed angle and X/Y-only drawing. Use this for fixed-angle comparisons or fixed screen layouts.";
        }
    }

    public bool CanChooseImage => !IsBusy;

    public bool CanGenerate => HasImage && !IsBusy;

    public bool CanOpenOutputFolder => HasResult && !IsBusy;

    public void SetImage(string path)
    {
        ImagePath = Path.GetFullPath(path);
        ImageName = Path.GetFileName(ImagePath);
        HasImage = true;
        ClearResult(
            "Image selected. Review the page and screen settings, then generate the CMYK set.");
    }

    public void SetGenerating(string message)
    {
        IsBusy = true;
        HasResult = false;
        ResultSummary = message;
        StatusText = message;
        GeneratedFiles = [];
        ManifestPath = string.Empty;
    }

    public void SetResult(
        CmykWorkspaceExportResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        IsBusy = false;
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
        HasResult = false;
        StatusText = "CMYK generation failed.";
        ResultSummary = message;
        GeneratedFiles = [];
        ManifestPath = string.Empty;
    }

    public bool TryCreateRequest(
        string baseOutputPath,
        out CmykWorkspaceExportRequest? request,
        out string error)
    {
        request = null;
        if (!HasImage ||
            string.IsNullOrWhiteSpace(ImagePath))
        {
            error = "Choose a source image first.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(baseOutputPath))
        {
            error = "Choose an output file.";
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
            !int.TryParse(
                ResolutionText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var resolution) ||
            !long.TryParse(
                SeedText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var seed))
        {
            error = "Resolution and seed must be whole numbers; other numeric fields must be valid numbers.";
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
        var motionMode =
            !IsMotionModeEnabled
                ? CmykWorkspaceMotionMode.FixedAngle
                : SelectedMotionChoice.Mode;
        request = new CmykWorkspaceExportRequest(
            ImagePath,
            baseOutputPath,
            motionMode,
            SelectedScreenChoice.Style,
            pageWidth,
            pageHeight,
            margin,
            spacing,
            penWidth,
            resolution,
            seed,
            motionMode ==
                CmykWorkspaceMotionMode.SharedRotatingA &&
            RowLockedCompensation);
        error = string.Empty;
        return true;
    }

    partial void OnSelectedScreenChoiceChanged(
        CmykScreenChoice value)
    {
        if (value.RequiresFixedAngle)
        {
            if (SelectedMotionChoice.Mode !=
                CmykWorkspaceMotionMode.FixedAngle)
            {
                _motionForcedByWave = true;
                SelectedMotionChoice =
                    MotionChoices.Single(
                        choice =>
                            choice.Mode ==
                            CmykWorkspaceMotionMode.FixedAngle);
            }
            RowLockedCompensation = false;
        }
        else if (_motionForcedByWave)
        {
            _motionForcedByWave = false;
            SelectedMotionChoice =
                MotionChoices.Single(
                    choice =>
                        choice.Mode ==
                        CmykWorkspaceMotionMode.SharedRotatingA);
        }
        NotifyMotionState();
    }

    partial void OnSelectedMotionChoiceChanged(
        CmykMotionChoice value)
    {
        if (!CanSelectRowLocked)
        {
            RowLockedCompensation = false;
        }
        NotifyMotionState();
    }

    partial void OnIsBusyChanged(bool value)
    {
        NotifyCommandStates();
    }

    partial void OnHasImageChanged(bool value)
    {
        NotifyCommandStates();
    }

    partial void OnHasResultChanged(bool value)
    {
        NotifyCommandStates();
    }

    partial void OnRowLockedCompensationChanged(bool value)
    {
        if (value && !CanSelectRowLocked)
        {
            RowLockedCompensation = false;
        }
    }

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

    private void NotifyMotionState()
    {
        OnPropertyChanged(nameof(IsMotionModeEnabled));
        OnPropertyChanged(nameof(CanSelectRowLocked));
        OnPropertyChanged(nameof(MotionHint));
    }

    private void NotifyCommandStates()
    {
        OnPropertyChanged(nameof(CanChooseImage));
        OnPropertyChanged(nameof(CanGenerate));
        OnPropertyChanged(nameof(CanOpenOutputFolder));
        ChooseImageCommand.NotifyCanExecuteChanged();
        GenerateCommand.NotifyCanExecuteChanged();
        OpenOutputFolderCommand.NotifyCanExecuteChanged();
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
