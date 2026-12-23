using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;

namespace ConverterV2.Host.Services;

public static class CmykPrintPackageUploadPlan
{
    public static async Task<SenderPackageUploadPlan> FromManifestAsync(
        string manifestPath,
        string profileId,
        CancellationToken cancellationToken = default,
        SenderPackagePenChangeMode penChangeMode =
            SenderPackagePenChangeMode.Automatic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        var fullManifestPath = Path.GetFullPath(manifestPath);
        var manifestDirectory = Path.GetDirectoryName(fullManifestPath) ??
                                throw new InvalidDataException(
                                    "CMYK manifest path has no directory.");
        await using var stream = File.OpenRead(fullManifestPath);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken);
        var root = document.RootElement;
        if (!root.TryGetProperty("kind", out var kind) ||
            !string.Equals(
                kind.GetString(),
                "cmyk-print-set",
                StringComparison.Ordinal) ||
            !root.TryGetProperty("passed", out var passed) ||
            passed.ValueKind != JsonValueKind.True)
        {
            throw new InvalidDataException(
                "The selected CMYK manifest is not a passed cmyk-print-set.");
        }

        if (root.TryGetProperty("profileId", out var manifestProfile) &&
            manifestProfile.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(manifestProfile.GetString()) &&
            !string.Equals(
                manifestProfile.GetString()!.Trim(),
                profileId.Trim(),
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"CMYK package profile {manifestProfile.GetString()} does not match sender profile {profileId}.");
        }

        if (!root.TryGetProperty("programs", out var manifestPrograms) ||
            manifestPrograms.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(
                "CMYK manifest does not contain a programs object.");
        }

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var channel in SenderPrintPackageContract.OrderedChannels)
        {
            if (!manifestPrograms.TryGetProperty(
                    channel.ToLowerInvariant(),
                    out var program) ||
                program.ValueKind != JsonValueKind.Object ||
                !program.TryGetProperty("path", out var pathValue) ||
                pathValue.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(pathValue.GetString()) ||
                !program.TryGetProperty("sha256", out var hashValue) ||
                hashValue.ValueKind != JsonValueKind.String ||
                !program.TryGetProperty("bytes", out var bytesValue) ||
                !bytesValue.TryGetInt64(out var expectedBytes))
            {
                throw new InvalidDataException(
                    $"CMYK manifest program {channel} is incomplete.");
            }

            var rawPath = pathValue.GetString()!;
            var programPath = Path.IsPathRooted(rawPath)
                ? Path.GetFullPath(rawPath)
                : Path.GetFullPath(Path.Combine(manifestDirectory, rawPath));
            var bytes = await File.ReadAllBytesAsync(
                programPath,
                cancellationToken);
            var actualHash = Convert.ToHexString(SHA256.HashData(bytes))
                .ToLowerInvariant();
            if (bytes.LongLength != expectedBytes ||
                !string.Equals(
                    actualHash,
                    hashValue.GetString(),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"CMYK program {channel} does not match its manifest hash or byte count.");
            }

            paths.Add(channel, programPath);
        }

        var manifestName = Path.GetFileName(fullManifestPath);
        var packageName = manifestName.EndsWith(
            "-set.json",
            StringComparison.OrdinalIgnoreCase)
            ? manifestName[..^"-set.json".Length]
            : Path.GetFileNameWithoutExtension(fullManifestPath);
        if (string.IsNullOrWhiteSpace(packageName))
        {
            packageName = "CMYK print package";
        }

        return await SenderPackageUploadPlan.FromFilesAsync(
            packageName,
            profileId,
            manifestName,
            paths,
            cancellationToken: cancellationToken,
            penChangeMode: penChangeMode);
    }
}
