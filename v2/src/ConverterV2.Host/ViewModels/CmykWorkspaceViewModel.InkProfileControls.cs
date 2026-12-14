using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Host.Services;

namespace ConverterV2.Host.ViewModels;

public sealed partial class CmykWorkspaceViewModel
{
    public event EventHandler? LoadInkProfileRequested;

    public bool CanLoadInkProfile => !IsBusy;

    public bool CanClearInkProfile =>
        InkProfile is not null && !IsBusy;

    [ObservableProperty]
    private CmykWorkspaceInkProfile? _inkProfile;

    [ObservableProperty]
    private string _inkProfileStatus =
        "Nominal process inks";

    public bool TryApplyInkProfile(
        CmykWorkspaceInkProfile profile,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(profile);
        try
        {
            CmykInkProfileService.Validate(profile);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
                InvalidDataException)
        {
            error = exception.Message;
            return false;
        }
        InkProfile = profile;
        InkProfileStatus = InkProfileStatusFor(profile);
        ClearResult(
            $"Loaded measured ink profile \"{profile.Name}\". Separation and subtractive preview now use its transmittances.");
        RequestPreview(regenerateGeometry: true);
        error = string.Empty;
        return true;
    }

    internal static string InkProfileStatusFor(
        CmykWorkspaceInkProfile? profile)
    {
        if (profile is null)
        {
            return "Nominal process inks";
        }
        var channels = new List<string>(4);
        if (profile.Cyan is not null)
        {
            channels.Add("C");
        }
        if (profile.Magenta is not null)
        {
            channels.Add("M");
        }
        if (profile.Yellow is not null)
        {
            channels.Add("Y");
        }
        if (profile.Black is not null)
        {
            channels.Add("K");
        }
        return $"Measured: {profile.Name} ({string.Join('/', channels)})";
    }

    public void SetInkProfileFailed(string message)
    {
        StatusText = message;
    }

    [RelayCommand(CanExecute = nameof(CanLoadInkProfile))]
    private void LoadInkProfile()
    {
        LoadInkProfileRequested?.Invoke(
            this,
            EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(CanClearInkProfile))]
    private void ClearInkProfile()
    {
        if (!CanClearInkProfile)
        {
            return;
        }
        InkProfile = null;
        InkProfileStatus = "Nominal process inks";
        ClearResult(
            "Restored nominal CMYK process transmittances for separation and subtractive preview.");
        RequestPreview(regenerateGeometry: true);
    }

    partial void OnInkProfileChanged(
        CmykWorkspaceInkProfile? value)
    {
        NotifyCommandStates();
    }
}
