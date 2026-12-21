namespace ConverterV2.Sender.Core;

public sealed class GrblHalControllerTransportOptions
{
    public const string SectionName = "Sender:ControllerTransport";

    public bool Enabled { get; set; }

    public bool EnableHardwareAuthority { get; set; }

    public bool EnableRuntimeControls { get; set; }

    public int CommandTimeoutMs { get; set; } = 10_000;

    public void Validate()
    {
        if (EnableHardwareAuthority && !Enabled)
        {
            throw new InvalidOperationException(
                $"{SectionName}:EnableHardwareAuthority requires {SectionName}:Enabled=true.");
        }

        if (EnableRuntimeControls && !Enabled)
        {
            throw new InvalidOperationException(
                $"{SectionName}:EnableRuntimeControls requires {SectionName}:Enabled=true.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(
            CommandTimeoutMs,
            100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            CommandTimeoutMs,
            60_000);
    }
}
