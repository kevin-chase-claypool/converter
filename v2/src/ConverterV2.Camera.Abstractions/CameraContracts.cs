namespace ConverterV2.Camera.Abstractions;

public enum CameraConnectionState
{
    Disabled,
    Unreachable,
    Ready,
    Streaming,
    Capturing,
    Stale,
    Fault
}

public sealed record CameraResolution(int Width, int Height);

public sealed record CameraQualityRange(
    int Minimum,
    int Maximum,
    int Step,
    int? Default);

public sealed record CameraImageFormat(
    int Id,
    string Description,
    CameraQualityRange? Quality);

public sealed record CameraSource(
    int Index,
    string? Name,
    CameraResolution CurrentResolution,
    double CurrentFrameRate,
    int CurrentImageFormat,
    double? CurrentQuality,
    IReadOnlyList<CameraImageFormat> ImageFormats,
    Uri PreviewUri);

public sealed record CameraDeviceSnapshot(
    bool Enabled,
    CameraConnectionState ConnectionState,
    string Endpoint,
    IReadOnlyList<CameraSource> Sources,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? LastResponseAt,
    bool IsFresh,
    string? LastError);

public sealed record CameraStillMetadata(
    int SourceIndex,
    string ContentType,
    long ContentLength,
    DateTimeOffset ReceivedAt,
    long? DeviceUptimeMilliseconds,
    string? CaptureId);

public sealed class CameraStill : IAsyncDisposable
{
    public CameraStill(Stream content, CameraStillMetadata metadata)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    public Stream Content { get; }

    public CameraStillMetadata Metadata { get; }

    public ValueTask DisposeAsync()
    {
        return Content.DisposeAsync();
    }
}

public interface ICameraStatusSource
{
    ValueTask<CameraDeviceSnapshot?> ReadSnapshotAsync(
        CancellationToken cancellationToken);
}

public interface ICameraStillSource
{
    Task<CameraStill> CaptureStillAsync(
        int sourceIndex,
        CancellationToken cancellationToken);
}

public interface ICameraPreviewSource
{
    Task<Stream> OpenPreviewStreamAsync(
        int sourceIndex,
        CancellationToken cancellationToken);
}
