using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;

namespace ConverterV2.Host.Views;

public sealed record DeviceBrowserStatus(
    bool IsInitialized,
    bool IsNavigating,
    string Url,
    string Message);

public partial class DeviceWebView : UserControl, IDisposable
{
    private string? _lastRequestedUrl;
    private string? _initializationError;
    private bool _disposed;

    public DeviceWebView()
    {
        InitializeComponent();
    }

    public event EventHandler<DeviceBrowserStatus>? StatusChanged;

    public bool IsWebViewInitialized => Browser.CoreWebView2 is not null;

    public async Task NavigateAsync(string url)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            SetStatus(
                isNavigating: false,
                url,
                "Enter an absolute HTTP or HTTPS URL for the device HMI.");
            return;
        }

        var normalizedUrl = uri.AbsoluteUri;
        var shouldReload = IsWebViewInitialized &&
            !string.IsNullOrWhiteSpace(_lastRequestedUrl) &&
            string.Equals(
                _lastRequestedUrl,
                normalizedUrl,
                StringComparison.OrdinalIgnoreCase);
        _lastRequestedUrl = normalizedUrl;
        _initializationError = null;
        await EnsureInitializedAsync();
        if (!IsWebViewInitialized)
        {
            SetStatus(false, uri.AbsoluteUri, _initializationError ?? "WebView2 could not initialize.");
            return;
        }

        if (shouldReload)
        {
            await ClearHmiCacheAsync();
            Browser.CoreWebView2.Reload();
        }
        else
        {
            Browser.Source = uri;
        }
    }

    public async Task ReloadAsync()
    {
        if (!string.IsNullOrWhiteSpace(_lastRequestedUrl))
        {
            await NavigateAsync(_lastRequestedUrl);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Browser.Dispose();
        _disposed = true;
    }

    private async Task EnsureInitializedAsync()
    {
        if (IsWebViewInitialized || _initializationError is not null)
        {
            return;
        }

        SetStatus(
            isNavigating: true,
            _lastRequestedUrl ?? string.Empty,
            "Starting the embedded Edge WebView2 runtime...");

        try
        {
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ConverterV2",
                "WebView2");
            Directory.CreateDirectory(userDataFolder);
            var environment = await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: userDataFolder);
            await Browser.EnsureCoreWebView2Async(environment);

            Browser.CoreWebView2.Settings.IsWebMessageEnabled = false;
            Browser.CoreWebView2.Settings.AreHostObjectsAllowed = false;
            Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
            Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            Browser.NavigationStarting += Browser_NavigationStarting;
            Browser.NavigationCompleted += Browser_NavigationCompleted;
            Browser.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
            Browser.CoreWebView2.ProcessFailed += CoreWebView2_ProcessFailed;
            await ClearHmiCacheAsync();

            Browser.Visibility = Visibility.Visible;
            StatusOverlay.Visibility = Visibility.Collapsed;
            SetStatus(
                isNavigating: false,
                Browser.Source?.AbsoluteUri ?? string.Empty,
                "WebView2 initialized. HMI controls remain governed by Pi Sender authority.");
        }
        catch (Exception exception)
        {
            _initializationError = exception.ToString();
            Browser.Visibility = Visibility.Collapsed;
            StatusOverlay.Visibility = Visibility.Visible;
            StatusTitle.Text = "WebView2 failed to initialize";
            StatusText.Text = exception.Message;
            SetStatus(false, _lastRequestedUrl ?? string.Empty, exception.Message);
        }
    }

    private async Task ClearHmiCacheAsync()
    {
        if (Browser.CoreWebView2 is null)
        {
            return;
        }

        try
        {
            await Browser.CoreWebView2.Profile.ClearBrowsingDataAsync(
                CoreWebView2BrowsingDataKinds.DiskCache |
                CoreWebView2BrowsingDataKinds.CacheStorage);
        }
        catch
        {
            // Navigation remains usable if the embedded runtime refuses
            // cache cleanup; the HMI also sends Cache-Control: no-store.
        }
    }

    private void Browser_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        SetStatus(true, e.Uri, "Loading the device HMI...");
    }

    private void Browser_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        var message = e.IsSuccess
            ? "Device HMI loaded. Converter upload and Send/Start Print remain gated by the Windows workflow supervisor."
            : $"Navigation failed: {e.WebErrorStatus}.";
        SetStatus(false, Browser.Source?.AbsoluteUri ?? string.Empty, message);
    }

    private void CoreWebView2_NewWindowRequested(
        object? sender,
        CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        SetStatus(false, e.Uri, "Pop-up navigation was blocked; use the Device URL field.");
    }

    private void CoreWebView2_ProcessFailed(
        object? sender,
        CoreWebView2ProcessFailedEventArgs e)
    {
        Browser.Visibility = Visibility.Collapsed;
        StatusOverlay.Visibility = Visibility.Visible;
        StatusTitle.Text = "WebView2 process stopped";
        StatusText.Text = $"{e.ProcessFailedKind}. Use Retry webview.";
        SetStatus(false, Browser.Source?.AbsoluteUri ?? string.Empty, StatusText.Text);
    }

    private async void Retry_Click(object sender, RoutedEventArgs e)
    {
        _initializationError = null;
        Browser.Visibility = Visibility.Collapsed;
        StatusOverlay.Visibility = Visibility.Visible;
        StatusTitle.Text = "Starting device webview";
        if (!string.IsNullOrWhiteSpace(_lastRequestedUrl))
        {
            await NavigateAsync(_lastRequestedUrl);
        }
        else
        {
            StatusText.Text = "Enter a Device URL before retrying.";
        }
    }

    private void SetStatus(bool isNavigating, string url, string message)
    {
        StatusChanged?.Invoke(
            this,
            new DeviceBrowserStatus(IsWebViewInitialized, isNavigating, url, message));
    }
}
