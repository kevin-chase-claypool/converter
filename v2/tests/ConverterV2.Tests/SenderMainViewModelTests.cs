using ConverterV2.Host.ViewModels;
using ConverterV2.Host.Services;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class SenderMainViewModelTests
{
    [Fact]
    public void Mock_sender_allows_upload_but_keeps_start_locked()
    {
        var viewModel = CreateViewModelWithPlan();
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "mock",
            HasHardwareAuthority: false,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));

        Assert.True(viewModel.CanUpload);
        Assert.False(viewModel.CanStartPrint);
        Assert.True(viewModel.CanUploadGcode);
        Assert.False(viewModel.CanStartPrintAction);
        Assert.False(viewModel.CanUploadAndStart);
        Assert.Contains(
            "Start Print remains locked",
            viewModel.GateSummary,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Ready_preflight_enables_start_only_with_hardware_authority()
    {
        var viewModel = CreateViewModelWithPlan();
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));
        viewModel.SetSenderJob(
            CreateJob(SenderJobState.Validated),
            preflightPassed: false);

        Assert.True(viewModel.CanUpload);
        Assert.False(viewModel.CanStartPrint);
        Assert.True(viewModel.CanUploadAndStart);

        viewModel.SetSenderJob(
            CreateJob(SenderJobState.Ready),
            preflightPassed: true);

        Assert.True(viewModel.CanStartPrint);
        Assert.True(viewModel.CanStartPrintAction);
    }

    [Fact]
    public void Sender_url_change_invalidates_authentication_evidence()
    {
        var viewModel = CreateViewModelWithPlan();
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));
        Assert.True(viewModel.HasAuthenticatedSender);

        viewModel.SenderUrl = "https://different-sender.example";

        Assert.False(viewModel.HasAuthenticatedSender);
        Assert.False(viewModel.HasHardwareAuthority);
        Assert.False(viewModel.CanUpload);
        Assert.False(viewModel.CanStartPrint);
    }

    [Fact]
    public void Cmyk_package_upload_requires_result_and_authenticated_sender()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "mock",
            HasHardwareAuthority: false,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));

        Assert.False(viewModel.CanUploadCmykPackage);
        Assert.False(viewModel.UploadCmykPackageCommand.CanExecute(null));
        viewModel.Cmyk.SetResult(new CmykWorkspaceExportResult(
            @"C:\out\art-set.json",
            [
                @"C:\out\art-cyan.gcode",
                @"C:\out\art-magenta.gcode",
                @"C:\out\art-yellow.gcode",
                @"C:\out\art-black.gcode"
            ],
            CmykWorkspaceMotionMode.FixedAngle,
            CmykFixedAngleScreenStyle.WavesColor,
            new string('a', 64),
            10,
            100,
            4));
        Assert.True(viewModel.CanUploadCmykPackage);
        Assert.True(viewModel.UploadCmykPackageCommand.CanExecute(null));
        var requested = false;
        viewModel.UploadCmykPackageRequested += (_, _) => requested = true;
        viewModel.UploadCmykPackageCommand.Execute(null);
        Assert.True(requested);

        viewModel.SetSenderBusy(true);
        Assert.False(viewModel.CanUploadCmykPackage);
        viewModel.SetSenderBusy(false);
        var now = DateTimeOffset.UtcNow;
        viewModel.SetSenderPackage(new SenderPackageSummary(
            "package-1",
            "art",
            "plotter-profile",
            "art-set.json",
            WorkQueuePackageState.Queued,
            SenderPrintPackageContract.OrderedChannels,
            [],
            "Y",
            "job-y",
            0,
            4,
            now,
            now,
            null,
            null));

        Assert.Contains("Y → C → M → K", viewModel.CmykPackageStatus);
        Assert.Contains("Queued", viewModel.CmykPackageStatus);
    }

    private static MainViewModel CreateViewModelWithPlan()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.SetPlanResult(new PlanningResult(
            "test",
            "sample.svg",
            "sample.gcode",
            Succeeded: true,
            ExitCode: 0,
            LineCount: 10,
            FileSizeBytes: 200,
            TimeSpan.FromSeconds(1),
            string.Empty,
            string.Empty));
        return viewModel;
    }

    private static SenderJobSummary CreateJob(SenderJobState state)
    {
        var now = DateTimeOffset.UtcNow;
        return new SenderJobSummary(
            "job-1",
            "sample.gcode",
            "plotter-profile",
            new string('d', 64),
            10,
            200,
            state,
            now,
            now,
            Revision: 2,
            SenderMotionMode.XYOnly);
    }
}
