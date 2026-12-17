using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConverterV2.Host.Services;
using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class CmykPrintPackageUploadPlanTests
{
    [Fact]
    public async Task Manifest_plan_reads_all_four_programs_in_ycmk_order()
    {
        using var fixture = await CreateFixtureAsync();

        var plan = await CmykPrintPackageUploadPlan.FromManifestAsync(
            fixture.ManifestPath,
            "profile-a",
            TestContext.Current.CancellationToken);

        Assert.Equal("art", plan.Name);
        Assert.Equal("art-set.json", plan.ManifestName);
        Assert.Equal("profile-a", plan.ProfileId);
        Assert.Equal(
            "YCMK",
            string.Concat(plan.Programs.Select(program => program.Channel)));
        Assert.Equal(
            new[]
            {
                "art-yellow.gcode",
                "art-cyan.gcode",
                "art-magenta.gcode",
                "art-black.gcode"
            },
            plan.Programs.Select(program => program.Name));
        Assert.Equal("; art Y\nM2\n", plan.Programs[0].GCode);
    }

    [Fact]
    public async Task Manifest_plan_rejects_a_tampered_program()
    {
        using var fixture = await CreateFixtureAsync();
        await File.AppendAllTextAsync(
            fixture.ProgramPaths["Y"],
            "; changed\n",
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            CmykPrintPackageUploadPlan.FromManifestAsync(
                fixture.ManifestPath,
                "profile-a",
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Manifest_plan_rejects_a_profile_mismatch()
    {
        using var fixture = await CreateFixtureAsync();

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            CmykPrintPackageUploadPlan.FromManifestAsync(
                fixture.ManifestPath,
                "profile-b",
                TestContext.Current.CancellationToken));
    }

    private static async Task<PackageFixture> CreateFixtureAsync()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "ConverterV2.PackagePlanTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        var manifestPrograms = new Dictionary<string, object>(
            StringComparer.Ordinal);
        foreach (var channel in SenderPrintPackageContract.OrderedChannels)
        {
            var label = SenderPrintPackageContract.Label(channel)
                .ToLowerInvariant();
            var path = Path.Combine(
                directory,
                $"art-{label}.gcode");
            var content = $"; art {channel}\nM2\n";
            await File.WriteAllTextAsync(
                path,
                content,
                new UTF8Encoding(false),
                TestContext.Current.CancellationToken);
            paths.Add(channel, path);
            var bytes = new UTF8Encoding(false).GetBytes(content);
            manifestPrograms.Add(
                channel.ToLowerInvariant(),
                new
                {
                    path,
                    sha256 = Convert.ToHexString(SHA256.HashData(bytes))
                        .ToLowerInvariant(),
                    bytes = bytes.LongLength
                });
        }

        var manifestPath = Path.Combine(directory, "art-set.json");
        var manifest = JsonSerializer.Serialize(
            new
            {
                kind = "cmyk-print-set",
                version = 1,
                profileId = "profile-a",
                passed = true,
                programs = manifestPrograms
            },
            new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });
        await File.WriteAllTextAsync(
            manifestPath,
            manifest,
            new UTF8Encoding(false),
            TestContext.Current.CancellationToken);
        return new PackageFixture(directory, manifestPath, paths);
    }

    private sealed class PackageFixture(
        string directory,
        string manifestPath,
        IReadOnlyDictionary<string, string> programPaths) : IDisposable
    {
        public string ManifestPath { get; } = manifestPath;

        public IReadOnlyDictionary<string, string> ProgramPaths { get; } =
            programPaths;

        public void Dispose()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
