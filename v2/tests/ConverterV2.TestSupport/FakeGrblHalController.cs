using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace ConverterV2.TestSupport;

public sealed class FakeGrblHalController : IAsyncDisposable
{
    private const int MaximumCommandLineBytes = 8_192;
    private readonly FakeGrblHalControllerOptions _options;
    private readonly ConcurrentQueue<FakeGrblHalRequest> _requests = new();
    private readonly LoopbackTcpServer _server;
    private long _requestCount;
    private long _statusQueryCount;

    public FakeGrblHalController(
        FakeGrblHalControllerOptions? options = null)
    {
        _options = options ?? new FakeGrblHalControllerOptions();
        ArgumentNullException.ThrowIfNull(_options.StatusResponses);
        if (_options.StatusResponses.Count == 0)
        {
            throw new ArgumentException(
                "At least one status response is required.",
                nameof(options));
        }

        _server = new LoopbackTcpServer(HandleConnectionAsync);
    }

    public int Port => _server.Port;

    public string Endpoint => _server.Endpoint;

    public int ConnectionCount => _server.ConnectionCount;

    public int ActiveConnectionCount => _server.ActiveConnectionCount;

    public long StatusQueryCount => Interlocked.Read(ref _statusQueryCount);

    public IReadOnlyList<FakeGrblHalRequest> Requests => _requests.ToArray();

    public async Task WaitForConnectionCountAsync(
        int count,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        await _server.WaitForConnectionCountAsync(
            count,
            timeout,
            cancellationToken);
    }

