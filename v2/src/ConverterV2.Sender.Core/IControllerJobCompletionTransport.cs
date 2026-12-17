namespace ConverterV2.Sender.Core;

public interface IControllerJobCompletionTransport
{
    Task NotifyJobCompletedAsync(CancellationToken cancellationToken);
}
