using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Host.Services;

namespace ConverterV2.Host.ViewModels;

public sealed partial class CmykWorkspaceViewModel
{
    private bool _suppressPreview;

    public event EventHandler? SavePresetRequested;

    public event EventHandler? LoadPresetRequested;

    public event EventHandler? SaveImageDefaultsRequested;

    public bool CanSavePreset => !IsBusy;

    public bool CanLoadPreset => !IsBusy;

    public bool CanSaveImageDefaults => HasImage && !IsBusy;

    public bool TryCreatePresetSettings(
        out CmykWorkspaceSettings? settings,
        out string error)
    {
        return TryCreateSettingsCore(
            requireImage: false,
            out settings,
            out error);
    }

    public bool TryApplyPreset(
        CmykWorkspacePreset preset,
        out string error)
    {
        if (!TryApplyPresetSettings(preset, out error))
        {
            return false;
        }
        ClearResult(
            $"Loaded CMYK preset '{preset.Name}'. Review the settings, then generate the set.");
        RequestPreview(regenerateGeometry: true);
        return true;
    }

    private bool TryApplyPresetSettings(
        CmykWorkspacePreset preset,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(preset);
        try
        {
            CmykWorkspacePresetService.Validate(preset);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidDataException)
        {
            error = exception.Message;
            return false;
        }
        var settings = preset.Settings;
        var screen = ScreenChoices.SingleOrDefault(
            choice =>
                choice.Style == settings.ScreenStyle);
        var motion =
            MotionChoices.Single(
                choice =>
                    choice.Mode ==
                    CmykWorkspaceMotionMode.FixedAngle);
        var fitMode =
            FitModeChoices.SingleOrDefault(
                choice =>
                    choice.Mode ==
                    settings.ArtworkFitMode);
        if (screen is null ||
            fitMode is null)
        {
            error =
                "The preset uses a screen, motion, or fit mode unavailable in this workspace.";
            return false;
        }

        _suppressPreview = true;
        try
        {
            SelectedScreenChoice = screen;
            SelectedMotionChoice = motion;
            SelectedFitModeChoice = fitMode;
            RowLockedCompensation =
                screen.RequiresFixedAngle;
            RegistrationMarksEnabled =
                settings.RegistrationMarksEnabled;
            PageWidthText = Number(settings.PageWidthMm);
            PageHeightText = Number(settings.PageHeightMm);
            MarginText = Number(settings.MarginMm);
            ScreenSpacingText = Number(settings.ScreenSpacingMm);
            PenWidthText = Number(settings.PenDiameterMm);
            ResolutionText = Integer(settings.ResolutionPixels);
            SeedText = Integer(settings.Seed);
            ArtworkScalePercentText =
                Number(settings.ArtworkScalePercent);
            PlacementOffsetXText =
                Number(settings.PlacementOffsetXmm);
            PlacementOffsetYText =
                Number(settings.PlacementOffsetYmm);
            CrosshatchLevelsText =
                Integer(settings.CrosshatchLevels);
            DotScaleText = Number(settings.DotScale);
            SolidDots = settings.SolidDots;
            OverdrawText = Integer(settings.Overdraw);
            MaximumMarksText = Integer(settings.MaximumMarks);
            PathToleranceText =
                Number(settings.PathToleranceMm);
            FieldMaximumCellsText =
                Integer(settings.FieldMaximumCells);
            WaveFrequencyVariationPercentText =
                Number(settings.WaveFrequencyVariation * 100.0);
            WavePeriodPitchesText =
                Number(settings.WavePeriodPitches);
            WavePeriodVariationPercentText =
                Number(settings.WavePeriodVariation * 100.0);
            WaveDepthIntensityPercentText =
                Number(settings.WaveDepthIntensity * 100.0);
            FidelityDensityGainPercentText =
                Number(settings.FidelityDensityGain * 100.0);

            var image = settings.Image;
            var separation = image.Separation;
            AutoLevels = image.AutoLevels;
            LevelClipPercentText =
                Number(image.LevelClipPercent);
            SaturationPercentText =
                Number(image.Saturation * 100.0);
            ContrastPercentText =
                Number(image.Contrast * 100.0);
            BrightnessPercentText =
                Number(image.BrightnessPercent);
            WhitePaperThresholdText =
                Number(image.WhitePaperThreshold);
            Sharpen = image.Sharpen;
            SharpenAmountPercentText =
                Number(image.SharpenAmountPercent);
            SharpenRadiusText =
                Number(image.SharpenRadiusMm);
            KOnlyShadows = image.KOnlyShadows;
            KOnlyShadowThresholdPercentText =
                Number(
                    image.KOnlyShadowThresholdPercent);
            KOnlyColorTolerancePercentText =
                Number(
                    image.KOnlyColorTolerancePercent);
            GcrPercentText =
                Number(separation.Gcr * 100.0);
            GammaText = Number(separation.Gamma);
            CyanWeightPercentText =
                Number(separation.CyanWeight * 100.0);
            MagentaWeightPercentText =
                Number(separation.MagentaWeight * 100.0);
            YellowWeightPercentText =
                Number(separation.YellowWeight * 100.0);
            BlackWeightPercentText =
                Number(separation.BlackWeight * 100.0);
            InkLimitText = Number(separation.InkLimit);
            IterationsText =
                Integer(separation.Iterations);
            InkProfile = separation.InkProfile;
            InkProfileStatus =
                InkProfileStatusFor(
                    separation.InkProfile);

            var registration = settings.Registration;
            CyanOffsetXText =
                Number(registration.Cyan.Xmm);
            CyanOffsetYText =
                Number(registration.Cyan.Ymm);
            MagentaOffsetXText =
                Number(registration.Magenta.Xmm);
            MagentaOffsetYText =
                Number(registration.Magenta.Ymm);
            YellowOffsetXText =
                Number(registration.Yellow.Xmm);
            YellowOffsetYText =
                Number(registration.Yellow.Ymm);
            BlackOffsetXText =
                Number(registration.Black.Xmm);
            BlackOffsetYText =
                Number(registration.Black.Ymm);
        }
        finally
        {
            _suppressPreview = false;
        }

        NotifyMotionState();
        NotifyAdvancedControlState();
        error = string.Empty;
        return true;
    }

    public void SetPresetSaved(string path)
    {
        StatusText =
            $"Saved CMYK preset {Path.GetFileName(path)}.";
    }

    public void SetImageDefaultsSaved(string path)
    {
        StatusText =
            $"Saved CMYK defaults for this image: {Path.GetFileName(path)}.";
    }

    public void SetPresetFailed(string message)
    {
        StatusText = message;
    }

    [RelayCommand(CanExecute = nameof(CanSavePreset))]
    private void SavePreset()
    {
        SavePresetRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanLoadPreset))]
    private void LoadPreset()
    {
        LoadPresetRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanSaveImageDefaults))]
    private void SaveImageDefaults()
    {
        SaveImageDefaultsRequested?.Invoke(this, EventArgs.Empty);
    }

    private static string Number(double value)
    {
        return value.ToString(
            "0.##########",
            CultureInfo.InvariantCulture);
    }

    private static string Integer(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}
