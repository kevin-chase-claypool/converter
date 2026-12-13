using System.IO;
using ConverterV2.Camera.Abstractions;

namespace ConverterV2.Tests;

public sealed class CameraDeviceContractTests
{
    [Fact]
    public void Default_camera_options_are_disabled_and_match_waveshare_ports()
    {
        var options = new Esp32P4CameraOptions();

        options.Validate();

        Assert.False(options.Enabled);
        Assert.Equal("10.10.10.20", options.Host);
        Assert.Equal(80, options.ControlPort);
        Assert.Equal(81, options.StreamPort);
        Assert.Equal(
            "http://10.10.10.20/api/get_camera_info",
            options.StatusUri.AbsoluteUri);
        Assert.Equal(
            "http://10.10.10.20/api/capture_image?source=0",
            options.CaptureUri.AbsoluteUri);
        Assert.Equal(
            "http://10.10.10.20:81/stream",
            options.StreamUri.AbsoluteUri);
    }

    [Fact]
    public void Camera_options_reject_path_in_host_and_relative_api_paths()
    {
        var hostWithPath = new Esp32P4CameraOptions
        {
            Host = "10.10.10.20/admin"
        };
        var relativeStatus = new Esp32P4CameraOptions
        {
            StatusPath = "api/get_camera_info"
        };

        Assert.Throws<InvalidOperationException>(hostWithPath.Validate);
        Assert.Throws<InvalidOperationException>(relativeStatus.Validate);
    }

    [Fact]
    public async Task Camera_still_owns_its_content_stream()
    {
        var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var still = new CameraStill(
            stream,
            new CameraStillMetadata(
                0,
                "image/jpeg",
                3,
                DateTimeOffset.UtcNow,
                1234,
                "capture-1"));

        await still.DisposeAsync();

        Assert.False(stream.CanRead);
    }
}
