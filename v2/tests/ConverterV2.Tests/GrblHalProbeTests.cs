using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;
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
    public async Task Telnet_client_captures_banner_and_reads_only_status_query()
    {
        const string banner = "GrblHAL 1.1f ['$' or '$HELP' for help]";
        const string status =
            "<Idle|MPos:1.000,2.000,0.000,4.000|FS:0,0>";
        await using var server = new FakeGrblHalServer(
            async (connection, stream, cancellationToken) =>
            {
                await WriteLineAsync(stream, banner, cancellationToken);
                Assert.True(await ReadStatusQueryAsync(stream, cancellationToken));
                await WriteLineAsync(stream, status, cancellationToken);
            });
        var options = CreateOptions(server.Port);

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
    }

    [Fact]
    public async Task Monitor_reports_fresh_status_and_reconnects_after_drop()
    {
        const string status =
            "<Idle|MPos:5.000,6.000,0.000,7.000|FS:0,0>";
        await using var server = new FakeGrblHalServer(
            async (connectionNumber, stream, cancellationToken) =>
            {
                await WriteLineAsync(
                    stream,
                    $"GrblHAL test connection {connectionNumber}",
                    cancellationToken);
                Assert.True(await ReadStatusQueryAsync(stream, cancellationToken));
                await WriteLineAsync(stream, status, cancellationToken);
                if (connectionNumber == 1)
                {
                    return;
                }

                while (true)
                {
                    if (!await ReadStatusQueryAsync(stream, cancellationToken))
                    {
                        return;
                    }

                    await WriteLineAsync(stream, status, cancellationToken);
                }
            });
        var options = CreateOptions(server.Port);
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
                    return current.Banner?.EndsWith(
                               "connection 2",
                               StringComparison.Ordinal) == true &&
                           current.IsFresh &&
                           current.ControllerState == GrblHalControllerState.Idle
                        ? current
                        : null;
                });

            Assert.True(server.ConnectionCount >= 2);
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

    private static async Task<bool> ReadStatusQueryAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        var request = new byte[1];
        var read = await stream.ReadAsync(request, cancellationToken);
        if (read == 0)
        {
            return false;
        }

        if (read != 1 || request[0] != (byte)'?')
        {
            throw new InvalidOperationException(
                $"Expected read-only status query '?'; received {read} byte(s).");
        }

        return true;
    }

    private static async Task WriteLineAsync(
        NetworkStream stream,
        string value,
        CancellationToken cancellationToken)
    {
        await using var writer = new StreamWriter(
            stream,
            Encoding.ASCII,
            bufferSize: 1_024,
            leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\r\n"
        };
        await writer.WriteLineAsync(value.AsMemory(), cancellationToken);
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

    private sealed class FakeGrblHalServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _shutdown = new();
        private readonly Func<int, NetworkStream, CancellationToken, Task> _handler;
        private readonly Task _serverTask;
        private int _connectionCount;

        public FakeGrblHalServer(
            Func<int, NetworkStream, CancellationToken, Task> handler)
        {
            _handler = handler;
            _listener.Start();
            _serverTask = RunAsync();
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public int ConnectionCount => Volatile.Read(ref _connectionCount);

        public async ValueTask DisposeAsync()
        {
            _shutdown.Cancel();
            _listener.Stop();
            try
            {
                await _serverTask;
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                _shutdown.Dispose();
            }
        }

        private async Task RunAsync()
        {
            while (!_shutdown.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(
                        _shutdown.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                using (client)
                {
                    var connection = Interlocked.Increment(ref _connectionCount);
                    await _handler(
                        connection,
                        client.GetStream(),
                        _shutdown.Token);
                }
            }
        }
    }
}
