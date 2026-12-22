using System.Globalization;
using System.Windows.Input;

namespace ConverterV2.Host.ViewModels;

public enum PrintReadinessStepState
{
    Waiting,
    Current,
    Confirming,
    Running,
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
        State switch
        {
            PrintReadinessStepState.Complete => "✓",
            PrintReadinessStepState.Confirming => "!",
            PrintReadinessStepState.Running => "…",
            _ => Number.ToString(CultureInfo.InvariantCulture)
        };

    public bool IsComplete =>
        State == PrintReadinessStepState.Complete;

    public bool IsCurrent =>
        State == PrintReadinessStepState.Current;

    public bool IsConfirming =>
        State == PrintReadinessStepState.Confirming;

    public bool IsRunning =>
        State == PrintReadinessStepState.Running;

    public bool IsBlocked =>
        State == PrintReadinessStepState.Blocked;
}
