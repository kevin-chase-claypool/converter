using System.IO;
using System.Text.Json;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;
using Microsoft.Extensions.Logging.Abstractions;

namespace ConverterV2.Tests;

public sealed class JobExecutionTraceTests
{
    [Fact]
    public void Accumulator_records_changes_in_order_and_deduplicates_unchanged_probe()
    {
        var started = new DateTimeOffset(
            2026, 12, 25, 20, 0, 0, TimeSpan.Zero);
        var job = CreateJob(started);
        var accumulator = new JobExecutionTraceAccumulator(
            job,
            maximumSamples: 10,
            startedAt: started);
        var firstProbe = CreateProbe(
            started,
            x: 1.0,
            a: 20.0,
            completedCommands: 1,
            totalCommands: 10,
            commandIndex: 1);
        var secondProbe = CreateProbe(
            started.AddMilliseconds(100),
            x: 2.0,
            a: 30.0,
            completedCommands: 2,
            totalCommands: 10,
            commandIndex: 2);

        Assert.True(accumulator.Append(firstProbe, job, started));
        Assert.False(accumulator.Append(firstProbe, job, started));
        Assert.True(accumulator.Append(
            secondProbe,
            job,
            started.AddMilliseconds(100)));

        var artifact = accumulator.Snapshot(
            job with { State = SenderJobState.Completed },
            finalized: true,
            started.AddSeconds(1));
        Assert.Equal(JobExecutionTraceSchema.Name, artifact.Schema);
        Assert.Equal(job.Id, artifact.JobId);
        Assert.Equal(job.Sha256, artifact.ProgramSha256);
        Assert.Equal(2, artifact.Samples.Count);
        Assert.Equal(new long[] { 1, 2 }, artifact.Samples.Select(x => x.Sequence));
        Assert.Equal(20.0, artifact.Samples[0].WorkPosition?.A);
        Assert.Equal(30.0, artifact.Samples[1].WorkPosition?.A);
        Assert.Equal(2, artifact.Samples[1].AcknowledgedCommandCount);
        Assert.True(artifact.Finalized);
        Assert.Equal(SenderJobState.Completed, artifact.FinalJobState);
        Assert.True(artifact.Authority.ControllerReportedOnly);
        Assert.False(artifact.Authority.PhysicalAngleTruth);
        Assert.False(artifact.Authority.IndependentMeasurement);
        Assert.False(artifact.Authority.AuthorizesMeshUpdate);
        Assert.False(artifact.Authority.ChangesGCode);
        var sealedTrace = JobExecutionTraceCodec.Seal(artifact);
        Assert.Equal(64, sealedTrace.Sha256.Length);
        JobExecutionTraceCodec.Validate(artifact);
    }

    [Fact]
    public void Accumulator_bounds_samples_and_reports_dropped_count()
    {
        var started = new DateTimeOffset(
            2026, 12, 25, 20, 0, 0, TimeSpan.Zero);
        var job = CreateJob(started);
        var accumulator = new JobExecutionTraceAccumulator(
            job,
            maximumSamples: 2,
            startedAt: started);
        for (var index = 1; index <= 4; index++)
        {
            accumulator.Append(
                CreateProbe(
                    started.AddMilliseconds(index * 100),
                    x: index,
                    a: index * 10,
                    completedCommands: index,
                    totalCommands: 4,
                    commandIndex: index),
                job,
                started.AddMilliseconds(index * 100));
        }

        var artifact = accumulator.Snapshot(job);
        Assert.Equal(2, artifact.Samples.Count);
        Assert.True(artifact.Truncated);
        Assert.Equal(2, artifact.DroppedSamples);
        JobExecutionTraceCodec.Validate(artifact);
    }

    [Fact]
    public void Accumulator_rejects_probe_for_a_different_job()
    {
        var started = DateTimeOffset.UtcNow;
        var job = CreateJob(started);
        var accumulator = new JobExecutionTraceAccumulator(job, 10, started);
        var other = CreateJob(started) with { Id = "other-job" };
        Assert.Throws<ArgumentException>(() =>
            accumulator.Append(CreateProbe(started), other, started));
    }

