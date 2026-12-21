namespace ConverterV2.Sender.Core;

public sealed class GrblHalControllerTransportOptions
{
    public const string SectionName = "Sender:ControllerTransport";

    public bool Enabled { get; set; }

    public bool EnableHardwareAuthority { get; set; }

    public bool EnableRuntimeControls { get; set; }

    public bool EnableCommissioningActions { get; set; }

    public string ExpectedAssertedInputPinFlags { get; set; } = string.Empty;

    public int CommandTimeoutMs { get; set; } = 10_000;

    public int JobCommandTimeoutMs { get; set; } = 30_000;

    public int JobCompletionTimeoutMs { get; set; } = 600_000;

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

        ValidateExpectedInputPinFlags();

        ArgumentOutOfRangeException.ThrowIfLessThan(
            CommandTimeoutMs,
            100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            CommandTimeoutMs,
            60_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            JobCommandTimeoutMs,
            100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            JobCommandTimeoutMs,
            600_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            JobCompletionTimeoutMs,
            1_000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            JobCompletionTimeoutMs,
            3_600_000);
        ArgumentOutOfRangeException.ThrowIfLessThan(
            CommissioningTimeoutMs,
            1_000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            CommissioningTimeoutMs,
            3_600_000);
    }

    private void ValidateExpectedInputPinFlags()
    {
        var flags = ExpectedAssertedInputPinFlags?.Trim() ?? string.Empty;
        if (flags.Any(flag =>
                flag is < 'A' or > 'Z' ||
                flag == 'P'))
        {
            throw new InvalidOperationException(
                $"{SectionName}:ExpectedAssertedInputPinFlags may contain only uppercase non-probe letters from A-Z; probe P is dynamic and must be omitted.");
        }

        if (flags.Distinct().Count() != flags.Length)
        {
            throw new InvalidOperationException(
                $"{SectionName}:ExpectedAssertedInputPinFlags cannot contain duplicate letters.");
        }
    }
}
