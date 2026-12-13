using System.Net;

namespace ConverterV2.Sender.Client;

public sealed class SenderApiClientOptions
{
    public const string TokenEnvironmentVariable = "CONVERTER_V2_SENDER_TOKEN";
    public const string UrlEnvironmentVariable = "CONVERTER_V2_SENDER_URL";
    public const string DefaultOwnerId = "converter-v2-windows";
    public const string DefaultUrl = "http://127.0.0.1:8767";

    private readonly string _apiToken;

    public SenderApiClientOptions(
        string baseUrl,
        string apiToken,
        string ownerId = DefaultOwnerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);

        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException(
                "Sender URL must be an absolute HTTP or HTTPS URL without credentials, query, or fragment.",
                nameof(baseUrl));
        }

        var normalizedPath = uri.AbsolutePath.EndsWith(
            "/",
            StringComparison.Ordinal)
            ? uri.AbsolutePath
            : $"{uri.AbsolutePath}/";
        BaseUri = new UriBuilder(uri)
        {
            Path = normalizedPath,
            Query = string.Empty,
            Fragment = string.Empty
        }.Uri;

        if (apiToken.Length is < 32 or > 4096 ||
            apiToken.Any(character => char.IsWhiteSpace(character)))
        {
            throw new ArgumentException(
                "Sender API token must contain 32-4096 non-whitespace characters.",
                nameof(apiToken));
        }

        ownerId = ownerId.Trim();
        if (ownerId.Length > 100 ||
            ownerId.Any(character => char.IsControl(character)))
        {
            throw new ArgumentException(
                "Sender owner id must contain 1-100 printable characters.",
                nameof(ownerId));
        }

        _apiToken = apiToken;
        OwnerId = ownerId;
    }

    public Uri BaseUri { get; }

    public string OwnerId { get; }

    internal string ApiToken => _apiToken;

    public static string GetConfiguredUrl(
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        if (environment is not null)
        {
            return environment.TryGetValue(UrlEnvironmentVariable, out var value) &&
                   !string.IsNullOrWhiteSpace(value)
                ? value
                : DefaultUrl;
        }

        return Environment.GetEnvironmentVariable(UrlEnvironmentVariable) is
                   { Length: > 0 } configured
            ? configured
            : DefaultUrl;
    }

    public static SenderApiClientOptions FromEnvironment(
        string? baseUrl = null,
        string ownerId = DefaultOwnerId)
    {
        var token = Environment.GetEnvironmentVariable(TokenEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException(
                $"{TokenEnvironmentVariable} is not configured for the Windows sender client.");
        }

        return new SenderApiClientOptions(
            string.IsNullOrWhiteSpace(baseUrl) ? GetConfiguredUrl() : baseUrl,
            token,
            ownerId);
    }

    public override string ToString()
    {
        return $"{BaseUri} ({OwnerId})";
    }
}
