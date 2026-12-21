namespace ConverterV2.Sender.Core;

public sealed partial class GrblHalControllerTransport
{
    private const string HomeAndRegisterCommand = "G65 P113";
    private const string HomeAndRegisterCompleteMessage =
        "[MSG:P113 HOME + REGISTER wrapper complete]";
    private const string PenUpAndParkCommand = "G65 P116";
    private const string PenUpAndParkCompleteMessage =
        "[MSG:P116 pen-up, home, and park complete]";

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

        BeginOperation(
            action == ControllerCommissioningAction.HomeAndRegister
                ? "Home & Register (G65 P113)"
                : "Pen Up & Park (G65 P116)");
        try
        {
            var client = GetClient();
            client.DrainProtocolMessages();
            var responses = new List<string>(
                await client.SendCommandLineAsync(
                    command,
                    _options.CommissioningTimeoutMs,
                    cancellationToken));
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
            var report = await client.PollStatusAsync(cancellationToken);
            ApplyStatus(report);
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
                report.State == GrblHalControllerState.Idle)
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
