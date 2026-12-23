using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Service;

public sealed class ControllerProbeMonitor : BackgroundService
{
    private const string Mode = "grblhal-telnet-readonly";
    private readonly object _gate = new();
    private readonly GrblHalProbeOptions _options;
    private readonly GrblHalControllerTransport? _transport;
    private readonly ILogger<ControllerProbeMonitor> _logger;
    private ControllerProbeSnapshot _snapshot;

    public ControllerProbeMonitor(
        GrblHalProbeOptions options,
        ILogger<ControllerProbeMonitor> logger,
        GrblHalControllerTransport? transport = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _transport = transport;
        _options.Validate();
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _snapshot = CreateSnapshot(
            _options.Enabled
                ? ControllerProbeConnectionState.Disconnected
                : ControllerProbeConnectionState.Disabled,
            banner: null,
            GrblHalControllerState.Unknown,
            rawControllerState: null,
            machinePosition: null,
            lastStatusAt: null,
            isFresh: false,
            lastError: _options.Enabled ? "Probe not started" : null);
    }

    public ControllerProbeSnapshot GetSnapshot()
    {
        if (_transport is not null)
        {
            return _transport.GetProbeSnapshot();
        }
        lock (_gate)
        {
            return _snapshot;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_transport is not null)
        {
            await MaintainTransportConnectionAsync(
                _transport,
                stoppingToken);
            return;
        }
        if (!_options.Enabled)
        {
            _logger.LogInformation(
                "Read-only grblHAL probe is disabled; no controller connection will be opened.");
            return;
        }

        _logger.LogInformation(
            "Read-only grblHAL probe will connect to {Endpoint}; G-code writes are unavailable.",
            _options.Endpoint);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Update(snapshot => snapshot with
                {
                    ConnectionState = ControllerProbeConnectionState.Connecting,
                    IsFresh = false,
                    UpdatedAt = DateTimeOffset.UtcNow,
                    LastError = null
                });

                await using var client = await GrblHalTelnetClient.ConnectAsync(
                    _options,
                    stoppingToken);
                var banner = client.Banner;
                Update(snapshot => snapshot with
                {
                    ConnectionState = ControllerProbeConnectionState.Connected,
                    Banner = banner,
                    UpdatedAt = DateTimeOffset.UtcNow,
                    LastError = null
                });
                _logger.LogInformation(
                    "Connected to read-only grblHAL endpoint {Endpoint}. Banner: {Banner}",
                    _options.Endpoint,
                    banner ?? "(none)");

                DateTimeOffset? lastStatusAt = GetSnapshot().LastStatusAt;
                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        var report = await client.PollStatusAsync(stoppingToken);
                        var now = DateTimeOffset.UtcNow;
                        lastStatusAt = now;
                        Update(snapshot => snapshot with
                        {
                            ConnectionState = ControllerProbeConnectionState.Connected,
                            ControllerState = report.State,
                            RawControllerState = report.RawState,
                            MachinePosition = report.MachinePosition,
                            WorkCoordinateOffset = report.WorkCoordinateOffset,
                            WorkPosition = report.WorkPosition,
                            UpdatedAt = now,
                            LastStatusAt = now,
                            IsFresh = true,
                            LastError = null
                        });
                    }
                    catch (OperationCanceledException) when (
                        stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception exception)
                    {
                        var now = DateTimeOffset.UtcNow;
                        var stillRecent = lastStatusAt is not null &&
                                          now - lastStatusAt <=
                                          TimeSpan.FromMilliseconds(_options.StaleAfterMs);
                        Update(snapshot => snapshot with
                        {
                            ConnectionState = stillRecent
                                ? ControllerProbeConnectionState.Stale
                                : ControllerProbeConnectionState.Disconnected,
                            UpdatedAt = now,
                            IsFresh = false,
                            LastError = exception.Message
                        });
                        _logger.LogWarning(
                            exception,
                            "Read-only grblHAL status poll failed for {Endpoint}.",
                            _options.Endpoint);
                        break;
                    }

                    await Task.Delay(_options.PollIntervalMs, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                Update(snapshot => snapshot with
                {
                    ConnectionState = ControllerProbeConnectionState.Disconnected,
                    UpdatedAt = DateTimeOffset.UtcNow,
                    IsFresh = false,
                    LastError = exception.Message
                });
                _logger.LogWarning(
                    exception,
                    "Read-only grblHAL connection to {Endpoint} failed.",
                    _options.Endpoint);
            }

            try
            {
                await Task.Delay(_options.ReconnectDelayMs, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task MaintainTransportConnectionAsync(
        GrblHalControllerTransport transport,
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (transport.State == SenderControllerState.Disconnected)
            {
                try
                {
                    await transport.ConnectAsync(stoppingToken);
                    _logger.LogInformation(
                        "Connected real grblHAL transport to {Endpoint}.",
                        _options.Endpoint);
                }
                catch (OperationCanceledException) when (
                    stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(
                        exception,
                        "Real grblHAL transport connection to {Endpoint} failed; will retry.",
                        _options.Endpoint);
                }
            }

            try
            {
                await Task.Delay(
                    _options.ReconnectDelayMs,
                    stoppingToken);
            }
            catch (OperationCanceledException) when (
                stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private void Update(Func<ControllerProbeSnapshot, ControllerProbeSnapshot> update)
    {
        lock (_gate)
        {
            _snapshot = update(_snapshot);
        }
    }

    private ControllerProbeSnapshot CreateSnapshot(
        ControllerProbeConnectionState connectionState,
        string? banner,
        GrblHalControllerState controllerState,
        string? rawControllerState,
        GrblHalMachinePosition? machinePosition,
        DateTimeOffset? lastStatusAt,
        bool isFresh,
        string? lastError)
    {
        return new ControllerProbeSnapshot(
            Mode,
            _options.Enabled,
            connectionState,
            _options.Endpoint,
            banner,
            controllerState,
            rawControllerState,
            machinePosition,
            DateTimeOffset.UtcNow,
            lastStatusAt,
            isFresh,
            lastError);
    }
}
