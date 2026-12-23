using System.Net;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;
using ConverterV2.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConverterV2.Tests;

public sealed class GrblHalProbeTests
{
    [Fact]
    public void Status_parser_reads_idle_state_and_machine_position()
    {
        var parsed = GrblHalStatusParser.TryParse(
            "<Idle|MPos:12.345,-6.500,0.000,4331.970,0.000|FS:0,0>",
            out var report);

        Assert.True(parsed);
        Assert.NotNull(report);
        Assert.Equal(GrblHalControllerState.Idle, report.State);
        Assert.Equal("Idle", report.RawState);
        Assert.Equal(12.345, report.MachinePosition?.X);
        Assert.Equal(-6.5, report.MachinePosition?.Y);
        Assert.Equal(0, report.MachinePosition?.Z);
        Assert.Equal(4331.97, report.MachinePosition?.A);
        Assert.Equal(0, report.MachinePosition?.B);
    }

    [Fact]
    public void Status_parser_preserves_alarm_state()
    {
        var parsed = GrblHalStatusParser.TryParse(
            "<Alarm|MPos:1.000,2.000,0.000,0.000|Pn:XY>",
            out var report);

        Assert.True(parsed);
        Assert.NotNull(report);
        Assert.Equal(GrblHalControllerState.Alarm, report.State);
        Assert.Equal("Alarm", report.RawState);
        Assert.Equal("<Alarm|MPos:1.000,2.000,0.000,0.000|Pn:XY>", report.Raw);
    }

    [Fact]
    public void Status_parser_accepts_hold_substate_suffix()
    {
        var parsed = GrblHalStatusParser.TryParse(
            "<Hold:0|MPos:1.000,2.000,0.000,0.000>",
            out var report);

        Assert.True(parsed);
        Assert.NotNull(report);
        Assert.Equal(GrblHalControllerState.Hold, report.State);
        Assert.Equal("Hold:0", report.RawState);
    }

    [Fact]
    public void Status_parser_reads_work_offset_and_work_position()
    {
        var parsed = GrblHalStatusParser.TryParse(
            "<Run|MPos:-312.500,-171.250,0.000,40.000|FS:350,0|WCO:-232.900,-191.200,0.000,0.000|WPos:-79.600,19.950,0.000,40.000>",
            out var report);

        Assert.True(parsed);
        Assert.NotNull(report);
        Assert.Equal(-232.9, report.WorkCoordinateOffset?.X);
        Assert.Equal(-191.2, report.WorkCoordinateOffset?.Y);
        Assert.Equal(-79.6, report.WorkPosition?.X);
        Assert.Equal(19.95, report.WorkPosition?.Y);
    }

    [Fact]
    public void Coordinate_system_query_extracts_g54_offset()
    {
        var parsed = GrblHalStatusParser.TryParseCoordinateSystemOffset(
            [
                "[TLO:0.000]",
                "[G54:-229.837,-193.475,0.000,1234.500]",
                "[G55:0.000,0.000,0.000,0.000]"
            ],
            "G54",
            out var offset);

        Assert.True(parsed);
        Assert.Equal(-229.837, offset?.X);
        Assert.Equal(-193.475, offset?.Y);
        Assert.Equal(0, offset?.Z);
        Assert.Equal(1234.5, offset?.A);
    }

    [Fact]
    public async Task Telnet_client_captures_banner_and_reads_only_status_query()
    {
        const string banner = "GrblHAL 1.1f ['$' or '$HELP' for help]";
        const string status =
            "<Idle|MPos:1.000,2.000,0.000,4.000|FS:0,0>";
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                Banner = banner,
                StatusResponses = new[] { status }
            });
        var options = CreateOptions(controller.Port);

        await using var client = await GrblHalTelnetClient.ConnectAsync(
            options,
            TestContext.Current.CancellationToken);
        var report = await client.PollStatusAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(banner, client.Banner);
        Assert.Equal(GrblHalControllerState.Idle, report.State);
        Assert.Equal(1, report.MachinePosition?.X);
        Assert.Equal(2, report.MachinePosition?.Y);
        Assert.Equal(4, report.MachinePosition?.A);
        Assert.Equal(1, controller.ConnectionCount);
        var request = Assert.Single(controller.Requests);
        Assert.Equal(FakeGrblHalRequestKind.StatusQuery, request.Kind);
        Assert.Equal("?", request.Payload);
    }

    [Fact]
    public async Task Monitor_reports_fresh_status_and_reconnects_after_drop()
    {
        const string status =
            "<Idle|MPos:5.000,6.000,0.000,7.000|FS:0,0>";
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return ValueTask.FromResult(
                        request.Kind == FakeGrblHalRequestKind.StatusQuery
                            ? FakeGrblHalResponse.Line(
                                status,
                                closeAfterResponse:
                                    request.ConnectionNumber == 1)
                            : FakeGrblHalResponse.Line("ok"));
                }
            });
        var options = CreateOptions(controller.Port);
        options.Enabled = true;
        options.PollIntervalMs = 50;
        options.StaleAfterMs = 250;
        options.ReconnectDelayMs = 100;
        using var monitor = new ControllerProbeMonitor(
            options,
            NullLogger<ControllerProbeMonitor>.Instance);

        await monitor.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var snapshot = await WaitForAsync(
                () =>
                {
                    var current = monitor.GetSnapshot();
                    return controller.ConnectionCount >= 2 &&
                           current.IsFresh &&
                           current.ControllerState == GrblHalControllerState.Idle
                        ? current
                        : null;
                });

            Assert.True(controller.ConnectionCount >= 2);
            Assert.Equal(
                ControllerProbeConnectionState.Connected,
                snapshot.ConnectionState);
            Assert.Equal(GrblHalControllerState.Idle, snapshot.ControllerState);
            Assert.Equal(5, snapshot.MachinePosition?.X);
            Assert.Equal(6, snapshot.MachinePosition?.Y);
            Assert.Equal(7, snapshot.MachinePosition?.A);
        }
        finally
        {
            await monitor.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    private static GrblHalProbeOptions CreateOptions(int port)
    {
        return new GrblHalProbeOptions
        {
            Enabled = false,
            Host = IPAddress.Loopback.ToString(),
            Port = port,
            PollIntervalMs = 50,
            ConnectTimeoutMs = 1_000,
            BannerTimeoutMs = 1_000,
            StatusTimeoutMs = 500,
            StaleAfterMs = 250,
            ReconnectDelayMs = 100
        };
    }

    private static async Task<ControllerProbeSnapshot> WaitForAsync(
        Func<ControllerProbeSnapshot?> read)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var snapshot = read();
            if (snapshot is not null)
            {
                return snapshot;
            }

            await Task.Delay(
                20,
                TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The controller probe did not reach the expected state.");
    }
}
