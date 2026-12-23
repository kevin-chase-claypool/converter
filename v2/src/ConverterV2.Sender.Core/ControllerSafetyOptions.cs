namespace ConverterV2.Sender.Core;

public sealed class ControllerSafetyOptions
{
    public const string SectionName = "Sender:Safety";

    public string? ActiveProfileId { get; set; }
}
