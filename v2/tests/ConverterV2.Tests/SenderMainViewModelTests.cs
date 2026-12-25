using ConverterV2.Host.ViewModels;
using ConverterV2.Host.Services;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;
using ConverterV2.Workflow;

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
        Assert.False(viewModel.ControllerSettings.CanStart);
        Assert.Contains(
            "No uploaded job",
            viewModel.ControllerSettings.PrimaryJobReason);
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
        Assert.False(viewModel.CanUploadAndStart);

        viewModel.SetSenderJob(
            CreateJob(SenderJobState.Ready),
            preflightPassed: true);

        Assert.True(viewModel.CanStartPrint);
        Assert.True(viewModel.CanStartPrintAction);
        Assert.True(viewModel.CanUploadAndStart);
        Assert.True(viewModel.ControllerSettings.CanStart);
        Assert.Equal(
            "Start",
            viewModel.ControllerSettings.PrimaryJobLabel);
        Assert.Contains(
            "Ready",
            viewModel.ControllerSettings.PrimaryJobReason);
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
    public void Workflow_selection_exposes_only_the_matching_upload_action()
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
            CreateJob(SenderJobState.Ready),
            preflightPassed: true);
        viewModel.Cmyk.SetResult(CreateCmykResult());

        Assert.True(viewModel.IsSingleArtworkWorkflow);
        Assert.False(viewModel.IsCmykWorkflow);
        Assert.True(viewModel.CanUploadGcode);
        Assert.True(viewModel.CanUploadAndStart);
        Assert.True(viewModel.CanStartPrintAction);
        Assert.False(viewModel.CanUploadCmykPackage);
        Assert.True(viewModel.CanSendToDevice);
        Assert.True(viewModel.SendToDeviceCommand.CanExecute(null));
        Assert.True(viewModel.StartPrintCommand.CanExecute(null));
        Assert.Equal(
            "Upload single G-code",
            viewModel.DeviceSendButtonLabel);
        Assert.Equal(viewModel.GateSummary, viewModel.DeviceGateSummary);

        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.Cmyk;

        Assert.False(viewModel.IsSingleArtworkWorkflow);
        Assert.True(viewModel.IsCmykWorkflow);
        Assert.False(viewModel.CanUploadGcode);
        Assert.False(viewModel.CanUploadAndStart);
        Assert.False(viewModel.CanStartPrintAction);
        Assert.False(viewModel.ControllerSettings.CanStart);
        Assert.Contains(
            "work-queue",
            viewModel.ControllerSettings.PrimaryJobReason);
        Assert.True(viewModel.CanUploadCmykPackage);
        Assert.True(viewModel.CanSendToDevice);
        Assert.True(viewModel.SendToDeviceCommand.CanExecute(null));
        Assert.False(viewModel.StartPrintCommand.CanExecute(null));
        Assert.Equal(
            "Upload CMYK package",
            viewModel.DeviceSendButtonLabel);
        Assert.Contains("Y → C → M → K", viewModel.DeviceGateSummary);

        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.SingleArtwork;

        Assert.True(viewModel.IsSingleArtworkWorkflow);
        Assert.True(viewModel.CanUploadGcode);
        Assert.False(viewModel.CanUploadCmykPackage);
        Assert.True(viewModel.CanSendToDevice);
        Assert.True(viewModel.SendToDeviceCommand.CanExecute(null));
    }

    [Fact]
    public void Upload_and_print_requires_hardware_authority_for_both_workflows()
    {
        var viewModel = CreateViewModelWithPlan();
        viewModel.Cmyk.SetResult(CreateCmykResult());
        viewModel.SelectedDeviceSendChoice =
            DeviceSendChoices.UploadAndPrint;
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "mock",
            HasHardwareAuthority: false,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));

        Assert.False(viewModel.CanSendToDevice);
        Assert.False(viewModel.SendToDeviceCommand.CanExecute(null));
        Assert.Equal(
            "Upload and print single G-code",
            viewModel.DeviceSendButtonLabel);

        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.Cmyk;

        Assert.False(viewModel.CanSendToDevice);
        Assert.False(viewModel.SendToDeviceCommand.CanExecute(null));
        Assert.Equal(
            "Upload and print CMYK package",
            viewModel.DeviceSendButtonLabel);
        Assert.Contains(
            "hardware control",
            viewModel.DeviceGateSummary,
            StringComparison.Ordinal);

        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));

        Assert.False(viewModel.CanSendToDevice);
        Assert.False(viewModel.SendToDeviceCommand.CanExecute(null));
        Assert.Contains(
            "Home & Register",
            viewModel.DeviceGateSummary,
            StringComparison.Ordinal);
        viewModel.MarkHomeAndRegistrationEvidence(
            DateTimeOffset.UtcNow);
        Assert.True(viewModel.CanSendToDevice);
        Assert.True(viewModel.SendToDeviceCommand.CanExecute(null));
        Assert.Contains(
            "fresh safety checks",
            viewModel.DeviceGateSummary,
            StringComparison.Ordinal);
        DeviceSendIntent? requested = null;
        viewModel.SendToDeviceRequested +=
            (_, args) => requested = args.Intent;
        viewModel.SendToDeviceCommand.Execute(null);
        Assert.Equal(DeviceSendIntent.UploadAndPrint, requested);
    }

    [Fact]
    public void Cmyk_print_order_matches_convert_workflow_after_package_generation()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.Cmyk;
        viewModel.Cmyk.SetImage(@"C:\art\portrait.png");
        viewModel.Cmyk.SetPreviewReady("Preview ready");

        Assert.Equal(4, viewModel.PrintReadinessSteps.Count);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.Equal("Generate CMYK", viewModel.PrintReadinessSteps[0].ActionLabel);

        viewModel.Cmyk.SetResult(CreateCmykResult());
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            Capabilities: CreateCommissioningCapabilities()));

        Assert.True(viewModel.PrintReadinessSteps[0].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[1].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[2].IsCurrent);
        Assert.True(viewModel.SendToPrinterCommand.CanExecute(null));
        Assert.False(viewModel.SendAndPrintCommand.CanExecute(null));

        viewModel.MarkHomeAndRegistrationEvidence(
            DateTimeOffset.UtcNow);

        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[3].IsCurrent);
        Assert.True(viewModel.SendToPrinterCommand.CanExecute(null));
        Assert.True(viewModel.SendAndPrintCommand.CanExecute(null));
        Assert.Equal(
            "Ready. Choose Send to printer or Send & print.",
            viewModel.PrintReadinessSummary);
    }

    [Fact]
    public void Cmyk_package_upload_requires_result_and_authenticated_sender()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.SelectedPreparationTool =
            PreparationToolCatalog.Cmyk;
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "mock",
            HasHardwareAuthority: false,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));

        Assert.False(viewModel.CanUploadCmykPackage);
        Assert.False(viewModel.CanSendToDevice);
        Assert.False(viewModel.SendToDeviceCommand.CanExecute(null));
        viewModel.Cmyk.SetResult(CreateCmykResult());
        Assert.True(viewModel.CanUploadCmykPackage);
        Assert.True(viewModel.CanSendToDevice);
        Assert.True(viewModel.SendToDeviceCommand.CanExecute(null));
        DeviceSendIntent? requested = null;
        viewModel.SendToDeviceRequested +=
            (_, args) => requested = args.Intent;
        viewModel.SendToDeviceCommand.Execute(null);
        Assert.Equal(DeviceSendIntent.UploadOnly, requested);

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
        Assert.Contains("automatic advance", viewModel.CmykPackageStatus);
        Assert.True(viewModel.RequireCmykPenChange);
    }

    [Fact]
    public void Header_send_menu_dispatches_upload_only_and_upload_and_print()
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
        var now = DateTimeOffset.UtcNow;
        viewModel.MarkHomeAndRegistrationEvidence(now);
        var requested = new List<DeviceSendIntent>();
        viewModel.SendToDeviceRequested +=
            (_, args) => requested.Add(args.Intent);

        Assert.True(viewModel.SendToPrinterCommand.CanExecute(null));
        Assert.True(viewModel.SendAndPrintCommand.CanExecute(null));
        viewModel.SendToPrinterCommand.Execute(null);
        viewModel.SendAndPrintCommand.Execute(null);

        Assert.Equal(
            [
                DeviceSendIntent.UploadOnly,
                DeviceSendIntent.UploadAndPrint
            ],
            requested);
        Assert.Same(
            DeviceSendChoices.UploadAndPrint,
            viewModel.SelectedDeviceSendChoice);
    }

    [Fact]
    public void Header_send_menu_keeps_print_gated_when_authority_is_missing()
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

        Assert.True(viewModel.SendToPrinterCommand.CanExecute(null));
        Assert.False(viewModel.SendAndPrintCommand.CanExecute(null));
    }

    [Fact]
    public void In_memory_slice_unlocks_send_without_a_saved_gcode_file()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.HasSource = true;
        viewModel.SetTransientSliceResult(
            CreateSliceResult(),
            viewModel.SettingsFingerprint,
            m3CommandCount: 2,
            m5CommandCount: 3);
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));

        Assert.True(viewModel.HasTransientSlice);
        Assert.False(viewModel.HasPlannedJob);
        Assert.True(viewModel.HasCurrentUploadableOutput);
        Assert.Equal(string.Empty, viewModel.GcodePath);
        Assert.Equal("Slice ready", viewModel.PlanStatus);
        Assert.Contains(
            "no G-code file was saved",
            viewModel.PlanSummary,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            new PlanSummaryRow("Output", "No G-code file was saved"),
            viewModel.PlanSummaryRows);
        Assert.True(viewModel.SendToPrinterCommand.CanExecute(null));
        Assert.False(viewModel.SendAndPrintCommand.CanExecute(null));
        var now = DateTimeOffset.UtcNow;
        viewModel.MarkHomeAndRegistrationEvidence(now);
        Assert.True(viewModel.SendAndPrintCommand.CanExecute(null));
    }

    [Fact]
    public void Print_order_checklist_advances_and_persists_with_verified_steps()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var now = DateTimeOffset.UtcNow;
        viewModel.HasSource = true;

        Assert.Equal(4, viewModel.PrintReadinessSteps.Count);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.Equal(
            "Next: Slice plate.",
            viewModel.PrintReadinessSummary);

        viewModel.SetTransientSliceResult(
            CreateSliceResult(),
            viewModel.SettingsFingerprint);
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            now,
            ControllerProbe: null,
            OwnerLease: null,
            Capabilities: CreateCommissioningCapabilities()));

        Assert.True(viewModel.PrintReadinessSteps[0].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[1].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[2].IsCurrent);
        Assert.False(viewModel.SendAndPrintCommand.CanExecute(null));
        Assert.StartsWith(
            "Next: Home & Register",
            viewModel.PrintReadinessSummary);

        viewModel.MarkHomeAndRegistrationEvidence(now);

        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[3].IsCurrent);
        Assert.True(viewModel.HasFreshPenClearEvidence);
        Assert.True(viewModel.SendAndPrintCommand.CanExecute(null));
        Assert.Equal(
            "Ready. Choose Send and print.",
            viewModel.PrintReadinessSummary);

        viewModel.RefreshSafetyEvidence(
            now + TimeSpan.FromMinutes(6));

        Assert.True(viewModel.HasFreshCommissioningEvidence);
        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[3].IsCurrent);
        Assert.True(viewModel.SendAndPrintCommand.CanExecute(null));
    }

    [Fact]
    public void Blocked_pen_clear_preflight_keeps_print_locked()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        viewModel.HasSource = true;
        viewModel.SetTransientSliceResult(
            CreateSliceResult(),
            viewModel.SettingsFingerprint);
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            Capabilities: CreateCommissioningCapabilities()));

        viewModel.SetSenderPreflightBlocked(
            "Safety preflight failed",
            [
                "Pen-clear state is not confirmed."
            ]);

        Assert.True(viewModel.HasFreshHomeAndRegistrationEvidence);
        Assert.False(viewModel.HasFreshPenClearEvidence);
        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.False(viewModel.PrintReadinessSteps[3].IsCurrent);
        Assert.False(viewModel.SendAndPrintCommand.CanExecute(null));
        Assert.Equal(
            "Next: Home & Register to refresh pen-clear evidence.",
            viewModel.PrintReadinessSummary);
    }

    [Fact]
    public void Remote_p113_evidence_confirms_pen_clear_without_parking()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var now = DateTimeOffset.UtcNow;
        viewModel.HasSource = true;
        var homeAt = now.AddMinutes(-2);
        var penAt = now.AddSeconds(-10);

        Assert.True(viewModel.ApplyRemoteCommissioningEvidence(
            new ControllerSafetyEvidenceSnapshot(
                Homed: false,
                Registered: false,
                PenClear: true,
                Parked: false,
                HomedObservedAt: null,
                RegisteredObservedAt: null,
                PenClearObservedAt: penAt,
                ParkedObservedAt: null)));

        Assert.False(viewModel.HasFreshHomeAndRegistrationEvidence);
        Assert.True(viewModel.HasFreshPenClearEvidence);
        Assert.False(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.Equal("Next: Slice plate.", viewModel.PrintReadinessSummary);

        Assert.True(viewModel.ApplyRemoteCommissioningEvidence(
            new ControllerSafetyEvidenceSnapshot(
                Homed: true,
                Registered: true,
                PenClear: true,
                Parked: false,
                HomedObservedAt: homeAt,
                RegisteredObservedAt: homeAt,
                PenClearObservedAt: penAt,
                ParkedObservedAt: null)));

        Assert.True(viewModel.HasFreshHomeAndRegistrationEvidence);
        Assert.True(viewModel.HasFreshPenClearEvidence);
        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.Equal("Next: Slice plate.", viewModel.PrintReadinessSummary);

        Assert.True(viewModel.ApplyRemoteCommissioningEvidence(
            new ControllerSafetyEvidenceSnapshot(
                Homed: true,
                Registered: true,
                PenClear: false,
                Parked: false,
                HomedObservedAt: homeAt,
                RegisteredObservedAt: homeAt,
                PenClearObservedAt: null,
                ParkedObservedAt: null)));

        Assert.True(viewModel.HasFreshHomeAndRegistrationEvidence);
        Assert.False(viewModel.HasFreshPenClearEvidence);
        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.False(viewModel.HasFreshCommissioningEvidence);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.Equal("Next: Slice plate.", viewModel.PrintReadinessSummary);

        Assert.True(viewModel.ApplyRemoteCommissioningEvidence(
            new ControllerSafetyEvidenceSnapshot(
                Homed: true,
                Registered: true,
                PenClear: true,
                Parked: false,
                HomedObservedAt: homeAt,
                RegisteredObservedAt: homeAt,
                PenClearObservedAt: penAt,
                ParkedObservedAt: null)));

        Assert.True(viewModel.HasFreshHomeAndRegistrationEvidence);
        Assert.True(viewModel.HasFreshPenClearEvidence);
        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.HasFreshCommissioningEvidence);

        Assert.False(viewModel.ApplyRemoteCommissioningEvidence(
            new ControllerSafetyEvidenceSnapshot(
                Homed: true,
                Registered: true,
                PenClear: true,
                Parked: false,
                HomedObservedAt: now.AddMinutes(-6),
                RegisteredObservedAt: now.AddMinutes(-6),
                PenClearObservedAt: now.AddMinutes(-6),
                ParkedObservedAt: null)));

        Assert.True(viewModel.HasFreshCommissioningEvidence);
        Assert.True(viewModel.PrintReadinessSteps[2].IsComplete);
    }

    [Fact]
    public void Settings_change_invalidates_the_in_memory_slice_before_send()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var profile = PlannerSettingsProfiles.CreateDefault();
        viewModel.SetSettingsProfile(profile);
        var slicedFingerprint = viewModel.SettingsFingerprint;
        viewModel.SetTransientSliceResult(
            CreateSliceResult(),
            slicedFingerprint);
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "hardware",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null));
        Assert.True(viewModel.CanUploadGcode);

        viewModel.SetSettingsProfile(
            PlannerSettingsProfiles.WithPenDiameter(
                profile,
                0.25));

        Assert.NotEqual(
            slicedFingerprint,
            viewModel.SettingsFingerprint);
        Assert.False(viewModel.HasCurrentUploadableOutput);
        Assert.False(viewModel.CanUploadGcode);
        Assert.False(viewModel.SendToPrinterCommand.CanExecute(null));
        Assert.False(viewModel.SendAndPrintCommand.CanExecute(null));

        viewModel.DiscardPreparedOutput(
            "Settings changed after slicing.");

        Assert.False(viewModel.HasTransientSlice);
        Assert.Equal("Slice required", viewModel.PlanStatus);
        Assert.Equal(string.Empty, viewModel.GcodePath);
    }

    [Fact]
    public void Slice_completed_with_stale_settings_is_not_uploadable()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var profile = PlannerSettingsProfiles.CreateDefault();
        viewModel.SetSettingsProfile(profile);
        var plannedFingerprint = viewModel.SettingsFingerprint;
        viewModel.SetSettingsProfile(
            PlannerSettingsProfiles.WithPenDiameter(
                profile,
                0.25));

        viewModel.SetTransientSliceResult(
            CreateSliceResult(),
            plannedFingerprint);

        Assert.False(viewModel.HasTransientSlice);
        Assert.False(viewModel.HasCurrentUploadableOutput);
        Assert.Equal("Settings changed", viewModel.PlanStatus);
    }

    [Fact]
    public void Commissioning_commands_require_authority_capability_and_idle_state()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var capabilities = new SenderControllerCapabilities(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: true,
            CanRunCommissioningActions: true);
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "grblhal-telnet",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            capabilities));

        var requested = new List<ControllerCommissioningAction>();
        viewModel.CommissioningRequested +=
            (_, args) => requested.Add(args.Action);
        Assert.True(viewModel.CanRunCommissioning);
        Assert.True(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.True(viewModel.PenUpAndParkCommand.CanExecute(null));

        viewModel.HomeAndRegisterCommand.Execute(null);
        Assert.Empty(requested);
        Assert.Equal(
            PrintReadinessStepState.Confirming,
            viewModel.PrintReadinessSteps[2].State);
        Assert.Equal(
            "Confirm Home & Register",
            viewModel.PrintReadinessSteps[2].ActionLabel);

        viewModel.HomeAndRegisterCommand.Execute(null);
        Assert.Equal(
            [ControllerCommissioningAction.HomeAndRegister],
            requested);
        Assert.Equal(
            PrintReadinessStepState.Running,
            viewModel.PrintReadinessSteps[2].State);
        Assert.False(viewModel.CanRunCommissioning);
        Assert.False(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.True(viewModel.CompleteCommissioningAction(
            ControllerCommissioningAction.HomeAndRegister));

        viewModel.PenUpAndParkCommand.Execute(null);
        Assert.Single(requested);
        Assert.True(viewModel.HasArmedCommissioningAction);
        Assert.Contains(
            "Confirm Pen Up & Park",
            viewModel.PrintReadinessSummary,
            StringComparison.Ordinal);

        viewModel.PenUpAndParkCommand.Execute(null);
        Assert.Equal(
            [
                ControllerCommissioningAction.HomeAndRegister,
                ControllerCommissioningAction.PenUpAndPark
            ],
            requested);
        Assert.True(viewModel.IsCommissioningActionRunning(
            ControllerCommissioningAction.PenUpAndPark));
        Assert.Equal(
            "Running Pen Up & Park (G65 P116) - waiting for controller acknowledgement.",
            viewModel.PrintReadinessSummary);
        Assert.True(viewModel.CompleteCommissioningAction(
            ControllerCommissioningAction.PenUpAndPark));

        viewModel.SetSenderConnection(new SenderServiceStatus(
            "grblhal-telnet",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: "active-job",
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            capabilities));
        Assert.False(viewModel.CanRunCommissioning);
        Assert.False(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.False(viewModel.PenUpAndParkCommand.CanExecute(null));

        viewModel.SenderUrl = "https://different-sender.example";
        Assert.False(viewModel.CanRunCommissioningActions);
    }

    [Fact]
    public void Commissioning_status_refreshes_when_sender_busy_clears()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var capabilities = new SenderControllerCapabilities(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: true,
            CanRunCommissioningActions: true);
        viewModel.SetSenderBusy(true, "Authenticating to the Pi sender...");
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "grblhal-telnet",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            capabilities));

        Assert.False(viewModel.CanRunCommissioning);
        Assert.Contains(
            "Commissioning requires",
            viewModel.CommissioningStatus,
            StringComparison.Ordinal);

        viewModel.SetSenderBusy(false);

        Assert.True(viewModel.CanRunCommissioning);
        Assert.True(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.True(viewModel.PenUpAndParkCommand.CanExecute(null));
        Assert.Equal(
            "Controller is Idle. Refresh home/register and clear/park evidence before Preflight.",
            viewModel.CommissioningStatus);

        viewModel.HomeAndRegisterCommand.Execute(null);
        viewModel.HomeAndRegisterCommand.Execute(null);
        viewModel.SetSenderBusy(true, "Running G65 P113 HOME + REGISTER...");
        var completion =
            "Home & Register completed: G65 P113 returned Idle. Safety evidence is fresh.";
        viewModel.SetCommissioningStatus(completion);
        viewModel.CompleteCommissioningAction(
            ControllerCommissioningAction.HomeAndRegister);
        viewModel.SetSenderBusy(false);

        Assert.Equal(completion, viewModel.CommissioningStatus);
    }

    [Fact]
    public void Sender_monitor_refreshes_stale_controller_gate_for_commissioning()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var capabilities = new SenderControllerCapabilities(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: true,
            CanRunCommissioningActions: true);
        var now = DateTimeOffset.UtcNow;
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "grblhal-telnet",
            HasHardwareAuthority: true,
            SenderControllerState.Run,
            ActiveJobId: null,
            now,
            ControllerProbe: null,
            OwnerLease: null,
            capabilities));
        Assert.False(viewModel.CanRunCommissioning);
        Assert.False(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.False(viewModel.PenUpAndParkCommand.CanExecute(null));

        SenderMonitorSnapshot IdleMonitor(long sequence) =>
            new(
                "stream-1",
                sequence,
                "status",
                now,
                new SenderStatusSnapshot(
                    "grblhal-telnet",
                    HasHardwareAuthority: true,
                    SenderControllerState.Idle,
                    ActiveJobId: null,
                    now,
                    capabilities),
                ActiveJob: null,
                LatestJob: null);

        viewModel.ApplySenderMonitor(IdleMonitor(1));

        Assert.True(viewModel.CanRunCommissioning);
        Assert.True(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.True(viewModel.PenUpAndParkCommand.CanExecute(null));
        Assert.Equal(
            "grblhal-telnet | Idle | hardware authority | no active job",
            viewModel.SenderConnectionStatus);
        Assert.Contains(
            "Controller is Idle.",
            viewModel.CommissioningStatus,
            StringComparison.Ordinal);

        viewModel.HomeAndRegisterCommand.Execute(null);
        Assert.True(viewModel.HasArmedCommissioningAction);
        viewModel.ApplySenderMonitor(IdleMonitor(2));
        Assert.True(viewModel.HasArmedCommissioningAction);
        Assert.Contains(
            "Confirm Home & Register",
            viewModel.CommissioningStatus,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Native_commissioning_click_arms_checklist_before_sending()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var capabilities = new SenderControllerCapabilities(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: true,
            CanRunCommissioningActions: true);
        viewModel.HasSource = true;
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "grblhal-telnet",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            capabilities));
        var requested = new List<ControllerCommissioningAction>();
        viewModel.CommissioningRequested +=
            (_, args) => requested.Add(args.Action);

        viewModel.HomeAndRegisterCommand.Execute(null);

        Assert.Empty(requested);
        Assert.True(viewModel.PrintReadinessSteps[2].IsConfirming);
        Assert.False(viewModel.PrintReadinessSteps[2].IsComplete);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.Equal(
            "Confirm Home & Register",
            viewModel.PrintReadinessSteps[2].ActionLabel);
        Assert.Equal(
            "Confirm · click again within 12 s",
            viewModel.PrintReadinessSteps[2].Status);
        Assert.Contains(
            "Confirm Home & Register",
            viewModel.PrintReadinessSummary,
            StringComparison.Ordinal);

        viewModel.RefreshSafetyEvidence(
            DateTimeOffset.UtcNow.AddSeconds(13));

        Assert.Empty(requested);
        Assert.False(viewModel.PrintReadinessSteps[2].IsConfirming);
        Assert.Equal("Home & Register", viewModel.PrintReadinessSteps[2].ActionLabel);
        Assert.Equal("Next: Slice plate.", viewModel.PrintReadinessSummary);
        Assert.Contains(
            "timed out",
            viewModel.CommissioningStatus,
            StringComparison.OrdinalIgnoreCase);

        viewModel.HomeAndRegisterCommand.Execute(null);
        viewModel.HomeAndRegisterCommand.Execute(null);

        Assert.Equal(
            [ControllerCommissioningAction.HomeAndRegister],
            requested);
        Assert.True(viewModel.PrintReadinessSteps[2].IsRunning);
        Assert.Equal("Running...", viewModel.PrintReadinessSteps[2].ActionLabel);
        Assert.Equal(
            "Running Home & Register (G65 P113) - waiting for controller acknowledgement.",
            viewModel.PrintReadinessSummary);

        Assert.True(viewModel.CompleteCommissioningAction(
            ControllerCommissioningAction.HomeAndRegister));

        Assert.False(viewModel.PrintReadinessSteps[2].IsRunning);
        Assert.Equal("Home & Register", viewModel.PrintReadinessSteps[2].ActionLabel);
    }

    [Fact]
    public void Remote_commissioning_operation_updates_checklist_running_state()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var capabilities = new SenderControllerCapabilities(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: true,
            CanRunCommissioningActions: true);
        viewModel.HasSource = true;
        viewModel.SetSenderConnection(new SenderServiceStatus(
            "grblhal-telnet",
            HasHardwareAuthority: true,
            SenderControllerState.Idle,
            ActiveJobId: null,
            DateTimeOffset.UtcNow,
            ControllerProbe: null,
            OwnerLease: null,
            capabilities));

        Assert.True(viewModel.ApplyRemoteCommissioningOperation(
            "Home & Register (G65 P113)"));

        Assert.True(viewModel.PrintReadinessSteps[2].IsRunning);
        Assert.Equal("Running...", viewModel.PrintReadinessSteps[2].ActionLabel);
        Assert.Equal(
            "Running Home & Register (G65 P113) - waiting for controller acknowledgement.",
            viewModel.PrintReadinessSummary);
        Assert.True(viewModel.PrintReadinessSteps[0].IsCurrent);
        Assert.False(viewModel.CanRunCommissioning);

        Assert.True(viewModel.ApplyRemoteCommissioningOperation(null));

        Assert.False(viewModel.PrintReadinessSteps[2].IsRunning);
        Assert.Equal("Next: Slice plate.", viewModel.PrintReadinessSummary);
        Assert.True(viewModel.CanRunCommissioning);
    }

    [Fact]
    public void Mock_commissioning_capability_remains_locked()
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
            OwnerLease: null,
            Capabilities: new SenderControllerCapabilities(
                true,
                true,
                false,
                true,
                false,
                false)));

        Assert.False(viewModel.CanRunCommissioning);
        Assert.False(viewModel.HomeAndRegisterCommand.CanExecute(null));
        Assert.False(viewModel.PenUpAndParkCommand.CanExecute(null));
    }

    [Fact]
    public void Operator_package_card_tracks_fifo_package_and_manual_pen_prompt()
    {
        var viewModel = new MainViewModel(
            "http://127.0.0.1:8766/",
            "http://127.0.0.1:8767",
            "plotter-profile",
            senderTokenConfigured: true);
        var packageRequests = 0;
        viewModel.OperatorPackageActionRequested += (_, _) =>
            packageRequests++;

        viewModel.ApplySenderMonitor(CreatePackageMonitor(
            WorkQueuePackageState.Queued,
            completedPrograms: 0,
            currentChannel: "Y"));
        Assert.True(viewModel.HasOperatorPackage);
        Assert.True(viewModel.CanPrintOperatorPackage);
        Assert.Equal("Start package print", viewModel.OperatorPackageActionLabel);
        Assert.True(viewModel.OperatorPackageActionCommand.CanExecute(null));
        viewModel.OperatorPackageActionCommand.Execute(null);
        Assert.Equal(1, packageRequests);

        viewModel.ApplySenderMonitor(CreatePackageMonitor(
            WorkQueuePackageState.AwaitingPenChange,
            completedPrograms: 1,
            currentChannel: "C"));
        Assert.True(viewModel.CanPrintOperatorPackage);
        Assert.Equal(
            "Confirm Cyan pen · Start C",
            viewModel.OperatorPackageActionLabel);
        Assert.Contains("Install the Cyan pen", viewModel.OperatorPackageReason);
        Assert.Contains(
            "Home & Register is not repeated",
            viewModel.OperatorPackageReason);

        viewModel.ApplySenderMonitor(CreatePackageMonitor(
            WorkQueuePackageState.Queued,
            completedPrograms: 0,
            currentChannel: "Y",
            active: true));
        Assert.False(viewModel.CanPrintOperatorPackage);
        Assert.Contains(
            "active job finishes",
            viewModel.OperatorPackageReason);
    }

    private static CmykWorkspaceExportResult CreateCmykResult()
    {
        return new CmykWorkspaceExportResult(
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
            4);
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

    private static SenderMonitorSnapshot CreatePackageMonitor(
        WorkQueuePackageState state,
        int completedPrograms,
        string? currentChannel,
        bool active = false)
    {
        var now = DateTimeOffset.UtcNow;
        var programs = SenderPrintPackageContract.OrderedChannels
            .Select((channel, index) => new SenderQueueProgramSummary(
                channel,
                SenderPrintPackageContract.Label(channel),
                $"job-{channel}",
                $"{channel}.gcode",
                new string(channel[0], 64).ToLowerInvariant(),
                index < completedPrograms
                    ? SenderJobState.Completed
                    : SenderJobState.Uploaded,
                null,
                null))
            .ToArray();
        var package = new SenderPackageSummary(
            "package-1",
            "portrait",
            "plotter-profile",
            "portrait-set.json",
            state,
            ["Y", "C", "M", "K"],
            programs,
            currentChannel,
            null,
            completedPrograms,
            4,
            now,
            now,
            state == WorkQueuePackageState.InProgress ? now : null,
            null);
        var probe = new ControllerProbeSnapshot(
            "grblhal-telnet-controller",
            true,
            ControllerProbeConnectionState.Connected,
            "10.10.10.2:23",
            null,
            active ? GrblHalControllerState.Run : GrblHalControllerState.Idle,
            active ? "Run" : "Idle",
            null,
            now,
            now,
            true,
            null,
            active ? "Running Y.gcode" : null);
        return new SenderMonitorSnapshot(
            "stream",
            1,
            "test",
            now,
            new SenderStatusSnapshot(
                "grblhal-telnet",
                true,
                active ? SenderControllerState.Run : SenderControllerState.Idle,
                active ? "job-Y" : null,
                now,
                CreateCommissioningCapabilities()),
            active ? CreateJob(SenderJobState.Running) : null,
            null,
            new SenderWorkQueueSnapshot([package], [], 10, now),
            probe);
    }

    private static SenderControllerCapabilities
        CreateCommissioningCapabilities()
    {
        return new SenderControllerCapabilities(
            CanObserveController: true,
            CanReadSettings: true,
            CanWriteSettings: false,
            CanUseRuntimeControls: true,
            CanStartMotion: true,
            CanRunCommissioningActions: true);
    }

    private static PlanningResult CreateSliceResult()
    {
        return new PlanningResult(
            "test slice planner",
            "sample.svg",
            "temporary.gcode",
            Succeeded: true,
            ExitCode: 0,
            LineCount: 10,
            FileSizeBytes: 200,
            TimeSpan.FromMilliseconds(25),
            StandardOutput: "slice generated",
            StandardError: string.Empty);
    }
}
