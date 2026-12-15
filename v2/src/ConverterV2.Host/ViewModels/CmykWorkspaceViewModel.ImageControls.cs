using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ConverterV2.Host.Services;
using ConverterV2.NativePlanning;

namespace ConverterV2.Host.ViewModels;

public sealed partial class CmykWorkspaceViewModel
{
    [ObservableProperty]
    private bool _autoLevels = true;

    [ObservableProperty]
    private string _levelClipPercentText = "1";

    [ObservableProperty]
    private string _saturationPercentText = "100";

    [ObservableProperty]
    private string _contrastPercentText = "100";

    [ObservableProperty]
    private string _brightnessPercentText = "100";

    [ObservableProperty]
    private string _whitePaperThresholdText = "0.98";

    [ObservableProperty]
    private bool _sharpen;

    [ObservableProperty]
    private string _sharpenAmountPercentText = "70";

    [ObservableProperty]
    private string _sharpenRadiusText = "1.5";

    [ObservableProperty]
    private bool _kOnlyShadows;

    [ObservableProperty]
    private string _kOnlyShadowThresholdPercentText = "70";

    [ObservableProperty]
    private string _kOnlyColorTolerancePercentText = "12";

    [ObservableProperty]
    private string _gcrPercentText = "100";

    [ObservableProperty]
    private string _gammaText = "1.0";

    [ObservableProperty]
    private string _cyanWeightPercentText = "100";

    [ObservableProperty]
    private string _magentaWeightPercentText = "100";

    [ObservableProperty]
    private string _yellowWeightPercentText = "100";

    [ObservableProperty]
    private string _blackWeightPercentText = "80";

    [ObservableProperty]
    private string _inkLimitText = "3.2";

    [ObservableProperty]
    private string _iterationsText = "8";

