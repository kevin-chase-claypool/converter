using System.Runtime.InteropServices;

namespace ConverterV2.Host.Services;

internal static class NativeTitleBarTheme
{
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    // DWM consumes COLORREF values in 0x00BBGGRR order.
    private const int CaptionColor = 0x0020150B; // #0B1520
    private const int TextColor = 0x00F8F2EA; // #EAF2F8
    private const int BorderColor = 0x004D3B25; // #253B4D

    public static void Apply(IntPtr windowHandle)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return;
        }

        var darkMode = 1;
        var result = DwmSetWindowAttribute(
            windowHandle,
            DwmwaUseImmersiveDarkMode,
            ref darkMode,
            sizeof(int));
        if (result != 0)
        {
            _ = DwmSetWindowAttribute(
                windowHandle,
                DwmwaUseImmersiveDarkModeBefore20H1,
                ref darkMode,
                sizeof(int));
        }

        // Exact caption colours require Windows 11. Unsupported attributes
        // return an error and leave the immersive dark fallback intact.
        var captionColor = CaptionColor;
        _ = DwmSetWindowAttribute(
            windowHandle,
            DwmwaCaptionColor,
            ref captionColor,
            sizeof(int));
        var textColor = TextColor;
        _ = DwmSetWindowAttribute(
            windowHandle,
            DwmwaTextColor,
            ref textColor,
            sizeof(int));
        var borderColor = BorderColor;
        _ = DwmSetWindowAttribute(
            windowHandle,
            DwmwaBorderColor,
            ref borderColor,
            sizeof(int));
    }

    [DllImport(
        "dwmapi.dll",
        ExactSpelling = true,
        PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr windowHandle,
        int attribute,
        ref int attributeValue,
        int attributeSize);
}
