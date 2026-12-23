using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;

namespace ConverterV2.Host.ViewModels;

public sealed record ControllerSettingRowViewModel(
    int Id,
    string Label,
    string RawValue,
    string Group,
    string? Unit,
    string? DecodedValue,
    bool IsReadOnly)
{
    public string DisplayId => $"${Id}";

    public string DisplayValue =>
        string.IsNullOrWhiteSpace(Unit)
            ? RawValue
            : $"{RawValue} {Unit}";

    public string Detail =>
        string.IsNullOrWhiteSpace(DecodedValue)
            ? Group
            : $"{Group} · {DecodedValue}";
}

public sealed record ControllerSettingGroupViewModel(
    string Group,
    IReadOnlyList<ControllerSettingRowViewModel> Settings);

public sealed class FeedOverrideRequestedEventArgs(int percent) : EventArgs
{
    public int Percent { get; } = percent;
}

public enum RuntimeJobControlAction
{
    Pause,
    Resume,
    Stop
}

public sealed class RuntimeJobActionRequestedEventArgs(
    RuntimeJobControlAction action) : EventArgs
{
    public RuntimeJobControlAction Action { get; } = action;
}

public sealed partial class DeviceControllerSettingsViewModel : ObservableObject
{
    private IReadOnlyList<ControllerSettingRowViewModel> _allSettings = [];

    public DeviceControllerSettingsViewModel()
    {
        RefreshCommand = new RelayCommand(
            RequestRefresh,
            () => CanRefreshSettings);
        DecreaseFeedBy10Command = new RelayCommand(
            () => RequestFeed(Math.Max(10, FeedOverridePercent - 10)),
            () => CanDecreaseFeed);
        DecreaseFeedBy1Command = new RelayCommand(
            () => RequestFeed(Math.Max(10, FeedOverridePercent - 1)),
            () => CanDecreaseFeed);
        ResetFeedOverrideCommand = new RelayCommand(
            () => RequestFeed(100),
            () => CanResetFeed);
        IncreaseFeedBy1Command = new RelayCommand(
            () => RequestFeed(Math.Min(200, FeedOverridePercent + 1)),
            () => CanIncreaseFeed);
        IncreaseFeedBy10Command = new RelayCommand(
            () => RequestFeed(Math.Min(200, FeedOverridePercent + 10)),
            () => CanIncreaseFeed);
        PrimaryJobCommand = new RelayCommand(
            RequestPrimaryJob,
            () => CanPrimaryJob);
        PauseActiveJobCommand = new RelayCommand(
            () => RequestRuntimeJobAction(
                RuntimeJobControlAction.Pause),
            () => CanPause && !IsRuntimeBusy);
        ResumeActiveJobCommand = new RelayCommand(
            () => RequestRuntimeJobAction(
                RuntimeJobControlAction.Resume),
            () => CanResume && !IsRuntimeBusy);
        StopActiveJobCommand = new RelayCommand(
            () => RequestRuntimeJobAction(
                RuntimeJobControlAction.Stop),
            () => CanStop && !IsRuntimeBusy);
    }

    public event EventHandler? RefreshRequested;

    public event EventHandler<FeedOverrideRequestedEventArgs>?
        FeedOverrideRequested;

    public event EventHandler<RuntimeJobActionRequestedEventArgs>?
        RuntimeJobActionRequested;

    public event EventHandler? StartJobRequested;

    public ObservableCollection<ControllerSettingRowViewModel> VisibleSettings
    { get; } = [];

    public ObservableCollection<ControllerSettingGroupViewModel> VisibleGroups
    { get; } = [];

    public RelayCommand RefreshCommand { get; }

    public RelayCommand DecreaseFeedBy10Command { get; }

    public RelayCommand DecreaseFeedBy1Command { get; }

    public RelayCommand ResetFeedOverrideCommand { get; }

    public RelayCommand IncreaseFeedBy1Command { get; }

    public RelayCommand IncreaseFeedBy10Command { get; }

    public RelayCommand PrimaryJobCommand { get; }

    public RelayCommand PauseActiveJobCommand { get; }

    public RelayCommand ResumeActiveJobCommand { get; }

    public RelayCommand StopActiveJobCommand { get; }

    [ObservableProperty]
    private bool _isAvailable;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isRuntimeBusy;

    [ObservableProperty]
    private string _statusMessage =
        "Check the sender to load read-only controller settings.";

