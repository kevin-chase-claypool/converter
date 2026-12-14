using System.IO;
using ConverterV2.Host.Services;
using ConverterV2.NativePlanning;

namespace ConverterV2.Tests;

public sealed class CmykInkProfileTests
{
    [Fact]
    public void Calibration_profile_loads_measured_transmittances()
    {
        var profile =
            CmykInkProfileService.Load(
                ProfilePath);

        Assert.Equal(
            "cmyk-ink-profile.json",
            profile.Name);
        var cyan = Assert.IsType<
            CmykWorkspaceInkTransmittance>(
            profile.Cyan);
        var magenta = Assert.IsType<
            CmykWorkspaceInkTransmittance>(
            profile.Magenta);
        var yellow = Assert.IsType<
            CmykWorkspaceInkTransmittance>(
            profile.Yellow);
        var black = Assert.IsType<
            CmykWorkspaceInkTransmittance>(
            profile.Black);
        Assert.Equal(0.12, cyan.Red);
        Assert.Equal(0.62, cyan.Green);
        Assert.Equal(0.9, cyan.Blue);
        Assert.Equal(0.9, magenta.Red);
        Assert.Equal(0.92, yellow.Green);
        Assert.Equal(0.27, black.Blue);

        var mapped = profile.ToTransmittances();
        Assert.Equal(4, mapped.Count);
        Assert.Equal(
            [0.12, 0.62, 0.9],
            mapped[CmykChannel.Cyan]);
        Assert.Equal(
            [0.25, 0.24, 0.27],
            mapped[CmykChannel.Black]);

        var partial =
            new CmykWorkspaceInkProfile(
                "Partial",
                new CmykWorkspaceInkTransmittance(
                    0.0,
                    0.5,
                    1.25),
                null,
                null,
                null);
        CmykInkProfileService.Validate(partial);
        var partialMapped =
            partial.ToTransmittances();
        Assert.Single(partialMapped);
        Assert.Equal(
            [1e-4, 0.5, 1.0],
            partialMapped[CmykChannel.Cyan]);
    }

    [Fact]
    public void Ink_profile_validation_rejects_bad_files_and_values()
    {
        CmykInkProfileService.Validate(null);
        Assert.Throws<InvalidDataException>(
            () => CmykInkProfileService.Validate(
                new CmykWorkspaceInkProfile(
                    "",
                    new CmykWorkspaceInkTransmittance(
                        0.2,
                        0.3,
                        0.4),
                    null,
                    null,
                    null)));
        Assert.Throws<InvalidDataException>(
            () => CmykInkProfileService.Validate(
                new CmykWorkspaceInkProfile(
                    "Empty",
                    null,
                    null,
                    null,
                    null)));
        Assert.Throws<InvalidDataException>(
            () => CmykInkProfileService.Validate(
                new CmykWorkspaceInkProfile(
                    "NaN",
                    new CmykWorkspaceInkTransmittance(
                        double.NaN,
                        0.3,
                        0.4),
                    null,
                    null,
                    null)));
        Assert.Throws<InvalidDataException>(
            () => CmykInkProfileService.Validate(
                new CmykWorkspaceInkProfile(
                    "Too high",
                    new CmykWorkspaceInkTransmittance(
                        1.6,
                        0.3,
                        0.4),
                    null,
                    null,
                    null)));
        Assert.Throws<InvalidDataException>(
            () => CmykInkProfileService.Validate(
                new CmykWorkspaceInkProfile(
                    "Negative",
                    new CmykWorkspaceInkTransmittance(
                        -0.01,
                        0.3,
                        0.4),
                    null,
                    null,
                    null)));

        var directory = Path.Combine(
            Path.GetTempPath(),
            $"converter-v2-ink-profile-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(
                directory,
                "invalid-profile.json");
            foreach (var content in new[]
                     {
                         "{ \"kind\": \"cmyk-ink-profile\"",
                         """
                         {"kind":"wrong","version":1,"inks":{"c":[0.1,0.2,0.3]}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","version":2,"inks":{"c":[0.1,0.2,0.3]}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","inks":{"c":[0.1,0.2,0.3]}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","version":1,"inks":{}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","version":1,"inks":{"x":[0.1,0.2,0.3]}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","version":1,"inks":{"c":[0.1,0.2]}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","version":1,"inks":{"c":[0.1,0.2,1.6]}}
                         """,
                         """
                         {"kind":"cmyk-ink-profile","version":1,"inks":{"c":[0.1,-0.2,0.3]}}
                         """
                     })
            {
                File.WriteAllText(path, content);
                Assert.Throws<InvalidDataException>(
                    () => CmykInkProfileService.Load(
                        path));
            }
        }
        finally
        {
            Directory.Delete(
                directory,
                recursive: true);
        }
    }

    private static string ProfilePath =>
        Path.Combine(
            FixturePaths.Directory,
            "cmyk-ink-profile.json");
}
