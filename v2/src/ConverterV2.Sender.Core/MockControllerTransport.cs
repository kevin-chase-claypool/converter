namespace ConverterV2.Sender.Core;

public sealed class MockControllerTransport :
    IControllerTransport,
    IControllerJobCompletionTransport
{
    private static readonly string[] MockSettings =
    [
        "$10=3",
        "$11=0.010",
        "$12=0.002",
        "$13=0",
        "$20=3",
        "$21=0",
        "$22=1",
        "$23=2",
        "$24=50.000",
        "$25=500.000",
        "$26=250",
        "$27=10.000",
        "$60=0",
        "$63=3",
        "$70=11",
        "$100=80.000",
        "$101=80.000",
        "$102=250.000",
        "$103=250.000",
        "$104=250.000",
        "$110=1000.000",
        "$111=1000.000",
        "$112=1000.000",
        "$113=1000.000",
        "$114=1000.000",
        "$120=500.000",
        "$121=500.000",
        "$122=500.000",
        "$123=500.000",
        "$124=500.000",
        "$130=177.800",
        "$131=177.800",
        "$132=177.800",
        "$133=177.800",
        "$134=177.800"
    ];

    private static readonly SenderControllerCapabilities SupportedCapabilities =
        new(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: false);

    private readonly object _gate = new();
    private SenderControllerState _state = SenderControllerState.Disconnected;
    private ControllerConfigurationSnapshot _configuration;
    private int _feedOverridePercent = 100;
    private DateTimeOffset _runtimeUpdatedAt = DateTimeOffset.UtcNow;

    public MockControllerTransport()
    {
        _configuration = GrblSettingsParser.CreateSnapshot(
            Mode,
            "RP23CNC mock controller",
            "grblHAL simulation",
            MockSettings,
            DateTimeOffset.UtcNow);
    }

    public string Mode => "mock";

    public bool HasHardwareAuthority => false;

    public SenderControllerCapabilities Capabilities =>
        SupportedCapabilities;

    public SenderControllerState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    public Task ConnectAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _state = SenderControllerState.Idle;
            _feedOverridePercent = 100;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
            _configuration = _configuration with
            {
                CapturedAt = _runtimeUpdatedAt,
                IsFresh = true,
                Error = null
            };
        }

        return Task.CompletedTask;
    }

    public ControllerConfigurationSnapshot GetControllerConfiguration()
    {
        lock (_gate)
        {
            return _configuration with
            {
                IsFresh = _state != SenderControllerState.Disconnected,
                Error = _state == SenderControllerState.Disconnected
                    ? "Mock controller is disconnected."
                    : null
            };
        }
    }

    public Task<ControllerConfigurationSnapshot> RefreshControllerConfigurationAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _configuration = _configuration with
            {
                CapturedAt = DateTimeOffset.UtcNow,
                IsFresh = _state != SenderControllerState.Disconnected,
                Error = _state == SenderControllerState.Disconnected
                    ? "Mock controller is disconnected."
                    : null
            };
            return Task.FromResult(_configuration);
        }
    }

    public SenderRuntimeControlSnapshot GetRuntimeControls()
    {
        lock (_gate)
        {
            return CreateRuntimeSnapshotLocked();
        }
    }

    public Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
        int percent,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (percent is < 10 or > 200)
        {
            throw new ArgumentOutOfRangeException(
                nameof(percent),
                "Feed override must be between 10 and 200 percent.");
        }

        lock (_gate)
        {
            if (_state is not (SenderControllerState.Run or SenderControllerState.Hold))
            {
                throw new SenderConflictException(
                    $"Feed override is available only while running or held; controller state is {_state}.");
            }

            _feedOverridePercent = percent;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
            return Task.FromResult(CreateRuntimeSnapshotLocked());
        }
    }

    public Task StartAsync(SenderJob job, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_state != SenderControllerState.Idle)
            {
                throw new SenderConflictException(
                    $"Cannot start a simulated job while controller state is {_state}.");
            }

            _state = SenderControllerState.Run;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }

    public Task PauseAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_state != SenderControllerState.Run)
            {
                throw new SenderConflictException(
                    $"Cannot pause while controller state is {_state}.");
            }

            _state = SenderControllerState.Hold;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }

    public async Task<bool> PauseAfterStrokeAsync(
        CancellationToken cancellationToken)
    {
        await PauseAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public Task<bool> WaitForPauseAfterStrokeAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(
                _state == SenderControllerState.Hold);
        }
    }

    public Task ResumeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_state != SenderControllerState.Hold)
            {
                throw new SenderConflictException(
                    $"Cannot resume while controller state is {_state}.");
            }

            _state = SenderControllerState.Run;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_state is not (SenderControllerState.Run or SenderControllerState.Hold))
            {
                throw new SenderConflictException(
                    $"Cannot stop while controller state is {_state}.");
            }

            _state = SenderControllerState.Idle;
            _feedOverridePercent = 100;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }

    public Task NotifyJobCompletedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_state is not (SenderControllerState.Run or SenderControllerState.Hold))
            {
                throw new SenderConflictException(
                    $"Cannot complete a simulated job while controller state is {_state}.");
            }

            _state = SenderControllerState.Idle;
            _feedOverridePercent = 100;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }

    private SenderRuntimeControlSnapshot CreateRuntimeSnapshotLocked()
    {
        return new SenderRuntimeControlSnapshot(
            _feedOverridePercent,
            CanAdjustFeedOverride:
                _state is SenderControllerState.Run or SenderControllerState.Hold,
            CanPause: _state == SenderControllerState.Run,
            CanResume: _state == SenderControllerState.Hold,
            CanStop:
                _state is SenderControllerState.Run or SenderControllerState.Hold,
            IsPersistent: false,
            _runtimeUpdatedAt,
            CanPauseAfterStroke:
                _state == SenderControllerState.Run);
    }
}
