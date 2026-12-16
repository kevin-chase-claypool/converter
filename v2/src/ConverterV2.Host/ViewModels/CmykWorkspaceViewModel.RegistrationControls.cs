using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Host.Services;

namespace ConverterV2.Host.ViewModels;

public sealed partial class CmykWorkspaceViewModel
{
    public event EventHandler? ImportMeasuredOffsetsRequested;

    public bool CanImportMeasuredOffsets => !IsBusy;

    [ObservableProperty]
    private string _cyanOffsetXText = "0";

    [ObservableProperty]
    private string _cyanOffsetYText = "0";

    [ObservableProperty]
    private string _magentaOffsetXText = "0";

    [ObservableProperty]
    private string _magentaOffsetYText = "0";

    [ObservableProperty]
    private string _yellowOffsetXText = "0";

    [ObservableProperty]
    private string _yellowOffsetYText = "0";

    [ObservableProperty]
    private string _blackOffsetXText = "0";

    [ObservableProperty]
    private string _blackOffsetYText = "0";

    private bool TryCreateRegistrationSettings(
        out CmykWorkspaceRegistrationSettings? registration,
        out string error)
    {
        registration = null;
        if (!TryNumber(
                CyanOffsetXText,
                out var cyanX) ||
            !TryNumber(
                CyanOffsetYText,
                out var cyanY) ||
            !TryNumber(
                MagentaOffsetXText,
                out var magentaX) ||
            !TryNumber(
                MagentaOffsetYText,
                out var magentaY) ||
            !TryNumber(
                YellowOffsetXText,
                out var yellowX) ||
            !TryNumber(
                YellowOffsetYText,
                out var yellowY) ||
            !TryNumber(
                BlackOffsetXText,
                out var blackX) ||
            !TryNumber(
                BlackOffsetYText,
                out var blackY))
        {
            error =
                "Pen offsets must contain valid numbers in millimetres.";
            return false;
        }
        if (!IsOffsetInRange(cyanX, cyanY))
        {
            error = "Cyan pen offset must be within +/-20 mm.";
            return false;
        }
        if (!IsOffsetInRange(magentaX, magentaY))
        {
            error = "Magenta pen offset must be within +/-20 mm.";
            return false;
        }
        if (!IsOffsetInRange(yellowX, yellowY))
        {
            error = "Yellow pen offset must be within +/-20 mm.";
            return false;
        }
        if (!IsOffsetInRange(blackX, blackY))
        {
            error = "Black pen offset must be within +/-20 mm.";
            return false;
        }
        registration = new CmykWorkspaceRegistrationSettings
        {
            Cyan = new CmykWorkspacePenOffset(cyanX, cyanY),
            Magenta = new CmykWorkspacePenOffset(
                magentaX,
                magentaY),
            Yellow = new CmykWorkspacePenOffset(
                yellowX,
                yellowY),
            Black = new CmykWorkspacePenOffset(blackX, blackY)
        };
        error = string.Empty;
        return true;
    }

    private static bool IsOffsetInRange(
        double x,
        double y)
    {
        return Math.Abs(x) <=
                   CmykWorkspaceRegistrationSettings
                       .MaximumOffsetMm &&
            Math.Abs(y) <=
                   CmykWorkspaceRegistrationSettings
                       .MaximumOffsetMm;
    }

    public bool TryApplyMeasuredAlignment(
        CmykPenAlignmentMeasurement measurement,
        out string error)
    {
        CmykWorkspaceRegistrationSettings corrections;
        try
        {
            corrections =
                CmykPenAlignmentMeasurementService
                    .ToCorrections(measurement);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidDataException)
        {
            error = exception.Message;
            return false;
        }
        _suppressPreview = true;
        try
        {
            CyanOffsetXText =
                Number(corrections.Cyan.Xmm);
            CyanOffsetYText =
                Number(corrections.Cyan.Ymm);
            MagentaOffsetXText =
                Number(corrections.Magenta.Xmm);
            MagentaOffsetYText =
                Number(corrections.Magenta.Ymm);
            YellowOffsetXText =
                Number(corrections.Yellow.Xmm);
            YellowOffsetYText =
                Number(corrections.Yellow.Ymm);
            BlackOffsetXText =
                Number(corrections.Black.Xmm);
            BlackOffsetYText =
                Number(corrections.Black.Ymm);
        }
        finally
        {
            _suppressPreview = false;
        }
        ClearResult(
            $"Imported pen alignment '{measurement.Name}'. Applied fixed-angle paper corrections rotated into each ink's parked bed frame relative to {measurement.ReferenceChannel}.");
        RequestPreview(regenerateGeometry: true);
        error = string.Empty;
        return true;
    }

    public void SetAlignmentImportFailed(string message)
    {
        StatusText = message;
    }

    [RelayCommand(CanExecute = nameof(CanImportMeasuredOffsets))]
    private void ImportMeasuredOffsets()
    {
        ImportMeasuredOffsetsRequested?.Invoke(
            this,
            EventArgs.Empty);
    }

    partial void OnCyanOffsetXTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnCyanOffsetYTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnMagentaOffsetXTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnMagentaOffsetYTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnYellowOffsetXTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnYellowOffsetYTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnBlackOffsetXTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);

    partial void OnBlackOffsetYTextChanged(string value) =>
        RequestPreview(regenerateGeometry: true);
}
