using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using ConverterV2.Sender.Core;
using ConverterV2.Sender.Service;

var builder = WebApplication.CreateBuilder(args);
var serviceUrl = builder.Configuration["Sender:Urls"] ?? "http://127.0.0.1:8767";
if (!Uri.TryCreate(serviceUrl, UriKind.Absolute, out var serviceUri) ||
    !IsLoopbackHost(serviceUri))
{
    throw new InvalidOperationException(
        "The staged sender service must bind to a loopback HTTP URL.");
}

builder.WebHost.UseUrls(serviceUrl);

var apiToken =
    builder.Configuration["Sender:ApiToken"] ??
    Environment.GetEnvironmentVariable("CONVERTER_V2_SENDER_TOKEN");
if (string.IsNullOrWhiteSpace(apiToken) || apiToken.Length < 32)
{
    throw new InvalidOperationException(
        "CONVERTER_V2_SENDER_TOKEN must contain at least 32 characters.");
}

var maximumJobBytes = builder.Configuration.GetValue<int?>("Sender:MaxJobBytes") ??
                      8 * 1024 * 1024;
var stateDirectory =
    builder.Configuration["Sender:StateDirectory"] ??
    DefaultStateDirectory();
var maximumPersistedJobs =
    builder.Configuration.GetValue<int?>("Sender:MaxPersistedJobs") ?? 64;
var maximumPersistedStorageBytes =
    builder.Configuration.GetValue<long?>("Sender:MaxPersistedStorageBytes") ??
    256L * 1024 * 1024;
var controllerProbeOptions =
    builder.Configuration
        .GetSection(GrblHalProbeOptions.SectionName)
        .Get<GrblHalProbeOptions>() ??
    new GrblHalProbeOptions();
controllerProbeOptions.Validate();
var tokenBytes = Encoding.UTF8.GetBytes(apiToken);

builder.Services.AddSingleton<MockControllerTransport>();
builder.Services.AddSingleton(controllerProbeOptions);
builder.Services.AddSingleton<ControllerProbeMonitor>();
builder.Services.AddHostedService(
    services => services.GetRequiredService<ControllerProbeMonitor>());
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<IControllerTransport>(
    services => services.GetRequiredService<MockControllerTransport>());
builder.Services.AddSingleton<IJobStore>(
    new FileSystemJobStore(
        stateDirectory,
        maximumPersistedJobs,
        maximumPersistedStorageBytes));
builder.Services.AddSingleton(
    services => new SenderSupervisor(
        services.GetRequiredService<IControllerTransport>(),
        services.GetRequiredService<IJobStore>(),
        maximumJobBytes));

var app = builder.Build();
app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/api"))
    {
        await next();
        return;
    }

    var authorization = context.Request.Headers.Authorization.ToString();
    const string bearerPrefix = "Bearer ";
    if (!authorization.StartsWith(bearerPrefix, StringComparison.Ordinal))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    var suppliedBytes = Encoding.UTF8.GetBytes(authorization[bearerPrefix.Length..]);
    if (suppliedBytes.Length != tokenBytes.Length ||
        !CryptographicOperations.FixedTimeEquals(suppliedBytes, tokenBytes))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    await next();
});

app.MapGet("/healthz", (
    SenderSupervisor supervisor,
    ControllerProbeMonitor controllerProbe) =>
{
    var status = supervisor.GetStatus();
    return Results.Ok(new
    {
        status.ServiceMode,
        status.HasHardwareAuthority,
        status.ControllerState,
        status.UpdatedAt,
        ControllerProbe = controllerProbe.GetSnapshot()
    });
});

app.MapGet("/api/v1/status", (
    SenderSupervisor supervisor,
    ControllerProbeMonitor controllerProbe) =>
{
    var status = supervisor.GetStatus();
    return Results.Ok(new
    {
        status.ServiceMode,
        status.HasHardwareAuthority,
        status.ControllerState,
        status.ActiveJobId,
        status.UpdatedAt,
        ControllerProbe = controllerProbe.GetSnapshot()
    });
});

app.MapGet("/api/v1/controller", (ControllerProbeMonitor controllerProbe) =>
    Results.Ok(controllerProbe.GetSnapshot()));

app.MapGet("/api/v1/jobs", (SenderSupervisor supervisor) =>
    Results.Ok(supervisor.ListJobs()));

app.MapGet("/api/v1/jobs/{jobId}", (string jobId, SenderSupervisor supervisor) =>
    Execute(() => Results.Ok(supervisor.GetJob(jobId))));

