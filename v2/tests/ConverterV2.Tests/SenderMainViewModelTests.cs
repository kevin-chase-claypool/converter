using ConverterV2.Host.ViewModels;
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
