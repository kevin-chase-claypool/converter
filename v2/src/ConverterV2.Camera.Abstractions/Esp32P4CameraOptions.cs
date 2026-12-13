namespace ConverterV2.Camera.Abstractions;

public sealed class Esp32P4CameraOptions
{
    public const string SectionName = "Camera:Esp32P4";

    public bool Enabled { get; set; }

    public string Scheme { get; set; } = "http";

    public string Host { get; set; } = "10.10.10.20";

    public int ControlPort { get; set; } = 80;

    public int StreamPort { get; set; } = 81;

    public string StatusPath { get; set; } = "/api/get_camera_info";

    public string CapturePath { get; set; } = "/api/capture_image";

    public string StreamPath { get; set; } = "/stream";

    public int SourceIndex { get; set; }

    public int HttpTimeoutMs { get; set; } = 5_000;

    public int StaleAfterMs { get; set; } = 10_000;

    public Uri ControlBaseUri => CreateBaseUri(ControlPort);

    public Uri StreamBaseUri => CreateBaseUri(StreamPort);

    public Uri StatusUri => CreateUri(ControlPort, StatusPath);

    public Uri CaptureUri => CreateUri(
        ControlPort,
        $"{CapturePath}?source={SourceIndex}");

    public Uri StreamUri => CreateUri(StreamPort, StreamPath);

    public void Validate()
    {
        if (!string.Equals(Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(Scheme, "https", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"{SectionName}:Scheme must be http or https.");
        }

        if (string.IsNullOrWhiteSpace(Host) ||
            Host.Any(char.IsWhiteSpace) ||
            Host.Contains('/') ||
            Host.Contains('\\'))
        {
            throw new InvalidOperationException(
                $"{SectionName}:Host must contain a hostname or address without a path.");
        }

        ValidatePort(ControlPort, nameof(ControlPort));
        ValidatePort(StreamPort, nameof(StreamPort));
        ValidatePath(StatusPath, nameof(StatusPath));
        ValidatePath(CapturePath, nameof(CapturePath));
        ValidatePath(StreamPath, nameof(StreamPath));
        ArgumentOutOfRangeException.ThrowIfLessThan(SourceIndex, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(HttpTimeoutMs, 100);
        ArgumentOutOfRangeException.ThrowIfLessThan(StaleAfterMs, 100);
    }

    private Uri CreateBaseUri(int port)
    {
        return new UriBuilder(Scheme, Host, port).Uri;
    }

    private Uri CreateUri(int port, string relativePath)
    {
        return new Uri(CreateBaseUri(port), relativePath);
    }

    private void ValidatePort(int value, string property)
    {
        if (value is < 1 or > 65_535)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{property} must be between 1 and 65535.");
        }
    }

    private void ValidatePath(string value, string property)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !value.StartsWith('/') ||
            value.StartsWith("//", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"{SectionName}:{property} must be an absolute path beginning with '/'.");
        }
    }
}
