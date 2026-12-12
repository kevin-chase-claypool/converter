using ConverterV2.Telemetry;
using Microsoft.AspNetCore.SignalR.Client;

namespace ConverterV2.Tests;

public sealed class TelemetryTests
{
    [Fact]
    public async Task Telemetry_boundary_builds_a_disconnected_client_without_starting_it()
    {
        var factory = new SignalRTelemetryClientFactory(new Uri("http://127.0.0.1:5199/telemetry"));
        await using var connection = factory.CreateConnection();

        Assert.Equal(HubConnectionState.Disconnected, connection.State);
    }
}
