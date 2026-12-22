using ConverterV2.Sender.Core;
using ConverterV2.Workflow;

namespace ConverterV2.Sender.Client;

public sealed class SenderWorkflowActions(ISenderApiClient client)
{
    private readonly ISenderApiClient _client =
        client ?? throw new ArgumentNullException(nameof(client));

    public async Task<SenderJobSummary> UploadAndValidateAsync(
        WorkflowGate gate,
        SenderJobUploadPlan plan,
        CancellationToken cancellationToken)
    {
        RequireUpload(gate);
        await _client.EnsureOwnershipAsync(cancellationToken);
        var uploaded = await _client.UploadAsync(plan, cancellationToken);
        return await EnsureValidatedAsync(
            uploaded,
            cancellationToken);
    }

    public async Task<SenderJobSummary> PreflightAsync(
        WorkflowGate gate,
        string jobId,
        CancellationToken cancellationToken)
    {
        RequireUpload(gate);
        await _client.EnsureOwnershipAsync(cancellationToken);
        var job = await _client.GetJobAsync(
            jobId,
            cancellationToken);
        if (job.State == SenderJobState.Ready)
        {
            return job;
        }
        if (job.State is SenderJobState.Uploaded or SenderJobState.Stopped)
        {
            job = await _client.ValidateAsync(
                jobId,
                cancellationToken);
        }
        if (job.State != SenderJobState.Validated)
        {
            throw new SenderConflictException(
                $"Job {jobId} is {job.State}; Preflight requires Validated.");
        }

        return await _client.PreflightAsync(jobId, cancellationToken);
    }

    public async Task<SenderJobSummary> StartAsync(
        WorkflowGate gate,
        string jobId,
        CancellationToken cancellationToken)
    {
        RequireStart(gate);
        await _client.EnsureOwnershipAsync(cancellationToken);
        var job = await _client.GetJobAsync(jobId, cancellationToken);
        if (job.State == SenderJobState.Validated)
        {
            job = await _client.PreflightAsync(jobId, cancellationToken);
        }

        if (job.State != SenderJobState.Ready)
        {
            throw new SenderConflictException(
                $"Job {jobId} is {job.State}; Start requires a current Ready preflight.");
        }

        return await _client.StartAsync(jobId, cancellationToken);
    }

    public async Task<SenderJobSummary> UploadAndStartAsync(
        WorkflowGate gate,
        SenderJobUploadPlan plan,
        CancellationToken cancellationToken)
    {
        RequireUpload(gate);
        var status = await _client.GetStatusAsync(cancellationToken);
        if (!status.HasHardwareAuthority)
        {
            throw new SenderActionBlockedException(
                "Upload and Start",
                new[]
                {
                    "The sender has not reported authoritative hardware control."
                });
        }

        await _client.EnsureOwnershipAsync(cancellationToken);
        var uploaded = await _client.UploadAsync(plan, cancellationToken);
        var validated = await EnsureValidatedAsync(
            uploaded,
            cancellationToken);
        if (validated.State == SenderJobState.Ready)
        {
            // Start rechecks fresh safety evidence in the sender and
            // downgrades stale Ready jobs before any motion begins.
            return await _client.StartAsync(
                validated.Id,
                cancellationToken);
        }

        var ready = await _client.PreflightAsync(
            validated.Id,
            cancellationToken);
        if (ready.State != SenderJobState.Ready)
        {
            throw new SenderConflictException(
                $"Job {validated.Id} is {ready.State}; Start requires Ready.");
        }

        return await _client.StartAsync(ready.Id, cancellationToken);
    }

    private async Task<SenderJobSummary> EnsureValidatedAsync(
        SenderJobSummary uploaded,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(uploaded);
        return uploaded.State switch
        {
            SenderJobState.Uploaded or SenderJobState.Stopped =>
                await _client.ValidateAsync(
                    uploaded.Id,
                    cancellationToken),
            SenderJobState.Validated or SenderJobState.Ready =>
                uploaded,
            _ => throw new SenderConflictException(
                $"Job {uploaded.Id} is {uploaded.State} and cannot be sent again while in that state.")
        };
    }

    private static void RequireUpload(WorkflowGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        if (!gate.UploadEnabled)
        {
            throw new SenderActionBlockedException(
                "Sender upload",
                gate.UploadReasons);
        }
    }

    private static void RequireStart(WorkflowGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        if (!gate.StartPrintEnabled)
        {
            throw new SenderActionBlockedException(
                "Start Print",
                gate.StartPrintReasons);
        }
    }
}
