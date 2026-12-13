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
var ownerLeaseTtlSeconds =
    builder.Configuration.GetValue<int?>("Sender:OwnerLeaseTtlSeconds") ?? 60;
if (ownerLeaseTtlSeconds is < 10 or > 600)
{
    throw new InvalidOperationException(
        "Sender:OwnerLeaseTtlSeconds must be between 10 and 600.");
}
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
builder.Services.AddSingleton<IMachineSafetyStateSource, UnsafeMachineSafetyStateSource>();
builder.Services.AddSingleton(
    new OwnershipLeaseManager(
        TimeProvider.System,
        TimeSpan.FromSeconds(ownerLeaseTtlSeconds)));
builder.Services.AddSingleton(
    services => new SenderSupervisor(
        services.GetRequiredService<IControllerTransport>(),
        services.GetRequiredService<IJobStore>(),
        services.GetRequiredService<IMachineSafetyStateSource>(),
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
    ControllerProbeMonitor controllerProbe,
    OwnershipLeaseManager ownershipLease) =>
{
    var status = supervisor.GetStatus();
    return Results.Ok(new
    {
        status.ServiceMode,
        status.HasHardwareAuthority,
        status.ControllerState,
        status.UpdatedAt,
        ControllerProbe = controllerProbe.GetSnapshot(),
        OwnerLease = ownershipLease.GetStatus()
    });
});

app.MapGet("/api/v1/status", (
    SenderSupervisor supervisor,
    ControllerProbeMonitor controllerProbe,
    OwnershipLeaseManager ownershipLease) =>
{
    var status = supervisor.GetStatus();
    return Results.Ok(new
    {
        status.ServiceMode,
        status.HasHardwareAuthority,
        status.ControllerState,
        status.ActiveJobId,
        status.UpdatedAt,
        ControllerProbe = controllerProbe.GetSnapshot(),
        OwnerLease = ownershipLease.GetStatus()
    });
});

app.MapGet("/api/v1/controller", (ControllerProbeMonitor controllerProbe) =>
    Results.Ok(controllerProbe.GetSnapshot()));

app.MapGet("/api/v1/owner", (OwnershipLeaseManager ownershipLease) =>
    Results.Ok(new { lease = ownershipLease.GetStatus() }));

app.MapPost(
    "/api/v1/owner/claim",
    (OwnerClaimRequest claim, OwnershipLeaseManager ownershipLease) =>
    {
        try
        {
            return Results.Ok(ownershipLease.Claim(claim.OwnerId));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/owner/renew",
    (HttpRequest request, OwnershipLeaseManager ownershipLease) =>
    {
        try
        {
            return Results.Ok(
                ownershipLease.Renew(ReadLeaseToken(request)));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/owner/release",
    (HttpRequest request, OwnershipLeaseManager ownershipLease) =>
    {
        try
        {
            ownershipLease.Release(ReadLeaseToken(request));
            return Results.NoContent();
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapGet("/api/v1/jobs", (SenderSupervisor supervisor) =>
    Results.Ok(supervisor.ListJobs()));

app.MapGet("/api/v1/jobs/{jobId}", (string jobId, SenderSupervisor supervisor) =>
    Execute(() => Results.Ok(supervisor.GetJob(jobId))));

app.MapPost(
    "/api/v1/jobs",
    async (
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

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
    "/api/v1/jobs/{jobId}/validate",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        return await ExecuteAction(() => supervisor.ValidateAsync(
            jobId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/preflight",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        return await ExecuteAction(() => supervisor.PreflightAsync(
            jobId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/recover",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        if (!string.Equals(
                request.Headers["X-Recovery-Confirm"].ToString(),
                "REVIEWED_SAFE",
                StringComparison.Ordinal))
        {
            return Results.BadRequest(
                new { error = "Recovery confirmation must be REVIEWED_SAFE." });
        }

        return await ExecuteAction(() => supervisor.RecoverInterruptedAsync(
            jobId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/start",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        return await ExecuteAction(() => supervisor.StartAsync(
            jobId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/pause",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        return await ExecuteAction(() => supervisor.PauseAsync(
            jobId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/resume",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        return await ExecuteAction(() => supervisor.ResumeAsync(
            jobId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/jobs/{jobId}/stop",
    async (
        string jobId,
        HttpRequest request,
        SenderSupervisor supervisor,
        OwnershipLeaseManager ownershipLease,
        CancellationToken cancellationToken) =>
    {
        var leaseFailure = RequireLease(request, ownershipLease);
        if (leaseFailure is not null)
        {
            return leaseFailure;
        }

        return await ExecuteAction(() => supervisor.StopAsync(
            jobId,
            cancellationToken));
    });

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

static string ReadLeaseToken(HttpRequest request)
{
    return request.Headers["X-Owner-Lease"].ToString();
}

static IResult? RequireLease(
    HttpRequest request,
    OwnershipLeaseManager ownershipLease)
{
    try
    {
        ownershipLease.Require(ReadLeaseToken(request));
        return null;
    }
    catch (SenderLeaseException exception)
    {
        return Results.Json(
            new { error = exception.Message },
            statusCode: StatusCodes.Status409Conflict);
    }
}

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
        SenderLeaseException => Results.Conflict(new { error = exception.Message }),
        SenderSafetyBlockedException safety => Results.Json(
            new { error = safety.Message, reasons = safety.Reasons },
            statusCode: StatusCodes.Status409Conflict),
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

public sealed record OwnerClaimRequest(string OwnerId);
