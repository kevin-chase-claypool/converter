using ConverterV2.Host.ViewModels;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;

namespace ConverterV2.Tests;

public sealed class DeviceControllerSettingsViewModelTests
{
    [Fact]
    public void Service_status_controls_read_only_configuration_availability()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        viewModel.ApplyServiceStatus(
            CreateStatus(
                new SenderControllerCapabilities(
                    CanObserveController: true,
                    CanReadSettings: true,
                    CanWriteSettings: false,
                    CanUseRuntimeControls: true,
                    CanStartMotion: false),
                Runtime(100, canAdjust: false)));

        Assert.True(viewModel.IsAvailable);
        Assert.True(viewModel.CanRefreshSettings);
        Assert.Equal("100%", viewModel.FeedOverrideText);
        Assert.False(viewModel.CanAdjustFeedOverride);
        Assert.Contains(
            "Locked until Running or Held",
            viewModel.RuntimeStatus);

        viewModel.ApplyServiceStatus(CreateStatus(null, null));
        Assert.False(viewModel.IsAvailable);
        Assert.False(viewModel.CanRefreshSettings);
    }

    [Fact]
    public void Configuration_snapshot_is_sorted_searchable_and_read_only()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        var capturedAt = new DateTimeOffset(
            2026,
            12,
            15,
            10,
            30,
            0,
            TimeSpan.Zero);
        viewModel.SetConfiguration(
            new ControllerConfigurationSnapshot(
                "mock",
                "Mock grblHAL RP23CNC",
                "grblHAL 1.1",
                capturedAt,
                7,
                "abc123def456",
                IsFresh: true,
                Error: null,
                [
                    new ControllerSettingValue(
                        130,
                        "Maximum X travel",
                        "177.800",
                        "Limits",
                        "mm"),
                    new ControllerSettingValue(
                        100,
                        "X steps per mm",
                        "80.000",
                        "Axes",
                        "steps/mm"),
                    new ControllerSettingValue(
                        999,
                        "$999",
                        "custom",
                        "Unknown")
                ]));

        Assert.False(viewModel.IsLoading);
        Assert.True(viewModel.IsAvailable);
        Assert.Equal("Mock grblHAL RP23CNC", viewModel.ControllerIdentity);
        Assert.Equal("abc123def456", viewModel.Fingerprint);
        Assert.Equal([100, 130, 999], viewModel.VisibleSettings.Select(
            setting => setting.Id));
        Assert.Equal(
            ["Axes", "Limits", "Unknown"],
            viewModel.VisibleGroups.Select(group => group.Group));
        Assert.Equal(
            "80.000 steps/mm",
            viewModel.VisibleSettings[0].DisplayValue);
        Assert.All(
            viewModel.VisibleSettings,
            setting => Assert.True(setting.IsReadOnly));

        viewModel.SearchText = "steps";
        var filtered = Assert.Single(viewModel.VisibleSettings);
        Assert.Equal(100, filtered.Id);
        Assert.Equal(
            "Axes",
            Assert.Single(viewModel.VisibleGroups).Group);

        viewModel.SearchText = "999";
        Assert.Equal(999, Assert.Single(viewModel.VisibleSettings).Id);

        viewModel.SearchText = "limits";
        Assert.Equal(130, Assert.Single(viewModel.VisibleSettings).Id);

        viewModel.SearchText = string.Empty;
        Assert.Equal(3, viewModel.VisibleSettings.Count);
    }

    [Fact]
    public void Feed_override_commands_are_enabled_only_for_live_runtime_state()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        var targets = new List<int>();
        viewModel.FeedOverrideRequested += (_, args) =>
        {
            targets.Add(args.Percent);
            viewModel.SetRuntime(
                Runtime(args.Percent, canAdjust: true));
        };

        viewModel.SetRuntime(Runtime(80, canAdjust: false));
        Assert.False(viewModel.IncreaseFeedBy10Command.CanExecute(null));
        viewModel.IncreaseFeedBy10Command.Execute(null);
        Assert.Empty(targets);

        viewModel.SetRuntime(Runtime(80, canAdjust: true));
        Assert.True(viewModel.IncreaseFeedBy10Command.CanExecute(null));
        Assert.True(viewModel.DecreaseFeedBy1Command.CanExecute(null));

        viewModel.IncreaseFeedBy10Command.Execute(null);
        Assert.Equal([90], targets);
        Assert.Equal("90%", viewModel.FeedOverrideText);

        viewModel.DecreaseFeedBy1Command.Execute(null);
        Assert.Equal(89, targets[^1]);

        viewModel.ResetFeedOverrideCommand.Execute(null);
        Assert.Equal(100, targets[^1]);
        Assert.False(viewModel.IsPersistent);
    }

    [Fact]
    public void Running_and_held_states_report_live_runtime_controls()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        viewModel.SetRuntime(Runtime(125, canAdjust: true));

        Assert.True(viewModel.CanAdjustFeedOverride);
        Assert.True(viewModel.CanDecreaseFeed);
        Assert.True(viewModel.CanIncreaseFeed);
        Assert.True(viewModel.CanResetFeed);
        Assert.Contains(
            "Adjustable while Running or Held",
            viewModel.RuntimeStatus);
        Assert.Contains("runtime only", viewModel.RuntimeStatus);
    }

    [Fact]
    public void Runtime_errors_disable_commands_and_report_inline()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        viewModel.SetRuntime(
            Runtime(
                80,
                canAdjust: true,
                canPause: true,
                canPauseAfterStroke: true,
                canStop: true));
        Assert.True(viewModel.IncreaseFeedBy10Command.CanExecute(null));
        Assert.True(viewModel.PauseActiveJobCommand.CanExecute(null));
        Assert.True(viewModel.StopActiveJobCommand.CanExecute(null));

        viewModel.BeginRuntimeUpdate();
        Assert.False(viewModel.IncreaseFeedBy10Command.CanExecute(null));
        Assert.False(viewModel.PauseActiveJobCommand.CanExecute(null));
        Assert.False(viewModel.StopActiveJobCommand.CanExecute(null));
        Assert.True(viewModel.IsRuntimeBusy);

        viewModel.SetRuntimeError("Feed override rejected: not Idle.");
        Assert.False(viewModel.IsRuntimeBusy);
        Assert.Equal(
            "Feed override rejected: not Idle.",
            viewModel.RuntimeStatus);
        Assert.False(viewModel.IncreaseFeedBy10Command.CanExecute(null));
        Assert.False(viewModel.PauseActiveJobCommand.CanExecute(null));
        Assert.False(viewModel.StopActiveJobCommand.CanExecute(null));
    }

    [Fact]
    public void Runtime_job_commands_follow_reported_capabilities()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        var actions = new List<RuntimeJobControlAction>();
        viewModel.RuntimeJobActionRequested += (_, args) =>
            actions.Add(args.Action);

        viewModel.SetRuntime(
            Runtime(
                80,
                canAdjust: true,
                canPause: true,
                canPauseAfterStroke: true,
                canResume: false,
                canStop: true));
        Assert.True(viewModel.PauseActiveJobCommand.CanExecute(null));
        Assert.False(viewModel.ResumeActiveJobCommand.CanExecute(null));
        Assert.True(viewModel.StopActiveJobCommand.CanExecute(null));

        viewModel.PauseActiveJobCommand.Execute(null);
        Assert.Equal(
            [RuntimeJobControlAction.Pause],
            actions);
        Assert.True(viewModel.IsRuntimeBusy);
        Assert.False(viewModel.PauseActiveJobCommand.CanExecute(null));

        viewModel.CancelRuntimeUpdate();
        Assert.False(viewModel.IsRuntimeBusy);
        Assert.True(viewModel.PauseActiveJobCommand.CanExecute(null));

        viewModel.SetRuntime(
            Runtime(
                80,
                canAdjust: true,
                canPause: true,
                canPauseAfterStroke: false,
                canResume: true,
                canStop: true));
        Assert.False(viewModel.PauseActiveJobCommand.CanExecute(null));
        Assert.True(viewModel.ResumeActiveJobCommand.CanExecute(null));

        viewModel.ResumeActiveJobCommand.Execute(null);
        viewModel.CancelRuntimeUpdate();
        viewModel.StopActiveJobCommand.Execute(null);

        Assert.Equal(
            [
                RuntimeJobControlAction.Pause,
                RuntimeJobControlAction.Resume,
                RuntimeJobControlAction.Stop
            ],
            actions);
        Assert.True(viewModel.IsRuntimeBusy);
    }

    [Fact]
    public void Primary_operator_control_combines_start_and_resume_with_reasons()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        var actions = new List<RuntimeJobControlAction>();
        var startRequests = 0;
        viewModel.RuntimeJobActionRequested += (_, args) =>
            actions.Add(args.Action);
        viewModel.StartJobRequested += (_, _) => startRequests++;

        viewModel.SetOperatorAvailability(
            canStart: true,
            "Ready. All safety checks passed.");

        Assert.Equal("Start", viewModel.PrimaryJobLabel);
        Assert.True(viewModel.PrimaryJobCommand.CanExecute(null));
        Assert.Equal(
            "Ready. All safety checks passed.",
            viewModel.PrimaryJobReason);

        viewModel.PrimaryJobCommand.Execute(null);
        Assert.Equal(1, startRequests);
        Assert.True(viewModel.IsRuntimeBusy);
        Assert.Empty(actions);

        viewModel.CancelRuntimeUpdate();
        viewModel.SetRuntime(
            Runtime(
                100,
                canAdjust: false,
                canPause: false,
                canPauseAfterStroke: false,
                canResume: true,
                canStop: true));

        Assert.Equal("Resume", viewModel.PrimaryJobLabel);
        Assert.True(viewModel.PrimaryJobCommand.CanExecute(null));
        Assert.Contains(
            "same confirmed pen-up",
            viewModel.PrimaryJobReason);
        viewModel.PrimaryJobCommand.Execute(null);
        Assert.Equal(
            [RuntimeJobControlAction.Resume],
            actions);
        Assert.Contains("Immediate controlled", viewModel.StopReason);
    }

    [Fact]
    public void Pause_reason_distinguishes_missing_safe_boundary()
    {
        var viewModel = new DeviceControllerSettingsViewModel();
        viewModel.SetRuntime(
            Runtime(
                100,
                canAdjust: true,
                canPause: true,
                canPauseAfterStroke: false,
                canStop: true));

        Assert.False(viewModel.PauseActiveJobCommand.CanExecute(null));
        Assert.Contains(
            "no confirmed M5/P115 pen-up boundary",
            viewModel.PauseReason);
        Assert.Contains(
            "Pause waits",
            viewModel.OperatorNextAction);
    }

    [Fact]
    public void Main_view_model_syncs_controller_settings_with_sender_status()
    {
        var viewModel = new MainViewModel(
            "https://rpi4-hmi.tail9c7564.ts.net/",
            "https://rpi4-hmi.tail9c7564.ts.net:8443",
            "profile",
            senderTokenConfigured: true);
        viewModel.SetSenderConnection(
            CreateStatus(
                new SenderControllerCapabilities(
                    CanObserveController: true,
                    CanReadSettings: true,
                    CanWriteSettings: false,
                    CanUseRuntimeControls: true,
                    CanStartMotion: false),
                Runtime(85, canAdjust: true)));

        Assert.True(viewModel.ControllerSettings.IsAvailable);
        Assert.True(
            viewModel.ControllerSettings.IncreaseFeedBy10Command.CanExecute(
                null));
        Assert.Equal("85%", viewModel.ControllerSettings.FeedOverrideText);

        viewModel.SetSenderConnectionFailure("offline");
        Assert.False(viewModel.ControllerSettings.IsAvailable);
        Assert.False(viewModel.ControllerSettings.CanAdjustFeedOverride);
    }

    private static SenderRuntimeControlSnapshot Runtime(
        int percent,
        bool canAdjust,
        bool canPause = false,
        bool canPauseAfterStroke = false,
        bool pauseAfterStrokePending = false,
        bool pausedAfterStroke = false,
        bool canResume = false,
        bool canStop = false) =>
        new(
            percent,
            canAdjust,
            CanPause: canPause,
            CanResume: canResume,
            CanStop: canStop,
            IsPersistent: false,
            UpdatedAt: new DateTimeOffset(
                2026,
                12,
                15,
                10,
                30,
                0,
                TimeSpan.Zero),
            CanPauseAfterStroke: canPauseAfterStroke,
            PauseAfterStrokePending: pauseAfterStrokePending,
            PausedAfterStroke: pausedAfterStroke);

    private static SenderServiceStatus CreateStatus(
        SenderControllerCapabilities? capabilities,
        SenderRuntimeControlSnapshot? runtime) =>
        new(
            "mock",
            HasHardwareAuthority: false,
            SenderControllerState.Idle,
            ActiveJobId: null,
            new DateTimeOffset(
                2026,
                12,
                15,
                10,
                30,
                0,
                TimeSpan.Zero),
            ControllerProbe: null,
            OwnerLease: null,
            Capabilities: capabilities,
            RuntimeControls: runtime);
}
