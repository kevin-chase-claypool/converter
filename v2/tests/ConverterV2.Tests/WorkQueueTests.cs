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
    public async Task Reprint_from_history_creates_fresh_jobs_and_keeps_history()
    {
        var supervisor = await CreateSupervisorAsync();
        var original = await supervisor.UploadPackageAsync(
            PackageRequest("portrait", "profile-a"),
            TestContext.Current.CancellationToken);
        await CompletePackageAsync(supervisor, original);

        var before = supervisor.GetWorkQueueSnapshot();
        Assert.Empty(before.Queue);
        var archived = Assert.Single(before.PastPrints);
        Assert.Equal(original.Id, archived.Id);

        var reprint = await supervisor.ReprintPackageAsync(
            original.Id,
            TestContext.Current.CancellationToken);

        Assert.NotEqual(original.Id, reprint.Id);
        Assert.Equal(original.Id, reprint.ReprintOfPackageId);
        Assert.Equal(reprint.Id, Assert.Single(
            supervisor.GetWorkQueueSnapshot().Queue).Id);
        Assert.Equal(
            original.Id,
            Assert.Single(
                supervisor.GetWorkQueueSnapshot().PastPrints).Id);
        Assert.Equal(WorkQueuePackageState.InProgress, reprint.State);
        Assert.Equal("Y", reprint.CurrentChannel);
        Assert.Equal(SenderJobState.Running, reprint.Programs[0].State);
        Assert.Equal(4, reprint.Programs.Count);
        for (var index = 0; index < reprint.Programs.Count; index++)
        {
            Assert.NotEqual(
                original.Programs[index].JobId,
                reprint.Programs[index].JobId);
            Assert.Equal(
                original.Programs[index].Sha256,
                reprint.Programs[index].Sha256);
        }
        Assert.Equal(8, supervisor.ListJobs().Count);
    }

    [Fact]
    public async Task Blocked_reprint_is_retried_without_duplicate_jobs()
    {
        var safety = new MachineSafetyTestSource();
        var supervisor = await CreateSupervisorAsync(safetySource: safety);
        var original = await supervisor.UploadPackageAsync(
            PackageRequest("retry-history", "profile-a"),
            TestContext.Current.CancellationToken);
        await CompletePackageAsync(supervisor, original);
        safety.IsSafe = false;

        await Assert.ThrowsAsync<SenderSafetyBlockedException>(() =>
            supervisor.ReprintPackageAsync(
                original.Id,
                TestContext.Current.CancellationToken));

        var blocked = Assert.Single(
            supervisor.GetWorkQueueSnapshot().Queue);
        Assert.Equal(original.Id, blocked.ReprintOfPackageId);
        Assert.Equal(WorkQueuePackageState.Blocked, blocked.State);
        Assert.Equal(8, supervisor.ListJobs().Count);

        safety.IsSafe = true;
        var resumed = await supervisor.ReprintPackageAsync(
            original.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(blocked.Id, resumed.Id);
        Assert.Equal(WorkQueuePackageState.InProgress, resumed.State);
        Assert.Equal("Y", resumed.CurrentChannel);
        Assert.Equal(8, supervisor.ListJobs().Count);
    }

    [Fact]
    public async Task Reprint_requires_the_work_queue_to_be_empty()
    {
        var supervisor = await CreateSupervisorAsync();
        var original = await supervisor.UploadPackageAsync(
            PackageRequest("completed-source", "profile-a"),
            TestContext.Current.CancellationToken);
        await CompletePackageAsync(supervisor, original);
        var pending = await supervisor.UploadPackageAsync(
            PackageRequest("pending-work", "profile-a"),
            TestContext.Current.CancellationToken);
        var jobsBefore = supervisor.ListJobs().Count;

        var exception = await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.ReprintPackageAsync(
                original.Id,
                TestContext.Current.CancellationToken));

        Assert.Contains("work queue must be empty", exception.Message);
        Assert.Equal(jobsBefore, supervisor.ListJobs().Count);
        Assert.Equal(
            pending.Id,
            Assert.Single(supervisor.GetWorkQueueSnapshot().Queue).Id);
        Assert.Equal(
            original.Id,
            Assert.Single(
                supervisor.GetWorkQueueSnapshot().PastPrints).Id);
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
                PackageRequest(
                    "completed",
                    "profile-a",
                    penChangeMode: SenderPackagePenChangeMode.Manual),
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

            var history = Assert.Single(snapshot.PastPrints);
            Assert.Equal(completed.Id, history.Id);
            Assert.Equal(
                SenderPackagePenChangeMode.Manual,
                history.PenChangeMode);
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
    public async Task File_system_reprint_link_survives_restart()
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
            var original = await first.UploadPackageAsync(
                PackageRequest("completed-reprint", "profile-a"),
                TestContext.Current.CancellationToken);
            await CompletePackageAsync(first, original);
            var reprint = await first.ReprintPackageAsync(
                original.Id,
                TestContext.Current.CancellationToken);

            var restarted = await CreateSupervisorAsync(
                jobStore: new FileSystemJobStore(directory),
                workQueueStore: new FileSystemWorkQueueStore(directory));
            var pending = Assert.Single(
                restarted.GetWorkQueueSnapshot().Queue);

            Assert.Equal(reprint.Id, pending.Id);
            Assert.Equal(original.Id, pending.ReprintOfPackageId);
            Assert.Equal(8, restarted.ListJobs().Count);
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

    [Fact]
    public async Task Package_print_starts_y_and_advances_after_verified_completion()
    {
        var supervisor = await CreateSupervisorAsync();
        var package = await supervisor.UploadPackageAsync(
            PackageRequest("automatic", "profile-a"),
            TestContext.Current.CancellationToken);

        var started = await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(WorkQueuePackageState.InProgress, started.State);
        Assert.Equal("Y", started.CurrentChannel);
        Assert.Equal(SenderJobState.Running, started.Programs[0].State);
        Assert.True(started.AutoPrintArmed);
        Assert.All(
            started.Programs.Skip(1),
            program => Assert.Equal(SenderJobState.Uploaded, program.State));

        foreach (var expectedChannel in new[] { "Y", "C", "M", "K" })
        {
            var current = supervisor.GetWorkQueueSnapshot().Queue[0];
            Assert.Equal(expectedChannel, current.CurrentChannel);
            Assert.Equal(
                SenderJobState.Running,
                current.Programs.Single(program =>
                    program.Channel == expectedChannel).State);
            var completed = await supervisor.AcknowledgeJobCompletionAsync(
                current.CurrentJobId!,
                CompleteEvidence(),
                TestContext.Current.CancellationToken);
            Assert.Equal(SenderJobState.Completed, completed.State);
        }

        var final = supervisor.GetWorkQueueSnapshot();
        Assert.Empty(final.Queue);
        var past = Assert.Single(final.PastPrints);
        Assert.Equal(package.Id, past.Id);
        Assert.Equal(WorkQueuePackageState.Completed, past.State);
        Assert.Equal(4, past.CompletedPrograms);
        Assert.False(past.AutoPrintArmed);
        Assert.Null(past.AutoPrintBlockedReason);
    }

    [Fact]
    public async Task Manual_pen_change_package_waits_after_each_parked_channel()
    {
        var supervisor = await CreateSupervisorAsync();
        var package = await supervisor.UploadPackageAsync(
            PackageRequest(
                "manual-pens",
                "profile-a",
                penChangeMode: SenderPackagePenChangeMode.Manual),
            TestContext.Current.CancellationToken);

        var started = await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(WorkQueuePackageState.InProgress, started.State);
        Assert.Equal(SenderPackagePenChangeMode.Manual, started.PenChangeMode);
        Assert.True(started.AutoPrintArmed);

        foreach (var (completedChannel, nextChannel) in new[]
                 {
                     ("Y", "C"),
                     ("C", "M"),
                     ("M", "K")
                 })
        {
            var current = Assert.Single(
                supervisor.GetWorkQueueSnapshot().Queue);
            Assert.Equal(completedChannel, current.CurrentChannel);
            await supervisor.AcknowledgeJobCompletionAsync(
                current.CurrentJobId!,
                CompleteEvidence(),
                TestContext.Current.CancellationToken);

            var waiting = Assert.Single(
                supervisor.GetWorkQueueSnapshot().Queue);
            Assert.Equal(
                WorkQueuePackageState.AwaitingPenChange,
                waiting.State);
            Assert.Equal(nextChannel, waiting.CurrentChannel);
            Assert.False(waiting.AutoPrintArmed);
            Assert.Null(waiting.AutoPrintBlockedReason);
            Assert.Null(supervisor.GetStatus().ActiveJobId);
            Assert.Equal(
                SenderJobState.Uploaded,
                waiting.Programs
                    .Single(program => program.Channel == nextChannel)
                    .State);

            var resumed = await supervisor.PrintPackageAsync(
                waiting.Id,
                TestContext.Current.CancellationToken);
            Assert.Equal(WorkQueuePackageState.InProgress, resumed.State);
            Assert.True(resumed.AutoPrintArmed);
            Assert.Equal(
                SenderJobState.Running,
                resumed.Programs
                    .Single(program => program.Channel == nextChannel)
                    .State);
        }

        var finalChannel = Assert.Single(
            supervisor.GetWorkQueueSnapshot().Queue);
        Assert.Equal("K", finalChannel.CurrentChannel);
        await supervisor.AcknowledgeJobCompletionAsync(
            finalChannel.CurrentJobId!,
            CompleteEvidence(),
            TestContext.Current.CancellationToken);

        var final = supervisor.GetWorkQueueSnapshot();
        Assert.Empty(final.Queue);
        var completed = Assert.Single(final.PastPrints);
        Assert.Equal(WorkQueuePackageState.Completed, completed.State);
        Assert.Equal(
            SenderPackagePenChangeMode.Manual,
            completed.PenChangeMode);
    }

    [Fact]
    public async Task Package_identity_includes_pen_change_mode()
    {
        var supervisor = await CreateSupervisorAsync();

        var automatic = await supervisor.UploadPackageAsync(
            PackageRequest("mode-check", "profile-a"),
            TestContext.Current.CancellationToken);
        var manual = await supervisor.UploadPackageAsync(
            PackageRequest(
                "mode-check",
                "profile-a",
                penChangeMode: SenderPackagePenChangeMode.Manual),
            TestContext.Current.CancellationToken);

        Assert.NotEqual(automatic.Id, manual.Id);
        Assert.Equal(
            SenderPackagePenChangeMode.Automatic,
            automatic.PenChangeMode);
        Assert.Equal(
            SenderPackagePenChangeMode.Manual,
            manual.PenChangeMode);
        Assert.Equal(2, supervisor.GetWorkQueueSnapshot().Queue.Count);
    }

    [Fact]
    public async Task Upload_only_does_not_arm_the_next_channel()
    {
        var supervisor = await CreateSupervisorAsync();
        var package = await supervisor.UploadPackageAsync(
            PackageRequest("manual", "profile-a"),
            TestContext.Current.CancellationToken);
        var yellow = package.Programs[0].JobId;
        await MakeReadyAsync(supervisor, yellow);
        await supervisor.StartAsync(
            yellow,
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.PrintPackageAsync(
                package.Id,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            WorkQueuePackageState.InProgress,
            supervisor.GetWorkQueueSnapshot().Queue[0].State);

        await supervisor.AcknowledgeJobCompletionAsync(
            yellow,
            CompleteEvidence(),
            TestContext.Current.CancellationToken);

        var snapshot = supervisor.GetWorkQueueSnapshot();
        var queued = Assert.Single(snapshot.Queue);
        Assert.Equal("C", queued.CurrentChannel);
        Assert.Equal(SenderJobState.Completed, queued.Programs[0].State);
        Assert.All(
            queued.Programs.Skip(1),
            program => Assert.Equal(SenderJobState.Uploaded, program.State));
        Assert.Null(supervisor.GetStatus().ActiveJobId);
    }

    [Fact]
    public async Task Unsafe_next_channel_blocks_auto_print_and_can_be_retried()
    {
        var safety = new MachineSafetyTestSource();
        var supervisor = await CreateSupervisorAsync(safetySource: safety);
        var package = await supervisor.UploadPackageAsync(
            PackageRequest("guarded", "profile-a"),
            TestContext.Current.CancellationToken);
        await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);
        safety.IsSafe = false;

        await supervisor.AcknowledgeJobCompletionAsync(
            package.Programs[0].JobId,
            CompleteEvidence(),
            TestContext.Current.CancellationToken);

        var blocked = Assert.Single(
            supervisor.GetWorkQueueSnapshot().Queue);
        Assert.Equal(WorkQueuePackageState.Blocked, blocked.State);
        Assert.Equal("C", blocked.CurrentChannel);
        Assert.Equal(SenderJobState.Validated, blocked.Programs[1].State);
        Assert.False(blocked.AutoPrintArmed);
        Assert.False(
            string.IsNullOrWhiteSpace(blocked.AutoPrintBlockedReason));
        Assert.Null(supervisor.GetStatus().ActiveJobId);

        safety.IsSafe = true;
        var resumed = await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(WorkQueuePackageState.InProgress, resumed.State);
        Assert.Equal("C", resumed.CurrentChannel);
        Assert.Equal(SenderJobState.Running, resumed.Programs[1].State);
        Assert.True(resumed.AutoPrintArmed);
        Assert.Null(resumed.AutoPrintBlockedReason);
    }

    [Fact]
    public async Task Package_print_blocks_until_first_channel_safety_passes()
    {
        var safety = new MachineSafetyTestSource { IsSafe = false };
        var supervisor = await CreateSupervisorAsync(safetySource: safety);
        var package = await supervisor.UploadPackageAsync(
            PackageRequest("first-gate", "profile-a"),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderSafetyBlockedException>(() =>
            supervisor.PrintPackageAsync(
                package.Id,
                TestContext.Current.CancellationToken));
        var blocked = Assert.Single(
            supervisor.GetWorkQueueSnapshot().Queue);
        Assert.Equal(WorkQueuePackageState.Blocked, blocked.State);
        Assert.Equal("Y", blocked.CurrentChannel);
        Assert.Equal(SenderJobState.Validated, blocked.Programs[0].State);
        Assert.Null(supervisor.GetStatus().ActiveJobId);

        safety.IsSafe = true;
        var resumed = await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(WorkQueuePackageState.InProgress, resumed.State);
        Assert.Equal(SenderJobState.Running, resumed.Programs[0].State);
    }

    [Fact]
    public async Task Stopped_package_channel_can_be_retried_with_print_request()
    {
        var supervisor = await CreateSupervisorAsync();
        var package = await supervisor.UploadPackageAsync(
            PackageRequest("restartable", "profile-a"),
            TestContext.Current.CancellationToken);
        var yellow = package.Programs[0].JobId;
        await MakeReadyAsync(supervisor, yellow);
        await supervisor.StartAsync(
            yellow,
            TestContext.Current.CancellationToken);
        await supervisor.StopAsync(
            yellow,
            TestContext.Current.CancellationToken);

        var resumed = await supervisor.PrintPackageAsync(
            package.Id,
            TestContext.Current.CancellationToken);

        Assert.Equal(WorkQueuePackageState.InProgress, resumed.State);
        Assert.Equal("Y", resumed.CurrentChannel);
        Assert.Equal(SenderJobState.Running, resumed.Programs[0].State);
    }

    [Fact]
    public async Task Package_print_requires_the_fifo_head()
    {
        var supervisor = await CreateSupervisorAsync();
        await supervisor.UploadPackageAsync(
            PackageRequest("first", "profile-a"),
            TestContext.Current.CancellationToken);
        var second = await supervisor.UploadPackageAsync(
            PackageRequest("second", "profile-a"),
            TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<SenderConflictException>(() =>
            supervisor.PrintPackageAsync(
                second.Id,
                TestContext.Current.CancellationToken));

        Assert.Contains("first", exception.Message);
        Assert.Null(supervisor.GetStatus().ActiveJobId);
        Assert.Equal(
            SenderJobState.Uploaded,
            supervisor.GetJob(second.Programs[0].JobId).State);
    }

    private static SenderPackageUploadRequest PackageRequest(
        string packageName,
        string profileId,
        bool shuffle = false,
        SenderPackagePenChangeMode penChangeMode =
            SenderPackagePenChangeMode.Automatic)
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
            programs,
            PenChangeMode: penChangeMode);
    }

    private static async Task<SenderSupervisor> CreateSupervisorAsync(
        IJobStore? jobStore = null,
        IWorkQueueStore? workQueueStore = null,
        MachineSafetyTestSource? safetySource = null)
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            jobStore ?? new InMemoryJobStore(),
            safetySource ?? new MachineSafetyTestSource(),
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

    private static async Task CompletePackageAsync(
        SenderSupervisor supervisor,
        SenderPackageSummary package)
    {
        foreach (var program in package.Programs)
        {
            await MakeReadyAsync(supervisor, program.JobId);
            await supervisor.StartAsync(
                program.JobId,
                TestContext.Current.CancellationToken);
            await supervisor.AcknowledgeJobCompletionAsync(
                program.JobId,
                CompleteEvidence(),
                TestContext.Current.CancellationToken);
        }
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