    [ObservableProperty]
    private string _controllerIdentity = "No controller snapshot loaded.";

    [ObservableProperty]
    private string _firmware = "Firmware unknown";

    [ObservableProperty]
    private string _fingerprint = "—";

    [ObservableProperty]
    private string _capturedAtText = "Never";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private int _feedOverridePercent = 100;

    [ObservableProperty]
    private bool _canAdjustFeedOverride;

    [ObservableProperty]
    private bool _canPause;

    [ObservableProperty]
    private bool _canStart;

    [ObservableProperty]
    private string _startBlockedReason =
        "No uploaded job. Slice and send the plate first.";

    [ObservableProperty]
    private bool _pauseAfterStrokePending;

    [ObservableProperty]
    private bool _pausedAfterStroke;

    [ObservableProperty]
    private bool _canResume;

    [ObservableProperty]
    private bool _canStop;

    [ObservableProperty]
    private bool _isPersistent;

    [ObservableProperty]
    private string _runtimeStatus =
        "Locked until a job is Running or Held.";

    public bool CanRefreshSettings =>
        IsAvailable &&
        !IsLoading;

    public bool CanDecreaseFeed =>
        CanAdjustFeedOverride &&
        !IsRuntimeBusy &&
        FeedOverridePercent > 10;

    public bool CanIncreaseFeed =>
        CanAdjustFeedOverride &&
        !IsRuntimeBusy &&
        FeedOverridePercent < 200;

    public bool CanResetFeed =>
        CanAdjustFeedOverride &&
        !IsRuntimeBusy &&
        FeedOverridePercent != 100;

    public string FeedOverrideText =>
        $"{FeedOverridePercent}%";

    private bool _runtimeCanPause;

    public bool CanPrimaryJob =>
        !IsRuntimeBusy &&
        (CanResume || CanStart);

    public string PrimaryJobLabel =>
        CanResume
            ? "Resume"
            : "Start";

    public string PrimaryJobReason =>
        IsRuntimeBusy
            ? "Sending command to the Sender…"
            : CanResume
                ? "Continues from the same confirmed pen-up."
                : CanStart
                    ? "Ready. All safety checks passed."
                    : StartBlockedReason;

    public string PauseReason =>
        PauseAfterStrokePending
            ? "Pause queued. Waiting for the next confirmed pen-up."
            : PausedAfterStroke
                ? "Paused safely at a confirmed pen-up."
                : CanPause
                    ? "Finishes the current stroke, lifts the pen, then waits."
                    : _runtimeCanPause
                        ? "Current job has no confirmed M5/P115 pen-up boundary."
                        : "No active job. Pause becomes available after Start.";

    public string StopReason =>
        CanStop
            ? "Immediate controlled software stop. Not the physical E-stop."
            : "No active job. Stop becomes available after Start.";

    public string OperatorNextAction =>
        IsRuntimeBusy
            ? "Sending command to the Sender…"
            : CanResume
                ? "Press Resume to continue from the same pen-up."
                : CanStart
                    ? "Start is ready. Press Start to begin the job."
                    : CanPause || CanStop
                        ? "Pause waits for the next confirmed pen-up. Stop is immediate."
                        : StartBlockedReason;

    partial void OnSearchTextChanged(string value)
    {
        ApplyFilter();
    }