    [Fact]
    public async Task File_store_round_trips_seals_and_detects_tampering()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileSystemJobExecutionTraceStore(directory.Path);
        var artifact = CreateFinalizedArtifact("job-trace-1");
        var stored = JobExecutionTraceCodec.Seal(artifact);

        await store.SaveAsync(
            stored,
            TestContext.Current.CancellationToken);
        var read = await store.ReadAsync(
            artifact.JobId,
            TestContext.Current.CancellationToken);

        Assert.NotNull(read);
        Assert.Equal(stored.Sha256, read.Sha256);
        Assert.Equal(artifact.Samples.Count, read.Artifact.Samples.Count);
        Assert.Empty(await store.LoadUnfinalizedAsync(
            TestContext.Current.CancellationToken));

        var path = Path.Combine(
            directory.Path,
            "execution-traces",
            artifact.JobId + ".json");
        var text = await File.ReadAllTextAsync(
            path,
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            path,
            text.Replace("profile-a", "profile-tampered", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<SenderStorageException>(() =>
            store.ReadAsync(
                artifact.JobId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task File_store_lists_unfinalized_checkpoints_for_recovery()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileSystemJobExecutionTraceStore(directory.Path);
        var artifact = CreateFinalizedArtifact("job-checkpoint") with
        {
            Finalized = false,
            FinalJobState = null,
            FinishedAt = null
        };
        await store.SaveAsync(
            JobExecutionTraceCodec.Seal(artifact),
            TestContext.Current.CancellationToken);

        var pending = await store.LoadUnfinalizedAsync(
            TestContext.Current.CancellationToken);
        var single = Assert.Single(pending);
        Assert.Equal("job-checkpoint", single.Artifact.JobId);
        Assert.False(single.Artifact.Finalized);
    }

    [Fact]
    public async Task File_store_prunes_oldest_traces_to_stay_bounded()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileSystemJobExecutionTraceStore(
            directory.Path,
            maximumTraceFiles: 2);
        for (var index = 1; index <= 3; index++)
        {
            var artifact = CreateFinalizedArtifact($"job-prune-{index}");
            await store.SaveAsync(
                JobExecutionTraceCodec.Seal(artifact),
                TestContext.Current.CancellationToken);
            File.SetLastWriteTimeUtc(
                Path.Combine(
                    directory.Path,
                    "execution-traces",
                    artifact.JobId + ".json"),
                new DateTime(2020, 1, 1, 0, 0, index, DateTimeKind.Utc));
        }

        Assert.Null(await store.ReadAsync(
            "job-prune-1",
            TestContext.Current.CancellationToken));
        Assert.NotNull(await store.ReadAsync(
            "job-prune-2",
            TestContext.Current.CancellationToken));
        Assert.NotNull(await store.ReadAsync(
            "job-prune-3",
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Recorder_follows_active_job_and_finalizes_on_stop()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileSystemJobStore(directory.Path);
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            store,
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);
        var uploaded = await supervisor.UploadAsync(
            new JobUploadRequest(
                "trace.gcode",
                "profile-trace",
                "G21\nG1 X1 Y2 A10 F100\nM2\n"),
            TestContext.Current.CancellationToken);
        await supervisor.ValidateAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await supervisor.PreflightAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await supervisor.StartAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);

        var traceStore = new InMemoryJobExecutionTraceStore();
        var probe = new ControllerProbeMonitor(
            new GrblHalProbeOptions { Enabled = false },
            NullLogger<ControllerProbeMonitor>.Instance);
        var recorder = new JobExecutionTraceRecorder(
            supervisor,
            probe,
            new GrblHalProbeOptions
            {
                Enabled = false,
                PollIntervalMs = 50
            },
            traceStore,
            new JobExecutionTraceRecorderOptions
            {
                PollIntervalMs = 50,
                MaximumSamples = 100,
                CheckpointIntervalSamples = 10
            },
            NullLogger<JobExecutionTraceRecorder>.Instance);
        var started = DateTimeOffset.UtcNow;

        await recorder.CaptureOnceAsync(
            TestContext.Current.CancellationToken,
            started);
        var checkpoint = await traceStore.ReadAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        Assert.NotNull(checkpoint);
        Assert.False(checkpoint.Artifact.Finalized);
        Assert.Single(checkpoint.Artifact.Samples);
        Assert.Equal(
            SenderJobState.Running,
            checkpoint.Artifact.Samples[0].ObservedJobState);

        await supervisor.StopAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await recorder.CaptureOnceAsync(
            TestContext.Current.CancellationToken,
            started.AddSeconds(1));
        var completed = await traceStore.ReadAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        Assert.NotNull(completed);
        Assert.True(completed.Artifact.Finalized);
        Assert.Equal(SenderJobState.Stopped, completed.Artifact.FinalJobState);
        Assert.Equal(2, completed.Artifact.Samples.Count);
        Assert.Equal(
            SenderJobState.Stopped,
            completed.Artifact.Samples[^1].ObservedJobState);
        Assert.Equal(
            50,
            completed.Artifact.RecorderPollIntervalMs);
        Assert.Equal(
            50,
            completed.Artifact.ControllerProbePollIntervalMs);
        Assert.Equal(uploaded.Sha256, completed.Artifact.ProgramSha256);
        JobExecutionTraceCodec.Validate(completed.Artifact);
    }

    private static SenderJobSummary CreateJob(DateTimeOffset now)
    {
        return new SenderJobSummary(
            "job-trace-1",
            "trace.gcode",
            "profile-a",
            new string('a', 64),
            10,
            100,
            SenderJobState.Running,
            now,
            now,
            Revision: 3,
            MotionMode: SenderMotionMode.XThetaYTheta,
            StartedAt: now);
    }

    private static ControllerProbeSnapshot CreateProbe(
        DateTimeOffset now,
        double x = 1.0,
        double a = 10.0,
        long completedCommands = 1,
        long totalCommands = 10,
        long commandIndex = 1)
    {
        return new ControllerProbeSnapshot(
            "grblhal-telnet-controller",
            Enabled: true,
            ControllerProbeConnectionState.Connected,
            "10.10.10.2:23",
            "GrblHAL",
            GrblHalControllerState.Run,
            "Run",
            new GrblHalMachinePosition(x + 10, 20, 0, a + 4331.97, 0),
            now,
            now,
            IsFresh: true,
            LastError: null,
            ActiveOperation: "Running trace.gcode",
            OperationStartedAt: now,
            WorkCoordinateOffset: new GrblHalMachinePosition(10, 20, 0, 4331.97, 0),
            WorkPosition: new GrblHalMachinePosition(x, 0, 0, a, 0),
            ActiveJobProgressPercent:
                (int)(completedCommands * 100 / totalCommands),
            ActiveJobCompletedCommands: completedCommands,
            ActiveJobTotalCommands: totalCommands,
            ActiveJobToolState: ControllerToolState.Engaged,
            ActiveJobStreamPhase: ControllerJobStreamPhase.Streaming,
            ActiveJobCommandIndex: commandIndex,
            ActiveJobCommandKind: ControllerJobCommandKind.Draw,
            ActiveJobPhaseStartedAt: now);
    }

    private static JobExecutionTraceArtifact CreateFinalizedArtifact(string jobId)
    {
        var now = new DateTimeOffset(
            2026, 12, 25, 20, 0, 0, TimeSpan.Zero);
        var job = CreateJob(now) with { Id = jobId };
        var accumulator = new JobExecutionTraceAccumulator(job, 10, now);
        accumulator.Append(
            CreateProbe(now),
            job with { State = SenderJobState.Completed },
            now);
        return accumulator.Snapshot(
            job with
            {
                State = SenderJobState.Completed,
                FinishedAt = now.AddSeconds(1)
            },
            finalized: true,
            now.AddSeconds(1));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "ConverterV2.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
