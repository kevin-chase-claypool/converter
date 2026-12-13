using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ConverterV2.Sender.Core;
using ConverterV2.TestSupport;

namespace ConverterV2.Tests;

public sealed class FakeGrblHalControllerTests
{
    [Fact]
    public async Task Controller_handles_command_lines_and_status_queries()
    {
        await using var controller = new FakeGrblHalController();
        using var client = new TcpClient();
        await client.ConnectAsync(
            IPAddress.Loopback,
            controller.Port,
            TestContext.Current.CancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(
            stream,
            Encoding.ASCII,
            leaveOpen: true);
        await using var writer = new StreamWriter(
            stream,
            Encoding.ASCII,
            leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\r\n"
        };

        Assert.Equal(
            FakeGrblHalControllerOptions.DefaultBanner,
            await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        await writer.WriteLineAsync(
            "G21".AsMemory(),
            TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            "ok",
            await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        await writer.WriteAsync(
            "G90\r".AsMemory(),
            TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            "ok",
            await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        await writer.WriteAsync('?');
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            FakeGrblHalControllerOptions.DefaultIdleStatus,
            await reader.ReadLineAsync(TestContext.Current.CancellationToken));

        Assert.Collection(
            controller.Requests,
            request =>
            {
                Assert.Equal(FakeGrblHalRequestKind.CommandLine, request.Kind);
                Assert.Equal("G21", request.Payload);
            },
            request =>
            {
                Assert.Equal(FakeGrblHalRequestKind.CommandLine, request.Kind);
                Assert.Equal("G90", request.Payload);
            },
            request =>
            {
                Assert.Equal(FakeGrblHalRequestKind.StatusQuery, request.Kind);
                Assert.Equal("?", request.Payload);
            });
    }

    [Fact]
    public async Task Request_handler_can_return_a_protocol_error()
    {
        await using var controller = new FakeGrblHalController(
            new FakeGrblHalControllerOptions
            {
                RequestHandler = (request, cancellationToken) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return ValueTask.FromResult(
                        request.Kind == FakeGrblHalRequestKind.StatusQuery
                            ? FakeGrblHalResponse.Line(
                                "error:9",
                                closeAfterResponse: true)
                            : FakeGrblHalResponse.Line("ok"));
                }
            });
        var options = new GrblHalProbeOptions
        {
            Host = IPAddress.Loopback.ToString(),
            Port = controller.Port,
            ConnectTimeoutMs = 1_000,
            BannerTimeoutMs = 1_000,
            StatusTimeoutMs = 500
        };
        await using var client = await GrblHalTelnetClient.ConnectAsync(
            options,
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<GrblHalProtocolException>(() =>
            client.PollStatusAsync(TestContext.Current.CancellationToken));

        Assert.Equal("error:9", exception.Message);
    }
}
