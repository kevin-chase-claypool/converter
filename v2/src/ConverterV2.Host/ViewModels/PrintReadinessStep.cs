using System.Globalization;
using System.Windows.Input;

namespace ConverterV2.Host.ViewModels;

public enum PrintReadinessStepState
{
    Waiting,
    Current,
    Complete,
    Blocked
}

public sealed record PrintReadinessStep(
    int Number,
    string Title,
    string Status,
    string ActionLabel,
    ICommand? ActionCommand,
    PrintReadinessStepState State)
{
    public string Badge =>
        State == PrintReadinessStepState.Complete
            ? "✓"
            : Number.ToString(CultureInfo.InvariantCulture);

    public bool IsComplete =>
        State == PrintReadinessStepState.Complete;

    public bool IsCurrent =>
        State == PrintReadinessStepState.Current;

    public bool IsBlocked =>
        State == PrintReadinessStepState.Blocked;
}