    partial void OnIsAvailableChanged(bool value)
    {
        NotifyFeedCommandStates();
        RefreshCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsLoadingChanged(bool value)
    {
        RefreshCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsRuntimeBusyChanged(bool value)
    {
        NotifyFeedCommandStates();
    }

    partial void OnFeedOverridePercentChanged(int value)
    {
        OnPropertyChanged(nameof(FeedOverrideText));
        NotifyFeedCommandStates();
    }

    partial void OnCanAdjustFeedOverrideChanged(bool value)
    {
        NotifyFeedCommandStates();
    }

    partial void OnCanPauseChanged(bool value)
    {
        NotifyRuntimeJobCommandStates();
    }

    partial void OnCanStartChanged(bool value)
    {
        NotifyRuntimeJobCommandStates();
    }

    partial void OnStartBlockedReasonChanged(string value)
    {
        NotifyRuntimeJobCommandStates();
    }

    partial void OnPauseAfterStrokePendingChanged(bool value)
    {
        NotifyRuntimeJobCommandStates();
    }

    partial void OnPausedAfterStrokeChanged(bool value)
    {
        NotifyRuntimeJobCommandStates();
    }

    partial void OnCanResumeChanged(bool value)
    {
        NotifyRuntimeJobCommandStates();
    }

    partial void OnCanStopChanged(bool value)
    {
        NotifyRuntimeJobCommandStates();
    }

    public void ApplyServiceStatus(SenderServiceStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        IsAvailable =
            status.Capabilities?.CanReadSettings == true;
        if (!IsAvailable)
        {
            StatusMessage =
                "Controller settings are unavailable in this sender mode.";
        }
        else if (VisibleSettings.Count == 0)
        {
            StatusMessage =
                "Controller settings are available to refresh.";
        }

        if (status.RuntimeControls is { } runtime)
        {
            SetRuntime(runtime);
        }
        else
        {
            CanAdjustFeedOverride = false;
            _runtimeCanPause = false;
            CanPause = false;
            CanResume = false;
            CanStop = false;
            RuntimeStatus =
                "Runtime controls are unavailable in this sender mode.";
        }
    }

    public void SetLoading()
    {
        IsLoading = true;
        StatusMessage = "Reading controller settings…";
    }

    public void SetConfiguration(
        ControllerConfigurationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        IsLoading = false;
        IsAvailable = true;
        ControllerIdentity = string.IsNullOrWhiteSpace(snapshot.Identity)
            ? "Unidentified controller"
            : snapshot.Identity;
        Firmware = string.IsNullOrWhiteSpace(snapshot.Firmware)
            ? "Firmware unknown"
            : snapshot.Firmware;
        Fingerprint = snapshot.Fingerprint;
        CapturedAtText =
            snapshot.CapturedAt.ToLocalTime().ToString(
                "yyyy-MM-dd HH:mm:ss");
        _allSettings = snapshot.Settings
            .Select(setting =>
                new ControllerSettingRowViewModel(
                    setting.Id,
                    setting.Label,
                    setting.RawValue,
                    setting.Group,
                    setting.Unit,
                    setting.DecodedValue,
                    setting.IsReadOnly))
            .OrderBy(setting => setting.Id)
            .ToArray();
        ApplyFilter();
        StatusMessage = snapshot.Error ??
            (snapshot.IsFresh
                ? $"{snapshot.Settings.Count} settings · " +
                  $"revision {snapshot.Revision} · {snapshot.Mode}"
                : $"Stale snapshot · revision {snapshot.Revision}");
    }

    public void SetUnavailable(string message)
    {
        IsLoading = false;
        IsAvailable = false;
        IsRuntimeBusy = false;
        CanAdjustFeedOverride = false;
        _runtimeCanPause = false;
        CanPause = false;
        PauseAfterStrokePending = false;
        PausedAfterStroke = false;
        CanResume = false;
        CanStop = false;
        StatusMessage = message;
        RuntimeStatus =
            "Runtime controls are unavailable until the sender reconnects.";
    }

    public void SetError(string message)
    {
        IsLoading = false;
        StatusMessage = message;
    }

    public void SetRuntime(
        SenderRuntimeControlSnapshot runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        IsRuntimeBusy = false;
        FeedOverridePercent = Math.Clamp(
            runtime.FeedOverridePercent,
            10,
            200);
        CanAdjustFeedOverride = runtime.CanAdjustFeedOverride;
        _runtimeCanPause = runtime.CanPause;
        CanPause = runtime.CanPauseAfterStroke;
        PauseAfterStrokePending = runtime.PauseAfterStrokePending;
        PausedAfterStroke = runtime.PausedAfterStroke;
        CanResume = runtime.CanResume;
        CanStop = runtime.CanStop;
        IsPersistent = runtime.IsPersistent;
        var state = runtime.CanAdjustFeedOverride
            ? "Adjustable while Running or Held"
            : "Locked until Running or Held";
        var persistence = runtime.IsPersistent
            ? "persistent"
            : "runtime only";
        var deferred = runtime.PausedAfterStroke
            ? "paused safely at pen-up"
            : runtime.PauseAfterStrokePending
                ? "pause after stroke pending"
                : "";
        RuntimeStatus =
            $"{state} · {persistence}" +
            (string.IsNullOrEmpty(deferred) ? "" : " · " + deferred) + " · " +
            runtime.UpdatedAt.ToLocalTime().ToString("HH:mm:ss");
    }

    public void BeginRuntimeUpdate()
    {
        IsRuntimeBusy = true;
    }

    public void SetRuntimeError(string message)
    {
        IsRuntimeBusy = false;
        CanAdjustFeedOverride = false;
        _runtimeCanPause = false;
        CanPause = false;
        PauseAfterStrokePending = false;
        PausedAfterStroke = false;
        CanResume = false;
        CanStop = false;
        RuntimeStatus = message;
    }

    public void CancelRuntimeUpdate()
    {
        IsRuntimeBusy = false;
    }

    public void SetOperatorAvailability(
        bool canStart,
        string blockedReason)
    {
        CanStart = canStart;
        StartBlockedReason = string.IsNullOrWhiteSpace(blockedReason)
            ? "Start is not available from the current workflow state."
            : blockedReason.Trim();
        NotifyRuntimeJobCommandStates();
    }

    private void RequestRefresh()
    {
        if (!CanRefreshSettings)
        {
            return;
        }

        RefreshRequested?.Invoke(this, EventArgs.Empty);
    }

    private void RequestFeed(int percent)
    {
        if (!CanAdjustFeedOverride || IsRuntimeBusy)
        {
            return;
        }

        IsRuntimeBusy = true;
        FeedOverrideRequested?.Invoke(
            this,
            new FeedOverrideRequestedEventArgs(percent));
    }

    private void RequestRuntimeJobAction(
        RuntimeJobControlAction action)
    {
        if (IsRuntimeBusy)
        {
            return;
        }

        var allowed = action switch
        {
            RuntimeJobControlAction.Pause => CanPause,
            RuntimeJobControlAction.Resume => CanResume,
            RuntimeJobControlAction.Stop => CanStop,
            _ => false
        };
        if (!allowed)
        {
            return;
        }

        IsRuntimeBusy = true;
        RuntimeJobActionRequested?.Invoke(
            this,
            new RuntimeJobActionRequestedEventArgs(action));
    }

    private void RequestPrimaryJob()
    {
        if (IsRuntimeBusy)
        {
            return;
        }

        if (CanResume)
        {
            RequestRuntimeJobAction(RuntimeJobControlAction.Resume);
            return;
        }

        if (!CanStart)
        {
            return;
        }

        IsRuntimeBusy = true;
        StartJobRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyFilter()
    {
        var query = SearchText.Trim();
        VisibleSettings.Clear();
        VisibleGroups.Clear();
        foreach (var setting in _allSettings)
        {
            if (query.Length == 0 ||
                setting.DisplayId.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase) ||
                setting.Label.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase) ||
                setting.RawValue.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase) ||
                setting.Group.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase) ||
                (setting.Unit?.Contains(
                    query,
                    StringComparison.OrdinalIgnoreCase) ?? false))
            {
                VisibleSettings.Add(setting);
            }
        }

