namespace ConverterV2.Sender.Core;

public sealed class MockControllerTransport : IControllerTransport
{
    private readonly object _gate = new();
    private SenderControllerState _state = SenderControllerState.Disconnected;

    public string Mode => "mock";

    public bool HasHardwareAuthority => false;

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
        }

        return Task.CompletedTask;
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
        }

        return Task.CompletedTask;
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
        }

        return Task.CompletedTask;
    }
}
