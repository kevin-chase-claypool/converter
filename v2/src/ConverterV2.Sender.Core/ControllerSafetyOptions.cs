namespace ConverterV2.Sender.Core;

public sealed class ControllerSafetyOptions
{
    public const string SectionName = "Sender:Safety";

    public string? ActiveProfileId { get; set; }

    public int EvidenceMaxAgeMs { get; set; } = 300_000;

    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            EvidenceMaxAgeMs,
            1_000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            EvidenceMaxAgeMs,
            86_400_000);
    }
}
