using Microsoft.AspNetCore.SignalR.Client;

namespace ConverterV2.Telemetry;

public interface ITelemetryClientFactory
{
    HubConnection CreateConnection();
}
