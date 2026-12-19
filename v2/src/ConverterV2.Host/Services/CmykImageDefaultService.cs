using System.IO;

namespace ConverterV2.Host.Services;

public static class CmykImageDefaultService
{
    public static string SidecarPath(string imagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);
        return Path.GetFullPath(imagePath) +
               CmykWorkspacePresetService.FileExtension;
    }

    public static CmykWorkspacePreset? FindForImage(string imagePath)
    {
        var sidecarPath = SidecarPath(imagePath);
        return File.Exists(sidecarPath)
            ? CmykWorkspacePresetService.Load(sidecarPath)
            : null;
    }

    public static void SaveForImage(
        CmykWorkspacePreset preset,
        string imagePath)
    {
        CmykWorkspacePresetService.Save(
            preset,
            SidecarPath(imagePath));
    }
}
