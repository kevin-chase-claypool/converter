using System.Net;
using System.Net.Sockets;

namespace ConverterV2.TestSupport;

public delegate Task LoopbackTcpConnectionHandler(
    int connectionNumber,
    NetworkStream stream,
    CancellationToken cancellationToken);

public sealed class LoopbackTcpServer : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _shutdown = new();
    private readonly LoopbackTcpConnectionHandler _handler;
    private readonly Task _serverTask;
    private int _connectionCount;
    private int _activeConnectionCount;
    private bool _disposed;

    public LoopbackTcpServer(LoopbackTcpConnectionHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        _listener.Start();
        _serverTask = RunAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public string Endpoint => $"{IPAddress.Loopback}:{Port}";

    public int ConnectionCount => Volatile.Read(ref _connectionCount);

    public int ActiveConnectionCount => Volatile.Read(ref _activeConnectionCount);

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
                    await _handler(
                        connectionNumber,
                        client.GetStream(),
                        _shutdown.Token);
                }
                catch (IOException) when (_shutdown.IsCancellationRequested)
                {
                }
                finally
                {
                    Interlocked.Decrement(ref _activeConnectionCount);
                }
            }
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

        throw new TimeoutException("The loopback test server did not reach the expected state.");
    }
}
