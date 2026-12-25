using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace ConverterV2.Sender.Core;

public sealed class GrblHalTelnetClient : IAsyncDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly GrblHalProbeOptions _options;
    private readonly SemaphoreSlim _lineGate = new(1, 1);
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly ConcurrentQueue<string> _protocolMessages = new();
    private bool _disposed;

    private GrblHalTelnetClient(
        TcpClient client,
        NetworkStream stream,
        StreamReader reader,
        StreamWriter writer,
        GrblHalProbeOptions options,
        string? banner)
    {
        _client = client;
        _stream = stream;
        _reader = reader;
        _writer = writer;
        _options = options;
        Banner = banner;
    }

    public string? Banner { get; }

    public string Endpoint => _options.Endpoint;

    public static async Task<GrblHalTelnetClient> ConnectAsync(
        GrblHalProbeOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        var client = new TcpClient
        {
            NoDelay = true
        };
        using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        connectTimeout.CancelAfter(options.ConnectTimeoutMs);
        try
        {
            await client.ConnectAsync(
                options.Host,
                options.Port,
                connectTimeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            client.Dispose();
            throw new TimeoutException(
                $"Timed out connecting to {options.Endpoint}.");
        }
        catch
        {
            client.Dispose();
            throw;
        }

        var stream = client.GetStream();
        var reader = new StreamReader(
            stream,
            Encoding.ASCII,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 4_096,
            leaveOpen: false);
        var writer = new StreamWriter(
            stream,
            Encoding.ASCII,
            bufferSize: 1_024,
            leaveOpen: false)
        {
            AutoFlush = true,
            NewLine = "\r\n"
        };

        string? banner;
        try
        {
            banner = await ReadLineWithTimeoutAsync(
                reader,
                options.BannerTimeoutMs,
                cancellationToken);
        }
        catch
        {
            await writer.DisposeAsync();
            reader.Dispose();
            client.Dispose();
            throw;
        }

        return new GrblHalTelnetClient(
            client,
            stream,
            reader,
            writer,
            options,
            banner?.Trim());
    }

    public async Task<GrblHalStatusReport> PollStatusAsync(
        CancellationToken cancellationToken,
        int? statusTimeoutMs = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var timeoutMs = statusTimeoutMs ?? _options.StatusTimeoutMs;
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutMs, 100);
        await _lineGate.WaitAsync(cancellationToken);
        try
        {
            await WriteRealtimeByteCoreAsync(
                (byte)'?',
                cancellationToken);

            string? lastProtocolLine = null;
            while (true)
            {
                var line = await ReadLineWithTimeoutAsync(
                    _reader,
                    timeoutMs,
                    cancellationToken);
                if (line is null)
                {
                    var detail = string.IsNullOrWhiteSpace(lastProtocolLine)
                        ? ""
                        : $" Last response: {lastProtocolLine.Trim()}";
                    throw new TimeoutException(
                        $"No grblHAL status arrived from {Endpoint}.{detail}");
                }

                if (GrblHalStatusParser.TryParse(line, out var report) &&
                    report is not null)
                {
                    return report;
                }

                var trimmed = line.Trim();
                if (trimmed.StartsWith("error:", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("ALARM:", StringComparison.OrdinalIgnoreCase))
                {
                    throw new GrblHalProtocolException(trimmed);
                }

                if (!string.IsNullOrWhiteSpace(trimmed) &&
                    !string.Equals(trimmed, "ok", StringComparison.OrdinalIgnoreCase))
                {
                    lastProtocolLine = trimmed;
                    _protocolMessages.Enqueue(trimmed);
                }
            }
        }
        finally
        {
            _lineGate.Release();
        }
    }

    public async Task SendCommandLineWithoutAcknowledgementAsync(
        string command,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidateCommandLine(command);
        await _lineGate.WaitAsync(cancellationToken);
        try
        {
            await WriteCommandLineCoreAsync(
                command,
                cancellationToken);
        }
        finally
        {
            _lineGate.Release();
        }
    }

    public async Task<IReadOnlyList<string>> SendCommandLineAsync(
        string command,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ValidateCommandLine(command);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutMs, 100);

        await _lineGate.WaitAsync(cancellationToken);
        try
        {
            await WriteCommandLineCoreAsync(
                command,
                cancellationToken);

            var response = new List<string>();
            while (true)
            {
                var line = await ReadLineWithTimeoutAsync(
                    _reader,
                    timeoutMs,
                    cancellationToken);
                if (line is null)
                {
                    throw new TimeoutException(
                        $"No grblHAL response arrived for '{command}' from {Endpoint}.");
                }

                var trimmed = line.Trim();
                if (trimmed.Length == 0 ||
                    trimmed.StartsWith('<'))
                {
                    continue;
                }

                if (string.Equals(
                        trimmed,
                        "ok",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return response;
                }

                if (trimmed.StartsWith(
                        "error:",
                        StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith(
                        "ALARM:",
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new GrblHalProtocolException(trimmed);
                }

                response.Add(line);
            }
        }
        finally
        {
            _lineGate.Release();
        }
    }

    public Task SendRealtimeByteAsync(
        byte command,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return WriteRealtimeByteCoreAsync(
            command,
            cancellationToken);
    }

    public IReadOnlyList<string> DrainProtocolMessages()
    {
        var messages = new List<string>();
        while (_protocolMessages.TryDequeue(out var message))
        {
            messages.Add(message);
        }

        return messages;
    }

    private async Task WriteRealtimeByteCoreAsync(
        byte command,
        CancellationToken cancellationToken)
    {
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            await _stream.WriteAsync(
                new[] { command },
                cancellationToken);
            await _stream.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private async Task WriteCommandLineCoreAsync(
        string command,
        CancellationToken cancellationToken)
    {
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            await _writer.WriteLineAsync(
                command.AsMemory(),
                cancellationToken);
            await _writer.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private static void ValidateCommandLine(string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        if (command.Contains('\r') || command.Contains('\n'))
        {
            throw new ArgumentException(
                "A grblHAL command line cannot contain CR or LF characters.",
                nameof(command));
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        await _writer.DisposeAsync();
        _reader.Dispose();
        _client.Dispose();
        _lineGate.Dispose();
        _writeGate.Dispose();
    }

    private static async Task<string?> ReadLineWithTimeoutAsync(
        StreamReader reader,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        timeout.CancelAfter(timeoutMs);
        try
        {
            return await reader.ReadLineAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
