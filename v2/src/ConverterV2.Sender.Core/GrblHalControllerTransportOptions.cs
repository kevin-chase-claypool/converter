namespace ConverterV2.Sender.Core;

public sealed class GrblHalControllerTransportOptions
{
    public const string SectionName = "Sender:ControllerTransport";

    public bool Enabled { get; set; }

    public bool EnableHardwareAuthority { get; set; }

    public bool EnableRuntimeControls { get; set; }

    public bool EnableCommissioningActions { get; set; }

    public int CommandTimeoutMs { get; set; } = 10_000;

    public int CommissioningTimeoutMs { get; set; } = 600_000;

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

        if (EnableCommissioningActions &&
            (!Enabled || !EnableHardwareAuthority))
        {
            throw new InvalidOperationException(
                $"{SectionName}:EnableCommissioningActions requires {SectionName}:Enabled=true and {SectionName}:EnableHardwareAuthority=true.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(
            CommandTimeoutMs,
            100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            CommandTimeoutMs,
            60_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            CommissioningTimeoutMs,
            1_000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            CommissioningTimeoutMs,
            3_600_000);
    }
}