    public async Task WaitForStatusQueryCountAsync(
        long count,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        await WaitForAsync(
            () => StatusQueryCount >= count,
            timeout,
            cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync();
    }

    private async Task HandleConnectionAsync(
        int connectionNumber,
        NetworkStream stream,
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
        using var writeGate = new SemaphoreSlim(1, 1);

        if (_options.Banner is not null)
        {
            await writer.WriteLineAsync(
                _options.Banner.AsMemory(),
                cancellationToken);
        }

        var commandLine = new StringBuilder();
        var singleByte = new byte[1];
        var ignoreLineFeed = false;
        while (!cancellationToken.IsCancellationRequested)
        {
            var read = await stream.ReadAsync(
                singleByte,
                cancellationToken);
            if (read == 0)
            {
                return;
            }

            var value = singleByte[0];
            if (value == (byte)'?')
            {
                ignoreLineFeed = false;
                commandLine.Clear();
                var request = RecordRequest(
                    connectionNumber,
                    FakeGrblHalRequestKind.StatusQuery,
                    "?");
                var response = await GetResponseAsync(
                    request,
                    cancellationToken);
                if (!await WriteResponseAsync(
                        writer,
                        response,
                        cancellationToken,
                        writeGate))
                {
                    return;
                }

                continue;
            }

            if (value is (byte)'!' or (byte)'~' or 0x18 or
                0x90 or 0x91 or 0x92 or 0x93 or 0x94)
            {
                ignoreLineFeed = false;
                commandLine.Clear();
                var realtimeRequest = RecordRequest(
                    connectionNumber,
                    FakeGrblHalRequestKind.RealtimeCommand,
                    $"0x{value:X2}");
                if (_options.RequestHandler is not null)
                {
                    _ = await _options.RequestHandler(
                        realtimeRequest,
                        cancellationToken);
                }
                continue;
            }

            if (value == (byte)'\r')
            {
                ignoreLineFeed = true;
                if (commandLine.Length == 0)
                {
                    continue;
                }

                var response = await ProcessCommandLineAsync(
                    writer,
                    connectionNumber,
                    commandLine.ToString(),
                    cancellationToken,
                    writeGate);
                commandLine.Clear();
                if (!response)
                {
                    return;
                }

                continue;
            }

            if (value == (byte)'\n')
            {
                if (ignoreLineFeed)
                {
                    ignoreLineFeed = false;
                    continue;
                }

                if (commandLine.Length == 0)
                {
                    continue;
                }

                var response = await ProcessCommandLineAsync(
                    writer,
                    connectionNumber,
                    commandLine.ToString(),
                    cancellationToken,
                    writeGate);
                commandLine.Clear();
                if (!response)
                {
                    return;
                }

                continue;
            }

            ignoreLineFeed = false;
            if (commandLine.Length >= MaximumCommandLineBytes)
            {
                throw new InvalidOperationException(
                    "Fake grblHAL command line exceeded the test limit.");
            }

            commandLine.Append((char)value);
        }
    }

    private async Task<bool> ProcessCommandLineAsync(
        StreamWriter writer,
        int connectionNumber,
        string payload,
        CancellationToken cancellationToken,
        SemaphoreSlim writeGate)
    {
        var commandRequest = RecordRequest(
            connectionNumber,
            FakeGrblHalRequestKind.CommandLine,
            payload);
        var commandResponse = await GetResponseAsync(
            commandRequest,
            cancellationToken);
        if (commandResponse.Delay > TimeSpan.Zero)
        {
            _ = WriteDelayedResponseAsync(
                writer,
                commandResponse with { Delay = default },
                cancellationToken,
                writeGate);
            return true;
        }
        return await WriteResponseAsync(
            writer,
            commandResponse,
            cancellationToken,
            writeGate);
    }

    private FakeGrblHalRequest RecordRequest(
        int connectionNumber,
        FakeGrblHalRequestKind kind,
        string payload)
    {
        var requestNumber = Interlocked.Increment(ref _requestCount);
        var statusQueryNumber = kind == FakeGrblHalRequestKind.StatusQuery
            ? Interlocked.Increment(ref _statusQueryCount)
            : StatusQueryCount;
        var request = new FakeGrblHalRequest(
            connectionNumber,
            requestNumber,
            statusQueryNumber,
            kind,
            payload);
        _requests.Enqueue(request);
        return request;
    }

    private ValueTask<FakeGrblHalResponse> GetResponseAsync(
        FakeGrblHalRequest request,
        CancellationToken cancellationToken)
    {
        if (_options.RequestHandler is not null)
        {
            return _options.RequestHandler(request, cancellationToken);
        }

        if (request.Kind == FakeGrblHalRequestKind.StatusQuery)
        {
            var index = (int)(
                (request.StatusQueryNumber - 1) %
                _options.StatusResponses.Count);
            return ValueTask.FromResult(
                FakeGrblHalResponse.Line(
                    _options.StatusResponses[index]));
        }

        return ValueTask.FromResult(
            FakeGrblHalResponse.Line(_options.CommandLineResponse));
    }

    private static async Task<bool> WriteResponseAsync(
        StreamWriter writer,
        FakeGrblHalResponse response,
        CancellationToken cancellationToken,
        SemaphoreSlim writeGate)
    {
        if (response.Delay > TimeSpan.Zero)
        {
            await Task.Delay(response.Delay, cancellationToken);
        }

        await writeGate.WaitAsync(cancellationToken);
        try
        {
            foreach (var line in response.Lines)
            {
                await writer.WriteLineAsync(
                    line.AsMemory(),
                    cancellationToken);
            }
        }
        finally
        {
            writeGate.Release();
        }

        return !response.CloseAfterResponse;
    }

    private static async Task WriteDelayedResponseAsync(
        StreamWriter writer,
        FakeGrblHalResponse response,
        CancellationToken cancellationToken,
        SemaphoreSlim writeGate)
    {
        try
        {
            await Task.Delay(response.Delay, cancellationToken);
            await WriteResponseAsync(
                writer,
                response,
                cancellationToken,
                writeGate);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static async Task WaitForAsync(
        Func<bool> predicate,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(20, cancellationToken);
        }

        throw new TimeoutException("The fake grblHAL controller did not reach the expected state.");
    }
}
