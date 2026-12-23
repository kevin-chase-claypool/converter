namespace ConverterV2.Sender.Core;

internal sealed class ControllerSafetyEvidenceTracker
{
    private readonly object _gate = new();
    private bool _homed;
    private bool _registered;
    private bool _penClear;
    private bool _parked;
    private DateTimeOffset? _homedObservedAt;
    private DateTimeOffset? _registeredObservedAt;
    private DateTimeOffset? _penClearObservedAt;
    private DateTimeOffset? _parkedObservedAt;

    public ControllerSafetyEvidenceSnapshot GetSnapshot()
    {
        lock (_gate)
        {
            return new ControllerSafetyEvidenceSnapshot(
                _homed,
                _registered,
                _penClear,
                _parked,
                _homedObservedAt,
                _registeredObservedAt,
                _penClearObservedAt,
                _parkedObservedAt);
        }
    }

    public void RecordCommissioningResult(
        ControllerCommissioningAction action,
        DateTimeOffset observedAt)
    {
        lock (_gate)
        {
            switch (action)
            {
                case ControllerCommissioningAction.HomeAndRegister:
                    _homed = true;
                    _homedObservedAt = observedAt;
                    _registered = true;
                    _registeredObservedAt = observedAt;
                    // P113 begins with M5 and a clearance dwell before any
                    // homing or registration motion. A completed wrapper is
                    // therefore sufficient pre-start pen-clear evidence, but
                    // it ends on the bed and does not claim the optional
                    // P116 full-retract/off-bed park.
                    _penClear = true;
                    _penClearObservedAt = observedAt;
                    _parked = false;
                    _parkedObservedAt = null;
                    break;
                case ControllerCommissioningAction.PenUpAndPark:
                    _homed = true;
                    _homedObservedAt = observedAt;
                    _penClear = true;
                    _penClearObservedAt = observedAt;
                    _parked = true;
                    _parkedObservedAt = observedAt;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(action),
                        action,
                        "Unknown controller commissioning action.");
            }
        }
    }

    public void RecordJobStarting()
    {
        lock (_gate)
        {
            _parked = false;
            _parkedObservedAt = null;
        }
    }

    public void RecordVerifiedJobCompletion(DateTimeOffset observedAt)
    {
        lock (_gate)
        {
            // Completion can refresh home/registration continuity only when
            // both facts were already established before the job. This never
            // fabricates commissioning evidence from Idle or a completed file.
            if (!_homed || !_registered)
            {
                return;
            }

            _homedObservedAt = observedAt;
            _registeredObservedAt = observedAt;
            _penClear = true;
            _penClearObservedAt = observedAt;
            _parked = true;
            _parkedObservedAt = observedAt;
        }
    }

    public void InvalidateAll()
    {
        lock (_gate)
        {
            _homed = false;
            _registered = false;
            _penClear = false;
            _parked = false;
            _homedObservedAt = null;
            _registeredObservedAt = null;
            _penClearObservedAt = null;
            _parkedObservedAt = null;
        }
    }
}
