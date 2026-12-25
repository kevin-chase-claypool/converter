using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
var controllerTransportOptions =
    builder.Configuration
        .GetSection(GrblHalControllerTransportOptions.SectionName)
        .Get<GrblHalControllerTransportOptions>() ??
    new GrblHalControllerTransportOptions();
controllerTransportOptions.Validate();
var controllerSafetyOptions =
    builder.Configuration
        .GetSection(ControllerSafetyOptions.SectionName)
        .Get<ControllerSafetyOptions>() ??
    new ControllerSafetyOptions();
var executionTraceOptions =
    builder.Configuration
        .GetSection(JobExecutionTraceRecorderOptions.SectionName)
        .Get<JobExecutionTraceRecorderOptions>() ??
    new JobExecutionTraceRecorderOptions();
executionTraceOptions.Validate();
if (controllerTransportOptions.Enabled &&
    controllerProbeOptions.Enabled)
{
    throw new InvalidOperationException(
        "Sender:ControllerProbe:Enabled and Sender:ControllerTransport:Enabled are mutually exclusive; the single real controller session owns the connection.");
}
var tokenBytes = Encoding.UTF8.GetBytes(apiToken);

builder.Services.AddSingleton(controllerTransportOptions);
builder.Services.AddSingleton(controllerProbeOptions);
builder.Services.AddSingleton(controllerSafetyOptions);
builder.Services.AddSingleton(executionTraceOptions);
builder.Services.AddSingleton<ControllerProbeMonitor>();
builder.Services.AddHostedService(
    services => services.GetRequiredService<ControllerProbeMonitor>());
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
if (controllerTransportOptions.Enabled)
{
    builder.Services.AddSingleton<GrblHalControllerTransport>();
    builder.Services.AddSingleton<IControllerTransport>(
        services =>
            services.GetRequiredService<GrblHalControllerTransport>());
    builder.Services.AddSingleton<ControllerMachineSafetyStateSource>();
    builder.Services.AddSingleton<IMachineSafetyStateSource>(
        services =>
            services.GetRequiredService<ControllerMachineSafetyStateSource>());
}
else
{
    builder.Services.AddSingleton<MockControllerTransport>();
    builder.Services.AddSingleton<IControllerTransport>(
        services =>
            services.GetRequiredService<MockControllerTransport>());
    builder.Services.AddSingleton<IMachineSafetyStateSource, UnsafeMachineSafetyStateSource>();
}
builder.Services.AddSingleton<IJobStore>(
    new FileSystemJobStore(
        stateDirectory,
        maximumPersistedJobs,
        maximumPersistedStorageBytes));
builder.Services.AddSingleton<IJobExecutionTraceStore>(
    new FileSystemJobExecutionTraceStore(
        stateDirectory,
        maximumTraceFiles: Math.Max(16, maximumPersistedJobs * 2),
        maximumStorageBytes: maximumPersistedStorageBytes));
builder.Services.AddSingleton<IWorkQueueStore>(
    new FileSystemWorkQueueStore(
        stateDirectory,
        SenderPrintPackageContract.MaximumPastPrints));
builder.Services.AddSingleton(
    new OwnershipLeaseManager(
        TimeProvider.System,
        TimeSpan.FromSeconds(ownerLeaseTtlSeconds)));
builder.Services.AddSingleton(
    services => new SenderSupervisor(
        services.GetRequiredService<IControllerTransport>(),
        services.GetRequiredService<IJobStore>(),
        services.GetRequiredService<IMachineSafetyStateSource>(),
        maximumJobBytes,
        services.GetRequiredService<IWorkQueueStore>()));
builder.Services.AddSingleton(
    new SenderServiceDiagnosticsOptions(
        serviceUrl,
        maximumJobBytes,
        maximumPersistedJobs,
        maximumPersistedStorageBytes,
        ownerLeaseTtlSeconds,
        controllerProbeOptions));
