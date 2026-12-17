namespace ConverterV2.Sender.Core;

public sealed partial class SenderSupervisor
{
    public async Task<SenderJobSummary> ValidateAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            return await ValidateCoreAsync(
                jobId,
                cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderJobSummary> PreflightAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            return await PreflightCoreAsync(
                jobId,
                cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    public async Task<SenderJobSummary> RecoverInterruptedAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        EnsureInitialized();
        await _operationGate.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                var job = GetRequiredJob(jobId).Summary;
                if (job.State != SenderJobState.Interrupted)
                {
                    throw new SenderConflictException(
                        $"Job {job.Id} cannot recover from state {job.State}.");
                }
            }

            var reasons = await ReadSafetyReasonsAsync(
                jobId,
                cancellationToken);
            if (reasons.Count > 0)
            {
                throw new SenderSafetyBlockedException(reasons);
            }

            return await UpdateJobStateAsync(
                jobId,
                SenderJobState.Stopped,
                setActive: false,
                clearActive: true,
                cancellationToken);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task<SenderJobSummary> ValidateCoreAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var job = GetRequiredJob(jobId).Summary;
            if (job.State is not (SenderJobState.Uploaded or SenderJobState.Stopped))
            {
                throw new SenderConflictException(
                    $"Job {job.Id} cannot validate from state {job.State}.");
            }
        }

        var current = GetJob(jobId);
        try
        {
            await _store.ReadProgramAsync(
                jobId,
                current.Sha256,
                cancellationToken);
        }
        catch
        {
            await FaultJobAsync(jobId, cancellationToken);
            throw;
        }

        return await UpdateJobStateAsync(
            jobId,
            SenderJobState.Validated,
            setActive: false,
            clearActive: false,
            cancellationToken);
    }

    private async Task<SenderJobSummary> PreflightCoreAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var job = GetRequiredJob(jobId).Summary;
            if (job.State != SenderJobState.Validated)
            {
                throw new SenderConflictException(
                    $"Job {job.Id} cannot preflight from state {job.State}.");
            }
        }

        var reasons = await ReadSafetyReasonsAsync(
            jobId,
            cancellationToken);
        if (reasons.Count > 0)
        {
            throw new SenderSafetyBlockedException(reasons);
        }

        return await UpdateJobStateAsync(
            jobId,
            SenderJobState.Ready,
            setActive: false,
            clearActive: false,
            cancellationToken);
    }

    private async Task RequireSafeStartAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        try
        {
            var reasons = await ReadSafetyReasonsAsync(
                jobId,
                cancellationToken);
            if (reasons.Count == 0)
            {
                return;
            }

            await UpdateJobStateAsync(
                jobId,
                SenderJobState.Validated,
                setActive: false,
                clearActive: false,
                cancellationToken);
            throw new SenderSafetyBlockedException(reasons);
        }
        catch (SenderSafetyBlockedException)
        {
            throw;
        }
        catch (Exception exception)
        {
            await UpdateJobStateAsync(
                jobId,
                SenderJobState.Validated,
                setActive: false,
                clearActive: false,
                cancellationToken);
            throw new SenderSafetyBlockedException(
                new[] { $"Safety state unavailable: {exception.Message}" });
        }
    }

    private async Task<IReadOnlyList<string>> ReadSafetyReasonsAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        var job = GetJob(jobId);
        try
        {
            var snapshot = await _safetySource.ReadSnapshotAsync(
                job,
                cancellationToken);
            return MachineSafetyGate.Evaluate(job, snapshot);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new[]
            {
                $"Safety state unavailable: {exception.Message}"
            };
        }
    }
}
