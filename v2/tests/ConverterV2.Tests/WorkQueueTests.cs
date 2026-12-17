using System.IO;
using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class WorkQueueTests
{
    [Fact]
    public async Task Package_upload_is_canonical_ycmk_and_idempotent()
    {
        var supervisor = await CreateSupervisorAsync();
        var request = PackageRequest("poster", "profile-a", shuffle: true);

        var package = await supervisor.UploadPackageAsync(
            request,
            TestContext.Current.CancellationToken);
        var repeated = await supervisor.UploadPackageAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(package.Id, repeated.Id);
        Assert.Equal(WorkQueuePackageState.Queued, package.State);
        Assert.Equal(
            SenderPrintPackageContract.OrderedChannels,
            package.Order);
        Assert.Equal(
            "YCMK",
            string.Concat(package.Programs.Select(program => program.Channel)));
        Assert.Equal("Y", package.CurrentChannel);
        Assert.Equal(0, package.CompletedPrograms);
        Assert.Equal(4, supervisor.ListJobs().Count);

        var snapshot = supervisor.GetWorkQueueSnapshot();
        var queued = Assert.Single(snapshot.Queue);
        Assert.Equal(package.Id, queued.Id);
        Assert.Equal(10, snapshot.MaximumPastPrints);
        Assert.Empty(snapshot.PastPrints);
        var monitor = supervisor.GetMonitorSnapshot();
        Assert.NotNull(monitor.WorkQueue);
        Assert.Equal(package.Id, Assert.Single(monitor.WorkQueue.Queue).Id);
    }

    [Fact]
    public async Task Package_requires_all_four_unique_channels()
    {
        var supervisor = await CreateSupervisorAsync();
        var missing = new SenderPackageUploadRequest(
            "missing",
            "profile-a",
            "missing-set.json",
            [
                new("Y", "y.gcode", "G21\nM2\n"),
                new("C", "c.gcode", "G21\nM2\n"),
                new("M", "m.gcode", "G21\nM2\n")
            ]);
        var duplicate = new SenderPackageUploadRequest(
            "duplicate",
            "profile-a",
            "duplicate-set.json",
            [
                new("Y", "y.gcode", "G21\nM2\n"),
                new("Y", "y2.gcode", "G21\nM2\n"),
                new("M", "m.gcode", "G21\nM2\n"),
                new("K", "k.gcode", "G21\nM2\n")
            ]);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            supervisor.UploadPackageAsync(
                missing,
                TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            supervisor.UploadPackageAsync(
                duplicate,
                TestContext.Current.CancellationToken));
        Assert.Empty(supervisor.GetWorkQueueSnapshot().Queue);
    }

    [Fact]
    public async Task Work_queue_and_channel_order_are_enforced()
    {
        var supervisor = await CreateSupervisorAsync();
        var first = await supervisor.UploadPackageAsync(
            PackageRequest("first", "profile-a"),
            TestContext.Current.CancellationToken);
        var second = await supervisor.UploadPackageAsync(
            PackageRequest("second", "profile-a"),
            TestContext.Current.CancellationToken);
        var firstYellow = first.Programs[0].JobId;
        var firstCyan = first.Programs[1].JobId;
        var secondYellow = second.Programs[0].JobId;
        await MakeReadyAsync(supervisor, firstYellow);
        await MakeReadyAsync(supervisor, firstCyan);
        await MakeReadyAsync(supervisor, secondYellow);

        var premature = await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.StartAsync(
                firstCyan,
                TestContext.Current.CancellationToken));
        Assert.Contains("Y → C → M → K", premature.Message);
        var laterPackage = await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.StartAsync(
                secondYellow,
                TestContext.Current.CancellationToken));
        Assert.Contains("first", laterPackage.Message);

        await supervisor.StartAsync(
            firstYellow,
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.StartAsync(
                firstCyan,
                TestContext.Current.CancellationToken));
        await supervisor.AcknowledgeJobCompletionAsync(
            firstYellow,
            CompleteEvidence(),
            TestContext.Current.CancellationToken);
        var cyan = await supervisor.StartAsync(
            firstCyan,
            TestContext.Current.CancellationToken);

        Assert.Equal(SenderJobState.Running, cyan.State);
        var snapshot = supervisor.GetWorkQueueSnapshot();
        Assert.Equal(first.Id, snapshot.Queue[0].Id);
        Assert.Equal(firstCyan, snapshot.Queue[0].CurrentJobId);
        Assert.Equal(1, snapshot.Queue[0].CompletedPrograms);
    }

    [Fact]
    public async Task Completion_requires_full_evidence_before_queue_advances()
    {
        var supervisor = await CreateSupervisorAsync();
        var package = await supervisor.UploadPackageAsync(
            PackageRequest("evidence", "profile-a"),
            TestContext.Current.CancellationToken);
        var yellow = package.Programs[0].JobId;
        await MakeReadyAsync(supervisor, yellow);
        await supervisor.StartAsync(
            yellow,
            TestContext.Current.CancellationToken);
        var incomplete = new SenderJobCompletionEvidence(
            ProgramEndedNormally: false,
            SenderDrained: true,
            ControllerIdle: true,
            PenClear: true,
            Parked: true,
            DateTimeOffset.UtcNow);

        var exception = await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.AcknowledgeJobCompletionAsync(
                yellow,
                incomplete,
                TestContext.Current.CancellationToken));

        Assert.Contains("Normal program end", exception.Message);
        Assert.Equal(
            SenderJobState.Running,
            supervisor.GetJob(yellow).State);
        Assert.Equal("Y", supervisor.GetWorkQueueSnapshot().Queue[0].CurrentChannel);
    }

    [Fact]
    public async Task Past_prints_keep_the_ten_newest_completed_packages()
    {
        var supervisor = await CreateSupervisorAsync(
            workQueueStore: new InMemoryWorkQueueStore(10));
        var start = new DateTimeOffset(
            2026,
            12,
            17,
            15,
            0,
            0,
            TimeSpan.Zero);
        for (var packageIndex = 1; packageIndex <= 12; packageIndex++)
        {
            var package = await supervisor.UploadPackageAsync(
                PackageRequest(
                    $"package-{packageIndex:00}",
                    "profile-a"),
                TestContext.Current.CancellationToken);
            for (var programIndex = 0;
                 programIndex < package.Programs.Count;
                 programIndex++)
            {
                var program = package.Programs[programIndex];
                await MakeReadyAsync(supervisor, program.JobId);
                await supervisor.StartAsync(
                    program.JobId,
                    TestContext.Current.CancellationToken);
                await supervisor.AcknowledgeJobCompletionAsync(
                    program.JobId,
                    CompleteEvidence(
                        start.AddMinutes(packageIndex).AddSeconds(
                            programIndex)),
                    TestContext.Current.CancellationToken);
            }
        }

        var snapshot = supervisor.GetWorkQueueSnapshot();

        Assert.Empty(snapshot.Queue);
        Assert.Equal(10, snapshot.PastPrints.Count);
        Assert.Equal(
            Enumerable.Range(3, 10)
                .Reverse()
                .Select(index => $"package-{index:00}"),
            snapshot.PastPrints.Select(item => item.Name));
        Assert.All(
            snapshot.PastPrints,
            package =>
            {
                Assert.Equal(WorkQueuePackageState.Completed, package.State);
                Assert.Equal(4, package.CompletedPrograms);
                Assert.Equal(
                    "YCMK",
                    string.Concat(package.Programs.Select(
                        program => program.Channel)));
                Assert.NotNull(package.CompletedAt);
            });
    }

    [Fact]
    public async Task File_system_queue_and_history_survive_restart()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "ConverterV2.WorkQueueTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var first = await CreateSupervisorAsync(
                jobStore: new FileSystemJobStore(directory),
                workQueueStore: new FileSystemWorkQueueStore(directory));
            var completed = await first.UploadPackageAsync(
                PackageRequest("completed", "profile-a"),
                TestContext.Current.CancellationToken);
            foreach (var program in completed.Programs)
            {
                await MakeReadyAsync(first, program.JobId);
                await first.StartAsync(
                    program.JobId,
                    TestContext.Current.CancellationToken);
                await first.AcknowledgeJobCompletionAsync(
                    program.JobId,
                    CompleteEvidence(),
                    TestContext.Current.CancellationToken);
            }

            var queued = await first.UploadPackageAsync(
                PackageRequest("queued", "profile-a"),
                TestContext.Current.CancellationToken);

            var restarted = await CreateSupervisorAsync(
                jobStore: new FileSystemJobStore(directory),
                workQueueStore: new FileSystemWorkQueueStore(directory));
            var snapshot = restarted.GetWorkQueueSnapshot();

            Assert.Equal(completed.Id, Assert.Single(snapshot.PastPrints).Id);
            var pending = Assert.Single(snapshot.Queue);
            Assert.Equal(queued.Id, pending.Id);
            Assert.Equal(
                "YCMK",
                string.Concat(pending.Programs.Select(
                    program => program.Channel)));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Malformed_queue_document_is_quarantined_and_starts_empty()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "ConverterV2.WorkQueueTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "work-queue.json");
            await File.WriteAllTextAsync(
                path,
                """
                {
                  "schemaVersion": 1,
                  "queued": [
                    {
                      "id": null,
                      "name": "malformed",
                      "profileId": "profile-a",
                      "manifestName": "malformed-set.json",
                      "idempotencyKeyHash": null,
                      "programs": [],
                      "enqueuedAt": "2026-12-17T15:00:00Z"
                    }
                  ],
                  "pastPrints": []
                }
                """,
                TestContext.Current.CancellationToken);
            var store = new FileSystemWorkQueueStore(directory);

            await store.InitializeAsync(
                TestContext.Current.CancellationToken);
            var snapshot = await store.LoadAsync(
                TestContext.Current.CancellationToken);

            Assert.Empty(snapshot.Queued);
            Assert.Empty(snapshot.PastPrints);
            Assert.False(File.Exists(path));
            Assert.Single(Directory.EnumerateFiles(
                Path.Combine(directory, "quarantine"),
                "work-queue-*.json"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SenderPackageUploadRequest PackageRequest(
        string packageName,
        string profileId,
        bool shuffle = false)
    {
        var programs = new List<SenderPackageProgramUpload>
        {
            new(
                "Y",
                $"{packageName}-yellow.gcode",
                $"; {packageName} Y\nG21\nG90\nM5\nM2\n"),
            new(
                "C",
                $"{packageName}-cyan.gcode",
                $"; {packageName} C\nG21\nG90\nM5\nM2\n"),
            new(
                "M",
                $"{packageName}-magenta.gcode",
                $"; {packageName} M\nG21\nG90\nM5\nM2\n"),
            new(
                "K",
                $"{packageName}-black.gcode",
                $"; {packageName} K\nG21\nG90\nM5\nM2\n")
        };
        if (shuffle)
        {
            programs = [programs[3], programs[2], programs[0], programs[1]];
        }

        return new SenderPackageUploadRequest(
            packageName,
            profileId,
            $"{packageName}-set.json",
            programs);
    }

    private static async Task<SenderSupervisor> CreateSupervisorAsync(
        IJobStore? jobStore = null,
        IWorkQueueStore? workQueueStore = null)
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            jobStore ?? new InMemoryJobStore(),
            new MachineSafetyTestSource(),
            workQueueStore: workQueueStore ?? new InMemoryWorkQueueStore());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(
            TestContext.Current.CancellationToken);
        return supervisor;
    }

    private static async Task MakeReadyAsync(
        SenderSupervisor supervisor,
        string jobId)
    {
        await supervisor.ValidateAsync(
            jobId,
            TestContext.Current.CancellationToken);
        await supervisor.PreflightAsync(
            jobId,
            TestContext.Current.CancellationToken);
    }

    private static SenderJobCompletionEvidence CompleteEvidence(
        DateTimeOffset? observedAt = null)
    {
        return new SenderJobCompletionEvidence(
            ProgramEndedNormally: true,
            SenderDrained: true,
            ControllerIdle: true,
            PenClear: true,
            Parked: true,
            ObservedAt: observedAt ?? DateTimeOffset.UtcNow);
    }
}
