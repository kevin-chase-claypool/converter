using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConverterV2.Sender.Core;

namespace ConverterV2.Sender.Client;

public sealed class HttpSenderApiClient : ISenderApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static readonly TimeSpan LeaseRenewalMargin = TimeSpan.FromSeconds(15);

    private readonly SenderApiClientOptions _options;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private string? _leaseToken;
    private OwnerLeaseSnapshot? _leaseSnapshot;
    private bool _disposed;

    public HttpSenderApiClient(
        SenderApiClientOptions options,
        HttpClient? httpClient = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _ownsHttpClient = httpClient is null;
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public async Task<SenderServiceStatus> GetStatusAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, "api/v1/status");
        return await SendJsonAsync<SenderServiceStatus>(
            request,
            cancellationToken);
    }

    public async Task<SenderMonitorSnapshot> GetMonitorAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, "api/v1/monitor");
        return await SendJsonAsync<SenderMonitorSnapshot>(
            request,
            cancellationToken);
    }

    public async Task<SenderWorkQueueSnapshot> GetWorkQueueAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, "api/v1/work-queue");
        return await SendJsonAsync<SenderWorkQueueSnapshot>(
            request,
            cancellationToken);
    }

    public async Task<ControllerConfigurationSnapshot> GetControllerSettingsAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            "api/v1/controller/settings");
        return await SendJsonAsync<ControllerConfigurationSnapshot>(
            request,
            cancellationToken);
    }

    public async Task<SenderRuntimeControlSnapshot> GetRuntimeControlsAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            "api/v1/controller/runtime");
        return await SendJsonAsync<SenderRuntimeControlSnapshot>(
            request,
            cancellationToken);
    }

    public async Task<SenderRuntimeControlSnapshot> SetFeedOverrideAsync(
        int percent,
        CancellationToken cancellationToken)
    {
        if (percent is < 10 or > 200)
        {
            throw new ArgumentOutOfRangeException(
                nameof(percent),
                percent,
                "Feed override must be between 10 and 200 percent.");
        }

        using var request = CreateRequest(
            HttpMethod.Post,
            "api/v1/controller/runtime/feed-override");
        request.Content = JsonContent.Create(
            new RuntimeFeedOverrideRequest(percent),
            options: JsonOptions);
        return await SendJsonAsync<SenderRuntimeControlSnapshot>(
            request,
            cancellationToken);
    }

    public Task<SenderRuntimeControlSnapshot> PauseActiveJobAsync(
        CancellationToken cancellationToken)
    {
        return SendRuntimeActionAsync(
            "hold",
            cancellationToken);
    }

    public Task<SenderRuntimeControlSnapshot>
        PauseActiveJobAfterStrokeAsync(
            CancellationToken cancellationToken)
    {
        return SendRuntimeActionAsync(
            "pause-after-stroke",
            cancellationToken);
    }

    public Task<SenderRuntimeControlSnapshot> ResumeActiveJobAsync(
        CancellationToken cancellationToken)
    {
        return SendRuntimeActionAsync(
            "resume",
            cancellationToken);
    }

    public Task<SenderRuntimeControlSnapshot> StopActiveJobAsync(
        CancellationToken cancellationToken)
    {
        return SendRuntimeActionAsync(
            "stop",
            cancellationToken);
    }

    public Task<ControllerCommissioningResult> HomeAndRegisterAsync(
        CancellationToken cancellationToken)
    {
        return RunCommissioningActionAsync(
            "home-register",
            "RUN_HOME_AND_REGISTER",
            cancellationToken);
    }

    public Task<ControllerCommissioningResult> PenUpAndParkAsync(
        CancellationToken cancellationToken)
    {
        return RunCommissioningActionAsync(
            "pen-up-park",
            "RUN_PEN_UP_AND_PARK",
            cancellationToken);
    }

    public async Task<IReadOnlyList<SenderJobSummary>> ListJobsAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, "api/v1/jobs");
        return await SendJsonAsync<SenderJobSummary[]>(
                   request,
                   cancellationToken) ??
               Array.Empty<SenderJobSummary>();
    }

    public async Task<SenderDiagnosticsSnapshot> GetDiagnosticsAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, "api/v1/diagnostics");
        return await SendJsonAsync<SenderDiagnosticsSnapshot>(
            request,
            cancellationToken);
    }

    public async Task<SenderStorageDiagnostics> GetStorageAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, "api/v1/storage");
        return await SendJsonAsync<SenderStorageDiagnostics>(
            request,
            cancellationToken);
    }

    public async Task<SenderStorageInspection> InspectStorageAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            "api/v1/storage/integrity");
        return await SendJsonAsync<SenderStorageInspection>(
            request,
            cancellationToken);
    }

    public async Task<byte[]> DownloadSupportBundleAsync(
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            "api/v1/support-bundle");
        using var response = await SendCoreAsync(request, cancellationToken);
        if (response.Content.Headers.ContentLength is > 5 * 1024 * 1024)
        {
            throw new InvalidDataException(
                "Sender support bundle exceeded the 5 MiB client limit.");
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length > 5 * 1024 * 1024)
        {
            throw new InvalidDataException(
                "Sender support bundle exceeded the 5 MiB client limit.");
        }

        return bytes;
    }

    public async Task<OwnerLeaseSnapshot> EnsureOwnershipAsync(
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        var now = DateTimeOffset.UtcNow;
        if (_leaseToken is not null &&
            _leaseSnapshot is not null &&
            _leaseSnapshot.ExpiresAt > now + LeaseRenewalMargin)
        {
            return _leaseSnapshot;
        }

        if (_leaseToken is not null)
        {
            try
            {
                using var renew = CreateRequest(
                    HttpMethod.Post,
                    "api/v1/owner/renew",
                    includeLease: true);
                _leaseSnapshot = await SendJsonAsync<OwnerLeaseSnapshot>(
                    renew,
                    cancellationToken);
                return _leaseSnapshot;
            }
            catch (SenderApiException exception) when (
                exception.StatusCode == HttpStatusCode.Conflict)
            {
                _leaseToken = null;
                _leaseSnapshot = null;
            }
        }

        using var claim = CreateRequest(
            HttpMethod.Post,
            "api/v1/owner/claim");
        claim.Content = JsonContent.Create(new { ownerId = _options.OwnerId });
        var result = await SendJsonAsync<OwnerLeaseClaim>(
            claim,
            cancellationToken);
        _leaseToken = result.LeaseToken;
        _leaseSnapshot = result.Snapshot;
        return result.Snapshot;
    }

    public async Task ReleaseOwnershipAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (_leaseToken is null)
        {
            return;
        }

        try
        {
            using var request = CreateRequest(
                HttpMethod.Post,
                "api/v1/owner/release",
                includeLease: true);
            await SendWithoutBodyAsync(request, cancellationToken);
        }
        finally
        {
            _leaseToken = null;
            _leaseSnapshot = null;
        }
    }

    public async Task<SenderJobSummary> UploadAsync(
        SenderJobUploadPlan plan,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        await EnsureOwnershipAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Post,
            "api/v1/jobs",
            includeLease: true);
        request.Headers.TryAddWithoutValidation("X-Job-Name", plan.Name);
        request.Headers.TryAddWithoutValidation("X-Profile-Id", plan.ProfileId);
        request.Headers.TryAddWithoutValidation(
            "Idempotency-Key",
            plan.IdempotencyKey);
        if (plan.EstimatedDurationSeconds is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "X-Estimated-Duration-Seconds",
                plan.EstimatedDurationSeconds.Value.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
        }

        request.Content = new StringContent(
            plan.GCode,
            Encoding.UTF8,
            "text/plain");
        return await SendJsonAsync<SenderJobSummary>(
            request,
            cancellationToken);
    }

    public async Task<SenderPackageSummary> UploadPackageAsync(
        SenderPackageUploadPlan plan,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Programs.Count != SenderPrintPackageContract.ProgramCount)
        {
            throw new ArgumentException(
                "A CMYK package upload requires four programs.",
                nameof(plan));
        }

        await EnsureOwnershipAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Post,
            "api/v1/work-queue/packages",
            includeLease: true);
        request.Content = JsonContent.Create(
            new
            {
                name = plan.Name,
                profileId = plan.ProfileId,
                manifestName = plan.ManifestName,
                idempotencyKey = plan.IdempotencyKey,
                penChangeMode = plan.PenChangeMode,
                programs = plan.Programs.Select(program => new
                {
                    channel = program.Channel,
                    name = program.Name,
                    gcode = program.GCode,
                    estimatedDurationSeconds =
                        program.EstimatedDurationSeconds
                }).ToArray()
            },
            options: JsonOptions);
        return await SendJsonAsync<SenderPackageSummary>(
            request,
            cancellationToken);
    }

    public async Task<SenderPackageSummary> PrintPackageAsync(
        string packageId,
        CancellationToken cancellationToken)
    {
        await EnsureOwnershipAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Post,
            $"api/v1/work-queue/packages/{RequirePackageId(packageId)}/print",
            includeLease: true);
        return await SendJsonAsync<SenderPackageSummary>(
            request,
            cancellationToken);
    }

    public async Task<SenderJobSummary> GetJobAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            $"api/v1/jobs/{RequireJobId(jobId)}");
        return await SendJsonAsync<SenderJobSummary>(
            request,
            cancellationToken);
    }

    public Task<SenderJobSummary> ValidateAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        return RunLeasedActionAsync(jobId, "validate", cancellationToken);
    }

    public Task<SenderJobSummary> PreflightAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        return RunLeasedActionAsync(jobId, "preflight", cancellationToken);
    }

    public Task<SenderJobSummary> StartAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        return RunLeasedActionAsync(jobId, "start", cancellationToken);
    }

    public Task<SenderJobSummary> PauseAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        return RunLeasedActionAsync(jobId, "pause", cancellationToken);
    }

    public Task<SenderJobSummary> ResumeAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        return RunLeasedActionAsync(jobId, "resume", cancellationToken);
    }

    public Task<SenderJobSummary> StopAsync(
        string jobId,
        CancellationToken cancellationToken)
    {
        return RunLeasedActionAsync(jobId, "stop", cancellationToken);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _leaseToken = null;
        _leaseSnapshot = null;
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private async Task<SenderJobSummary> RunLeasedActionAsync(
        string jobId,
        string action,
        CancellationToken cancellationToken)
    {
        await EnsureOwnershipAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Post,
            $"api/v1/jobs/{RequireJobId(jobId)}/{action}",
            includeLease: true);
        return await SendJsonAsync<SenderJobSummary>(
            request,
            cancellationToken);
    }

    private async Task<ControllerCommissioningResult>
        RunCommissioningActionAsync(
            string action,
            string confirmation,
            CancellationToken cancellationToken)
    {
        await EnsureOwnershipAsync(cancellationToken);
        using var request = CreateRequest(
            HttpMethod.Post,
            $"api/v1/controller/{action}",
            includeLease: true);
        request.Headers.TryAddWithoutValidation(
            "X-Commissioning-Confirm",
            confirmation);
        return await SendJsonAsync<ControllerCommissioningResult>(
            request,
            cancellationToken,
            TimeSpan.FromMinutes(12));
    }

    private async Task<SenderRuntimeControlSnapshot>
        SendRuntimeActionAsync(
            string action,
            CancellationToken cancellationToken)
    {
        using var request = CreateRequest(
            HttpMethod.Post,
            $"api/v1/controller/runtime/{action}");
        return await SendJsonAsync<SenderRuntimeControlSnapshot>(
            request,
            cancellationToken);
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        bool includeLease = false)
    {
        ThrowIfDisposed();
        var request = new HttpRequestMessage(
            method,
            new Uri(_options.BaseUri, path));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            _options.ApiToken);
        if (includeLease)
        {
            if (string.IsNullOrWhiteSpace(_leaseToken))
            {
                request.Dispose();
                throw new InvalidOperationException(
                    "The sender owner lease has not been acquired.");
            }

            request.Headers.TryAddWithoutValidation(
                "X-Owner-Lease",
                _leaseToken);
        }

        return request;
    }

    private async Task<T> SendJsonAsync<T>(
        HttpRequestMessage request,
        CancellationToken cancellationToken,
        TimeSpan? requestTimeout = null)
    {
        using var response = await SendCoreAsync(
            request,
            cancellationToken,
            requestTimeout);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<T>(content, JsonOptions);
        return result ??
               throw new InvalidDataException(
                   $"Sender API returned an empty {typeof(T).Name} response.");
    }

    private async Task SendWithoutBodyAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using var response = await SendCoreAsync(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendCoreAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken,
        TimeSpan? requestTimeout = null)
    {
        using var requestCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        requestCancellation.CancelAfter(
            requestTimeout ?? TimeSpan.FromSeconds(20));
        var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            requestCancellation.Token);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var statusCode = response.StatusCode;
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        response.Dispose();
        var error = ParseError(body);
        throw new SenderApiException(
            statusCode,
            error?.Error ??
            $"Sender API returned HTTP {(int)statusCode} ({statusCode}).",
            error?.Reasons);
    }

    private static ApiErrorResponse? ParseError(string body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > 64 * 1024)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ApiErrorResponse>(
                body,
                JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string RequireJobId(string jobId)
    {
        return RequireSafeId(
            jobId,
            nameof(jobId),
            "Sender job id is invalid.");
    }

    private static string RequirePackageId(string packageId)
    {
        return RequireSafeId(
            packageId,
            nameof(packageId),
            "Sender package id is invalid.");
    }

    private static string RequireSafeId(
        string value,
        string parameterName,
        string errorMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.Length > 128 ||
            value.Any(character =>
                !char.IsAsciiLetterOrDigit(character) &&
                character is not ('.' or '_' or '-')))
        {
            throw new ArgumentException(errorMessage, parameterName);
        }

        return value;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private sealed record ApiErrorResponse(
        string? Error,
        IReadOnlyList<string>? Reasons);
}
