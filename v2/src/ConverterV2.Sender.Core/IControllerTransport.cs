namespace ConverterV2.Sender.Core;

public interface IControllerTransport
{
    string Mode { get; }

    bool HasHardwareAuthority { get; }

    SenderControllerState State { get; }

    Task ConnectAsync(CancellationToken cancellationToken);

    Task StartAsync(SenderJob job, CancellationToken cancellationToken);

    Task PauseAsync(CancellationToken cancellationToken);

    Task ResumeAsync(CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
