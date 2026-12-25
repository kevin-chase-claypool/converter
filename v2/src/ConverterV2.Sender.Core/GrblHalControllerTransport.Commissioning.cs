namespace ConverterV2.Sender.Core;

public sealed partial class GrblHalControllerTransport
{
    private const string HomeAndRegisterCommand = "G65 P113";
    private const string HomeAndRegisterCompleteMessage =
        "[MSG:P113 HOME + REGISTER wrapper complete]";
    private const string PenUpAndParkCommand = "G65 P116";
    private const string PenUpAndParkCompleteMessage =
        "[MSG:P116 pen-up, home, and park complete]";
    private const int MaximumCommissioningStatusTimeoutMs = 30_000;

    public Task<ControllerCommissioningResult> HomeAndRegisterAsync(
        CancellationToken cancellationToken)
    {
        return RunCommissioningAsync(
            ControllerCommissioningAction.HomeAndRegister,
            HomeAndRegisterCommand,
            HomeAndRegisterCompleteMessage,
            cancellationToken);
    }

    public Task<ControllerCommissioningResult> PenUpAndParkAsync(
        CancellationToken cancellationToken)
    {
        return RunCommissioningAsync(
            ControllerCommissioningAction.PenUpAndPark,
            PenUpAndParkCommand,
            PenUpAndParkCompleteMessage,
            cancellationToken);
    }

    private async Task<ControllerCommissioningResult> RunCommissioningAsync(
        ControllerCommissioningAction action,
        string command,
        string expectedMessage,
        CancellationToken cancellationToken)
    {
        RequireCommissioningActions();
        var observation = GetObservation();
        if (!observation.Connected ||
            !observation.Fresh ||
            observation.State != SenderControllerState.Idle)
        {
            throw new SenderConflictException(
                $"Commissioning action {action} requires a connected, fresh, Idle controller; observed {observation.State}.");
        }

        var inputBaseline = ControllerInputFlags.Evaluate(
            observation.InputPinFlags,
            _options.ExpectedAssertedInputPinFlags);
        if (!inputBaseline.MatchesExactly)
        {
            throw new SenderSafetyBlockedException(
            [
                $"Controller asserted-input baseline mismatch: observed Pn:{inputBaseline.ObservedNonProbeFlags} (probe P excluded), expected exact baseline '{inputBaseline.ExpectedNonProbeFlags}'. Explain the input state and update the verified baseline before commissioning motion."
            ]);
        }

        var client = GetClient();
        await RefreshWorkCoordinateOffsetBestEffortAsync(
            client,
            cancellationToken);
        BeginOperation(
            action == ControllerCommissioningAction.HomeAndRegister
                ? "Home & Register (G65 P113)"
                : "Pen Up & Park (G65 P116)");
        lock (_gate)
        {
            _exclusiveStatusPolling = true;
        }
        try
        {
            client.DrainProtocolMessages();
            await client.SendCommandLineWithoutAcknowledgementAsync(
                command,
                cancellationToken);
            var responses = new List<string>();
            await WaitForCommissioningCompletionAsync(
                client,
                command,
                expectedMessage,
                responses,
                cancellationToken);

            var observedAt = DateTimeOffset.UtcNow;
            _safetyEvidence.RecordCommissioningResult(action, observedAt);
            return new ControllerCommissioningResult(
                action,
                command,
                SenderControllerState.Idle,
                observedAt,
                responses);
        }
        finally
        {
            ClearActiveOperation();
            lock (_gate)
            {
                _exclusiveStatusPolling = false;
            }
        }
    }

    private async Task RefreshWorkCoordinateOffsetBestEffortAsync(
        GrblHalTelnetClient client,
        CancellationToken cancellationToken)
    {
        try
        {
            var lines = await client.SendCommandLineAsync(
                "$#",
                Math.Max(100, Math.Min(_options.CommandTimeoutMs, 4_000)),
                cancellationToken);
            if (!GrblHalStatusParser.TryParseCoordinateSystemOffset(
                    lines,
                    "G54",
                    out var offset) ||
                offset is null)
            {
                return;
            }
            lock (_gate)
            {
                _workCoordinateOffset = offset;
                if (_machinePosition is not null)
                {
                    _workPosition = SubtractPositions(
                        _machinePosition,
                        offset);
                }
            }
        }
        catch (OperationCanceledException) when (
            cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Visual frame alignment is optional; never block a guarded
            // commissioning request because the read-only offset query failed.
        }
    }

    private async Task WaitForCommissioningCompletionAsync(
        GrblHalTelnetClient client,
        string command,
        string expectedMessage,
        ICollection<string> responses,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow +
            TimeSpan.FromMilliseconds(_options.CommissioningTimeoutMs);
        var acknowledgementObserved = responses.Any(response =>
            string.Equals(
                response.Trim(),
                expectedMessage,
                StringComparison.OrdinalIgnoreCase));
        var consecutiveIdleReports = 0;
        while (DateTimeOffset.UtcNow < deadline)
        {
            var remainingMs = (int)Math.Clamp(
                (deadline - DateTimeOffset.UtcNow).TotalMilliseconds,
                100,
                MaximumCommissioningStatusTimeoutMs);
            var statusTimeoutMs = Math.Max(
                _connectionOptions.StatusTimeoutMs,
                remainingMs);
            GrblHalStatusReport? report = null;
            try
            {
                report = await client.PollStatusAsync(
                    cancellationToken,
                    statusTimeoutMs);
                ApplyStatus(report);
            }
            catch (TimeoutException)
            {
                // Homing and expression-macro stages can legitimately pause
                // realtime status replies longer than the normal poll bound.
                // Keep waiting for messages/completion until the
                // commissioning deadline instead of dropping the transport
                // and interrupting the controller macro.
            }
            foreach (var message in client.DrainProtocolMessages())
            {
                responses.Add(message);
                if (string.Equals(
                        message.Trim(),
                        expectedMessage,
                        StringComparison.OrdinalIgnoreCase))
                {
                    acknowledgementObserved = true;
                }
            }

            if (acknowledgementObserved &&
                report?.State == GrblHalControllerState.Idle)
            {
                consecutiveIdleReports++;
                if (consecutiveIdleReports >= 2)
                {
                    return;
                }
            }
            else
            {
                consecutiveIdleReports = 0;
            }

            await Task.Delay(
                Math.Max(50, _connectionOptions.PollIntervalMs),
                cancellationToken);
        }

        throw new TimeoutException(
            $"{command} did not produce '{expectedMessage}' followed by two fresh Idle status reports before the commissioning timeout.");
    }

    private void RequireCommissioningActions()
    {
        if (!_options.EnableCommissioningActions)
        {
            throw new SenderConflictException(
                "Real controller commissioning actions are disabled; Sender:ControllerTransport:EnableCommissioningActions is false.");
        }
    }
}