        foreach (var group in VisibleSettings
                     .GroupBy(setting => setting.Group)
                     .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            VisibleGroups.Add(
                new ControllerSettingGroupViewModel(
                    group.Key,
                    group.ToArray()));
        }
    }

    private void NotifyFeedCommandStates()
    {
        OnPropertyChanged(nameof(CanDecreaseFeed));
        OnPropertyChanged(nameof(CanIncreaseFeed));
        OnPropertyChanged(nameof(CanResetFeed));
        DecreaseFeedBy10Command.NotifyCanExecuteChanged();
        DecreaseFeedBy1Command.NotifyCanExecuteChanged();
        ResetFeedOverrideCommand.NotifyCanExecuteChanged();
        IncreaseFeedBy1Command.NotifyCanExecuteChanged();
        IncreaseFeedBy10Command.NotifyCanExecuteChanged();
        NotifyRuntimeJobCommandStates();
    }

    private void NotifyRuntimeJobCommandStates()
    {
        OnPropertyChanged(nameof(CanPrimaryJob));
        OnPropertyChanged(nameof(PrimaryJobLabel));
        OnPropertyChanged(nameof(PrimaryJobReason));
        OnPropertyChanged(nameof(PauseReason));
        OnPropertyChanged(nameof(StopReason));
        OnPropertyChanged(nameof(OperatorNextAction));
        PrimaryJobCommand.NotifyCanExecuteChanged();
        PauseActiveJobCommand.NotifyCanExecuteChanged();
        ResumeActiveJobCommand.NotifyCanExecuteChanged();
        StopActiveJobCommand.NotifyCanExecuteChanged();
    }
}
