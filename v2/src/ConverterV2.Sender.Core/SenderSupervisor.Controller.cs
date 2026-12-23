namespace ConverterV2.Sender.Core;

public sealed partial class SenderSupervisor
{
    public ControllerConfigurationSnapshot GetControllerConfiguration()
    {
        return _transport.GetControllerConfiguration();
    }

    public Task<ControllerConfigurationSnapshot>
        RefreshControllerConfigurationAsync(
            CancellationToken cancellationToken)
    {
        return _transport.RefreshControllerConfigurationAsync(
            cancellationToken);
    }

    public SenderRuntimeControlSnapshot GetRuntimeControls()
    {
        return _transport.GetRuntimeControls();
    }

    public async Task<SenderRuntimeControlSnapshot> PauseActiveJobAsync(
        CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        var jobId = RequireActiveJobId();
        await PauseAsync(jobId, cancellationToken).ConfigureAwait(false);
        return _transport.GetRuntimeControls();
    }

    public async Task<SenderRuntimeControlSnapshot>
        PauseActiveJobAfterStrokeAsync(
            CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        var jobId = RequireActiveJobId();
        await PauseAfterStrokeAsync(jobId, cancellationToken)
            .ConfigureAwait(false);
        return _transport.GetRuntimeControls();
    }

    public async Task<SenderRuntimeControlSnapshot> ResumeActiveJobAsync(
        CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        var jobId = RequireActiveJobId();
        await ResumeAsync(jobId, cancellationToken).ConfigureAwait(false);
        return _transport.GetRuntimeControls();
    }

    public async Task<SenderRuntimeControlSnapshot> StopActiveJobAsync(
        CancellationToken cancellationToken)
    {
        RequireRuntimeControls();
        var jobId = RequireActiveJobId();
        await StopAsync(jobId, cancellationToken).ConfigureAwait(false);
        return _transport.GetRuntimeControls();
    }

    public async Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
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

        EnsureInitialized();
        RequireRuntimeControls();
        if (_transport.State is not
            (SenderControllerState.Run or SenderControllerState.Hold))
        {
            throw new SenderConflictException(
                "Feed override is available only while a job is running or held.");
        }

        var snapshot = await _transport
            .SetFeedOverrideAsync(percent, cancellationToken)
            .ConfigureAwait(false);
        lock (_gate)
        {
            _updatedAt = DateTimeOffset.UtcNow;
            PublishEventLocked("runtime-feed-override");
        }

        return snapshot;
    }

    private void RequireRuntimeControls()
    {
        if (!_transport.Capabilities.CanUseRuntimeControls)
        {
            throw new SenderConflictException(
                "The active controller session does not expose runtime controls.");
        }
    }

    private string RequireActiveJobId()
    {
        EnsureInitialized();
        lock (_gate)
        {
            return _activeJobId ??
                   throw new SenderConflictException(
                       "No active job is available for runtime control.");
        }
    }
}
