namespace ConverterV2.Sender.Core;

public sealed record SenderControllerCapabilities(
    bool CanObserveController,
    bool CanReadSettings,
    bool CanWriteSettings,
    bool CanUseRuntimeControls,
    bool CanStartMotion,
    bool CanRunCommissioningActions = false);

public sealed record ControllerSettingValue(
    int Id,
    string Label,
    string RawValue,
    string Group,
    string? Unit = null,
    string? DecodedValue = null,
    bool IsReadOnly = true);

public sealed record ControllerConfigurationSnapshot(
    string Mode,
    string Identity,
    string? Firmware,
    DateTimeOffset CapturedAt,
    long Revision,
    string Fingerprint,
    bool IsFresh,
    string? Error,
    IReadOnlyList<ControllerSettingValue> Settings);

public sealed record SenderRuntimeControlSnapshot(
    int FeedOverridePercent,
    bool CanAdjustFeedOverride,
    bool CanPause,
    bool CanResume,
    bool CanStop,
    bool IsPersistent,
    DateTimeOffset UpdatedAt,
    bool CanPauseAfterStroke = false,
    bool PauseAfterStrokePending = false,
    bool PausedAfterStroke = false);

public sealed record RuntimeFeedOverrideRequest(int Percent);
