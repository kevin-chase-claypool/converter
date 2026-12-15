using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConverterV2.Planning;

namespace ConverterV2.NativePlanning;

public interface ICmykPublicationFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    void CreateDirectory(string path);

    Task WriteAllTextAsync(
        string path,
        string content,
        CancellationToken cancellationToken);

    void FlushToDisk(string path);

    void MoveFile(string source, string destination);

    void DeleteFile(string path);

    void DeleteDirectory(string path);
}

public sealed class CmykSetPublisher
{
    private static readonly UTF8Encoding Utf8NoBom =
        new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly ICmykPublicationFileSystem _fileSystem;

    public CmykSetPublisher(
        ICmykPublicationFileSystem? fileSystem = null)
    {
        _fileSystem =
            fileSystem ??
            new PhysicalCmykPublicationFileSystem();
    }

    public async Task<CmykPublicationResult> PublishAsync(
        CmykSetPublicationRequest request,
        CancellationToken cancellationToken = default,
        IProgress<PlanningProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(
            request.BaseOutputPath);
        ArgumentNullException.ThrowIfNull(request.Programs);
        ArgumentNullException.ThrowIfNull(request.Profile);
        ValidateInkProfileEvidence(
            request.InkProfileEvidence);
        cancellationToken.ThrowIfCancellationRequested();
        const int progressTotal = 7;
        var progressCompleted = 0;
        progress?.Report(
            new PlanningProgress(
                "Auditing CMYK set for publication",
                progressCompleted,
                progressTotal));

        var channelErrors = new List<string>();
        CmykSetIdentityValidator.ValidateChannels(
            request.Programs,
            channelErrors);
        if (channelErrors.Count > 0)
        {
            throw new ArgumentException(
                string.Join(" ", channelErrors),
                nameof(request));
        }

        var auditOptions = request.AuditOptions;
        if (request.SharedATrajectoryEvidence is { } trajectoryEvidence)
        {
            if (request.SharedThetaTrajectory is not null &&
                !string.Equals(
                    trajectoryEvidence.ScheduleIdentity,
                    request.SharedThetaTrajectory.Identity,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Shared A program evidence does not match the supplied shared trajectory.");
            }
            auditOptions =
                (auditOptions ?? new CmykSetAuditOptions()) with
                {
                    ExpectedSharedATrajectoryEvidence =
                        trajectoryEvidence
                };
        }
        var audit = CmykSetAuditor.Audit(
            request.Programs,
            request.Profile,
            auditOptions,
            cancellationToken: cancellationToken);
        if (!audit.Passed)
        {
            throw new CmykPublicationBlockedException(audit);
        }
        if (request.SharedThetaTrajectory is not null &&
            !string.Equals(
                audit.Identity.AScheduleIdentity,
                request.SharedThetaTrajectory.Identity,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Shared A trajectory evidence does not match the audited G-code schedule identity.");
        }
        cancellationToken.ThrowIfCancellationRequested();
        progressCompleted++;

        var basePath = Path.GetFullPath(
            request.BaseOutputPath);
        var outputDirectory =
            Path.GetDirectoryName(basePath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            throw new ArgumentException(
                "CMYK set base output path must include a directory.",
                nameof(request));
        }
        var stem = Path.GetFileName(basePath);
        foreach (var extension in new[]
                 {
                     ".gcode",
                     ".nc",
                     ".tap"
                 })
        {
            if (stem.EndsWith(
                    extension,
                    StringComparison.OrdinalIgnoreCase))
            {
                stem = stem[..^extension.Length];
                break;
            }
        }
        if (string.IsNullOrWhiteSpace(stem))
        {
            throw new ArgumentException(
                "CMYK set base output path has no file stem.",
                nameof(request));
        }

        var targets = CmykSetContract.Channels
            .ToDictionary(
                channel => channel,
                channel => Path.Combine(
                    outputDirectory,
                    $"{stem}-{CmykSetContract.Label(channel).ToLowerInvariant()}.gcode"));
        var manifestPath =
            Path.Combine(
                outputDirectory,
                $"{stem}-set.json");
        if (targets.Values
                .Append(manifestPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() !=
            targets.Count + 1)
        {
            throw new InvalidOperationException(
                "CMYK publication output paths are not unique.");
        }
        foreach (var target in targets.Values)
        {
            if (_fileSystem.DirectoryExists(target))
            {
                throw new IOException(
                    $"CMYK output target is a directory: {target}");
            }
        }
        if (_fileSystem.DirectoryExists(manifestPath))
        {
            throw new IOException(
                $"CMYK manifest target is a directory: {manifestPath}");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _fileSystem.CreateDirectory(outputDirectory);
        var transactionId =
            Convert.ToHexStringLower(
                RandomNumberGenerator.GetBytes(12));
        var stagingDirectory = Path.Combine(
            outputDirectory,
            $".{stem}-cmyk-stage-{transactionId}");
        var backupDirectory = Path.Combine(
            outputDirectory,
            $".{stem}-cmyk-backup-{transactionId}");
        _fileSystem.CreateDirectory(stagingDirectory);
        _fileSystem.CreateDirectory(backupDirectory);

        var stagedPrograms = new Dictionary<
            CmykChannel,
            string>();
        var published = new List<CmykPublishedProgram>();
        try
        {
            foreach (var channel in CmykSetContract.Channels)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(
                    new PlanningProgress(
                        $"Publishing {CmykSetContract.Label(channel)} program",
                        progressCompleted,
                        progressTotal));
                var gcode = request.Programs[channel];
                var stagedPath = Path.Combine(
                    stagingDirectory,
                    Path.GetFileName(targets[channel]));
                await WriteDurablyAsync(
                    stagedPath,
                    gcode,
                    cancellationToken).ConfigureAwait(false);
                stagedPrograms[channel] = stagedPath;
                var bytes = Utf8NoBom.GetBytes(gcode);
                published.Add(
                    new CmykPublishedProgram(
                        channel,
                        targets[channel],
                        Convert.ToHexStringLower(
                            SHA256.HashData(bytes)),
                        bytes.LongLength));
                progressCompleted++;
            }

            var manifest = CreateManifest(
                request,
                audit,
                targets,
                published,
                transactionId,
                DateTimeOffset.UtcNow);
            var stagedManifest = Path.Combine(
                stagingDirectory,
                Path.GetFileName(manifestPath));
            progress?.Report(
                new PlanningProgress(
                    "Publishing CMYK set manifest",
                    progressCompleted,
                    progressTotal));
            await WriteDurablyAsync(
                stagedManifest,
                JsonSerializer.Serialize(
                    manifest,
                    JsonOptions) + "\n",
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            progressCompleted++;
            progress?.Report(
                new PlanningProgress(
                    "Committing CMYK set",
                    progressCompleted,
                    progressTotal));

            Commit(
                stagedPrograms,
                targets,
                stagedManifest,
                manifestPath,
                backupDirectory);
        }
        catch (CmykPublicationRollbackIncompleteException)
        {
            TryDeleteDirectory(stagingDirectory);
            throw;
        }
        catch
        {
            TryDeleteDirectory(stagingDirectory);
            TryDeleteDirectory(backupDirectory);
            throw;
        }

        TryDeleteDirectory(stagingDirectory);
        TryDeleteDirectory(backupDirectory);
        progressCompleted++;
        progress?.Report(
            new PlanningProgress(
                "CMYK set published",
                progressCompleted,
                progressTotal));
        return new CmykPublicationResult(
            manifestPath,
            published,
            audit,
            transactionId);
    }

    private async Task WriteDurablyAsync(
        string path,
        string content,
        CancellationToken cancellationToken)
    {
        await _fileSystem.WriteAllTextAsync(
            path,
            content,
            cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        _fileSystem.FlushToDisk(path);
    }

    private void Commit(
        IReadOnlyDictionary<CmykChannel, string> stagedPrograms,
        IReadOnlyDictionary<CmykChannel, string> targets,
        string stagedManifest,
        string manifestPath,
        string backupDirectory)
    {
        var backups = new List<(string Original, string Backup)>();
        var installed = new List<string>();
        try
        {
            foreach (var target in targets.Values.Append(manifestPath))
            {
                if (!_fileSystem.FileExists(target))
                {
                    continue;
                }
                var backup = Path.Combine(
                    backupDirectory,
                    Path.GetFileName(target));
                _fileSystem.MoveFile(target, backup);
                backups.Add((target, backup));
            }

            foreach (var channel in CmykSetContract.Channels)
            {
                _fileSystem.MoveFile(
                    stagedPrograms[channel],
                    targets[channel]);
                installed.Add(targets[channel]);
            }
            _fileSystem.MoveFile(
                stagedManifest,
                manifestPath);
            installed.Add(manifestPath);
        }
        catch (Exception exception)
        {
            var rollbackErrors = new List<string>();
            foreach (var target in installed.AsEnumerable().Reverse())
            {
                try
                {
                    if (_fileSystem.FileExists(target))
                    {
                        _fileSystem.DeleteFile(target);
                    }
                }
                catch (Exception rollback)
                {
                    rollbackErrors.Add(
                        $"delete {target}: {rollback.Message}");
                }
            }
            foreach (var (original, backup) in
                     backups.AsEnumerable().Reverse())
            {
                try
                {
                    if (_fileSystem.FileExists(backup))
                    {
                        _fileSystem.MoveFile(backup, original);
                    }
                }
                catch (Exception rollback)
                {
                    rollbackErrors.Add(
                        $"restore {original}: {rollback.Message}");
                }
            }
            if (rollbackErrors.Count > 0)
            {
                throw new CmykPublicationRollbackIncompleteException(
                    "CMYK set publication failed and rollback was incomplete.",
                    new AggregateException(
                        [
                            exception,
                            .. rollbackErrors.Select(
                                message => new IOException(message))
                        ]));
            }
            throw new IOException(
                "CMYK set publication failed; the prior set was restored.",
                exception);
        }
    }

    private static object CreateManifest(
        CmykSetPublicationRequest request,
        CmykSetAuditReport audit,
        IReadOnlyDictionary<CmykChannel, string> targets,
        IReadOnlyList<CmykPublishedProgram> published,
        string transactionId,
        DateTimeOffset publishedAt)
    {
        var profile = PlannerSettingsProfiles.ResolveForPython(
            request.Profile);
        var sharedTrajectory =
            request.SharedThetaTrajectory is { } schedule
                ? new
                {
                    kind = "shared-a-trajectory",
                    fingerprint = schedule.Fingerprint,
                    peakBedDeg = schedule.PeakDegrees,
                    travelBedDeg = schedule.TravelDegrees,
                    maxStepDeg = schedule.MaximumStepDegrees,
                    angleDeg = schedule.AngleDegrees,
                    identity = schedule.Identity
                }
                : null;
        return new
        {
            kind = "cmyk-print-set",
            version = 1,
            transactionId,
            publishedAtUtc = publishedAt.ToUniversalTime()
                .ToString("O"),
            sourcePath = string.IsNullOrWhiteSpace(request.SourcePath)
                ? null
                : Path.GetFullPath(request.SourcePath),
            profileId = profile.ProfileId,
            settingsFingerprint = profile.Fingerprint,
            physicalOverlay = audit.PhysicalOverlay,
            passed = audit.Passed,
            auditScope = audit.Scope,
            aTrajectoryMode =
                sharedTrajectory is null
                    ? null
                    : "shared_paper_x_schedule",
            sharedAExactTrajectory = sharedTrajectory,
            sharedAProgramEvidence =
                request.SharedATrajectoryEvidence is { } trajectoryEvidence
                    ? new
                    {
                        trajectoryEvidence.ScheduleIdentity,
                        trajectoryEvidence.CoordinateDecimalPlaces,
                        drawMoveCounts =
                            trajectoryEvidence.DrawMoveCounts.ToDictionary(
                                pair =>
                                    CmykSetContract.ShortName(pair.Key),
                                pair => pair.Value),
                        drawASequenceHashes =
                            trajectoryEvidence.DrawASequenceHashes.ToDictionary(
                                pair =>
                                    CmykSetContract.ShortName(pair.Key),
                                pair => pair.Value)
                    }
                    : null,
            inkProfile =
                request.InkProfileEvidence is { } inkProfile
                    ? new
                    {
                        name = inkProfile.Name,
                        transmittances =
                            inkProfile.Transmittances.ToDictionary(
                                pair =>
                                    CmykSetContract.ShortName(
                                        pair.Key),
                                pair => pair.Value)
                    }
                    : null,
            identity = new
            {
                referenceChannel = audit.Identity.ReferenceChannel is null
                    ? null
                    : CmykSetContract.ShortName(
                        audit.Identity.ReferenceChannel.Value),
                frameCenterMm = audit.Identity.FrameCenterMm,
                profileFingerprint = audit.Identity.ProfileFingerprint,
                machineReachRadiusMm =
                    audit.Identity.MachineReachRadiusMm,
                compensationReserveMm =
                    audit.Identity.CompensationReserveMm,
                penRadiusMm = audit.Identity.PenRadiusMm,
                planningRadiusMm =
                    audit.Identity.PlanningRadiusMm,
                finalScale = audit.Identity.FinalScale,
                aScheduleIdentity =
                    audit.Identity.AScheduleIdentity,
                programs = audit.Identity.Programs.ToDictionary(
                    pair => CmykSetContract.ShortName(pair.Key),
                    pair => new
                    {
                        hasG54 = pair.Value.HasG54,
                        frameCenterMm = pair.Value.FrameCenterMm,
                        profileFingerprint =
                            pair.Value.ProfileFingerprint,
                        machineReachRadiusMm =
                            pair.Value.MachineReachRadiusMm,
                        compensationReserveMm =
                            pair.Value.CompensationReserveMm,
                        penRadiusMm = pair.Value.PenRadiusMm,
                        planningRadiusMm =
                            pair.Value.PlanningRadiusMm,
                        rowAngleDegrees =
                            pair.Value.RowAngleDegrees,
                        finalScale = pair.Value.FinalScale,
                        aScheduleIdentity =
                            pair.Value.AScheduleIdentity
                    })
            },
            registration = new
            {
                audit.Registration.Passed,
                referenceChannel =
                    audit.Registration.ReferenceChannel is null
                        ? null
                        : CmykSetContract.ShortName(
                            audit.Registration.ReferenceChannel.Value),
                audit.Registration.MarkIds,
                audit.Registration.ToleranceMm,
                audit.Registration.RmsToleranceMm,
                audit.Registration.PhysicalOverlay,
                inks = audit.Registration.Inks.ToDictionary(
                    pair => CmykSetContract.ShortName(pair.Key),
                    pair => new
                    {
                        pair.Value.Passed,
                        pair.Value.Errors,
                        pair.Value.MarkCount,
                        pair.Value.MatchedMarkCount,
                        pair.Value.CentroidMm,
                        pair.Value.TranslationMm,
                        pair.Value.RotationDegrees,
                        pair.Value.Scale,
                        pair.Value.RotationToleranceDegrees,
                        pair.Value.ScaleTolerance,
                        pair.Value.RmsResidualMm,
                        pair.Value.MaximumResidualMm,
                        pair.Value.PenOffsetMaximumErrorMm,
                        marks = pair.Value.Marks.ToDictionary(
                            mark => mark.Key,
                            mark => new
                            {
                                mark.Value.ObservedCenterMm,
                                mark.Value.NormalizedCenterMm,
                                mark.Value.ExpectedCenterMm,
                                mark.Value.PenOffsetMm,
                                mark.Value.ResidualMm,
                                arms = mark.Value.Arms.ToDictionary(
                                    arm => arm.Key,
                                    arm => new
                                    {
                                        arm.Value.CenterMm,
                                        arm.Value.EndpointsMm
                                    })
                            })
                    })
            },
            errors = audit.Errors,
            programs = published.ToDictionary(
                item => CmykSetContract.ShortName(item.Channel),
                item => new
                {
                    path = targets[item.Channel],
                    item.Sha256,
                    item.Bytes
                })
        };
    }

    private static void ValidateInkProfileEvidence(
        CmykInkProfileEvidence? evidence)
    {
        if (evidence is null)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(evidence.Name) ||
            evidence.Name.Length > 120 ||
            evidence.Name.Any(char.IsControl))
        {
            throw new InvalidDataException(
                "CMYK ink profile evidence must have a 1-120 character printable name.");
        }
        if (evidence.Transmittances is null ||
            evidence.Transmittances.Count == 0)
        {
            throw new InvalidDataException(
                "CMYK ink profile evidence must include at least one ink.");
        }
        foreach (var pair in evidence.Transmittances)
        {
            if (!Enum.IsDefined(pair.Key) ||
                pair.Value is null ||
                pair.Value.Length != 3 ||
                pair.Value.Any(value =>
                    !double.IsFinite(value) ||
                    value is < 1e-4 or > 1.0))
            {
                throw new InvalidDataException(
                    $"CMYK ink profile evidence for {pair.Key} must contain three normalized RGB transmittances.");
            }
        }
    }

    private void TryDeleteDirectory(string path)
    {
        try
        {
            if (_fileSystem.DirectoryExists(path))
            {
                _fileSystem.DeleteDirectory(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class PhysicalCmykPublicationFileSystem :
        ICmykPublicationFileSystem
    {
        public bool FileExists(string path)
        {
            return File.Exists(path);
        }

        public bool DirectoryExists(string path)
        {
            return Directory.Exists(path);
        }

        public void CreateDirectory(string path)
        {
            Directory.CreateDirectory(path);
        }

        public Task WriteAllTextAsync(
            string path,
            string content,
            CancellationToken cancellationToken)
        {
            return File.WriteAllTextAsync(
                path,
                content,
                Utf8NoBom,
                cancellationToken);
        }

        public void FlushToDisk(string path)
        {
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.Read,
                bufferSize: 1,
                FileOptions.WriteThrough);
            stream.Flush(flushToDisk: true);
        }

        public void MoveFile(string source, string destination)
        {
            File.Move(source, destination);
        }

        public void DeleteFile(string path)
        {
            File.Delete(path);
        }

        public void DeleteDirectory(string path)
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private sealed class CmykPublicationRollbackIncompleteException
        : IOException
    {
        public CmykPublicationRollbackIncompleteException(
            string message,
            Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
