using ConverterV2.Sender.Core;

namespace ConverterV2.Host.ViewModels;

public enum DeviceSendIntent
{
    UploadOnly,
    UploadAndPrint
}

public sealed record DeviceSendChoice(
    DeviceSendIntent Intent,
    string Label);

public static class DeviceSendChoices
{
    public static DeviceSendChoice UploadOnly { get; } =
        new(DeviceSendIntent.UploadOnly, "Upload only");

    public static DeviceSendChoice UploadAndPrint { get; } =
        new(DeviceSendIntent.UploadAndPrint, "Upload and print");

    public static IReadOnlyList<DeviceSendChoice> All { get; } =
    [
        UploadOnly,
        UploadAndPrint
    ];
}

public sealed class DeviceSendRequestedEventArgs(
    DeviceSendIntent intent) : EventArgs
{
    public DeviceSendIntent Intent { get; } = intent;
}

public sealed class ControllerCommissioningRequestedEventArgs(
    ControllerCommissioningAction action) : EventArgs
{
    public ControllerCommissioningAction Action { get; } = action;
}
