namespace ConverterV2.Sender.Core;

public sealed partial class SenderSupervisor
{
    private void StartTransportCompletionMonitor(string jobId)
    {
        if (_transport is not IControllerJobCompletionEvidenceSource)
        {
            return;
        }

        _ = MonitorTransportCompletionAsync(jobId);
    }

    private async Task MonitorTransportCompletionAsync(string jobId)
    {
        if (_transport is not IControllerJobCompletionEvidenceSource source)
        {
            return;
        }

        try
        {
            var evidence = await source.WaitForJobCompletionAsync(
                jobId,
                CancellationToken.None).ConfigureAwait(false);
            await AcknowledgeJobCompletionAsync(
                jobId,
                evidence,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (SenderConflictException)
        {
        }
        catch
        {
            var shouldFault = false;
            lock (_gate)
            {
                shouldFault =
                    _activeJobId == jobId &&
                    _jobs.TryGetValue(jobId, out var job) &&
                    job.Summary.State is
                        SenderJobState.Running or SenderJobState.Held;
            }

            if (shouldFault)
            {
                await FaultJobAsync(
                    jobId,
                    CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}
