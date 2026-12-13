namespace ConverterV2.Sender.Core;

public sealed class GrblHalProbeOptions
{
    public const string SectionName = "Sender:ControllerProbe";

    public bool Enabled { get; set; }

    public string Host { get; set; } = "10.10.10.2";

    public int Port { get; set; } = 23;

    public int PollIntervalMs { get; set; } = 500;

    public int ConnectTimeoutMs { get; set; } = 2_000;

    public int BannerTimeoutMs { get; set; } = 1_000;

    public int StatusTimeoutMs { get; set; } = 1_000;

    public int StaleAfterMs { get; set; } = 2_000;

    public int ReconnectDelayMs { get; set; } = 3_000;

    public string Endpoint => $"{Host}:{Port}";

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host) || Host.Any(char.IsWhiteSpace))
        {
            throw new InvalidOperationException(
                $"{SectionName}:Host must contain a single hostname or address.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(Port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Port, 65_535);
        ArgumentOutOfRangeException.ThrowIfLessThan(PollIntervalMs, 50);
        ArgumentOutOfRangeException.ThrowIfLessThan(ConnectTimeoutMs, 100);
        ArgumentOutOfRangeException.ThrowIfLessThan(BannerTimeoutMs, 100);
        ArgumentOutOfRangeException.ThrowIfLessThan(StatusTimeoutMs, 100);
        ArgumentOutOfRangeException.ThrowIfLessThan(StaleAfterMs, PollIntervalMs);
        ArgumentOutOfRangeException.ThrowIfLessThan(ReconnectDelayMs, 100);
    }
}