app.MapPost(
    "/api/v1/jobs",
    async (
        HttpRequest request,
        SenderSupervisor supervisor,
        CancellationToken cancellationToken) =>
    {
        if (request.ContentLength is > 0 && request.ContentLength > maximumJobBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var name = request.Headers["X-Job-Name"].ToString();
        var profileId = request.Headers["X-Profile-Id"].ToString();
        var idempotencyKey = request.Headers["Idempotency-Key"].ToString();
        var gcode = await ReadBodyLimitedAsync(
            request.Body,
            maximumJobBytes,
            cancellationToken);
        if (gcode is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var job = await supervisor.UploadAsync(
            new JobUploadRequest(name, profileId, gcode, idempotencyKey),
            cancellationToken);
        return Results.Created($"/api/v1/jobs/{job.Id}", job);
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/start",
    (string jobId, SenderSupervisor supervisor, CancellationToken cancellationToken) =>
        ExecuteAction(() => supervisor.StartAsync(jobId, cancellationToken)));

app.MapPost(
    "/api/v1/jobs/{jobId}/pause",
    (string jobId, SenderSupervisor supervisor, CancellationToken cancellationToken) =>
        ExecuteAction(() => supervisor.PauseAsync(jobId, cancellationToken)));

app.MapPost(
    "/api/v1/jobs/{jobId}/resume",
    (string jobId, SenderSupervisor supervisor, CancellationToken cancellationToken) =>
        ExecuteAction(() => supervisor.ResumeAsync(jobId, cancellationToken)));

app.MapPost(
    "/api/v1/jobs/{jobId}/stop",
    (string jobId, SenderSupervisor supervisor, CancellationToken cancellationToken) =>
        ExecuteAction(() => supervisor.StopAsync(jobId, cancellationToken)));

var supervisor = app.Services.GetRequiredService<SenderSupervisor>();
var initialization = await supervisor.InitializeAsync(
    app.Lifetime.ApplicationStopping);
await supervisor.ConnectAsync(app.Lifetime.ApplicationStopping);
app.Logger.LogInformation(
    "Loaded {LoadedJobs} persistent sender job(s); {InterruptedJobs} in-progress job(s) were marked Interrupted; {QuarantinedJobs} invalid job(s) were quarantined.",
    initialization.LoadedJobs,
    initialization.InterruptedJobs,
    initialization.QuarantinedJobIds.Count);
app.Logger.LogWarning(
    "Converter V2 sender service is running in MOCK mode with hardwareAuthority=false. " +
    "The grblHAL probe is {ProbeState}.",
    controllerProbeOptions.Enabled
        ? $"enabled read-only for {controllerProbeOptions.Endpoint}"
        : "disabled");

app.Run();

static async Task<IResult> ExecuteAction(
    Func<Task<SenderJobSummary>> action)
{
    try
    {
        return Results.Ok(await action());
    }
    catch (Exception exception)
    {
        return MapException(exception);
    }
}

static IResult Execute(Func<IResult> action)
{
    try
    {
        return action();
    }
    catch (Exception exception)
    {
        return MapException(exception);
    }
}

static IResult MapException(Exception exception)
{
    return exception switch
    {
        SenderNotFoundException => Results.NotFound(new { error = exception.Message }),
        SenderConflictException => Results.Conflict(new { error = exception.Message }),
        SenderStorageException => Results.Json(
            new { error = exception.Message },
            statusCode: StatusCodes.Status507InsufficientStorage),
        ArgumentException => Results.BadRequest(new { error = exception.Message }),
        _ => throw exception
    };
}

static async Task<string?> ReadBodyLimitedAsync(
    Stream body,
    int maximumBytes,
    CancellationToken cancellationToken)
{
    using var buffer = new MemoryStream();
    var chunk = new byte[64 * 1024];
    while (true)
    {
        var read = await body.ReadAsync(chunk, cancellationToken);
        if (read == 0)
        {
            break;
        }

        if (buffer.Length + read > maximumBytes)
        {
            return null;
        }

        await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
    }

    return Encoding.UTF8.GetString(buffer.ToArray());
}

static bool IsLoopbackHost(Uri uri)
{
    return uri.Scheme == Uri.UriSchemeHttp &&
           (uri.IsLoopback ||
            string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase));
}

static string DefaultStateDirectory()
{
    return OperatingSystem.IsLinux()
        ? "/var/lib/converter-v2/sender"
        : Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "ConverterV2",
            "sender");
}

public partial class Program;
