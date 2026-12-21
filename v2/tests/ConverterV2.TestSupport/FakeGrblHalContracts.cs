namespace ConverterV2.TestSupport;

public enum FakeGrblHalRequestKind
{
    StatusQuery,
    CommandLine,
    RealtimeCommand
}

public sealed record FakeGrblHalRequest(
    int ConnectionNumber,
    long RequestNumber,
    long StatusQueryNumber,
    FakeGrblHalRequestKind Kind,
    string Payload);

public sealed record FakeGrblHalResponse(
    IReadOnlyList<string> Lines,
    bool CloseAfterResponse = false,
    TimeSpan Delay = default)
{
    public static FakeGrblHalResponse Line(
        string line,
        bool closeAfterResponse = false,
        TimeSpan delay = default)
    {
        return new FakeGrblHalResponse(
            new[] { line },
            closeAfterResponse,
            delay);
    }

    public static FakeGrblHalResponse FromLines(params string[] lines)
    {
        return new FakeGrblHalResponse(lines);
    }
}

public delegate ValueTask<FakeGrblHalResponse> FakeGrblHalRequestHandler(
    FakeGrblHalRequest request,
    CancellationToken cancellationToken);
