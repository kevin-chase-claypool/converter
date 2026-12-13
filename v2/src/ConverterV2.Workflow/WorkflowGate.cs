namespace ConverterV2.Workflow;

public sealed record WorkflowGate(
    bool UploadEnabled,
    bool StartPrintEnabled,
    IReadOnlyList<string> UploadReasons,
    IReadOnlyList<string> StartPrintReasons)
{
    public IReadOnlyList<string> Reasons => StartPrintReasons;
}

public static class WorkflowGateEvaluator
{
    public static WorkflowGate Evaluate(
        bool hasPlannedJob,
        bool hasAuthenticatedSender,
        bool hasFreshSafeState = false,
        bool hasMatchingJobProfile = false,
        bool hasHardwareAuthority = false)
    {
        var uploadReasons = new List<string>();
        if (!hasPlannedJob)
        {
            uploadReasons.Add("No planned G-code job is ready.");
        }

        if (!hasAuthenticatedSender)
        {
            uploadReasons.Add(
                "No authenticated Pi sender is connected. Device upload remains locked.");
        }

        if (!hasMatchingJobProfile)
        {
            uploadReasons.Add(
                "The planned job and selected machine/profile revision are not matched.");
        }

        var startReasons = new List<string>(uploadReasons);
        if (!hasHardwareAuthority)
        {
            startReasons.Add(
                "The sender has not reported authoritative hardware control.");
        }

        if (!hasFreshSafeState)
        {
            startReasons.Add(
                "Fresh Idle, registration, pen-clear, park, and controller/toolhead safety acknowledgements are unavailable.");
        }

        return new WorkflowGate(
            uploadReasons.Count == 0,
            startReasons.Count == 0,
            uploadReasons,
            startReasons);
    }
}
