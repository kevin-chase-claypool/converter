using System.IO;
using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class SenderPersistenceTests
{
    [Fact]
    public async Task Upload_is_written_atomically_and_reloaded_after_restart()
    {
        using var directory = new TemporaryDirectory();
        var first = await CreateSupervisorAsync(directory.Path);
        const string gcode =
            "(frame center 0,0 mm, bed motion XY only)\n" +
            "G21\nG90\nG1 X1 Y2\nM2\n";
        var uploaded = await first.UploadAsync(
            new JobUploadRequest(
                "persistent.gcode",
                "profile-a",
                gcode,
                "stable-key",
                EstimatedDurationSeconds: 321),
            TestContext.Current.CancellationToken);

        var jobDirectory = Path.Combine(directory.Path, "jobs", uploaded.Id);
        Assert.True(File.Exists(Path.Combine(jobDirectory, "job.json")));
        Assert.True(File.Exists(Path.Combine(jobDirectory, "program.gcode")));
        Assert.DoesNotContain(
            "stable-key",
            await File.ReadAllTextAsync(
                Path.Combine(jobDirectory, "job.json"),
                TestContext.Current.CancellationToken));

        var secondStore = new FileSystemJobStore(directory.Path);
        var second = new SenderSupervisor(
            new MockControllerTransport(),
            secondStore,
            new MachineSafetyTestSource());
        var initialization = await second.InitializeAsync(
            TestContext.Current.CancellationToken);
        await second.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, initialization.LoadedJobs);
        Assert.Equal(0, initialization.InterruptedJobs);
        Assert.Empty(initialization.QuarantinedJobIds);
        var reloaded = Assert.Single(second.ListJobs());
        Assert.Equal(uploaded.Id, reloaded.Id);
        Assert.Equal(SenderJobState.Uploaded, reloaded.State);
        Assert.Equal(SenderMotionMode.XYOnly, reloaded.MotionMode);
        Assert.Equal(321, reloaded.EstimatedDurationSeconds);
        Assert.Equal(gcode, await secondStore.ReadProgramAsync(
            reloaded.Id,
            reloaded.Sha256,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Idempotency_key_survives_restart()
    {
        using var directory = new TemporaryDirectory();
        var first = await CreateSupervisorAsync(directory.Path);
        var request = new JobUploadRequest(
            "idempotent.gcode",
            "profile-a",
            "G21\nM2\n",
            "restart-key");
        var uploaded = await first.UploadAsync(
            request,
            TestContext.Current.CancellationToken);

        var second = await CreateSupervisorAsync(directory.Path);
        var repeated = await second.UploadAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.Equal(uploaded.Id, repeated.Id);
        Assert.Single(second.ListJobs());
    }

    [Fact]
    public async Task Running_job_becomes_interrupted_and_is_never_active_after_restart()
    {
        using var directory = new TemporaryDirectory();
        var first = await CreateSupervisorAsync(directory.Path);
        var uploaded = await first.UploadAsync(
            new JobUploadRequest(
                "running.gcode",
                "profile-a",
                "G21\nG1 X1\nM2\n"),
            TestContext.Current.CancellationToken);
        await first.ValidateAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await first.PreflightAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await first.StartAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(uploaded.Id, first.GetStatus().ActiveJobId);

        var second = new SenderSupervisor(
            new MockControllerTransport(),
            new FileSystemJobStore(directory.Path),
            new MachineSafetyTestSource());
        var initialization = await second.InitializeAsync(
            TestContext.Current.CancellationToken);
        await second.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, initialization.InterruptedJobs);
        Assert.Null(second.GetStatus().ActiveJobId);
        Assert.Equal(
            SenderJobState.Interrupted,
            second.GetJob(uploaded.Id).State);
        Assert.NotNull(second.GetJob(uploaded.Id).StartedAt);
        Assert.NotNull(second.GetJob(uploaded.Id).FinishedAt);

        await Assert.ThrowsAsync<SenderConflictException>(() =>
            second.StartAsync(
                uploaded.Id,
                TestContext.Current.CancellationToken));
        var recovered = await second.RecoverInterruptedAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        Assert.Equal(SenderJobState.Stopped, recovered.State);
    }

    [Fact]
    public async Task Corrupt_job_is_quarantined_instead_of_loaded()
    {
        using var directory = new TemporaryDirectory();
        var first = await CreateSupervisorAsync(directory.Path);
        var uploaded = await first.UploadAsync(
            new JobUploadRequest(
                "corrupt.gcode",
                "profile-a",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path.Combine(
                directory.Path,
                "jobs",
                uploaded.Id,
                "program.gcode"),
            "tampered",
            TestContext.Current.CancellationToken);

        var second = new SenderSupervisor(
            new MockControllerTransport(),
            new FileSystemJobStore(directory.Path),
            new MachineSafetyTestSource());
        var initialization = await second.InitializeAsync(
            TestContext.Current.CancellationToken);
        await second.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.Empty(second.ListJobs());
        Assert.Equal(new[] { uploaded.Id }, initialization.QuarantinedJobIds);
        Assert.NotEmpty(Directory.GetDirectories(
            Path.Combine(directory.Path, "quarantine")));
    }

    [Fact]
    public async Task Interrupted_job_recovery_requires_current_safe_state()
    {
        using var directory = new TemporaryDirectory();
        var first = await CreateSupervisorAsync(directory.Path);
        var uploaded = await first.UploadAsync(
            new JobUploadRequest(
                "recovery.gcode",
                "profile-a",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);
        await first.ValidateAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await first.PreflightAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);
        await first.StartAsync(
            uploaded.Id,
            TestContext.Current.CancellationToken);

        var second = new SenderSupervisor(
            new MockControllerTransport(),
            new FileSystemJobStore(directory.Path),
            new MachineSafetyTestSource { IsSafe = false });
        await second.InitializeAsync(TestContext.Current.CancellationToken);
        await second.ConnectAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderSafetyBlockedException>(() =>
            second.RecoverInterruptedAsync(
                uploaded.Id,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            SenderJobState.Interrupted,
            second.GetJob(uploaded.Id).State);
    }

    [Fact]
    public async Task Persistent_job_limit_rejects_additional_upload()
    {
        using var directory = new TemporaryDirectory();
        var supervisor = await CreateSupervisorAsync(
            directory.Path,
            maximumJobs: 1);
        await supervisor.UploadAsync(
            new JobUploadRequest(
                "first.gcode",
                "profile-a",
                "G21\nM2\n"),
            TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SenderStorageException>(() =>
            supervisor.UploadAsync(
                new JobUploadRequest(
                    "second.gcode",
                    "profile-a",
                    "G21\nG90\nM2\n"),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Startup_removes_abandoned_staging_and_manifest_temp_files()
    {
        using var directory = new TemporaryDirectory();
        var store = new FileSystemJobStore(directory.Path);
        await store.InitializeAsync(TestContext.Current.CancellationToken);
        var jobsRoot = Path.Combine(directory.Path, "jobs");
        var abandoned = Path.Combine(jobsRoot, ".staging-abandoned");
        var fakeJob = Path.Combine(jobsRoot, "fake-job");
        Directory.CreateDirectory(abandoned);
        Directory.CreateDirectory(fakeJob);
        await File.WriteAllTextAsync(
            Path.Combine(abandoned, "partial"),
            "partial",
            TestContext.Current.CancellationToken);
        var temporaryManifest = Path.Combine(fakeJob, "job.json.tmp-abandoned");
        await File.WriteAllTextAsync(
            temporaryManifest,
            "partial",
            TestContext.Current.CancellationToken);

        await store.InitializeAsync(TestContext.Current.CancellationToken);

        Assert.False(Directory.Exists(abandoned));
        Assert.False(File.Exists(temporaryManifest));
        Assert.True(Directory.Exists(fakeJob));
    }

    private static async Task<SenderSupervisor> CreateSupervisorAsync(
        string path,
        int maximumJobs = 64)
    {
        var supervisor = new SenderSupervisor(
            new MockControllerTransport(),
            new FileSystemJobStore(
                path,
                maximumJobs,
                maximumStorageBytes: 4 * 1024 * 1024),
            new MachineSafetyTestSource());
        await supervisor.InitializeAsync(
            TestContext.Current.CancellationToken);
        await supervisor.ConnectAsync(TestContext.Current.CancellationToken);
        return supervisor;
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
