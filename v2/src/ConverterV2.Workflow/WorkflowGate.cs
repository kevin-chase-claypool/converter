namespace ConverterV2.Workflow;

public sealed record WorkflowGate(
    bool UploadEnabled,
    bool StartPrintEnabled,
    IReadOnlyList<string> Reasons);

public static class WorkflowGateEvaluator
{
    public static WorkflowGate Evaluate(
        bool hasPlannedJob,
        bool hasAuthenticatedMotionSupervisor,
        bool hasFreshSafeState = false,
        bool hasMatchingJobProfile = false)
    {
        var reasons = new List<string>();
        if (!hasPlannedJob)
        {
            reasons.Add("No planned G-code job is ready.");
        }

        if (!hasAuthenticatedMotionSupervisor)
        {
            reasons.Add(
                "No authenticated single sender/motion supervisor is connected. The webview remains review-only.");
        }

        if (!hasFreshSafeState)
        {
            reasons.Add(
                "Fresh Idle, registration, pen-clear, park, and controller/toolhead safety acknowledgements are unavailable.");
        }

        if (!hasMatchingJobProfile)
        {
            reasons.Add("The planned job and selected machine/profile revision are not matched.");
        }

        var enabled = reasons.Count == 0;
        return new WorkflowGate(enabled, enabled, reasons);
    }
}
