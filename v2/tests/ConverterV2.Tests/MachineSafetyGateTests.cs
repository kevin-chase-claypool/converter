using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class MachineSafetyGateTests
{
    [Fact]
    public void Complete_matching_evidence_passes()
    {
        var job = CreateJob();
        var snapshot = CreateSafeSnapshot(job);

        Assert.Empty(MachineSafetyGate.Evaluate(job, snapshot));
    }

    [Fact]
    public void Home_register_and_pen_clear_pass_without_optional_park()
    {
        var job = CreateJob();
        var snapshot = CreateSafeSnapshot(job) with
        {
            Parked = false
        };

        Assert.Empty(MachineSafetyGate.Evaluate(job, snapshot));
    }

    [Fact]
    public void Stale_or_mismatched_machine_and_plan_evidence_blocks_start()
    {
        var job = CreateJob();
        var snapshot = CreateSafeSnapshot(job) with
        {
            ControllerConnected = false,
            ControllerStateFresh = false,
            ControllerState = SenderControllerState.Hold,
            Homed = false,
            Registered = false,
            PenClear = false,
            Parked = false,
            ActiveProfileId = "other-profile",
            LoadedPlanSha256 = "other-hash",
            LoadedPlanRevision = job.Revision + 1,
            BlockingReasons = new[] { "Toolhead state unknown." }
        };

        var reasons = MachineSafetyGate.Evaluate(job, snapshot);

        Assert.Contains(reasons, reason => reason.Contains("not connected"));
        Assert.Contains(reasons, reason => reason.Contains("stale"));
        Assert.Contains(reasons, reason => reason.Contains("not Idle"));
        Assert.Contains(reasons, reason => reason.Contains("home"));
        Assert.Contains(reasons, reason => reason.Contains("registration"));
        Assert.Contains(reasons, reason => reason.Contains("Pen-clear"));
        Assert.Contains(reasons, reason => reason.Contains("profile"));
        Assert.Contains(reasons, reason => reason.Contains("hash"));
        Assert.Contains(reasons, reason => reason.Contains("revision"));
        Assert.Contains("Toolhead state unknown.", reasons);
    }

    private static SenderJobSummary CreateJob()
    {
        var now = DateTimeOffset.UtcNow;
        return new SenderJobSummary(
            "job-id",
            "job.gcode",
            "profile-a",
            "job-hash",
            4,
            40,
            SenderJobState.Ready,
            now,
            now,
            3);
    }

    private static MachineSafetySnapshot CreateSafeSnapshot(SenderJobSummary job)
    {
        return new MachineSafetySnapshot(
            true,
            true,
            SenderControllerState.Idle,
            true,
            true,
            true,
            true,
            job.ProfileId,
            job.Sha256,
            job.Revision,
            DateTimeOffset.UtcNow,
            Array.Empty<string>());
    }
}
