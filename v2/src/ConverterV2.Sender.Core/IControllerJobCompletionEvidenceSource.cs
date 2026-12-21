namespace ConverterV2.Sender.Core;

public interface IControllerJobCompletionEvidenceSource
{
    Task<SenderJobCompletionEvidence> WaitForJobCompletionAsync(
        string jobId,
        CancellationToken cancellationToken);
}