    private bool TryCreateImageSettings(
        out CmykWorkspaceImageSettings? image,
        out string error)
    {
        image = null;
        if (!TryNumber(
                WhitePaperThresholdText,
                out var whitePaperThreshold) ||
            whitePaperThreshold <
                CmykImagePreparer.MinimumWhitePaperThreshold ||
            whitePaperThreshold >
                CmykImagePreparer.MaximumWhitePaperThreshold)
        {
            error =
                $"White threshold must be between {CmykImagePreparer.MinimumWhitePaperThreshold:0.00} and {CmykImagePreparer.MaximumWhitePaperThreshold:0.00}.";
            return false;
        }
        var levelClipPercent = 1.0;
        if (!TryNumber(
                LevelClipPercentText,
                out var parsedLevelClip))
        {
            if (AutoLevels)
            {
                error =
                    "Auto-level clip must be a valid number between 0 and 20 percent.";
                return false;
            }
        }
        else
        {
            levelClipPercent = parsedLevelClip;
        }
        var sharpenAmountPercent = 70.0;
        if (!TryNumber(
                SharpenAmountPercentText,
                out sharpenAmountPercent) ||
            sharpenAmountPercent is < 0.0 or > 200.0)
        {
            if (Sharpen)
            {
                error =
                    "Sharpen amount must be between 10 and 200 percent.";
                return false;
            }
            sharpenAmountPercent = 70.0;
        }
        var sharpenRadiusMm = 1.5;
        if (!TryNumber(
                SharpenRadiusText,
                out sharpenRadiusMm) ||
            sharpenRadiusMm is < 0.2 or > 5.0)
        {
            if (Sharpen)
            {
                error =
                    "Sharpen radius must be between 0.2 and 5.0 mm.";
                return false;
            }
            sharpenRadiusMm = 1.5;
        }
        var kOnlyShadowThresholdPercent = 70.0;
        if (!TryNumber(
                KOnlyShadowThresholdPercentText,
                out kOnlyShadowThresholdPercent) ||
            kOnlyShadowThresholdPercent is < 40.0 or > 95.0)
        {
            if (KOnlyShadows)
            {
                error =
                    "K-only shadow start must be between 40 and 95 percent.";
                return false;
            }
            kOnlyShadowThresholdPercent = 70.0;
        }
        var kOnlyColorTolerancePercent = 12.0;
        if (!TryNumber(
                KOnlyColorTolerancePercentText,
                out kOnlyColorTolerancePercent) ||
            kOnlyColorTolerancePercent is < 2.0 or > 30.0)
        {
            if (KOnlyShadows)
            {
                error =
                    "K-only color tolerance must be between 2 and 30 percent.";
                return false;
            }
            kOnlyColorTolerancePercent = 12.0;
        }
        if (!TryNumber(
                SaturationPercentText,
                out var saturationPercent) ||
            !TryNumber(
                ContrastPercentText,
                out var contrastPercent) ||
            !TryNumber(
                BrightnessPercentText,
                out var brightnessPercent) ||
            !TryNumber(
                GcrPercentText,
                out var gcrPercent) ||
            !TryNumber(GammaText, out var gamma) ||
            !TryNumber(
                CyanWeightPercentText,
                out var cyanWeightPercent) ||
            !TryNumber(
                MagentaWeightPercentText,
                out var magentaWeightPercent) ||
            !TryNumber(
                YellowWeightPercentText,
                out var yellowWeightPercent) ||
            !TryNumber(
                BlackWeightPercentText,
                out var blackWeightPercent) ||
            !TryNumber(
                InkLimitText,
                out var inkLimit) ||
            !int.TryParse(
                IterationsText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var iterations))
        {
            error =
                "Image and separation fields must contain valid numbers; iterations must be a whole number.";
            return false;
        }
        if (AutoLevels &&
            (levelClipPercent is < 0.0 or > 20.0))
        {
            error =
                "Auto-level clip must be between 0 and 20 percent.";
            return false;
        }
        if (saturationPercent is < 0.0 or > 200.0)
        {
            error =
                "Saturation must be between 0 and 200 percent.";
            return false;
        }
        if (contrastPercent is < 25.0 or > 300.0)
        {
            error =
                "Contrast must be between 25 and 300 percent.";
            return false;
        }
        if (brightnessPercent is < 20.0 or > 200.0)
        {
            error =
                "Brightness must be between 20 and 200 percent.";
            return false;
        }
        if (Sharpen &&
            sharpenAmountPercent is < 10.0 or > 200.0)
        {
            error =
                "Sharpen amount must be between 10 and 200 percent.";
            return false;
        }
        if (gcrPercent is < 0.0 or > 100.0)
        {
            error = "GCR must be between 0 and 100 percent.";
            return false;
        }
        if (gamma is < 0.2 or > 3.0)
        {
            error = "Ink gamma must be between 0.2 and 3.0.";
            return false;
        }
        if (cyanWeightPercent is < 0.0 or > 150.0 ||
            magentaWeightPercent is < 0.0 or > 150.0 ||
            yellowWeightPercent is < 0.0 or > 150.0 ||
            blackWeightPercent is < 0.0 or > 150.0)
        {
            error =
                "C/M/Y/K weights must be between 0 and 150 percent.";
            return false;
        }
        if (inkLimit is < 0.5 or > 4.0)
        {
            error =
                "Total ink limit must be between 0.5 and 4.0.";
            return false;
        }
        if (iterations is < 1 or > 32)
        {
            error =
                "Separation iterations must be between 1 and 32.";
            return false;
        }
        var inkProfile = InkProfile;
        try
        {
            CmykInkProfileService.Validate(
                inkProfile);
        }
        catch (InvalidDataException exception)
        {
            error = exception.Message;
            return false;
        }
        image = new CmykWorkspaceImageSettings
        {
            AutoLevels = AutoLevels,
            LevelClipPercent = levelClipPercent,
            Saturation = saturationPercent / 100.0,
            Contrast = contrastPercent / 100.0,
            BrightnessPercent = brightnessPercent,
            WhitePaperThreshold = whitePaperThreshold,
            Sharpen = Sharpen,
            SharpenAmountPercent = sharpenAmountPercent,
            SharpenRadiusMm = sharpenRadiusMm,
            KOnlyShadows = KOnlyShadows,
            KOnlyShadowThresholdPercent =
                kOnlyShadowThresholdPercent,
            KOnlyColorTolerancePercent =
                kOnlyColorTolerancePercent,
            Separation = new CmykWorkspaceSeparationSettings
            {
                Gcr = gcrPercent / 100.0,
                Gamma = gamma,
                CyanWeight = cyanWeightPercent / 100.0,
                MagentaWeight =
                    magentaWeightPercent / 100.0,
                YellowWeight =
                    yellowWeightPercent / 100.0,
                BlackWeight = blackWeightPercent / 100.0,
                InkLimit = inkLimit,
                Iterations = iterations,
                InkProfile = inkProfile
            }
        };
        error = string.Empty;
        return true;
    }

    partial void OnAutoLevelsChanged(bool value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnLevelClipPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnSaturationPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnContrastPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnBrightnessPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnWhitePaperThresholdTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnSharpenChanged(bool value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnSharpenAmountPercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnSharpenRadiusTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnKOnlyShadowsChanged(bool value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnKOnlyShadowThresholdPercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnKOnlyColorTolerancePercentTextChanged(
        string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnGcrPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnGammaTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnCyanWeightPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnMagentaWeightPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnYellowWeightPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnBlackWeightPercentTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnInkLimitTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnIterationsTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);
}
