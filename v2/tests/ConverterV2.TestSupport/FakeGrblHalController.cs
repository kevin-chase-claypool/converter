using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ConverterV2.TestSupport;

public sealed class FakeGrblHalController : IAsyncDisposable
{
    private const int MaximumCommandLineBytes = 8_192;
    private readonly object _gate = new();
    private readonly FakeGrblHalControllerOptions _options;
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly ConcurrentQueue<FakeGrblHalRequest> _requests = new();
    private readonly Task _serverTask;
    private long _requestCount;
    private long _statusQueryCount;
    private int _connectionCount;
    private int _activeConnectionCount;
    private bool _disposed;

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

        _listener.Start();
        _serverTask = RunAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string Endpoint => $"{IPAddress.Loopback}:{Port}";

    public int ConnectionCount => Volatile.Read(ref _connectionCount);

    public int ActiveConnectionCount => Volatile.Read(ref _activeConnectionCount);

    public long StatusQueryCount => Interlocked.Read(ref _statusQueryCount);

    public IReadOnlyList<FakeGrblHalRequest> Requests => _requests.ToArray();

    public async Task WaitForConnectionCountAsync(
        int count,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        await WaitForAsync(
            () => ConnectionCount >= count,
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
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        _shutdown.Cancel();
        _listener.Stop();
        try
        {
            await _serverTask.WaitAsync(TimeSpan.FromSeconds(5));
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
            catch (ObjectDisposedException)
            {
                return;
            }

            using (client)
            {
                var connectionNumber = Interlocked.Increment(
                    ref _connectionCount);
                Interlocked.Increment(ref _activeConnectionCount);
                try
                {
                    await HandleConnectionAsync(
                        client.GetStream(),
                        connectionNumber,
                        _shutdown.Token);
                }
                finally
                {
                    Interlocked.Decrement(ref _activeConnectionCount);
                }
            }
        }
    }

    private async Task HandleConnectionAsync(
        NetworkStream stream,
        int connectionNumber,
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
                        cancellationToken))
                {
                    return;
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
                    cancellationToken);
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
                    cancellationToken);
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
        CancellationToken cancellationToken)
    {
        var commandRequest = RecordRequest(
            connectionNumber,
            FakeGrblHalRequestKind.CommandLine,
            payload);
        var commandResponse = await GetResponseAsync(
            commandRequest,
            cancellationToken);
        return await WriteResponseAsync(
            writer,
            commandResponse,
            cancellationToken);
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
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Delay > TimeSpan.Zero)
        {
            await Task.Delay(response.Delay, cancellationToken);
        }

        foreach (var line in response.Lines)
        {
            await writer.WriteLineAsync(
                line.AsMemory(),
                cancellationToken);
        }

        return !response.CloseAfterResponse;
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
