using Microsoft.AspNetCore.SignalR.Client;

namespace ConverterV2.Telemetry;

public sealed class SignalRTelemetryClientFactory(Uri endpoint) : ITelemetryClientFactory
{
    public Uri Endpoint { get; } =
        endpoint ?? throw new ArgumentNullException(nameof(endpoint));

    public HubConnection CreateConnection()
    {
        return new HubConnectionBuilder()
            .WithUrl(Endpoint)
            .Build();
    }
}