builder.Services.AddSingleton<SenderDiagnosticsService>();
builder.Services.AddSingleton<JobExecutionTraceRecorder>();
builder.Services.AddHostedService(
    services => services.GetRequiredService<JobExecutionTraceRecorder>());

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
        Capabilities = status.Capabilities,
        RuntimeControls = status.RuntimeControls,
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
        Capabilities = status.Capabilities,
        RuntimeControls = status.RuntimeControls,
        ControllerProbe = controllerProbe.GetSnapshot(),
        OwnerLease = ownershipLease.GetStatus()
    });
});

app.MapGet(
    "/api/v1/monitor",
    (SenderSupervisor supervisor, ControllerProbeMonitor controllerProbe) =>
        Results.Ok(CreateMonitorSnapshot(supervisor, controllerProbe)));

app.MapGet("/api/v1/work-queue", (SenderSupervisor supervisor) =>
    Results.Ok(supervisor.GetWorkQueueSnapshot()));

app.MapGet("/api/v1/events", async (
    HttpContext context,
    SenderSupervisor supervisor,
    ControllerProbeMonitor controllerProbe) =>
{
    await StreamSenderEventsAsync(
        context,
        supervisor,
        controllerProbe);
});

app.MapGet("/api/v1/controller", (ControllerProbeMonitor controllerProbe) =>
    Results.Ok(controllerProbe.GetSnapshot()));

app.MapGet(
    "/api/v1/controller/settings",
    (SenderSupervisor supervisor) =>
        Results.Ok(supervisor.GetControllerConfiguration()));

app.MapGet(
    "/api/v1/controller/runtime",
    (SenderSupervisor supervisor) =>
        Results.Ok(supervisor.GetRuntimeControls()));

