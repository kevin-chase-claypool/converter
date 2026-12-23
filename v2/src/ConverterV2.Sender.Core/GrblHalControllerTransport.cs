using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ConverterV2.Sender.Core;

public sealed partial class GrblHalControllerTransport :
    IControllerTransport,
    IControllerObservationSource,
    IControllerSafetyEvidenceSource,
    IControllerCommissioningTransport,
    IControllerJobCompletionEvidenceSource,
    IControllerJobCompletionTransport,
    IAsyncDisposable
{
    private const byte FeedOverrideReset = 0x90;
    private const byte FeedOverridePlusTen = 0x91;
    private const byte FeedOverrideMinusTen = 0x92;
    private const byte FeedOverridePlusOne = 0x93;
    private const byte FeedOverrideMinusOne = 0x94;
    private const byte FeedHold = (byte)'!';
    private const byte CycleStart = (byte)'~';
    private const byte SoftReset = 0x18;
    private static readonly double[] RegistrationPreservingGCodes =
        [0, 1, 2, 3, 4, 17, 21, 53, 54, 65, 90, 94];
    private static readonly double[] RegistrationPreservingMCodes =
        [2, 3, 5, 30, 64, 65];

    private readonly object _gate = new();
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly GrblHalProbeOptions _connectionOptions;
    private readonly GrblHalControllerTransportOptions _options;
    private readonly ControllerSafetyEvidenceTracker _safetyEvidence = new();
    private GrblHalTelnetClient? _client;
    private CancellationTokenSource? _lifetime;
    private CancellationTokenSource? _jobCancellation;
    private Task? _pollTask;
    private Task? _jobTask;
    private TaskCompletionSource<SenderJobCompletionEvidence>? _jobCompletion;
    private string? _jobCompletionId;
    private DateTimeOffset? _verifiedCompletionObservedAt;
    private bool _verifiedCompletionPreservesRegistration = true;
    private bool _pauseAfterStrokeRequested;
    private bool _pausedAfterStroke;
    private TaskCompletionSource<bool>? _pauseAfterStrokeReached;
    private TaskCompletionSource? _pauseAfterStrokeGate;
    private string? _pauseAfterStrokeJobId;
    private bool _activeJobCanPauseAfterStroke;
    private SenderControllerState _state = SenderControllerState.Disconnected;
    private ControllerConfigurationSnapshot _configuration;
    private int _feedOverridePercent = 100;
    private DateTimeOffset _runtimeUpdatedAt = DateTimeOffset.UtcNow;
    private DateTimeOffset? _lastStatusAt;
    private GrblHalStatusReport? _lastReport;
    private GrblHalMachinePosition? _machinePosition;
    private GrblHalMachinePosition? _workCoordinateOffset;
    private GrblHalMachinePosition? _workPosition;
    private bool _exclusiveStatusPolling;
    private string? _banner;
    private string? _lastError;
    private string? _activeOperation;
    private DateTimeOffset? _operationStartedAt;
    private long _activeJobCompletedCommands;
    private long _activeJobTotalCommands;
    private ControllerToolState _activeJobToolState =
        ControllerToolState.Unknown;
    private ControllerJobStreamPhase _activeJobStreamPhase =
        ControllerJobStreamPhase.Unknown;
    private ControllerJobCommandKind _activeJobCommandKind =
        ControllerJobCommandKind.Unknown;
    private long _activeJobCommandIndex;
    private DateTimeOffset? _activeJobPhaseStartedAt;
    private readonly Queue<long> _recentJobAcknowledgements = new();
    private readonly long[] _activeJobCommandTotals =
        new long[Enum.GetValues<ControllerJobCommandKind>().Length];
    private readonly long[] _activeJobCommandCompleted =
        new long[Enum.GetValues<ControllerJobCommandKind>().Length];
    private readonly long[] _activeJobCommandSamples =
        new long[Enum.GetValues<ControllerJobCommandKind>().Length];
    private readonly double[] _activeJobCommandLatencyMs =
        new double[Enum.GetValues<ControllerJobCommandKind>().Length];
    private double _activeJobCommandsPerSecond;
    private double _activeJobAcknowledgementLatencyMs;
    private bool _disposed;
    private long _configurationRevision;

    public GrblHalControllerTransport(
        GrblHalProbeOptions connectionOptions,
        GrblHalControllerTransportOptions options)
    {
        _connectionOptions = connectionOptions ??
            throw new ArgumentNullException(nameof(connectionOptions));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _connectionOptions.Validate();
        _options.Validate();
        _configuration = GrblSettingsParser.CreateSnapshot(
            Mode,
            "RP23CNC grblHAL",
            null,
            [],
            DateTimeOffset.UtcNow,
            revision: 1);
        _configurationFailed = true;
    }

    private bool _configurationFailed { get; set; }

    public string Mode => "grblhal-telnet";

    public bool HasHardwareAuthority =>
        _options.EnableHardwareAuthority &&
        IsConnectedAndFresh();

    public SenderControllerCapabilities Capabilities =>
        new(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: _options.EnableRuntimeControls,
            CanStartMotion: _options.EnableHardwareAuthority,
            CanRunCommissioningActions: _options.EnableCommissioningActions);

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

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_client is not null)
            {
                return;
            }

            var client = await GrblHalTelnetClient.ConnectAsync(
                _connectionOptions,
                cancellationToken);
            lock (_gate)
            {
                _client = client;
                _banner = client.Banner;
                _lastError = null;
                _lastReport = null;
                _machinePosition = null;
                _workCoordinateOffset = null;
                _workPosition = null;
                _exclusiveStatusPolling = false;
                _lifetime = new CancellationTokenSource();
            }

            var report = await client.PollStatusAsync(cancellationToken);
            ApplyStatus(report);
            await RefreshControllerConfigurationAsync(cancellationToken);
            var lifetime = GetLifetime();
            _pollTask = Task.Run(
                () => PollLoopAsync(client, lifetime.Token),
                CancellationToken.None);
        }
        finally
        {
            _connectGate.Release();
        }
    }

    public ControllerConfigurationSnapshot GetControllerConfiguration()
    {
        lock (_gate)
        {
            return _configuration with
            {
                IsFresh = _state != SenderControllerState.Disconnected &&
                          !_configurationFailed,
                Error = _configurationFailed
                    ? _lastError ?? "Controller settings have not been read."
                    : null
            };
        }
    }

    public async Task<ControllerConfigurationSnapshot>
        RefreshControllerConfigurationAsync(
            CancellationToken cancellationToken)
    {
        var client = GetClient();
        try
        {
            var lines = await client.SendCommandLineAsync(
                "$$",
                _options.CommandTimeoutMs,
                cancellationToken);
            ControllerConfigurationSnapshot snapshot;
            lock (_gate)
            {
                snapshot = GrblSettingsParser.CreateSnapshot(
                    Mode,
                    "RP23CNC grblHAL",
                    _banner,
                    lines,
                    DateTimeOffset.UtcNow,
                    checked(++_configurationRevision));
                _configuration = snapshot;
                _configurationFailed = false;
            }
            return snapshot;
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException)
        {
            lock (_gate)
            {
                _configurationFailed = true;
                _lastError = $"Controller settings read failed: {exception.Message}";
                _configuration = _configuration with
                {
                    IsFresh = false,
                    Error = _lastError
                };
                return _configuration;
            }
        }
    }

    public SenderRuntimeControlSnapshot GetRuntimeControls()
    {
        lock (_gate)
        {
            return CreateRuntimeSnapshotLocked();
        }
    }

    public async Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
        int percent,
        CancellationToken cancellationToken)
    {
        if (percent is < 10 or > 200)
        {
            throw new ArgumentOutOfRangeException(
                nameof(percent),
                "Feed override must be between 10 and 200 percent.");
        }
        RequireRuntimeControls();
        var state = State;
        if (state is not (SenderControllerState.Run or SenderControllerState.Hold))
        {
            throw new SenderConflictException(
                $"Feed override is available only while running or held; controller state is {state}.");
        }

        var client = GetClient();
        var current = GetRuntimeControls().FeedOverridePercent;
        if (current != percent)
        {
            if (percent == 100)
            {
                await client.SendRealtimeByteAsync(
                    FeedOverrideReset,
                    cancellationToken);
            }
            else
            {
                await SendOverrideStepsAsync(
                    client,
                    current,
                    percent,
                    cancellationToken);
            }
        }

        var report = await PollUntilAsync(
            candidate => candidate.FeedOverridePercent == percent,
            cancellationToken);
        ApplyStatus(report);
        return GetRuntimeControls();
    }

    public async Task StartAsync(
        SenderJob job,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!_options.EnableHardwareAuthority)
        {
            throw new SenderConflictException(
                "Real controller motion is disabled; Sender:ControllerTransport:EnableHardwareAuthority is false.");
        }
        if (State != SenderControllerState.Idle)
        {
            throw new SenderConflictException(
                $"Cannot start a job while controller state is {State}.");
        }
        var lines = job.GCode
            .Split('\n', StringSplitOptions.None)
            .Select(line => line.TrimEnd('\r'))
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToArray();
        if (lines.Length == 0)
        {
            throw new ArgumentException(
                "The uploaded G-code contains no command lines.",
                nameof(job));
        }
        var commandTotals = CountJobCommandKinds(lines);

        var client = GetClient();
        var lifetime = GetLifetime();
        _safetyEvidence.RecordJobStarting();
        var completion = new TaskCompletionSource<SenderJobCompletionEvidence>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationTokenSource jobCancellation;
        lock (_gate)
        {
            _jobCancellation?.Cancel();
            _jobCancellation?.Dispose();
            jobCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            _jobCancellation = jobCancellation;
            _jobCompletion = completion;
            _jobCompletionId = job.Summary.Id;
            _verifiedCompletionObservedAt = null;
            _verifiedCompletionPreservesRegistration = true;
            _pauseAfterStrokeRequested = false;
            _pausedAfterStroke = false;
            _pauseAfterStrokeReached = null;
            _pauseAfterStrokeGate = null;
            _pauseAfterStrokeJobId = job.Summary.Id;
            _activeJobCanPauseAfterStroke = false;
            _activeOperation = $"Running {job.Summary.Name}";
            _operationStartedAt = DateTimeOffset.UtcNow;
            _activeJobCompletedCommands = 0;
            _activeJobTotalCommands = lines.Length;
            _activeJobToolState = ControllerToolState.Unknown;
            _activeJobStreamPhase = ControllerJobStreamPhase.Queued;
            _activeJobCommandKind = ControllerJobCommandKind.Unknown;
            _activeJobCommandIndex = 0;
            _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
            _recentJobAcknowledgements.Clear();
            Array.Copy(
                commandTotals,
                _activeJobCommandTotals,
                commandTotals.Length);
            Array.Clear(_activeJobCommandCompleted);
            Array.Clear(_activeJobCommandSamples);
            Array.Clear(_activeJobCommandLatencyMs);
            _activeJobCommandsPerSecond = 0;
            _activeJobAcknowledgementLatencyMs = 0;
            _state = SenderControllerState.Run;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        var started = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _jobTask = Task.Run(
            () => StreamJobAsync(
                client,
                lines,
                started,
                completion,
                jobCancellation.Token),
            CancellationToken.None);
        try
        {
            await started.Task.WaitAsync(
                TimeSpan.FromMilliseconds(_options.CommandTimeoutMs),
                cancellationToken);
        }
        catch
        {
            jobCancellation.Cancel();
            throw;
        }
    }

    public async Task PauseAsync(CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        TaskCompletionSource<bool>? reached;
        lock (_gate)
        {
            if (_pausedAfterStroke)
            {
                return;
            }
            _pauseAfterStrokeRequested = false;
            reached = _pauseAfterStrokeReached;
            _pauseAfterStrokeReached = null;
        }
        reached?.TrySetResult(false);
        if (State != SenderControllerState.Run)
        {
            throw new SenderConflictException(
                $"Cannot pause while controller state is {State}.");
        }
        var client = GetClient();
        await client.SendRealtimeByteAsync(
            FeedHold,
            cancellationToken);
        var report = await PollUntilAsync(
            candidate => candidate.State == GrblHalControllerState.Hold,
            cancellationToken);
        ApplyStatus(report);
    }

    public Task<bool> PauseAfterStrokeAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireRuntimeControls();
        lock (_gate)
        {
            if (_jobCompletionId is null ||
                _jobCancellation is null ||
                _state != SenderControllerState.Run)
            {
                throw new SenderConflictException(
                    $"Pause after stroke requires a running job; controller state is {_state}.");
            }
            if (!_activeJobCanPauseAfterStroke)
            {
                throw new SenderConflictException(
                    "Pause after stroke requires a P115-acknowledged pen-clear boundary in the active program.");
            }
            if (_pausedAfterStroke)
            {
                return Task.FromResult(true);
            }
            _pauseAfterStrokeReached ??=
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            _pauseAfterStrokeJobId = _jobCompletionId;
            _pauseAfterStrokeRequested = true;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.FromResult(true);
    }

    public Task<bool> WaitForPauseAfterStrokeAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        Task<bool> reached;
        lock (_gate)
        {
            if (!string.Equals(
                    _pauseAfterStrokeJobId,
                    jobId,
                    StringComparison.Ordinal) ||
                _pauseAfterStrokeReached is null)
            {
                throw new SenderConflictException(
                    $"Job {jobId} has no pending pause-after-stroke request.");
            }
            reached = _pauseAfterStrokeReached.Task;
        }

        return reached.WaitAsync(cancellationToken);
    }

    public async Task ResumeAsync(CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        TaskCompletionSource? gate;
        lock (_gate)
        {
            gate = _pausedAfterStroke
                ? _pauseAfterStrokeGate
                : null;
            if (gate is not null)
            {
                _pauseAfterStrokeGate = null;
                _pausedAfterStroke = false;
                _pauseAfterStrokeRequested = false;
                _activeJobStreamPhase =
                    ControllerJobStreamPhase.Streaming;
                _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
                _runtimeUpdatedAt = DateTimeOffset.UtcNow;
            }
        }
        if (gate is not null)
        {
            gate.TrySetResult();
            return;
        }
        if (State != SenderControllerState.Hold)
        {
            throw new SenderConflictException(
                $"Cannot resume while controller state is {State}.");
        }
        var client = GetClient();
        await client.SendRealtimeByteAsync(
            CycleStart,
            cancellationToken);
        var report = await PollUntilAsync(
            candidate => candidate.State == GrblHalControllerState.Run,
            cancellationToken);
        ApplyStatus(report);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        CancellationTokenSource? jobCancellation;
        bool pausedAfterStroke;
        lock (_gate)
        {
            jobCancellation = _jobCancellation;
            pausedAfterStroke = _pausedAfterStroke;
        }
        if (!pausedAfterStroke &&
            State is not (SenderControllerState.Run or SenderControllerState.Hold))
        {
            throw new SenderConflictException(
                $"Cannot stop while controller state is {State}.");
        }
        ResetPauseAfterStroke(reached: false);
        jobCancellation?.Cancel();
        if (pausedAfterStroke &&
            State == SenderControllerState.Idle)
        {
            CompleteStoppedTransportState();
            return;
        }
        var client = GetClient();
        await client.SendRealtimeByteAsync(
            FeedHold,
            cancellationToken);
        _ = await PollUntilAsync(
            candidate => candidate.State == GrblHalControllerState.Hold,
            cancellationToken);
        await client.SendRealtimeByteAsync(
            SoftReset,
            cancellationToken);
        var report = await PollUntilAsync(
            candidate => candidate.State == GrblHalControllerState.Idle,
            cancellationToken);
        ApplyStatus(report);
        CompleteStoppedTransportState();
    }

    private void CompleteStoppedTransportState()
    {
        _safetyEvidence.InvalidateAll();
        lock (_gate)
        {
            _activeOperation = null;
            _operationStartedAt = null;
            _activeJobToolState = ControllerToolState.Unknown;
            _activeJobStreamPhase = ControllerJobStreamPhase.Stopped;
            _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
            _feedOverridePercent = 100;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }
    }

    public ControllerProbeSnapshot GetProbeSnapshot()
    {
        lock (_gate)
        {
            var fresh = _state != SenderControllerState.Disconnected &&
                        _lastStatusAt is not null &&
                        DateTimeOffset.UtcNow - _lastStatusAt <=
                        TimeSpan.FromMilliseconds(
                            _connectionOptions.StaleAfterMs);
            return new ControllerProbeSnapshot(
                "grblhal-telnet-controller",
                Enabled: true,
                fresh
                    ? ControllerProbeConnectionState.Connected
                    : ControllerProbeConnectionState.Disconnected,
                _connectionOptions.Endpoint,
                _banner,
                _lastReport?.State ?? GrblHalControllerState.Unknown,
                _lastReport?.RawState,
                _machinePosition,
                DateTimeOffset.UtcNow,
                _lastStatusAt,
                fresh,
                _lastError,
                _activeOperation,
                _operationStartedAt,
                _workCoordinateOffset,
                _workPosition,
                _activeJobTotalCommands > 0
                    ? (int)Math.Clamp(
                        (_activeJobCompletedCommands * 100L) /
                        _activeJobTotalCommands,
                        0,
                        100)
                    : null,
                _activeJobTotalCommands > 0
                    ? _activeJobCompletedCommands
                    : null,
                _activeJobTotalCommands > 0
                    ? _activeJobTotalCommands
                    : null,
                _activeOperation is null
                    ? null
                    : _activeJobToolState,
                _activeJobStreamPhase,
                _activeJobCommandIndex > 0
                    ? _activeJobCommandIndex
                    : null,
                _activeJobCommandKind,
                _activeJobPhaseStartedAt,
                _activeJobCommandsPerSecond > 0
                    ? _activeJobCommandsPerSecond
                    : null,
                _activeJobAcknowledgementLatencyMs > 0
                    ? _activeJobAcknowledgementLatencyMs
                    : null,
                _safetyEvidence.GetSnapshot(),
                CreateCommandPhaseTelemetryLocked(),
                _pauseAfterStrokeRequested,
                _pausedAfterStroke);
        }
    }

    private IReadOnlyList<ControllerCommandPhaseTelemetry>
        CreateCommandPhaseTelemetryLocked()
    {
        var phases = new List<ControllerCommandPhaseTelemetry>();
        foreach (var kind in Enum.GetValues<ControllerJobCommandKind>())
        {
            var index = (int)kind;
            if (_activeJobCommandTotals[index] <= 0)
            {
                continue;
            }

            phases.Add(new ControllerCommandPhaseTelemetry(
                kind,
                _activeJobCommandTotals[index],
                _activeJobCommandCompleted[index],
                _activeJobCommandSamples[index],
                _activeJobCommandSamples[index] > 0
                    ? _activeJobCommandLatencyMs[index]
                    : null));
        }

        return phases;
    }

    public ControllerObservationSnapshot GetObservation()
    {
        lock (_gate)
        {
            var fresh = _state != SenderControllerState.Disconnected &&
                        _lastStatusAt is not null &&
                        DateTimeOffset.UtcNow - _lastStatusAt <=
                        TimeSpan.FromMilliseconds(
                            _connectionOptions.StaleAfterMs);
            return new ControllerObservationSnapshot(
                Connected:
                    fresh && _state != SenderControllerState.Disconnected,
                Fresh: fresh,
                _state,
                _machinePosition,
                _lastReport?.InputPinFlags,
                _lastStatusAt ?? _runtimeUpdatedAt,
                ControllerInputFlags.NormalizeExpectedBaseline(
                    _options.ExpectedAssertedInputPinFlags));
        }
    }

    public ControllerSafetyEvidenceSnapshot GetSafetyEvidence()
    {
        return _safetyEvidence.GetSnapshot();
    }

    public Task<SenderJobCompletionEvidence> WaitForJobCompletionAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        Task<SenderJobCompletionEvidence> completion;
        lock (_gate)
        {
            if (!string.Equals(
                    _jobCompletionId,
                    jobId,
                    StringComparison.Ordinal) ||
                _jobCompletion is null)
            {
                throw new SenderConflictException(
                    $"Job {jobId} is not the active real-controller job.");
            }

            completion = _jobCompletion.Task;
        }

        return completion.WaitAsync(cancellationToken);
    }

    public Task NotifyJobCompletedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset? completedAt;
        bool preservesRegistration;
        lock (_gate)
        {
            completedAt = _verifiedCompletionObservedAt;
            preservesRegistration =
                _verifiedCompletionPreservesRegistration;
            _verifiedCompletionObservedAt = null;
            _verifiedCompletionPreservesRegistration = true;
        }

        if (completedAt is { } observedAt)
        {
            if (preservesRegistration)
            {
                _safetyEvidence.RecordVerifiedJobCompletion(observedAt);
            }
            else
            {
                _safetyEvidence.InvalidateAll();
            }
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        CancellationTokenSource? lifetime;
        CancellationTokenSource? jobCancellation;
        GrblHalTelnetClient? client;
        lock (_gate)
        {
            lifetime = _lifetime;
            jobCancellation = _jobCancellation;
            client = _client;
            _client = null;
        }
        lifetime?.Cancel();
        jobCancellation?.Cancel();
        if (_jobTask is not null)
        {
            try
            {
                await _jobTask;
            }
            catch (OperationCanceledException)
            {
            }
        }
        if (_pollTask is not null)
        {
            try
            {
                await _pollTask;
            }
            catch (OperationCanceledException)
            {
            }
        }
        if (client is not null)
        {
            await client.DisposeAsync();
        }
        jobCancellation?.Dispose();
        lifetime?.Dispose();
        _connectGate.Dispose();
    }

    private async Task PollLoopAsync(
        GrblHalTelnetClient client,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(
                    _connectionOptions.PollIntervalMs,
                    cancellationToken);
                bool exclusive;
                lock (_gate)
                {
                    exclusive = _exclusiveStatusPolling;
                }
                if (exclusive)
                {
                    continue;
                }
                var report = await client.PollStatusAsync(cancellationToken);
                ApplyStatus(report);
            }
            catch (OperationCanceledException) when (
                cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _safetyEvidence.InvalidateAll();
                GrblHalTelnetClient? disconnectedClient = null;
                CancellationTokenSource? disconnectedLifetime = null;
                CancellationTokenSource? disconnectedJob = null;
                lock (_gate)
                {
                    _lastError = exception.Message;
                    _state = SenderControllerState.Disconnected;
                    if (ReferenceEquals(_client, client))
                    {
                        _client = null;
                        disconnectedClient = client;
                        disconnectedLifetime = _lifetime;
                        _lifetime = null;
                        disconnectedJob = _jobCancellation;
                    }
                }
                disconnectedLifetime?.Cancel();
                disconnectedJob?.Cancel();
                if (disconnectedClient is not null)
                {
                    await disconnectedClient.DisposeAsync();
                }
                disconnectedLifetime?.Dispose();
                return;
            }
        }
    }

    private async Task StreamJobAsync(
        GrblHalTelnetClient client,
        IReadOnlyList<string> lines,
        TaskCompletionSource started,
        TaskCompletionSource<SenderJobCompletionEvidence> completion,
        CancellationToken cancellationToken)
    {
        try
        {
            var preservesMachineRegistration =
                lines.All(IsRegistrationPreservingJobCommand);
            var hasClearBoundary = HasClearBoundary(lines);
            lock (_gate)
            {
                _activeJobCanPauseAfterStroke = hasClearBoundary;
            }
            var penClear = false;
            var penCommandClear = false;
            var toolState = ControllerToolState.Unknown;
            GrblHalMachinePosition? parkTarget = null;
            var finalCommand = string.Empty;
            for (var index = 0; index < lines.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await PauseAtStrokeBoundaryIfRequestedAsync(
                    toolState,
                    cancellationToken);
                var commandKind = ClassifyJobCommand(
                    lines[index],
                    toolState);
                var commandStartedAt = Stopwatch.GetTimestamp();
                var responses = await client.SendCommandLineAsync(
                    lines[index],
                    _options.JobCommandTimeoutMs,
                    cancellationToken);
                ObserveJobCommand(
                    lines[index],
                    responses,
                    ref penClear,
                    ref penCommandClear,
                    ref toolState,
                    ref parkTarget);
                lock (_gate)
                {
                    _activeJobCompletedCommands = index + 1;
                    _activeJobCommandIndex = index + 1;
                    _activeJobStreamPhase =
                        ControllerJobStreamPhase.Streaming;
                    if (_activeJobCommandKind != commandKind)
                    {
                        _activeJobCommandKind = commandKind;
                        _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
                    }
                    _activeJobToolState = toolState;
                    RecordJobAcknowledgement(
                        commandStartedAt,
                        Stopwatch.GetTimestamp(),
                        commandKind);
                }
                finalCommand = lines[index];
                if (index == 0)
                {
                    started.TrySetResult();
                }
            }

            lock (_gate)
            {
                _activeJobStreamPhase =
                    ControllerJobStreamPhase.Draining;
                _activeJobCommandKind =
                    ControllerJobCommandKind.Other;
                _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
            }
            var report = await PollUntilAsync(
                candidate => candidate.State == GrblHalControllerState.Idle,
                cancellationToken,
                _options.JobCompletionTimeoutMs);
            ApplyStatus(report);
            var parked = IsAtParkTarget(
                report.MachinePosition,
                parkTarget);
            var completedAt = DateTimeOffset.UtcNow;
            var evidence = new SenderJobCompletionEvidence(
                ProgramEndedNormally: IsProgramEnd(finalCommand),
                SenderDrained: true,
                ControllerIdle: report.State == GrblHalControllerState.Idle,
                PenClear: penClear,
                Parked: parked,
                completedAt);
            lock (_gate)
            {
                _verifiedCompletionObservedAt =
                    evidence.MissingReasons.Count == 0
                        ? completedAt
                        : null;
                _verifiedCompletionPreservesRegistration =
                    preservesMachineRegistration;
                _activeJobCompletedCommands = lines.Count;
                _activeOperation = null;
                _operationStartedAt = null;
                _activeJobToolState = ControllerToolState.Unknown;
                _activeJobStreamPhase =
                    ControllerJobStreamPhase.Completed;
                _activeJobCommandKind =
                    ControllerJobCommandKind.Other;
                _activeJobPhaseStartedAt = completedAt;
                _feedOverridePercent = 100;
                _runtimeUpdatedAt = DateTimeOffset.UtcNow;
            }
            ResetPauseAfterStroke(reached: false);
            completion.TrySetResult(evidence);
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            started.TrySetCanceled(cancellationToken);
            completion.TrySetCanceled(cancellationToken);
            ResetPauseAfterStroke(reached: false);
            ClearActiveOperation();
            lock (_gate)
            {
                _verifiedCompletionObservedAt = null;
                _verifiedCompletionPreservesRegistration = true;
                _activeJobStreamPhase =
                    ControllerJobStreamPhase.Stopped;
                _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
            }
        }
        catch (Exception exception)
        {
            started.TrySetException(exception);
            completion.TrySetException(exception);
            ResetPauseAfterStroke(reached: false);
            _safetyEvidence.InvalidateAll();
            ClearActiveOperation();
            lock (_gate)
            {
                _verifiedCompletionObservedAt = null;
                _verifiedCompletionPreservesRegistration = true;
                _activeJobStreamPhase =
                    ControllerJobStreamPhase.Faulted;
                _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
                _lastError = exception.Message;
                _state = exception is GrblHalProtocolException
                    ? SenderControllerState.Alarm
                    : SenderControllerState.Disconnected;
            }
        }
    }

    private void RecordJobAcknowledgement(
        long commandStartedAt,
        long acknowledgedAt,
        ControllerJobCommandKind commandKind)
    {
        var latencyMs = Stopwatch.GetElapsedTime(
            commandStartedAt,
            acknowledgedAt).TotalMilliseconds;
        var kindIndex = (int)commandKind;
        _activeJobCommandCompleted[kindIndex]++;
        _activeJobCommandSamples[kindIndex]++;
        _activeJobCommandLatencyMs[kindIndex] =
            _activeJobCommandSamples[kindIndex] == 1
                ? latencyMs
                : (_activeJobCommandLatencyMs[kindIndex] * 0.8) +
                  (latencyMs * 0.2);
        _activeJobAcknowledgementLatencyMs =
            _activeJobAcknowledgementLatencyMs <= 0
                ? latencyMs
                : (_activeJobAcknowledgementLatencyMs * 0.8) +
                  (latencyMs * 0.2);
        _recentJobAcknowledgements.Enqueue(acknowledgedAt);
        var cutoff = acknowledgedAt -
            (long)(Stopwatch.Frequency * 10.0);
        while (_recentJobAcknowledgements.Count > 0 &&
               _recentJobAcknowledgements.Peek() < cutoff)
        {
            _recentJobAcknowledgements.Dequeue();
        }
        if (_recentJobAcknowledgements.Count >= 2)
        {
            var first = _recentJobAcknowledgements.Peek();
            var spanSeconds =
                (acknowledgedAt - first) /
                (double)Stopwatch.Frequency;
            _activeJobCommandsPerSecond = spanSeconds > 0.001
                ? (_recentJobAcknowledgements.Count - 1) /
                  spanSeconds
                : 0;
        }
    }

    private static bool HasClearBoundary(
        IReadOnlyList<string> lines)
    {
        var penClearPending = false;
        foreach (var line in lines)
        {
            var command = StripComments(line).Trim();
            if (command.Length == 0)
            {
                continue;
            }
            if (IsWord(command, 'M', 3))
            {
                penClearPending = false;
                continue;
            }
            if (IsWord(command, 'M', 5))
            {
                penClearPending = true;
                continue;
            }
            if (penClearPending &&
                IsWord(command, 'G', 65) &&
                IsWord(command, 'P', 115) &&
                (IsWord(command, 'Q', 0) ||
                 IsWord(command, 'Q', 1)))
            {
                return true;
            }
        }

        return false;
    }

    private async Task PauseAtStrokeBoundaryIfRequestedAsync(
        ControllerToolState toolState,
        CancellationToken cancellationToken)
    {
        TaskCompletionSource? gate;
        TaskCompletionSource<bool>? reached;
        lock (_gate)
        {
            if (!_pauseAfterStrokeRequested ||
                toolState != ControllerToolState.Clear)
            {
                return;
            }
            _pauseAfterStrokeRequested = false;
            _pausedAfterStroke = true;
            gate = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _pauseAfterStrokeGate = gate;
            reached = _pauseAfterStrokeReached;
            _activeJobStreamPhase =
                ControllerJobStreamPhase.Holding;
            _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
            _runtimeUpdatedAt = DateTimeOffset.UtcNow;
        }

        reached?.TrySetResult(true);
        await gate.Task.WaitAsync(cancellationToken);
    }

    private void ResetPauseAfterStroke(bool reached)
    {
        TaskCompletionSource<bool>? reachedSource;
        TaskCompletionSource? gate;
        lock (_gate)
        {
            _pauseAfterStrokeRequested = false;
            _pausedAfterStroke = false;
            _activeJobCanPauseAfterStroke = false;
            reachedSource = _pauseAfterStrokeReached;
            gate = _pauseAfterStrokeGate;
            _pauseAfterStrokeReached = null;
            _pauseAfterStrokeGate = null;
        }

        reachedSource?.TrySetResult(reached);
        if (gate is not null &&
            !gate.Task.IsCompleted)
        {
            gate.TrySetCanceled();
        }
    }

    private static ControllerJobCommandKind ClassifyJobCommand(
        string line,
        ControllerToolState toolState)
    {
        var command = StripComments(line).Trim();
        if (command.Length == 0)
        {
            return ControllerJobCommandKind.Other;
        }
        if (IsWord(command, 'M', 3) ||
            IsWord(command, 'M', 5) ||
            (IsWord(command, 'G', 65) &&
             IsWord(command, 'P', 115)))
        {
            return ControllerJobCommandKind.Tool;
        }
        if (IsWord(command, 'G', 4))
        {
            return ControllerJobCommandKind.Dwell;
        }
        if (IsWord(command, 'G', 0))
        {
            return ControllerJobCommandKind.Travel;
        }
        if (IsWord(command, 'G', 1) ||
            IsWord(command, 'G', 2) ||
            IsWord(command, 'G', 3))
        {
            return toolState is ControllerToolState.Engaged or
                ControllerToolState.Clearing
                ? ControllerJobCommandKind.Draw
                : ControllerJobCommandKind.Travel;
        }
        return ControllerJobCommandKind.Other;
    }

    private static long[] CountJobCommandKinds(
        IReadOnlyList<string> lines)
    {
        var totals = new long[
            Enum.GetValues<ControllerJobCommandKind>().Length];
        var toolState = ControllerToolState.Unknown;
        var penCommandClear = false;
        foreach (var line in lines)
        {
            totals[(int)ClassifyJobCommand(line, toolState)]++;
            var command = StripComments(line).Trim();
            if (IsWord(command, 'M', 3))
            {
                toolState = ControllerToolState.Engaging;
                penCommandClear = false;
            }
            else if (IsWord(command, 'M', 5))
            {
                toolState = ControllerToolState.Clearing;
                penCommandClear = true;
            }
            else if (IsWord(command, 'G', 65) &&
                     IsWord(command, 'P', 115))
            {
                if (IsWord(command, 'Q', 0))
                {
                    toolState = ControllerToolState.Clear;
                }
                else if (IsWord(command, 'Q', 1))
                {
                    toolState = penCommandClear
                        ? ControllerToolState.Clear
                        : ControllerToolState.Engaged;
                }
            }
        }
        return totals;
    }

    private static void ObserveJobCommand(
        string line,
        IReadOnlyList<string> responses,
        ref bool penClear,
        ref bool penCommandClear,
        ref ControllerToolState toolState,
        ref GrblHalMachinePosition? parkTarget)
    {
        var command = StripComments(line).Trim();
        if (command.Length == 0)
        {
            return;
        }

        if (IsWord(command, 'M', 3))
        {
            penClear = false;
            penCommandClear = false;
            toolState = ControllerToolState.Engaging;
        }

        if (IsWord(command, 'M', 5))
        {
            penClear = false;
            penCommandClear = true;
            toolState = ControllerToolState.Clearing;
        }

        var p115Acknowledged = responses.Any(response =>
            string.Equals(
                response.Trim(),
                "[MSG:P115 toolhead completion acknowledged]",
                StringComparison.OrdinalIgnoreCase));
        if (p115Acknowledged &&
            IsWord(command, 'G', 65) &&
            IsWord(command, 'P', 115))
        {
            if (IsWord(command, 'Q', 0))
            {
                penClear = true;
                toolState = ControllerToolState.Clear;
            }
            else if (IsWord(command, 'Q', 1))
            {
                if (penCommandClear)
                {
                    penClear = true;
                    toolState = ControllerToolState.Clear;
                }
                else
                {
                    toolState = ControllerToolState.Engaged;
                }
            }
        }

        if (TryGetG53ParkTarget(command, out var target))
        {
            parkTarget = target;
        }
    }

    private static bool IsProgramEnd(string line)
    {
        var command = StripComments(line).Trim();
        return IsWord(command, 'M', 2) ||
               IsWord(command, 'M', 30);
    }

    private static bool TryGetG53ParkTarget(
        string command,
        out GrblHalMachinePosition? target)
    {
        target = null;
        if (!IsWord(command, 'G', 53))
        {
            return false;
        }

        double? x = null;
        double? y = null;
        foreach (var token in command.Split(
                     ' ',
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length < 2 ||
                !double.TryParse(
                    token.AsSpan(1),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var value))
            {
                continue;
            }

            if (char.ToUpperInvariant(token[0]) == 'X')
            {
                x = value;
            }
            else if (char.ToUpperInvariant(token[0]) == 'Y')
            {
                y = value;
            }
        }

        if (x is null || y is null)
        {
            return false;
        }

        target = new GrblHalMachinePosition(x, y, null, null, null);
        return true;
    }

    private static bool IsAtParkTarget(
        GrblHalMachinePosition? position,
        GrblHalMachinePosition? target)
    {
        const double toleranceMm = 0.25;
        return position?.X is { } x &&
               position.Y is { } y &&
               target?.X is { } targetX &&
               target.Y is { } targetY &&
               Math.Abs(x - targetX) <= toleranceMm &&
               Math.Abs(y - targetY) <= toleranceMm;
    }

    private static bool IsWord(
        string command,
        char letter,
        double value)
    {
        foreach (var token in command.Split(
                     ' ',
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length < 2 ||
                char.ToUpperInvariant(token[0]) !=
                    char.ToUpperInvariant(letter) ||
                !double.TryParse(
                    token.AsSpan(1),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var parsed))
            {
                continue;
            }

            if (Math.Abs(parsed - value) <= 1e-9)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsRegistrationPreservingJobCommand(string line)
    {
        var command = StripComments(line).Trim();
        if (command.Length == 0)
        {
            return true;
        }

        var gCodes = new List<double>();
        var pValues = new List<double>();
        foreach (var token in command.Split(
                     ' ',
                     StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length < 2 ||
                !double.TryParse(
                    token.AsSpan(1),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var value))
            {
                return false;
            }

            var letter = char.ToUpperInvariant(token[0]);
            if (letter == 'G')
            {
                if (!RegistrationPreservingGCodes.Any(
                        allowed =>
                            Math.Abs(allowed - value) <= 1e-9))
                {
                    return false;
                }
                gCodes.Add(value);
                continue;
            }

            if (letter == 'M')
            {
                if (!RegistrationPreservingMCodes.Any(
                        allowed =>
                            Math.Abs(allowed - value) <= 1e-9))
                {
                    return false;
                }
                continue;
            }

            if (letter == 'P')
            {
                pValues.Add(value);
                continue;
            }

            if ("XYZABCFIJKQRSTDHLW".IndexOf(letter) < 0)
            {
                return false;
            }
        }

        return !gCodes.Any(code =>
                Math.Abs(code - 65) <= 1e-9) ||
            (pValues.Count > 0 &&
             pValues.All(value =>
                 Math.Abs(value - 115) <= 1e-9));
    }

    private static string StripComments(string line)
    {
        var output = new StringBuilder(line.Length);
        var depth = 0;
        foreach (var character in line)
        {
            if (character == '(')
            {
                depth++;
                continue;
            }

            if (character == ')')
            {
                if (depth > 0)
                {
                    depth--;
                }

                continue;
            }

            if (depth == 0)
            {
                output.Append(character);
            }
        }

        return output.ToString();
    }

    private void BeginOperation(string operation)
    {
        lock (_gate)
        {
            _activeOperation = operation;
            _operationStartedAt = DateTimeOffset.UtcNow;
        }
    }

    private void ClearActiveOperation()
    {
        lock (_gate)
        {
            _activeOperation = null;
            _operationStartedAt = null;
            _activeJobToolState = ControllerToolState.Unknown;
        }
    }

    private async Task<GrblHalStatusReport> PollUntilAsync(
        Func<GrblHalStatusReport, bool> predicate,
        CancellationToken cancellationToken,
        int? timeoutMs = null)
    {
        var client = GetClient();
        var deadline = DateTimeOffset.UtcNow +
            TimeSpan.FromMilliseconds(
                timeoutMs ?? _options.CommandTimeoutMs);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var report = await client.PollStatusAsync(cancellationToken);
            ApplyStatus(report);
            if (predicate(report))
            {
                return report;
            }
            await Task.Delay(25, cancellationToken);
        }
        throw new TimeoutException(
            $"Controller did not reach the requested state at {_connectionOptions.Endpoint}.");
    }

    private static async Task SendOverrideStepsAsync(
        GrblHalTelnetClient client,
        int current,
        int target,
        CancellationToken cancellationToken)
    {
        var difference = target - current;
        var direction = Math.Sign(difference);
        var remaining = Math.Abs(difference);
        while (remaining >= 10)
        {
            await client.SendRealtimeByteAsync(
                direction > 0
                    ? FeedOverridePlusTen
                    : FeedOverrideMinusTen,
                cancellationToken);
            remaining -= 10;
        }
        while (remaining > 0)
        {
            await client.SendRealtimeByteAsync(
                direction > 0
                    ? FeedOverridePlusOne
                    : FeedOverrideMinusOne,
                cancellationToken);
            remaining--;
        }
    }

    private void ApplyStatus(GrblHalStatusReport report)
    {
        var state = report.State switch
        {
            GrblHalControllerState.Idle => SenderControllerState.Idle,
            GrblHalControllerState.Run => SenderControllerState.Run,
            GrblHalControllerState.Hold => SenderControllerState.Hold,
            GrblHalControllerState.Alarm => SenderControllerState.Alarm,
            _ => SenderControllerState.Disconnected
        };
        lock (_gate)
        {
            _lastReport = report;
            if (report.MachinePosition is not null)
            {
                _machinePosition = report.MachinePosition;
            }
            if (report.WorkCoordinateOffset is not null)
            {
                _workCoordinateOffset = report.WorkCoordinateOffset;
            }
            if (report.WorkPosition is not null)
            {
                _workPosition = report.WorkPosition;
            }
            else if (_machinePosition is not null &&
                     _workCoordinateOffset is not null)
            {
                _workPosition = SubtractPositions(
                    _machinePosition,
                    _workCoordinateOffset);
            }
            _lastStatusAt = DateTimeOffset.UtcNow;
            _state = state;
            _lastError = null;
            if (_activeOperation?.StartsWith(
                    "Running ",
                    StringComparison.Ordinal) == true)
            {
                if (state == SenderControllerState.Hold &&
                    _activeJobStreamPhase ==
                    ControllerJobStreamPhase.Streaming)
                {
                    _activeJobStreamPhase =
                        ControllerJobStreamPhase.Holding;
                    _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
                }
                else if (state == SenderControllerState.Run &&
                         _activeJobStreamPhase ==
                         ControllerJobStreamPhase.Holding)
                {
                    _activeJobStreamPhase =
                        ControllerJobStreamPhase.Streaming;
                    _activeJobPhaseStartedAt = DateTimeOffset.UtcNow;
                }
            }
            if (report.FeedOverridePercent is { } percent)
            {
                _feedOverridePercent = Math.Clamp(percent, 10, 200);
                _runtimeUpdatedAt = DateTimeOffset.UtcNow;
            }
        }
        if (state is SenderControllerState.Disconnected or
            SenderControllerState.Alarm)
        {
            _safetyEvidence.InvalidateAll();
        }
    }

    private SenderRuntimeControlSnapshot CreateRuntimeSnapshotLocked()
    {
        var enabled = _options.EnableRuntimeControls;
        return new SenderRuntimeControlSnapshot(
            _feedOverridePercent,
            CanAdjustFeedOverride:
                enabled &&
                _state is SenderControllerState.Run or SenderControllerState.Hold,
            CanPause:
                enabled &&
                _state == SenderControllerState.Run &&
                !_pausedAfterStroke,
            CanResume:
                enabled &&
                (_state == SenderControllerState.Hold ||
                 _pausedAfterStroke),
            CanStop:
                enabled &&
                (_state is SenderControllerState.Run or
                    SenderControllerState.Hold ||
                 _pausedAfterStroke),
            IsPersistent: false,
            _runtimeUpdatedAt,
            CanPauseAfterStroke:
                enabled &&
                _state == SenderControllerState.Run &&
                _activeJobCanPauseAfterStroke &&
                !_pauseAfterStrokeRequested &&
                !_pausedAfterStroke,
            PauseAfterStrokePending: _pauseAfterStrokeRequested,
            PausedAfterStroke: _pausedAfterStroke);
    }

    private static GrblHalMachinePosition SubtractPositions(
        GrblHalMachinePosition left,
        GrblHalMachinePosition right) =>
        new(
            Subtract(left.X, right.X),
            Subtract(left.Y, right.Y),
            Subtract(left.Z, right.Z),
            Subtract(left.A, right.A),
            Subtract(left.B, right.B));

    private static double? Subtract(double? left, double? right) =>
        left is null || right is null
            ? null
            : left.Value - right.Value;

    private void RequireRuntimeControls()
    {
        if (!_options.EnableRuntimeControls)
        {
            throw new SenderConflictException(
                "Real controller runtime controls are disabled; Sender:ControllerTransport:EnableRuntimeControls is false.");
        }
    }

    private bool IsConnectedAndFresh()
    {
        lock (_gate)
        {
            return _state != SenderControllerState.Disconnected &&
                   _lastStatusAt is not null &&
                   DateTimeOffset.UtcNow - _lastStatusAt <=
                   TimeSpan.FromMilliseconds(
                       _connectionOptions.StaleAfterMs);
        }
    }

    private GrblHalTelnetClient GetClient()
    {
        lock (_gate)
        {
            return _client ??
                   throw new InvalidOperationException(
                       "The grblHAL controller is not connected.");
        }
    }

    private CancellationTokenSource GetLifetime()
    {
        lock (_gate)
        {
            return _lifetime ??
                   throw new InvalidOperationException(
                       "The grblHAL controller is not connected.");
        }
    }
}
