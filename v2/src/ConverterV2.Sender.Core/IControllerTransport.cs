namespace ConverterV2.Sender.Core;

public interface IControllerTransport
{
    string Mode { get; }

    bool HasHardwareAuthority { get; }

    SenderControllerState State { get; }

    SenderControllerCapabilities Capabilities { get; }

    Task ConnectAsync(CancellationToken cancellationToken);

    ControllerConfigurationSnapshot GetControllerConfiguration();

    Task<ControllerConfigurationSnapshot> RefreshControllerConfigurationAsync(
        CancellationToken cancellationToken);

    SenderRuntimeControlSnapshot GetRuntimeControls();

    Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
        int percent,
        CancellationToken cancellationToken);

    Task StartAsync(SenderJob job, CancellationToken cancellationToken);

    Task PauseAsync(CancellationToken cancellationToken);

    Task<bool> PauseAfterStrokeAsync(CancellationToken cancellationToken);

    Task<bool> WaitForPauseAfterStrokeAsync(
        string jobId,
        CancellationToken cancellationToken);

    Task ResumeAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
