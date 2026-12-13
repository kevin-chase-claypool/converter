namespace ConverterV2.TestSupport;

public sealed class FakeGrblHalControllerOptions
{
    public const string DefaultBanner =
        "GrblHAL 1.1f ['$' or '$HELP' for help]";
    public const string DefaultIdleStatus =
        "<Idle|MPos:0.000,0.000,0.000,0.000|FS:0,0>";

    public string? Banner { get; init; } = DefaultBanner;

    public IReadOnlyList<string> StatusResponses { get; init; } =
        new[] { DefaultIdleStatus };

    public FakeGrblHalRequestHandler? RequestHandler { get; init; }

    public string CommandLineResponse { get; init; } = "ok";
}