app.MapPost(
    "/api/v1/controller/runtime/feed-override",
    async (
        RuntimeFeedOverrideRequest request,
        SenderSupervisor supervisor,
        CancellationToken cancellationToken) =>
    {
        try
        {
            return Results.Ok(
                await supervisor.SetFeedOverrideAsync(
                    request.Percent,
                    cancellationToken));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/controller/runtime/hold",
    async (
        SenderSupervisor supervisor,
        CancellationToken cancellationToken) =>
    {
        try
        {
            return Results.Ok(
                await supervisor.PauseActiveJobAsync(
                    cancellationToken));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/controller/runtime/pause-after-stroke",
    async (
        SenderSupervisor supervisor,
        CancellationToken cancellationToken) =>
    {
        try
        {
            return Results.Ok(
                await supervisor.PauseActiveJobAfterStrokeAsync(
                    cancellationToken));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/controller/runtime/resume",
    async (
        SenderSupervisor supervisor,
        CancellationToken cancellationToken) =>
    {
        try
        {
            return Results.Ok(
                await supervisor.ResumeActiveJobAsync(
                    cancellationToken));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/controller/runtime/stop",
    async (
        SenderSupervisor supervisor,
        CancellationToken cancellationToken) =>
    {
        try
        {
            return Results.Ok(
                await supervisor.StopActiveJobAsync(
                    cancellationToken));
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapGet(
    "/api/v1/diagnostics",
    async (
        SenderDiagnosticsService diagnostics,
        CancellationToken cancellationToken) =>
        Results.Ok(await diagnostics.GetDiagnosticsAsync(cancellationToken)));

app.MapGet(
    "/api/v1/storage",
    async (
        SenderDiagnosticsService diagnostics,
        CancellationToken cancellationToken) =>
        Results.Ok(await diagnostics.GetStorageAsync(cancellationToken)));

app.MapGet(
    "/api/v1/storage/integrity",
    async (
        SenderDiagnosticsService diagnostics,
        CancellationToken cancellationToken) =>
        Results.Ok(await diagnostics.InspectStorageAsync(cancellationToken)));

app.MapGet(
    "/api/v1/support-bundle",
    async (
        SenderDiagnosticsService diagnostics,
        CancellationToken cancellationToken) =>
    {
        var bytes = await diagnostics.CreateSupportBundleAsync(cancellationToken);
        return Results.File(
            bytes,
            "application/zip",
            $"converter-v2-support-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.zip");
    });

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

app.MapGet(
    "/api/v1/jobs/{jobId}/execution-trace",
    async (
        string jobId,
        SenderSupervisor supervisor,
        IJobExecutionTraceStore traceStore,
        CancellationToken cancellationToken) =>
    {
        try
        {
            _ = supervisor.GetJob(jobId);
            var trace = await traceStore.ReadAsync(
                jobId,
                cancellationToken);
            if (trace is null)
            {
                return Results.NotFound(
                    new { error = $"Execution trace for job {jobId} was not found." });
            }

            if (!trace.Artifact.Finalized)
            {
                return Results.Conflict(
                    new { error = $"Execution trace for job {jobId} is not finalized." });
            }

            return Results.Ok(trace);
        }
        catch (SenderNotFoundException exception)
        {
            return Results.NotFound(new { error = exception.Message });
        }
        catch (SenderStorageException exception)
        {
            return Results.Json(
                new { error = exception.Message },
                statusCode: StatusCodes.Status507InsufficientStorage);
        }
    });

app.MapGet(
    "/api/v1/jobs/{jobId}/preview.svg",
    async (
        string jobId,
        HttpContext context,
        SenderSupervisor supervisor,
        IJobStore store,
        CancellationToken cancellationToken) =>
    {
        try
        {
            var job = supervisor.GetJob(jobId);
            var program = await store.ReadProgramAsync(
                job.Id,
                job.Sha256,
                cancellationToken);
            var svg = GCodePreviewRenderer.Render(job.Name, program);
            context.Response.ContentType = "image/svg+xml; charset=utf-8";
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["Content-Security-Policy"] =
                "default-src 'none'; style-src 'unsafe-inline'";
            await context.Response.WriteAsync(svg, cancellationToken);
        }
        catch (SenderNotFoundException exception)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsJsonAsync(
                new { error = exception.Message },
                cancellationToken);
        }
        catch (SenderStorageException exception)
        {
            context.Response.StatusCode =
                StatusCodes.Status507InsufficientStorage;
            await context.Response.WriteAsJsonAsync(
                new { error = exception.Message },
                cancellationToken);
        }
    });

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
        var estimatedDurationHeader =
            request.Headers["X-Estimated-Duration-Seconds"].ToString();
        int? estimatedDurationSeconds = null;
        if (!string.IsNullOrWhiteSpace(estimatedDurationHeader))
        {
            if (!int.TryParse(estimatedDurationHeader, out var parsedDuration) ||
                parsedDuration is <= 0 or > 7 * 24 * 60 * 60)
            {
                return Results.BadRequest(
                    new
                    {
                        error =
                            "X-Estimated-Duration-Seconds must be an integer between 1 and 604800."
                    });
            }

            estimatedDurationSeconds = parsedDuration;
        }

        var gcode = await ReadBodyLimitedAsync(
            request.Body,
            maximumJobBytes,
            cancellationToken);
        if (gcode is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var job = await supervisor.UploadAsync(
            new JobUploadRequest(
                name,
                profileId,
                gcode,
                idempotencyKey,
                estimatedDurationSeconds),
            cancellationToken);
        return Results.Created($"/api/v1/jobs/{job.Id}", job);
    });

app.MapPost(
    "/api/v1/work-queue/packages",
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

        var maximumPackageBytes = (int)Math.Min(
            64L * 1024 * 1024,
            (maximumJobBytes * 4L) + (1024L * 1024));
        if (request.ContentLength is > 0 &&
            request.ContentLength > maximumPackageBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        var body = await ReadBodyLimitedAsync(
            request.Body,
            maximumPackageBytes,
            cancellationToken);
        if (body is null)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        SenderPackageUploadRequest? packageRequest;
        try
        {
            var packageJsonOptions = new JsonSerializerOptions(
                JsonSerializerDefaults.Web);
            packageJsonOptions.Converters.Add(
                new JsonStringEnumConverter());
            packageRequest = JsonSerializer.Deserialize<SenderPackageUploadRequest>(
                body,
                packageJsonOptions);
        }
        catch (JsonException exception)
        {
            return Results.BadRequest(
                new
                {
                    error = "Package request JSON is invalid: " + exception.Message
                });
        }

        if (packageRequest is null)
        {
            return Results.BadRequest(new { error = "Package request is empty." });
        }

        try
        {
            var package = await supervisor.UploadPackageAsync(
                packageRequest,
                cancellationToken);
            return Results.Created(
                $"/api/v1/work-queue/packages/{package.Id}",
                package);
        }
        catch (Exception exception)
        {
            return MapException(exception);
        }
    });

app.MapPost(
    "/api/v1/work-queue/packages/{packageId}/print",
    async (
        string packageId,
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

        return await ExecuteAction(() => supervisor.PrintPackageAsync(
            packageId,
            cancellationToken));
    });

app.MapPost(
    "/api/v1/work-queue/packages/{packageId}/reprint",
    async (
        string packageId,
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

        return await ExecuteAction(() => supervisor.ReprintPackageAsync(
            packageId,
            cancellationToken));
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

if (controllerTransportOptions.Enabled)
{
    app.MapPost(
        "/api/v1/controller/home-register",
        async (
            HttpRequest request,
            GrblHalControllerTransport transport,
            OwnershipLeaseManager ownershipLease,
            CancellationToken cancellationToken) =>
        {
            var leaseFailure = RequireLease(request, ownershipLease);
            if (leaseFailure is not null)
            {
                return leaseFailure;
            }

            if (!string.Equals(
                    request.Headers["X-Commissioning-Confirm"].ToString(),
                    "RUN_HOME_AND_REGISTER",
                    StringComparison.Ordinal))
            {
                return Results.BadRequest(
                    new
                    {
                        error =
                            "Home and register confirmation must be RUN_HOME_AND_REGISTER."
                    });
            }

            return await ExecuteAction(() =>
                transport.HomeAndRegisterAsync(cancellationToken));
        });
    app.MapPost(
        "/api/v1/controller/pen-up-park",
        async (
            HttpRequest request,
            GrblHalControllerTransport transport,
            OwnershipLeaseManager ownershipLease,
            CancellationToken cancellationToken) =>
        {
            var leaseFailure = RequireLease(request, ownershipLease);
            if (leaseFailure is not null)
            {
                return leaseFailure;
            }

            if (!string.Equals(
                    request.Headers["X-Commissioning-Confirm"].ToString(),
                    "RUN_PEN_UP_AND_PARK",
                    StringComparison.Ordinal))
            {
                return Results.BadRequest(
                    new
                    {
                        error =
                            "Pen-up-and-park confirmation must be RUN_PEN_UP_AND_PARK."
                    });
            }

            return await ExecuteAction(() =>
                transport.PenUpAndParkAsync(cancellationToken));
        });
}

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
try
{
    await supervisor.ConnectAsync(app.Lifetime.ApplicationStopping);
}
catch (OperationCanceledException) when (
    app.Lifetime.ApplicationStopping.IsCancellationRequested)
{
    throw;
}
catch (Exception exception)
{
    app.Logger.LogWarning(
        exception,
        "Initial controller connection failed; Sender remains available and the background monitor will retry.");
}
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

static async Task<IResult> ExecuteAction<T>(
    Func<Task<T>> action)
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

static async Task StreamSenderEventsAsync(
    HttpContext context,
    SenderSupervisor supervisor,
    ControllerProbeMonitor controllerProbe)
{
    var cancellationToken = context.RequestAborted;
    context.Response.StatusCode = StatusCodes.Status200OK;
    context.Response.ContentType = "text/event-stream; charset=utf-8";
    context.Response.Headers.CacheControl = "no-cache, no-transform";
    context.Response.Headers.Connection = "keep-alive";
    context.Response.Headers["X-Accel-Buffering"] = "no";
    var serializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    serializerOptions.Converters.Add(new JsonStringEnumConverter());
    long lastSequence = -1;
    var lastProbeFingerprint = string.Empty;
    var lastHeartbeat = DateTimeOffset.MinValue;
    await context.Response.WriteAsync("retry: 2000\n\n", cancellationToken);
    await context.Response.Body.FlushAsync(cancellationToken);
    try
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var snapshot = CreateMonitorSnapshot(
                supervisor,
                controllerProbe);
            var probeFingerprint = CreateProbeFingerprint(
                snapshot.ControllerProbe);
            var now = DateTimeOffset.UtcNow;
            if (snapshot.Sequence != lastSequence ||
                !string.Equals(
                    probeFingerprint,
                    lastProbeFingerprint,
                    StringComparison.Ordinal))
            {
                var data = JsonSerializer.Serialize(snapshot, serializerOptions);
                await context.Response.WriteAsync(
                    $"id: {snapshot.StreamId}:{snapshot.Sequence}\n" +
                    "event: sender-state\n" +
                    $"data: {data}\n\n",
                    cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
                lastSequence = snapshot.Sequence;
                lastProbeFingerprint = probeFingerprint;
                lastHeartbeat = now;
            }
            else if (now - lastHeartbeat >= TimeSpan.FromSeconds(10))
            {
                await context.Response.WriteAsync(
                    ": keepalive\n\n",
                    cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
                lastHeartbeat = now;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
    }
}

static SenderMonitorSnapshot CreateMonitorSnapshot(
    SenderSupervisor supervisor,
    ControllerProbeMonitor controllerProbe)
{
    return supervisor.GetMonitorSnapshot() with
    {
        ControllerProbe = controllerProbe.GetSnapshot()
    };
}

static string CreateProbeFingerprint(ControllerProbeSnapshot? probe)
{
    if (probe is null)
    {
        return string.Empty;
    }

    static string Position(double? value)
    {
        return value?.ToString("R", CultureInfo.InvariantCulture) ?? "";
    }

    return string.Join(
        '|',
        new[]
        {
            probe.Mode,
            probe.Enabled.ToString(CultureInfo.InvariantCulture),
            probe.ConnectionState.ToString(),
            probe.ControllerState.ToString(),
            probe.RawControllerState ?? "",
        Position(probe.MachinePosition?.X),
        Position(probe.MachinePosition?.Y),
        Position(probe.MachinePosition?.Z),
        Position(probe.MachinePosition?.A),
        Position(probe.MachinePosition?.B),
            probe.IsFresh.ToString(CultureInfo.InvariantCulture),
            probe.LastError ?? "",
            probe.ActiveOperation ?? "",
            probe.OperationStartedAt?.ToString("O", CultureInfo.InvariantCulture) ?? "",
            Position(probe.WorkCoordinateOffset?.X),
            Position(probe.WorkCoordinateOffset?.Y),
            Position(probe.WorkCoordinateOffset?.A),
            Position(probe.WorkPosition?.X),
            Position(probe.WorkPosition?.Y),
            Position(probe.WorkPosition?.A),
            probe.ActiveJobProgressPercent?.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.ActiveJobCompletedCommands?.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.ActiveJobTotalCommands?.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.ActiveJobToolState?.ToString() ?? "",
            probe.ActiveJobStreamPhase?.ToString() ?? "",
            probe.ActiveJobCommandIndex?.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.ActiveJobCommandKind?.ToString() ?? "",
            probe.ActiveJobPhaseStartedAt?.ToString("O", CultureInfo.InvariantCulture) ?? "",
            Position(probe.ActiveJobCommandsPerSecond),
            Position(probe.ActiveJobAcknowledgementLatencyMs),
            probe.CommissioningEvidence?.Homed.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.Registered.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.PenClear.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.Parked.ToString(CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.HomedObservedAt?.ToString("O", CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.RegisteredObservedAt?.ToString("O", CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.PenClearObservedAt?.ToString("O", CultureInfo.InvariantCulture) ?? "",
            probe.CommissioningEvidence?.ParkedObservedAt?.ToString("O", CultureInfo.InvariantCulture) ?? ""
        });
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
