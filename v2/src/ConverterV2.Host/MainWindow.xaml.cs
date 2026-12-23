using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ConverterV2.Domain.Scene;
using ConverterV2.Host.Services;
using ConverterV2.Host.ViewModels;
using ConverterV2.NativePlanning;
using ConverterV2.Planning;
using ConverterV2.Preview;
using ConverterV2.Preview.Camera;
using ConverterV2.Preview.Rendering;
using ConverterV2.Sender.Client;
using ConverterV2.Sender.Core;
using ConverterV2.Svg;
using ConverterV2.Workflow;
using Microsoft.Win32;
using OpenTK.Mathematics;
using OpenTK.Wpf;

namespace ConverterV2.Host;

public partial class MainWindow : Window
{
    private readonly StartupOptions _startupOptions;
    private readonly MainViewModel _viewModel;
    private readonly Viewport2D _viewport = new();
    private readonly CancellationTokenSource _senderLifetime = new();
    private readonly CancellationTokenSource _cmykLifetime = new();
    private readonly CmykWorkspaceExportService _cmykExporter = new();
    private readonly CmykWorkspacePreviewService _cmykPreviewService = new();
    private CancellationTokenSource? _cmykPreviewCancellation;
    private CancellationTokenSource? _cmykExportCancellation;
    private CancellationTokenSource? _motionPreviewCancellation;
    private CmykWorkspacePreviewSnapshot? _cmykPreviewSnapshot;

    private readonly IPlannerBackend? _plannerBridge;
    private readonly NativePlannerBackend? _nativePlannerBackend;
    private readonly PlannerSettingsProfile? _plannerSettingsProfile;
    private readonly string? _plannerInitializationError;
    private ISenderApiClient? _senderClient;
    private string? _senderClientUrl;
    private OpenGlSceneRenderer? _renderer;
    private GpuScene? _pendingScene;
    private GpuScene? _activeScene;
    private GpuScene? _sourceGpuScene;
    private GpuScene? _rawSourceGpuScene;
    private SvgScene? _sourceSvgScene;
    private PlannerSettingsProfile? _prepareSettingsProfile;
    private string? _fastPreviewCacheKey;
    private MotionPreviewPlan? _cachedFastPreview;
    private TransientGcodePlan? _transientSlice;
    private string? _singleArtworkOutputFingerprint;
    private MotionPlayback? _playback;
    private DispatcherTimer? _playbackTimer;
    private DispatcherTimer? _machineEvidenceTimer;
    private DispatcherTimer? _senderEvidenceTimer;
    private bool _senderEvidencePollInFlight;
    private DateTimeOffset _lastPlaybackTick;
    private bool _resetPendingSceneView;
    private DispatcherTimer? _renderProbeTimer;
    private Point _lastMousePosition;
    private bool _isDragging;
    private bool _isDraggingArtwork;
    private bool _viewportInitialized;
    private int _renderedFrames;
    private bool _renderEvidenceWritten;

    public MainWindow(StartupOptions startupOptions)
    {
        _startupOptions = startupOptions;
        _viewModel = new MainViewModel(
            startupOptions.DeviceUrl,
            startupOptions.SenderUrl,
            startupOptions.SenderProfileId,
            !string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    SenderApiClientOptions.TokenEnvironmentVariable)));
        try
        {
            _plannerBridge = CreatePlannerBridge(
                out var settingsProfile,
                out var nativePlannerBackend);
            _nativePlannerBackend = nativePlannerBackend;
            _plannerSettingsProfile = settingsProfile;
            _prepareSettingsProfile = settingsProfile;
            _viewModel.SetSettingsProfile(settingsProfile);
        }
        catch (Exception exception)
        {
            _plannerInitializationError = exception.Message;
        }

        InitializeComponent();
        DataContext = _viewModel;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
        _viewModel.OpenSvgRequested += ViewModel_OpenSvgRequested;
        _viewModel.PreviewPlanRequested +=
            ViewModel_PreviewPlanRequested;
        _viewModel.CancelPreviewPlanRequested +=
            ViewModel_CancelPreviewPlanRequested;
        _viewModel.ResetViewRequested += ViewModel_ResetViewRequested;
        _viewModel.ExportGcodeRequested += ViewModel_ExportGcodeRequested;
        _viewModel.SlicePlateRequested += ViewModel_SlicePlateRequested;
        _viewModel.NavigateDeviceRequested += ViewModel_NavigateDeviceRequested;
        _viewModel.CheckSenderRequested += ViewModel_CheckSenderRequested;
        _viewModel.ControllerSettings.RefreshRequested +=
            ViewModel_RefreshControllerSettingsRequested;
        _viewModel.ControllerSettings.FeedOverrideRequested +=
            ViewModel_FeedOverrideRequested;
        _viewModel.ControllerSettings.RuntimeJobActionRequested +=
            ViewModel_RuntimeJobActionRequested;
        _viewModel.ControllerSettings.StartJobRequested +=
            ViewModel_StartJobRequested;
        _viewModel.SendToDeviceRequested +=
            ViewModel_SendToDeviceRequested;
        _viewModel.StartPrintRequested += ViewModel_StartPrintRequested;
        _viewModel.OperatorPackageActionRequested +=
            ViewModel_OperatorPackageActionRequested;
        _viewModel.CommissioningRequested +=
            ViewModel_CommissioningRequested;
        _viewModel.RefreshSenderDiagnosticsRequested +=
            ViewModel_RefreshSenderDiagnosticsRequested;
        _viewModel.InspectSenderStorageRequested +=
            ViewModel_InspectSenderStorageRequested;
        _viewModel.DownloadSupportBundleRequested +=
            ViewModel_DownloadSupportBundleRequested;
        _viewModel.TogglePlaybackRequested += ViewModel_TogglePlaybackRequested;
        _viewModel.RestartPlaybackRequested += ViewModel_RestartPlaybackRequested;
        _viewModel.Cmyk.ChooseImageRequested +=
            ViewModel_CmykChooseImageRequested;
        _viewModel.Cmyk.GenerateRequested +=
            ViewModel_CmykGenerateRequested;
        _viewModel.Cmyk.CancelExportRequested +=
            ViewModel_CmykCancelExportRequested;
        _viewModel.Cmyk.OpenOutputFolderRequested +=
            ViewModel_CmykOpenOutputFolderRequested;
        _viewModel.Cmyk.SavePresetRequested +=
            ViewModel_CmykSavePresetRequested;
        _viewModel.Cmyk.LoadPresetRequested +=
            ViewModel_CmykLoadPresetRequested;
        _viewModel.Cmyk.SaveImageDefaultsRequested +=
            ViewModel_CmykSaveImageDefaultsRequested;
        _viewModel.Cmyk.ImportMeasuredOffsetsRequested +=
            ViewModel_CmykImportMeasuredOffsetsRequested;
        _viewModel.Cmyk.LoadInkProfileRequested +=
            ViewModel_CmykLoadInkProfileRequested;
        _viewModel.Cmyk.PreviewRequested +=
            ViewModel_CmykPreviewRequested;
        _viewModel.Cmyk.CancelPreviewRequested +=
            ViewModel_CmykCancelPreviewRequested;
        _viewModel.SettingsProfileChanged +=
            ViewModel_SettingsProfileChanged;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        DeviceBrowser.StatusChanged += DeviceBrowser_StatusChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeTitleBarTheme.Apply(
            new WindowInteropHelper(this).Handle);
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            GlControl.Start(new GLWpfControlSettings
            {
                MajorVersion = 3,
                MinorVersion = 3,
                RenderContinuously = true,
                UseDeviceDpi = false
            });
            GlControl.Render += GlControl_Render;
            GlControl.RenderContinuously = true;
            GlControl.InvalidateVisual();

            if (_startupOptions.IsRenderSelfTest)
            {
                StartRenderProbeTimer();
            }

            LoadSvg(_startupOptions.FixturePath);
            StartMachineEvidenceTimer();
            StartSenderEvidenceMonitor();
        }
        catch (Exception exception)
        {
            CompleteRenderFailure(exception);
            return;
        }

        if (!_startupOptions.IsRenderSelfTest &&
            !string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    SenderApiClientOptions.TokenEnvironmentVariable)))
        {
            await CheckSenderAsync();
        }
    }

    private void GlControl_Render(TimeSpan elapsed)
    {
        if (_renderEvidenceWritten)
        {
            return;
        }

        try
        {
            if (_pendingScene is not null)
            {
                if (_renderer is null)
                {
                    _renderer = new OpenGlSceneRenderer(_pendingScene);
                }
                else
                {
                    _renderer.ReplaceScene(_pendingScene);
                }
                _activeScene = _pendingScene;
                _pendingScene = null;
                if (_resetPendingSceneView)
                {
                    _viewportInitialized = false;
                    _resetPendingSceneView = false;
                }
                _viewModel.SetGpuSummary(
                    $"{_renderer.GpuInfo.Renderer}\nOpenGL {_renderer.GpuInfo.Version}\nGLSL {_renderer.GpuInfo.ShadingLanguageVersion}");
            }

            if (_renderer is null || _activeScene is null)
            {
                return;
            }

            if (!_viewportInitialized)
            {
                ResetView();
            }

            _renderer.Render(
                _viewport,
                GlControl.FrameBufferWidth,
                GlControl.FrameBufferHeight,
                (int)Math.Ceiling(GlControl.ActualWidth),
                (int)Math.Ceiling(GlControl.ActualHeight));
            UpdateViewportStatus();

            _renderedFrames++;
            if (_startupOptions.IsRenderSelfTest &&
                _renderedFrames >=
                OpenGlSceneRenderer.TemporalSampleCount)
            {
                WriteRenderEvidence(elapsed);
            }
            else if (_startupOptions.IsRenderSelfTest)
            {
                GlControl.InvalidateVisual();
            }
        }
        catch (Exception exception)
        {
            CompleteRenderFailure(exception);
        }
    }

    private void LoadSvg(string path)
    {
        _motionPreviewCancellation?.Cancel();
        var scene = SvgSceneReader.ReadFile(path);
        _nativePlannerBackend?.CacheSvgScene(path, scene);
        var rawScene = GpuSceneBuilder.Build(
            scene,
            curveTolerance: 0.10);
        var gpuScene =
            _prepareSettingsProfile is null
                ? rawScene
                : PrepareArtworkSceneBuilder.Build(
                    rawScene,
                    _prepareSettingsProfile.Settings);

        _sourceSvgScene = scene;
        _rawSourceGpuScene = rawScene;
        _sourceGpuScene = gpuScene;
        SetPendingScene(gpuScene, resetView: true);
        StopPlayback();
        _playback = null;
        _viewModel.ClearPlayback();
        _transientSlice = null;
        _singleArtworkOutputFingerprint = null;
        _viewModel.SetScene(scene, path, gpuScene.Paths.Count, gpuScene.VertexCount);
        ResetView();
        GlControl.InvalidateVisual();
    }

    private void ViewModel_SettingsProfileChanged(
        PlannerSettingsProfile profile)
    {
        if (_singleArtworkOutputFingerprint is not null &&
            !string.Equals(
                _singleArtworkOutputFingerprint,
                _viewModel.SettingsFingerprint,
                StringComparison.Ordinal))
        {
            _transientSlice = null;
            _singleArtworkOutputFingerprint = null;
            StopPlayback();
            _playback = null;
            _viewModel.ClearPlayback();
            _viewModel.DiscardPreparedOutput(
                "Settings changed after slicing. Slice plate again before sending.");
        }
        _prepareSettingsProfile = profile;
        RebuildPrepareScene(resetView: false);
    }

    private void RebuildPrepareScene(bool resetView)
    {
        if (_sourceSvgScene is null ||
            _rawSourceGpuScene is null ||
            _prepareSettingsProfile is null)
        {
            return;
        }
        var placed = PrepareArtworkSceneBuilder.Build(
            _rawSourceGpuScene,
            _prepareSettingsProfile.Settings);
        _sourceGpuScene = placed;
        if (!_viewModel.IsSingleArtworkStage)
        {
            return;
        }
        SetPendingScene(placed, resetView);
        if (resetView)
        {
            ResetView();
        }
        GlControl.InvalidateVisual();
    }

    private void GlControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _lastMousePosition = e.GetPosition(GlControl);
        _isDragging = GlControl.CaptureMouse();
        _isDraggingArtwork =
            _isDragging &&
            _viewModel.IsSingleArtworkStage &&
            (Keyboard.Modifiers & ModifierKeys.Shift) == 0;
        GlControl.Focus();
        e.Handled = true;
    }

    private void GlControl_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(GlControl);
        var screenDelta =
            ToBottomOrigin(position) -
            ToBottomOrigin(_lastMousePosition);
        if (_isDraggingArtwork)
        {
            if (_viewModel.ConvertSettings.MoveArtworkBy(
                    screenDelta.X / _viewport.Scale,
                    screenDelta.Y / _viewport.Scale))
            {
                _lastMousePosition = position;
            }
            e.Handled = true;
            return;
        }
        _viewport.PanByPixels(screenDelta);
        _lastMousePosition = position;
        UpdateViewportStatus();
        GlControl.InvalidateVisual();
        e.Handled = true;
    }

    private void GlControl_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
        _isDraggingArtwork = false;
        GlControl.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void GlControl_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var viewportSize = new Vector2d(GlControl.ActualWidth, GlControl.ActualHeight);
        var pointer = ToBottomOrigin(e.GetPosition(GlControl));
        var multiplier = Math.Pow(1.12, e.Delta / 120.0);
        _viewport.ZoomAt(pointer, viewportSize, multiplier);
        UpdateViewportStatus();
        GlControl.InvalidateVisual();
        e.Handled = true;
    }

    private void ViewModel_OpenSvgRequested(object? sender, EventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open SVG for Converter V2 preview",
            Filter = "SVG files (*.svg)|*.svg|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            LoadSvg(dialog.FileName);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                exception.Message,
                "SVG load failure",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ViewModel_PreviewPlanRequested(
        object? sender,
        EventArgs e)
    {
        _motionPreviewCancellation?.Cancel();
        _motionPreviewCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _motionPreviewCancellation = cancellation;
        _ = PlanMotionPreviewAsync(cancellation);
    }

    private void ViewModel_CancelPreviewPlanRequested(
        object? sender,
        EventArgs e)
    {
        _motionPreviewCancellation?.Cancel();
    }

    private async Task PlanMotionPreviewAsync(
        CancellationTokenSource cancellation)
    {
        var token = cancellation.Token;
        try
        {
            if (_plannerBridge is null)
            {
                throw new InvalidOperationException(
                    _plannerInitializationError ??
                    "The authoritative planner bridge is unavailable.");
            }
            if (!_viewModel.TryCreatePlanningProfile(
                    out var planningProfile,
                    out var profileError) ||
                planningProfile is null)
            {
                throw new InvalidOperationException(profileError);
            }

            StopPlayback();
            _playback = null;
            _viewModel.ClearPlayback();
            if (_sourceGpuScene is not null)
            {
                SetPendingScene(
                    _sourceGpuScene,
                    resetView: false);
                GlControl.InvalidateVisual();
            }

            IProgress<PlanningProgress> previewProgress =
                new Progress<PlanningProgress>(
                    update => _viewModel.SetPreviewPlanningStatus(
                        update.Total > 0
                            ? $"{update.Stage} ({update.Completed}/{update.Total})"
                            : update.Stage));
            MotionPreviewPlan? preview = null;
            var fastProfile =
                planningProfile.Settings.Compensation.ExactPreview ||
                _rawSourceGpuScene is null ||
                _nativePlannerBackend is null
                    ? null
                    : PrepareArtworkSceneBuilder.CreateFastPreviewProfile(
                        _rawSourceGpuScene,
                        planningProfile);
            if (fastProfile is not null &&
                _nativePlannerBackend is not null)
            {
                var sourceInfo = new FileInfo(
                    _viewModel.SourcePath);
                var cacheKey =
                    $"{sourceInfo.FullName}|" +
                    $"{sourceInfo.Length}|" +
                    $"{sourceInfo.LastWriteTimeUtc.Ticks}|" +
                    $"{PlannerSettingsProfiles.ResolveForPython(fastProfile).Fingerprint}";
                if (string.Equals(
                        cacheKey,
                        _fastPreviewCacheKey,
                        StringComparison.Ordinal) &&
                    _cachedFastPreview is not null)
                {
                    previewProgress.Report(new PlanningProgress(
                        "Fast preview cache hit",
                        1,
                        1));
                    preview = _cachedFastPreview with
                    {
                        Result = _cachedFastPreview.Result with
                        {
                            Elapsed = TimeSpan.Zero,
                            StandardOutput =
                                "Cached " +
                                _cachedFastPreview.Result.StandardOutput
                        }
                    };
                }
                else
                {
                    try
                    {
                        // The native preview path is CPU-bound and completes
                        // synchronously before returning its task. Run it off
                        // the WPF dispatcher so progress paints and Cancel
                        // preview can signal the cancellation token.
                        var artifact =
                            await Task.Run(
                                () => _nativePlannerBackend.PlanPreviewAsync(
                                    new PlanningRequest(
                                        _viewModel.SourcePath,
                                        string.Empty,
                                        TimeSpan.FromMinutes(10),
                                        fastProfile),
                                    previewProgress,
                                    token),
                                token);
                        preview = new MotionPreviewPlan(
                            artifact.Program,
                            artifact.Result with
                            {
                                Backend =
                                    "Converter V2 native fast nominal preview",
                                StandardOutput =
                                    "Fast nominal preview; no G-code file was generated; bed and pen-width compensation are omitted. " +
                                    artifact.Result.StandardOutput
                            });
                        _fastPreviewCacheKey = cacheKey;
                        _cachedFastPreview = preview;
                    }
                    catch (NativePlanningNotSupportedException exception)
                    {
                        previewProgress.Report(new PlanningProgress(
                            $"Exact preview fallback: {exception.Message}",
                            0,
                            1));
                    }
                }
            }
            if (preview is null)
            {
                preview = await Task.Run(
                    () => new MotionPreviewPlanner(
                            _plannerBridge)
                        .PlanAsync(
                            _viewModel.SourcePath,
                            planningProfile,
                            token,
                            TimeSpan.FromMinutes(10),
                            previewProgress),
                    token);
            }
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(
                    _motionPreviewCancellation,
                    cancellation))
            {
                return;
            }

            LoadPlaybackProgram(
                preview.Program,
                planningProfile);
            var commandCounts = CountPenCommands(preview.Program);
            _viewModel.SetMotionPreviewReady(
                preview.Result,
                commandCounts.M3,
                commandCounts.M5);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            if (!token.IsCancellationRequested &&
                ReferenceEquals(
                    _motionPreviewCancellation,
                    cancellation))
            {
                _playback = null;
                StopPlayback();
                _viewModel.SetMotionPreviewFailure(
                    exception.Message);
                if (_sourceGpuScene is not null)
                {
                    SetPendingScene(
                        _sourceGpuScene,
                        resetView: false);
                    GlControl.InvalidateVisual();
                }
                MessageBox.Show(
                    this,
                    exception.Message,
                    "Preview failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        finally
        {
            if (ReferenceEquals(
                    _motionPreviewCancellation,
                    cancellation))
            {
                _motionPreviewCancellation = null;
                cancellation.Dispose();
            }
        }
    }

    private void ViewModel_CmykChooseImageRequested(
        object? sender,
        EventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a CMYK source image",
            Filter =
                "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var imagePath = Path.GetFullPath(dialog.FileName);
        CmykWorkspacePreset? imageDefaults = null;
        string? imageDefaultsDiagnostic = null;
        try
        {
            imageDefaults =
                CmykImageDefaultService.FindForImage(imagePath);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                InvalidDataException)
        {
            imageDefaultsDiagnostic =
                $"Saved defaults for this image could not be loaded: {exception.Message}";
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 1600;
            bitmap.UriSource = new Uri(
                imagePath,
                UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            CmykSourceImage.Source = bitmap;
            _viewModel.Cmyk.SetImage(
                imagePath,
                imageDefaults,
                imageDefaultsDiagnostic);
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetFailure(
                "Image preview failed: " + exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "Image load failure",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ViewModel_CmykSavePresetRequested(
        object? sender,
        EventArgs e)
    {
        if (!_viewModel.Cmyk.TryCreatePresetSettings(
                out var settings,
                out var validationError) ||
            settings is null)
        {
            _viewModel.Cmyk.SetPresetFailed(validationError);
            MessageBox.Show(
                this,
                validationError,
                "Check CMYK preset settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }
        var stem = _viewModel.Cmyk.HasImage
            ? Path.GetFileNameWithoutExtension(
                _viewModel.Cmyk.ImagePath)
            : "cmyk";
        var dialog = new SaveFileDialog
        {
            Title = "Save CMYK workspace preset",
            Filter =
                $"CMYK workspace presets (*{CmykWorkspacePresetService.FileExtension})|*{CmykWorkspacePresetService.FileExtension}|JSON files (*.json)|*.json|All files (*.*)|*.*",
            FileName =
                $"{stem}{CmykWorkspacePresetService.FileExtension}",
            DefaultExt = ".json",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        try
        {
            var name =
                CmykWorkspacePresetService.NameFromPath(
                    dialog.FileName);
            CmykWorkspacePresetService.Save(
                new CmykWorkspacePreset(name, settings),
                dialog.FileName);
            _viewModel.Cmyk.SetPresetSaved(dialog.FileName);
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetPresetFailed(
                "Preset save failed: " + exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "CMYK preset save failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ViewModel_CmykLoadPresetRequested(
        object? sender,
        EventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Load CMYK workspace preset",
            Filter =
                $"CMYK workspace presets (*{CmykWorkspacePresetService.FileExtension})|*{CmykWorkspacePresetService.FileExtension}|JSON files (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        try
        {
            var preset =
                CmykWorkspacePresetService.Load(
                    dialog.FileName);
            if (!_viewModel.Cmyk.TryApplyPreset(
                    preset,
                    out var validationError))
            {
                _viewModel.Cmyk.SetPresetFailed(validationError);
                MessageBox.Show(
                    this,
                    validationError,
                    "Check CMYK preset",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetPresetFailed(
                "Preset load failed: " + exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "CMYK preset load failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ViewModel_CmykSaveImageDefaultsRequested(
        object? sender,
        EventArgs e)
    {
        if (!_viewModel.Cmyk.TryCreatePresetSettings(
                out var settings,
                out var validationError) ||
            settings is null)
        {
            _viewModel.Cmyk.SetPresetFailed(validationError);
            MessageBox.Show(
                this,
                validationError,
                "Check CMYK image defaults",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }
        try
        {
            var imagePath =
                _viewModel.Cmyk.ImagePath;
            var preset = new CmykWorkspacePreset(
                Path.GetFileNameWithoutExtension(imagePath),
                settings);
            CmykImageDefaultService.SaveForImage(
                preset,
                imagePath);
            _viewModel.Cmyk.SetImageDefaultsSaved(
                CmykImageDefaultService.SidecarPath(imagePath));
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetPresetFailed(
                "Image default save failed: " + exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "CMYK image default save failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ViewModel_CmykImportMeasuredOffsetsRequested(
        object? sender,
        EventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import CMYK pen-alignment measurements",
            Filter =
                $"CMYK pen alignment (*{CmykPenAlignmentMeasurementService.FileExtension})|*{CmykPenAlignmentMeasurementService.FileExtension}|JSON files (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        try
        {
            var measurement =
                CmykPenAlignmentMeasurementService.Load(
                    dialog.FileName);
            if (!_viewModel.Cmyk.TryApplyMeasuredAlignment(
                    measurement,
                    out var validationError))
            {
                _viewModel.Cmyk.SetAlignmentImportFailed(
                    validationError);
                MessageBox.Show(
                    this,
                    validationError,
                    "Check pen-alignment measurements",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetAlignmentImportFailed(
                "Pen-alignment import failed: " +
                exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "Pen-alignment import failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ViewModel_CmykLoadInkProfileRequested(
        object? sender,
        EventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Load CMYK ink transmittance profile",
            Filter =
                "CMYK ink profiles (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        try
        {
            var profile =
                CmykInkProfileService.Load(
                    dialog.FileName);
            if (!_viewModel.Cmyk.TryApplyInkProfile(
                    profile,
                    out var validationError))
            {
                _viewModel.Cmyk.SetInkProfileFailed(
                    validationError);
                MessageBox.Show(
                    this,
                    validationError,
                    "Check ink profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetInkProfileFailed(
                "Ink profile load failed: " +
                exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "Ink profile load failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void ViewModel_CmykGenerateRequested(
        object? sender,
        EventArgs e)
    {
        if (_plannerSettingsProfile is null)
        {
            var message =
                _plannerInitializationError ??
                "The typed planner profile is unavailable.";
            _viewModel.Cmyk.SetFailure(message);
            MessageBox.Show(
                this,
                message,
                "CMYK export unavailable",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        var stem = Path.GetFileNameWithoutExtension(
            _viewModel.Cmyk.ImagePath);
        var dialog = new SaveFileDialog
        {
            Title = "Create four-program CMYK set",
            Filter =
                "G-code set base (*.gcode)|*.gcode|All files (*.*)|*.*",
            FileName = $"{stem}-cmyk.gcode",
            DefaultExt = ".gcode",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }
        if (!_viewModel.Cmyk.TryCreateRequest(
                dialog.FileName,
                out var request,
                out var validationError) ||
            request is null)
        {
            _viewModel.Cmyk.SetFailure(validationError);
            MessageBox.Show(
                this,
                validationError,
                "Check CMYK settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                _cmykLifetime.Token);
        _cmykExportCancellation = cancellation;
        _viewModel.Cmyk.SetGenerating(
            "Preparing tones, screening four inks, planning motion, auditing the set, and publishing four programs plus the manifest.");
        var progress =
            new Progress<CmykWorkspaceExportProgress>(
                update =>
                    _viewModel.Cmyk.SetExportProgress(
                        update));
        try
        {
            var result = await Task.Run(
                () => _cmykExporter.Export(
                    request,
                    _plannerSettingsProfile,
                    cancellation.Token,
                    progress),
                cancellation.Token);
            _viewModel.Cmyk.SetResult(result);
        }
        catch (OperationCanceledException)
        {
            _viewModel.Cmyk.SetCancelled(
                "No CMYK programs were published. Existing output files were left unchanged.");
        }
        catch (Exception exception)
        {
            _viewModel.Cmyk.SetFailure(exception.Message);
            if (IsLoaded)
            {
                MessageBox.Show(
                    this,
                    exception.Message,
                    "CMYK export failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        finally
        {
            if (ReferenceEquals(
                    _cmykExportCancellation,
                    cancellation))
            {
                _cmykExportCancellation = null;
            }
            cancellation.Dispose();
        }
    }

    private void ViewModel_CmykCancelExportRequested(
        object? sender,
        EventArgs e)
    {
        _cmykExportCancellation?.Cancel();
    }

    private void ViewModel_CmykOpenOutputFolderRequested(
        object? sender,
        EventArgs e)
    {
        var manifestPath =
            _viewModel.Cmyk.ManifestPath;
        if (string.IsNullOrWhiteSpace(manifestPath) ||
            !File.Exists(manifestPath))
        {
            return;
        }
        Process.Start(
            new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{manifestPath}\"",
                UseShellExecute = true
            });
    }

    private void ViewModel_CmykPreviewRequested(
        object? sender,
        CmykPreviewRequestedEventArgs e)
    {
        if (!_viewModel.Cmyk.HasImage)
        {
            return;
        }
        if (!e.RegenerateGeometry &&
            _cmykPreviewSnapshot is not null)
        {
            ApplyCmykPreviewScene(resetView: false);
            return;
        }
        if (e.RegenerateGeometry)
        {
            ScheduleCmykPreview();
        }
    }

    private void ViewModel_CmykCancelPreviewRequested(
        object? sender,
        EventArgs e)
    {
        _cmykPreviewCancellation?.Cancel();
    }

    private void ScheduleCmykPreview()
    {
        _cmykPreviewCancellation?.Cancel();
        _cmykPreviewCancellation?.Dispose();
        var cancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                _cmykLifetime.Token);
        _cmykPreviewCancellation = cancellation;
        _ = RefreshCmykPreviewAsync(cancellation);
    }

    private async Task RefreshCmykPreviewAsync(
        CancellationTokenSource cancellation)
    {
        var token = cancellation.Token;
        try
        {
            await Task.Delay(
                TimeSpan.FromMilliseconds(350),
                token);
            if (!_viewModel.Cmyk.TryCreateSettings(
                    out var settings,
                    out var validationError) ||
                settings is null)
            {
                _cmykPreviewSnapshot = null;
                _viewModel.Cmyk.SetPreviewFailure(
                    validationError);
                return;
            }
            _viewModel.Cmyk.SetPreviewGenerating();
            var request = new CmykWorkspacePreviewRequest(
                _viewModel.Cmyk.ImagePath,
                settings,
                BaseProfile: _plannerSettingsProfile);
            var snapshot = await Task.Run(
                () => _cmykPreviewService.Generate(
                    request,
                    token),
                token);
            if (token.IsCancellationRequested ||
                !ReferenceEquals(
                    _cmykPreviewCancellation,
                    cancellation))
            {
                return;
            }
            _cmykPreviewSnapshot = snapshot;
            _viewModel.Cmyk.SetPreviewReady(
                snapshot.Summary);
            if (_viewModel.IsCmykPreviewSurface)
            {
                ApplyCmykPreviewScene(resetView: true);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            if (!token.IsCancellationRequested &&
                ReferenceEquals(
                    _cmykPreviewCancellation,
                    cancellation))
            {
                _cmykPreviewSnapshot = null;
                _viewModel.Cmyk.SetPreviewFailure(
                    exception.Message);
            }
        }
        finally
        {
            if (ReferenceEquals(
                    _cmykPreviewCancellation,
                    cancellation))
            {
                _cmykPreviewCancellation = null;
                cancellation.Dispose();
            }
        }
    }

    private void ApplyCmykPreviewScene(bool resetView)
    {
        if (_cmykPreviewSnapshot is null ||
            !_viewModel.Cmyk.ShowScreenedGpuPreview)
        {
            return;
        }
        var cmyk = _viewModel.Cmyk;
        SetPendingScene(
            _cmykPreviewService.CreateScene(
                _cmykPreviewSnapshot,
                cmyk.ShowCyan,
                cmyk.ShowMagenta,
                cmyk.ShowYellow,
                cmyk.ShowBlack,
                cmyk.InkSimulationEnabled,
                cmyk.ShowPenMotion),
            resetView);
        GlControl.InvalidateVisual();
    }

    private void ViewModel_ResetViewRequested(object? sender, EventArgs e)
    {
        ResetView();
        GlControl.InvalidateVisual();
    }

    private async void ViewModel_SlicePlateRequested(object? sender, EventArgs e)
    {
        if (!_viewModel.HasSource ||
            string.IsNullOrWhiteSpace(_viewModel.SourcePath))
        {
            return;
        }

        if (_plannerBridge is null)
        {
            var message = _plannerInitializationError ??
                          "The authoritative planner bridge is unavailable.";
            _viewModel.SetPlanFailure(message);
            MessageBox.Show(
                this,
                message,
                "Planner unavailable",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }
        if (!_viewModel.TryCreatePlanningProfile(
                out var planningProfile,
                out var profileError) ||
            planningProfile is null)
        {
            _viewModel.SetPlanFailure(profileError);
            MessageBox.Show(
                this,
                profileError,
                "Check production settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var plannedFingerprint = _viewModel.SettingsFingerprint;
        var sourcePath = _viewModel.SourcePath;
        var plannerBridge = _plannerBridge;
        _transientSlice = null;
        _singleArtworkOutputFingerprint = null;
        StopPlayback();
        _playback = null;
        _viewModel.ClearPlayback();
        if (_sourceGpuScene is not null)
        {
            SetPendingScene(_sourceGpuScene, resetView: false);
            GlControl.InvalidateVisual();
        }
        _viewModel.SetPlanning(
            "Slicing authoritative G-code into memory...");
        try
        {
            IProgress<PlanningProgress> progress =
                new Progress<PlanningProgress>(
                    update => _viewModel.SetPlanning(
                        update.Total > 0
                            ? $"{update.Stage} ({update.Completed}/{update.Total})"
                            : update.Stage));
            var plan = await Task.Run(
                () => new TransientGcodePlanner(plannerBridge)
                    .PlanAsync(
                        sourcePath,
                        planningProfile,
                        CancellationToken.None,
                        TimeSpan.FromMinutes(10),
                        progress));
            var commandCounts = CountPenCommands(plan.Program);
            _viewModel.SetTransientSliceResult(
                plan.Result,
                plannedFingerprint,
                commandCounts.M3,
                commandCounts.M5);
            if (_viewModel.HasTransientSlice)
            {
                _transientSlice = plan;
                _singleArtworkOutputFingerprint =
                    plannedFingerprint;
                LoadPlaybackProgram(
                    plan.Program,
                    planningProfile);
            }
        }
        catch (Exception exception)
        {
            _viewModel.SetPlanFailure(exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "Slicing failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void ViewModel_ExportGcodeRequested(object? sender, EventArgs e)
    {
        if (!_viewModel.HasSource || string.IsNullOrWhiteSpace(_viewModel.SourcePath))
        {
            return;
        }

        if (_plannerBridge is null)
        {
            var message = _plannerInitializationError ??
                          "The authoritative Python planner bridge is unavailable.";
            _viewModel.SetPlanFailure(message);
            MessageBox.Show(
                this,
                message,
                "Planner unavailable",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }
        if (!_viewModel.TryCreatePlanningProfile(
                out var planningProfile,
                out var profileError) ||
            planningProfile is null)
        {
            _viewModel.SetPlanFailure(profileError);
            MessageBox.Show(
                this,
                profileError,
                "Check production settings",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var sourceBaseName = Path.GetFileNameWithoutExtension(_viewModel.SourcePath);
        var dialog = new SaveFileDialog
        {
            Title = "Export G-code",
            Filter = "G-code files (*.gcode)|*.gcode|All files (*.*)|*.*",
            FileName = $"{sourceBaseName}.gcode",
            DefaultExt = ".gcode",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var plannedFingerprint = _viewModel.SettingsFingerprint;
        StopPlayback();
        _playback = null;
        _viewModel.ClearPlayback();
        if (_sourceGpuScene is not null)
        {
            SetPendingScene(_sourceGpuScene, resetView: true);
            GlControl.InvalidateVisual();
        }
        _viewModel.SetPlanning("Preparing the capability-routed converter...");
        try
        {
            var result = await _plannerBridge.PlanAsync(
                new PlanningRequest(
                    _viewModel.SourcePath,
                    dialog.FileName,
                    TimeSpan.FromMinutes(10),
                    planningProfile),
                CancellationToken.None,
                new Progress<PlanningProgress>(
                    update => _viewModel.SetPlanning(
                        update.Total > 0
                            ? $"{update.Stage} ({update.Completed}/{update.Total})"
                            : update.Stage)));
            if (!result.Succeeded)
            {
                _viewModel.SetPlanResult(result);
                MessageBox.Show(
                    this,
                    result.StandardError.Length == 0
                        ? $"Planner exited with code {result.ExitCode}."
                        : result.StandardError,
                    "Planning failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            else
            {
                var outputIsCurrent = string.Equals(
                    plannedFingerprint,
                    _viewModel.SettingsFingerprint,
                    StringComparison.Ordinal);
                if (outputIsCurrent)
                {
                    _transientSlice = null;
                }
                _singleArtworkOutputFingerprint = outputIsCurrent
                    ? plannedFingerprint
                    : null;
                var program = TryReadPlanProgram(result);
                if (program is null)
                {
                    _viewModel.SetPlanResult(
                        result,
                        settingsFingerprint: plannedFingerprint);
                }
                else
                {
                    var commandCounts = CountPenCommands(program);
                    _viewModel.SetPlanResult(
                        result,
                        commandCounts.M3,
                        commandCounts.M5,
                        plannedFingerprint);
                    LoadPlaybackProgram(
                        program,
                        _plannerSettingsProfile!);
                }
                if (!outputIsCurrent)
                {
                    _viewModel.DiscardPreparedOutput(
                        "The exported copy uses the settings active when export began. Settings changed during export; Slice plate again before sending.");
                }
            }
        }
        catch (Exception exception)
        {
            _viewModel.SetPlanFailure(exception.Message);
            MessageBox.Show(
                this,
                exception.Message,
                "Planning failed",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void ViewModel_NavigateDeviceRequested(object? sender, EventArgs e)
    {
        await NavigateDeviceAsync();
    }

    private async void ViewModel_CheckSenderRequested(object? sender, EventArgs e)
    {
        await CheckSenderAsync();
    }

    private async Task CheckSenderAsync()
    {
        _viewModel.SetSenderBusy(true, "Authenticating to the Pi sender...");
        try
        {
            var client = GetOrCreateSenderClient();
            var status = await client.GetStatusAsync(_senderLifetime.Token);
            _viewModel.SetSenderConnection(status);
            await RefreshControllerSettingsAsync(client);
            var diagnostics = await client.GetDiagnosticsAsync(
                _senderLifetime.Token);
            _viewModel.SetSenderDiagnosticsStatus(
                FormatDiagnosticsStatus(diagnostics));
            var matchingJob = diagnostics.Jobs.FirstOrDefault(job =>
                string.Equals(
                    job.ProfileId,
                    _viewModel.SenderProfileId,
                    StringComparison.Ordinal));
            if (matchingJob is not null)
            {
                _viewModel.SetSenderJob(matchingJob);
            }
        }
        catch (OperationCanceledException) when (
            _senderLifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderConnectionFailure(FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async void ViewModel_RefreshControllerSettingsRequested(
        object? sender,
        EventArgs e)
    {
        try
        {
            await RefreshControllerSettingsAsync(
                GetOrCreateSenderClient());
        }
        catch (Exception exception)
        {
            _viewModel.ControllerSettings.SetError(
                "Controller settings unavailable: " +
                FormatSenderError(exception));
        }
    }

    private async Task RefreshControllerSettingsAsync(
        ISenderApiClient client)
    {
        _viewModel.ControllerSettings.SetLoading();
        try
        {
            var configuration =
                await client.GetControllerSettingsAsync(
                    _senderLifetime.Token);
            _viewModel.ControllerSettings.SetConfiguration(
                configuration);
        }
        catch (Exception exception)
        {
            _viewModel.ControllerSettings.SetError(
                "Controller settings unavailable: " +
                FormatSenderError(exception));
            return;
        }

        try
        {
            var runtime =
                await client.GetRuntimeControlsAsync(
                    _senderLifetime.Token);
            _viewModel.ControllerSettings.SetRuntime(runtime);
        }
        catch (Exception exception)
        {
            _viewModel.ControllerSettings.SetRuntimeError(
                "Runtime controls unavailable: " +
                FormatSenderError(exception));
        }
    }

    private async void ViewModel_FeedOverrideRequested(
        object? sender,
        FeedOverrideRequestedEventArgs e)
    {
        try
        {
            var runtime = await GetOrCreateSenderClient()
                .SetFeedOverrideAsync(
                    e.Percent,
                    _senderLifetime.Token);
            _viewModel.ControllerSettings.SetRuntime(runtime);
        }
        catch (Exception exception)
        {
            _viewModel.ControllerSettings.SetRuntimeError(
                "Feed override rejected: " +
                FormatSenderError(exception));
        }
    }

    private async void ViewModel_RuntimeJobActionRequested(
        object? sender,
        RuntimeJobActionRequestedEventArgs e)
    {
        if (e.Action == RuntimeJobControlAction.Stop &&
            MessageBox.Show(
                this,
                "Request a controlled software stop of the active job?\n\n" +
                "This is not the physical emergency stop. The sender will " +
                "acknowledge the stop and the job will be marked Stopped, " +
                "not Completed.",
                "Stop current job",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            _viewModel.ControllerSettings.CancelRuntimeUpdate();
            return;
        }

        try
        {
            var client = GetOrCreateSenderClient();
            var runtime = e.Action switch
            {
                RuntimeJobControlAction.Pause =>
                    await client.PauseActiveJobAfterStrokeAsync(
                        _senderLifetime.Token),
                RuntimeJobControlAction.Resume =>
                    await client.ResumeActiveJobAsync(
                        _senderLifetime.Token),
                RuntimeJobControlAction.Stop =>
                    await client.StopActiveJobAsync(
                        _senderLifetime.Token),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(e),
                    e.Action,
                    "Unsupported runtime job control.")
            };
            _viewModel.ControllerSettings.SetRuntime(runtime);
            _viewModel.SetSenderOperationStatus(
                e.Action switch
                {
                    RuntimeJobControlAction.Pause =>
                        "Sender will pause after the next P115-confirmed pen-up.",
                    RuntimeJobControlAction.Resume =>
                        "Sender acknowledged job-scoped resume.",
                    RuntimeJobControlAction.Stop =>
                        "Sender acknowledged controlled stop; the job is not marked complete.",
                    _ => "Sender acknowledged runtime action."
                });
            try
            {
                var status = await client.GetStatusAsync(
                    _senderLifetime.Token);
                _viewModel.SetSenderConnection(status);
            }
            catch
            {
                // The runtime action already succeeded; leave its returned
                // state visible until the next explicit sender check.
            }
        }
        catch (Exception exception)
        {
            _viewModel.ControllerSettings.SetRuntimeError(
                $"{e.Action} rejected: " +
                FormatSenderError(exception));
        }
    }

    private async void ViewModel_RefreshSenderDiagnosticsRequested(
        object? sender,
        EventArgs e)
    {
        _viewModel.SetSenderBusy(true, "Refreshing sender diagnostics...");
        try
        {
            var diagnostics = await GetOrCreateSenderClient()
                .GetDiagnosticsAsync(_senderLifetime.Token);
            _viewModel.SetSenderDiagnosticsStatus(
                FormatDiagnosticsStatus(diagnostics));
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderDiagnosticsStatus(
                "Diagnostics failed: " + FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async void ViewModel_InspectSenderStorageRequested(
        object? sender,
        EventArgs e)
    {
        _viewModel.SetSenderBusy(true, "Inspecting stored sender jobs...");
        try
        {
            var inspection = await GetOrCreateSenderClient()
                .InspectStorageAsync(_senderLifetime.Token);
            var invalid = inspection.Entries.Count(entry =>
                entry.Status != SenderJobIntegrityStatus.Valid);
            _viewModel.SetSenderJobStoreStatus(
                $"{inspection.Entries.Count} jobs inspected | " +
                $"{invalid} invalid | " +
                (inspection.AllValid ? "all identities valid." : "review required."));
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderJobStoreStatus(
                "Job-store inspection failed: " + FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async void ViewModel_DownloadSupportBundleRequested(
        object? sender,
        EventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Converter V2 sender support bundle",
            Filter = "ZIP archives (*.zip)|*.zip|All files (*.*)|*.*",
            FileName = $"converter-v2-support-{DateTime.Now:yyyyMMdd-HHmmss}.zip",
            DefaultExt = ".zip",
            AddExtension = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        _viewModel.SetSenderBusy(true, "Downloading redacted sender support bundle...");
        try
        {
            var bytes = await GetOrCreateSenderClient()
                .DownloadSupportBundleAsync(_senderLifetime.Token);
            await File.WriteAllBytesAsync(
                dialog.FileName,
                bytes,
                _senderLifetime.Token);
            _viewModel.SetSenderDiagnosticsStatus(
                $"Support bundle saved: {dialog.FileName} " +
                $"({bytes.Length:N0} bytes)");
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderDiagnosticsStatus(
                "Support bundle failed: " + FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async void ViewModel_SendToDeviceRequested(
        object? sender,
        DeviceSendRequestedEventArgs e)
    {
        if (!_viewModel.CanSendToDevice)
        {
            return;
        }

        if (_viewModel.IsCmykWorkflow)
        {
            await UploadCmykPackageAsync(
                e.Intent == DeviceSendIntent.UploadAndPrint);
            return;
        }

        if (e.Intent == DeviceSendIntent.UploadAndPrint)
        {
            await UploadAndPrintSingleGcodeAsync();
        }
        else
        {
            await UploadSingleGcodeAsync();
        }
    }

    private async Task UploadSingleGcodeAsync()
    {
        if (!_viewModel.CanUploadGcode)
        {
            return;
        }

        _viewModel.SetSenderBusy(true, "Uploading immutable G-code to the Pi sender...");
        try
        {
            var client = GetOrCreateSenderClient();
            var actions = new SenderWorkflowActions(client);
            var plan = await CreateSingleArtworkUploadPlanAsync();
            var job = await actions.UploadAndValidateAsync(
                _viewModel.CurrentGate,
                plan,
                _senderLifetime.Token);
            _viewModel.SetSenderJob(job);
            _viewModel.SetSenderOperationStatus(
                $"Uploaded and validated {job.Id} at revision {job.Revision}.");

            try
            {
                var ready = await actions.PreflightAsync(
                    _viewModel.CurrentGate,
                    job.Id,
                    _senderLifetime.Token);
                _viewModel.SetSenderJob(ready, preflightPassed: true);
                _viewModel.SetSenderOperationStatus(
                    $"Preflight ready at revision {ready.Revision}. Start Print remains subject to the motion gate.");
            }
            catch (Exception preflightException)
            {
                _viewModel.SetSenderPreflightBlocked(
                    "Uploaded and validated; preflight blocked: " +
                    FormatSenderError(preflightException),
                    SenderBlockingReasons(preflightException));
            }
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderOperationStatus(
                "Upload failed: " + FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async Task UploadCmykPackageAsync(bool printAfterUpload)
    {
        if ((printAfterUpload
                ? !_viewModel.CanUploadAndPrintCmykPackage
                : !_viewModel.CanUploadCmykPackage) ||
            string.IsNullOrWhiteSpace(_viewModel.Cmyk.ManifestPath))
        {
            return;
        }

        _viewModel.SetSenderBusy(
            true,
            printAfterUpload
                ? "Preparing CMYK package, uploading, and requesting Y → C → M → K print..."
                : "Preparing and uploading the CMYK package in Y → C → M → K order...");
        SenderPackageSummary? uploadedPackage = null;
        try
        {
            var plan = await CmykPrintPackageUploadPlan.FromManifestAsync(
                _viewModel.Cmyk.ManifestPath,
                _viewModel.SenderProfileId,
                _senderLifetime.Token,
                _viewModel.RequireCmykPenChange
                    ? SenderPackagePenChangeMode.Manual
                    : SenderPackagePenChangeMode.Automatic);
            var client = GetOrCreateSenderClient();
            var package = await client.UploadPackageAsync(
                plan,
                _senderLifetime.Token);
            uploadedPackage = package;
            _viewModel.SetSenderPackage(package);

            if (printAfterUpload)
            {
                _viewModel.SetSenderOperationStatus(
                    $"Package {package.Name} uploaded; requesting print...");
                package = await client.PrintPackageAsync(
                    package.Id,
                    _senderLifetime.Token);
            }

            var status = await client.GetStatusAsync(_senderLifetime.Token);
            _viewModel.SetSenderConnection(status);
            _viewModel.SetSenderPackage(package);
            _viewModel.SetSenderOperationStatus(
                printAfterUpload
                    ? $"Uploaded and started CMYK package {package.Name} at {package.CurrentChannel} ({package.State})."
                    : $"Queued CMYK package {package.Name}: {string.Join(" → ", package.Order)}.");
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderOperationStatus(
                uploadedPackage is not null && printAfterUpload
                    ? $"CMYK package {uploadedPackage.Name} uploaded, but print did not start: {FormatSenderError(exception)}"
                    : "CMYK package upload failed: " + FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async Task UploadAndPrintSingleGcodeAsync()
    {
        if (!_viewModel.CanUploadAndStart)
        {
            return;
        }

        _viewModel.SetSenderBusy(true, "Uploading and starting through the Pi sender...");
        try
        {
            var client = GetOrCreateSenderClient();
            var actions = new SenderWorkflowActions(client);
            var plan = await CreateSingleArtworkUploadPlanAsync();
            var job = await actions.UploadAndStartAsync(
                _viewModel.CurrentGate,
                plan,
                _senderLifetime.Token);
            _viewModel.SetSenderJob(job, preflightPassed: true);
            _viewModel.SetSenderOperationStatus(
                $"Sender accepted {job.Id}; revision {job.Revision} is {job.State}.");
            await RefreshControllerSettingsAsync(client);
        }
        catch (Exception exception)
        {
            var blockedReasons = SenderBlockingReasons(exception);
            if (blockedReasons.Count > 0)
            {
                _viewModel.ObservePreflightBlockedReasons(
                    blockedReasons);
            }
            var detail = FormatSenderError(exception);
            _viewModel.SetSenderOperationStatus(
                "Upload and start failed: " + detail);
            MessageBox.Show(
                this,
                "Print was not started." +
                Environment.NewLine +
                Environment.NewLine +
                detail +
                Environment.NewLine +
                Environment.NewLine +
                "The Print order checklist above shows the next required step. The controller was not started.",
                "Send and print blocked",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async Task<SenderJobUploadPlan> CreateSingleArtworkUploadPlanAsync()
    {
        if (_viewModel.HasTransientSlice &&
            _transientSlice is not null)
        {
            return SenderJobUploadPlan.FromGCode(
                _transientSlice.Name,
                _transientSlice.GCode,
                _viewModel.SenderProfileId,
                estimatedDurationSeconds:
                    _viewModel.EstimatedDurationSeconds);
        }

        if (!string.IsNullOrWhiteSpace(_viewModel.GcodePath))
        {
            return await SenderJobUploadPlan.FromFileAsync(
                _viewModel.GcodePath,
                _viewModel.SenderProfileId,
                estimatedDurationSeconds:
                    _viewModel.EstimatedDurationSeconds,
                cancellationToken: _senderLifetime.Token);
        }

        throw new InvalidOperationException(
            "No current G-code is ready. Use Slice plate before sending.");
    }

    private async void ViewModel_StartPrintRequested(object? sender, EventArgs e)
    {
        await StartPrintAsync();
    }

    private async void ViewModel_StartJobRequested(object? sender, EventArgs e)
    {
        try
        {
            await StartPrintAsync();
        }
        finally
        {
            _viewModel.ControllerSettings.CancelRuntimeUpdate();
        }
    }

    private async Task StartPrintAsync()
    {
        if (!_viewModel.CanStartPrintAction ||
            string.IsNullOrWhiteSpace(_viewModel.SenderJobId))
        {
            return;
        }

        _viewModel.SetSenderBusy(true, "Requesting sender preflight and start...");
        try
        {
            var client = GetOrCreateSenderClient();
            var actions = new SenderWorkflowActions(client);
            var job = await actions.StartAsync(
                _viewModel.CurrentGate,
                _viewModel.SenderJobId,
                _senderLifetime.Token);
            _viewModel.SetSenderJob(job, preflightPassed: true);
            _viewModel.SetSenderOperationStatus(
                $"Sender accepted {job.Id}; revision {job.Revision} is {job.State}.");
            await RefreshControllerSettingsAsync(client);
        }
        catch (Exception exception)
        {
            var blockedReasons = SenderBlockingReasons(exception);
            if (blockedReasons.Count > 0)
            {
                _viewModel.ObservePreflightBlockedReasons(
                    blockedReasons);
            }
            _viewModel.SetSenderOperationStatus(
                "Start Print failed: " + FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async void ViewModel_OperatorPackageActionRequested(
        object? sender,
        EventArgs e)
    {
        if (!_viewModel.CanPrintOperatorPackage ||
            string.IsNullOrWhiteSpace(_viewModel.OperatorPackageId))
        {
            return;
        }

        var confirmed = MessageBox.Show(
            this,
            _viewModel.OperatorPackageReason +
            "\n\nConfirm the paper, bed, toolhead and physical E-stop.",
            _viewModel.OperatorPackageActionLabel,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes;
        if (!confirmed)
        {
            return;
        }

        var packageId = _viewModel.OperatorPackageId;
        _viewModel.SetSenderBusy(
            true,
            "Requesting CMYK package print...");
        try
        {
            var client = GetOrCreateSenderClient();
            var package = await client.PrintPackageAsync(
                packageId,
                _senderLifetime.Token);
            _viewModel.SetSenderPackage(package);
            _viewModel.SetSenderOperationStatus(
                $"Sender accepted package {package.Name}: {package.State}.");
            await RefreshControllerSettingsAsync(client);
        }
        catch (Exception exception)
        {
            _viewModel.SetSenderOperationStatus(
                "Package print failed: " +
                FormatSenderError(exception));
        }
        finally
        {
            _viewModel.SetSenderBusy(false);
        }
    }

    private async void ViewModel_CommissioningRequested(
        object? sender,
        ControllerCommissioningRequestedEventArgs e)
    {
        if (!_viewModel.IsCommissioningActionRunning(e.Action))
        {
            return;
        }

        var (title, running) = e.Action switch
        {
            ControllerCommissioningAction.HomeAndRegister =>
                (
                    "Home & Register",
                    "Running G65 P113 HOME + REGISTER..."
                ),
            ControllerCommissioningAction.PenUpAndPark =>
                (
                    "Pen Up & Park",
                    "Running G65 P116 PEN UP + PARK..."
                ),
            _ => throw new ArgumentOutOfRangeException(
                nameof(e),
                e.Action,
                "Unknown controller commissioning action.")
        };

        _viewModel.SetSenderBusy(true, running);
        _viewModel.SetCommissioningStatus(running);
        try
        {
            var client = GetOrCreateSenderClient();
            var result = e.Action switch
            {
                ControllerCommissioningAction.HomeAndRegister =>
                    await client.HomeAndRegisterAsync(_senderLifetime.Token),
                ControllerCommissioningAction.PenUpAndPark =>
                    await client.PenUpAndParkAsync(_senderLifetime.Token),
                _ => throw new ArgumentOutOfRangeException(nameof(e))
            };
            var status = await client.GetStatusAsync(_senderLifetime.Token);
            _viewModel.SetSenderConnection(status);
            if (e.Action == ControllerCommissioningAction.HomeAndRegister)
            {
                _viewModel.MarkHomeAndRegistrationEvidence(
                    DateTimeOffset.UtcNow);
            }
            else
            {
                _viewModel.MarkPenClearEvidence(
                    DateTimeOffset.UtcNow);
            }
            var message =
                $"{title} completed: {result.Command} returned {result.ControllerState}. Safety evidence is fresh.";
            _viewModel.SetCommissioningStatus(message);
            _viewModel.SetSenderOperationStatus(message);
            await RefreshControllerSettingsAsync(client);
        }
        catch (Exception exception)
        {
            var message =
                $"{title} failed: {FormatSenderError(exception)}";
            _viewModel.SetCommissioningStatus(message);
            _viewModel.SetSenderOperationStatus(message);
        }
        finally
        {
            _viewModel.CompleteCommissioningAction(e.Action);
            _viewModel.SetSenderBusy(false);
        }
    }

    private void DeviceBrowser_StatusChanged(object? sender, Views.DeviceBrowserStatus status)
    {
        _viewModel.SetDeviceStatus(status.Message);
    }

    private async void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is
            nameof(MainViewModel.ShowPreviewDrawing) or
            nameof(MainViewModel.ShowPreviewPath))
        {
            if (_playback is not null &&
                _viewModel.SelectedStage == WorkflowStage.Preview)
            {
                UpdatePlaybackVisual(resetView: false);
            }
            return;
        }
        if (e.PropertyName !=
                nameof(MainViewModel.SelectedStage) &&
            e.PropertyName !=
                nameof(MainViewModel.IsCmykPreviewSurface))
        {
            return;
        }
        if (_viewModel.SelectedStage == WorkflowStage.Device)
        {
            await NavigateDeviceAsync();
            return;
        }
        if (_viewModel.IsCmykPreviewSurface)
        {
            ApplyCmykPreviewScene(resetView: false);
            return;
        }
        if (_playback is not null &&
            _viewModel.SelectedStage == WorkflowStage.Preview)
        {
            UpdatePlaybackVisual(resetView: false);
        }
        else if (_sourceGpuScene is not null)
        {
            SetPendingScene(
                _sourceGpuScene,
                resetView: false);
            GlControl.InvalidateVisual();
        }
    }

    private async Task NavigateDeviceAsync()
    {
        _viewModel.SetDeviceStatus("Initializing the embedded device HMI...");
        await DeviceBrowser.NavigateAsync(
            BuildDeviceMonitorUrl(_viewModel.DeviceUrl));
    }

    private static string BuildDeviceMonitorUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp &&
             uri.Scheme != Uri.UriSchemeHttps))
        {
            return url;
        }

        var parameters = uri.Query
            .TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(parameter => !parameter.StartsWith(
                "embed=",
                StringComparison.OrdinalIgnoreCase))
            .Append("embed=monitor");
        return new UriBuilder(uri)
        {
            Query = string.Join("&", parameters)
        }.Uri.AbsoluteUri;
    }

    private ISenderApiClient GetOrCreateSenderClient()
    {
        var token = Environment.GetEnvironmentVariable(
            SenderApiClientOptions.TokenEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException(
                $"{SenderApiClientOptions.TokenEnvironmentVariable} is not configured for the Windows user.");
        }

        if (_senderClient is not null &&
            string.Equals(
                _senderClientUrl,
                _viewModel.SenderUrl,
                StringComparison.Ordinal))
        {
            return _senderClient;
        }

        _senderClient?.Dispose();
        var options = new SenderApiClientOptions(
            _viewModel.SenderUrl,
            token,
            SenderApiClientOptions.DefaultOwnerId);
        _senderClient = new HttpSenderApiClient(options);
        _senderClientUrl = _viewModel.SenderUrl;
        return _senderClient;
    }

    private static string FormatSenderError(Exception exception)
    {
        return exception switch
        {
            SenderApiException api when api.Reasons.Count > 0 =>
                $"{api.Message}{Environment.NewLine}{string.Join(Environment.NewLine, api.Reasons)}",
            SenderActionBlockedException blocked =>
                blocked.Message,
            _ => exception.Message
        };
    }

    private static IReadOnlyCollection<string> SenderBlockingReasons(
        Exception exception)
    {
        return exception switch
        {
            SenderApiException api when api.Reasons.Count > 0 =>
                api.Reasons,
            SenderActionBlockedException blocked =>
                blocked.Reasons,
            _ => Array.Empty<string>()
        };
    }

    private static string FormatDiagnosticsStatus(
        SenderDiagnosticsSnapshot diagnostics)
    {
        var available = diagnostics.Storage.FilesystemAvailableBytes is null
            ? "unknown"
            : $"{diagnostics.Storage.FilesystemAvailableBytes:N0} bytes";
        return
            $"Build {diagnostics.Runtime.BuildId} | " +
            $"{diagnostics.Storage.JobCount} jobs | " +
            $"{diagnostics.Storage.StoredBytes:N0} stored bytes | " +
            $"{diagnostics.Storage.QuarantineEntryCount} quarantined | " +
            $"{available} free | " +
            $"probe {diagnostics.ControllerProbe.ConnectionState}";
    }

    private MotionProgram? TryReadPlanProgram(PlanningResult result)
    {
        if (_plannerSettingsProfile is null)
        {
            _viewModel.SetPlaybackFailure(
                "No typed settings profile is available for G-code readback.");
            return null;
        }
        try
        {
            return GCodeMotionReader.ReadFile(
                result.OutputPath,
                _plannerSettingsProfile);
        }
        catch (Exception exception)
        {
            _playback = null;
            StopPlayback();
            _viewModel.SetPlaybackFailure(
                $"G-code readback failed: {exception.Message}");
            if (_sourceGpuScene is not null)
            {
                SetPendingScene(_sourceGpuScene, resetView: true);
                GlControl.InvalidateVisual();
            }
            return null;
        }
    }

    private static (int M3, int M5) CountPenCommands(
        MotionProgram program)
    {
        var m3 = 0;
        var m5 = 0;
        foreach (var motion in program.Events)
        {
            if (motion.Kind == MotionEventKind.PenDown)
            {
                m3++;
            }
            else if (motion.Kind == MotionEventKind.PenUp)
            {
                m5++;
            }
        }
        return (m3, m5);
    }

    private void LoadPlaybackProgram(
        MotionProgram program,
        PlannerSettingsProfile profile)
    {
        _playback = new MotionPlayback(
            program,
            profile.Settings.Preview.PlaybackSpeedMmPerSecond);
        _viewModel.SetPlaybackProgram(
            program,
            _playback.SpeedMillimetersPerSecond,
            profile.Settings);
        UpdatePlaybackViewModel(isPlaying: false);
        UpdatePlaybackVisual(resetView: true);
    }

    private void ViewModel_TogglePlaybackRequested(object? sender, EventArgs e)
    {
        if (_playback is null)
        {
            return;
        }
        if (_viewModel.IsPlaybackPlaying)
        {
            StopPlayback();
            UpdatePlaybackViewModel(isPlaying: false);
            return;
        }
        if (_playback.IsComplete)
        {
            _playback.Reset();
            UpdatePlaybackVisual(resetView: false);
        }
        EnsurePlaybackTimer();
        _lastPlaybackTick = DateTimeOffset.UtcNow;
        _playbackTimer!.Start();
        UpdatePlaybackViewModel(isPlaying: true);
    }

    private void ViewModel_RestartPlaybackRequested(object? sender, EventArgs e)
    {
        if (_playback is null)
        {
            return;
        }
        _playbackTimer?.Stop();
        _playback.Reset();
        UpdatePlaybackViewModel(isPlaying: false);
        UpdatePlaybackVisual(resetView: true);
    }

    private void EnsurePlaybackTimer()
    {
        if (_playbackTimer is not null)
        {
            return;
        }
        _playbackTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(33)
        };
        _playbackTimer.Tick += PlaybackTimer_Tick;
    }

    private void PlaybackTimer_Tick(object? sender, EventArgs e)
    {
        if (_playback is null)
        {
            StopPlayback();
            return;
        }
        var now = DateTimeOffset.UtcNow;
        var elapsed = now - _lastPlaybackTick;
        _lastPlaybackTick = now;
        var continuing = _playback.Advance(elapsed);
        UpdatePlaybackVisual(resetView: false);
        UpdatePlaybackViewModel(isPlaying: continuing);
        if (!continuing)
        {
            StopPlayback();
        }
    }

    private void StopPlayback()
    {
        _playbackTimer?.Stop();
    }

    private void UpdatePlaybackVisual(bool resetView)
    {
        if (_playback is null)
        {
            return;
        }
        SetPendingScene(
            _playback.BuildScene(
                showDrawing: _viewModel.ShowPreviewDrawing,
                showDrawingPath: _viewModel.ShowPreviewPath),
            resetView);
        if (resetView)
        {
            ResetView();
        }
        GlControl.InvalidateVisual();
    }

    private void UpdatePlaybackViewModel(bool isPlaying)
    {
        if (_playback is null)
        {
            return;
        }
        _viewModel.UpdatePlayback(
            isPlaying,
            _playback.IsComplete,
            _playback.Progress,
            _playback.CurrentPosition,
            _playback.CurrentCommand);
    }

    private void SetPendingScene(GpuScene scene, bool resetView)
    {
        _pendingScene = scene;
        _resetPendingSceneView = resetView;
    }

    private void ResetView()
    {
        var scene = _pendingScene ?? _activeScene;
        if (scene is null || GlControl.ActualWidth <= 0.0 || GlControl.ActualHeight <= 0.0)
        {
            _viewportInitialized = false;
            return;
        }

        var viewBounds = scene.ViewBounds;
        var radius =
            Math.Max(viewBounds.Width, viewBounds.Height) / 2.0;
        _viewport.Reset(new ViewportExtent(
            viewBounds.Center.X,
            viewBounds.Center.Y,
            radius,
            GlControl.ActualWidth,
            GlControl.ActualHeight));
        _viewportInitialized = true;
        UpdateViewportStatus();
    }

    private void UpdateViewportStatus()
    {
        _viewModel.SetViewport(_viewport.Pan.X, _viewport.Pan.Y, _viewport.Scale);
    }

    private Vector2d ToBottomOrigin(Point point)
    {
        return new Vector2d(point.X, GlControl.ActualHeight - point.Y);
    }

    private static IPlannerBackend CreatePlannerBridge(
        out PlannerSettingsProfile settingsProfile,
        out NativePlannerBackend nativePlannerBackend)
    {
        var repositoryRoot = FindRepositoryRoot();
        var pythonExecutable =
            Environment.GetEnvironmentVariable("CONVERTER_PYTHON") ??
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "Python",
                "Python313",
                "python.exe");
        var softwareRoot = Path.Combine(repositoryRoot, "software");
        settingsProfile = PlannerSettingsProfiles.CreateProductionDefault(
            Path.Combine(
                repositoryRoot,
                PlannerSettingsProfiles.DefaultCompensationProfile));

        nativePlannerBackend = new NativePlannerBackend();
        return new HybridPlannerBackend(
            nativePlannerBackend,
            new PythonPlannerBridge(
                pythonExecutable,
                Path.Combine(softwareRoot, "svg_to_gcode.pyw"),
                softwareRoot));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "software", "svg_to_gcode.pyw")) &&
                File.Exists(Path.Combine(directory.FullName, "v2", "ConverterV2.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate the Converter V2 repository root from the host executable.");
    }

    private void WriteRenderEvidence(TimeSpan elapsed)
    {
        if (_startupOptions.RenderEvidencePath is null ||
            _renderer is null ||
            _activeScene is null)
        {
            return;
        }

        var probe = _renderer.CaptureOffscreenRenderProbe();
        var passed =
            probe.FramebufferComplete &&
            probe.Blue >= 128 &&
            probe.Alpha >= 128 &&
            probe.Error == "NoError" &&
            _renderer.PathCount >= 3 &&
            _renderer.VertexCount >= 50;

        var evidence = new
        {
            success = passed,
            capturedUtc = DateTimeOffset.UtcNow,
            runtimeVersion = Environment.Version.ToString(),
            processArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
            osDescription = RuntimeInformation.OSDescription,
            wpfStarted = true,
            fixture = Path.GetFileName(_startupOptions.FixturePath),
            sourceName = _activeScene.SourceName,
            geometryBounds = new
            {
                _activeScene.Bounds.MinX,
                _activeScene.Bounds.MinY,
                _activeScene.Bounds.MaxX,
                _activeScene.Bounds.MaxY
            },
            shaderProgramsCompiled = true,
            gpu = new
            {
                _renderer.GpuInfo.Vendor,
                _renderer.GpuInfo.Renderer,
                _renderer.GpuInfo.Version,
                _renderer.GpuInfo.ShadingLanguageVersion
            },
            renderedFrames = _renderedFrames,
            accumulatedTemporalSamples =
                _renderer.AccumulatedTemporalSamples,
            temporalSampleCount =
                OpenGlSceneRenderer.TemporalSampleCount,
            elapsedMilliseconds = elapsed.TotalMilliseconds,
            pathCount = _renderer.PathCount,
            vertexCount = _renderer.VertexCount,
            framebufferWidth = GlControl.FrameBufferWidth,
            framebufferHeight = GlControl.FrameBufferHeight,
            offscreenRenderProbe = probe,
            panZoomTechnique = "projection matrix uniform; geometry uploaded once"
        };

        WriteEvidenceFile(_startupOptions.RenderEvidencePath, evidence);
        _renderEvidenceWritten = true;
        _renderProbeTimer?.Stop();
        Dispatcher.BeginInvoke(() => Application.Current.Shutdown(passed ? 0 : 2));
    }

    private void CompleteRenderFailure(Exception exception)
    {
        if (_renderEvidenceWritten)
        {
            return;
        }

        _renderEvidenceWritten = true;
        _renderProbeTimer?.Stop();
        if (_startupOptions.RenderEvidencePath is not null)
        {
            WriteEvidenceFile(
                _startupOptions.RenderEvidencePath,
                new
                {
                    success = false,
                    capturedUtc = DateTimeOffset.UtcNow,
                    runtimeVersion = Environment.Version.ToString(),
                    processArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
                    osDescription = RuntimeInformation.OSDescription,
                    exception = exception.ToString()
                });
            Dispatcher.BeginInvoke(() => Application.Current.Shutdown(1));
            return;
        }

        MessageBox.Show(
            this,
            exception.Message,
            "Converter V2 OpenGL failure",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private static void WriteEvidenceFile(string path, object evidence)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(
            path,
            JsonSerializer.Serialize(
                evidence,
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                }));
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _playbackTimer?.Stop();
        _machineEvidenceTimer?.Stop();
        _senderEvidenceTimer?.Stop();
        _renderProbeTimer?.Stop();
        _senderLifetime.Cancel();
        _senderLifetime.Dispose();
        _cmykExportCancellation?.Cancel();
        _cmykLifetime.Cancel();
        _cmykPreviewCancellation?.Cancel();
        _cmykPreviewCancellation?.Dispose();
        _cmykPreviewCancellation = null;
        _motionPreviewCancellation?.Cancel();
        _motionPreviewCancellation?.Dispose();
        _motionPreviewCancellation = null;
        _cmykLifetime.Dispose();
        _senderClient?.Dispose();
        _renderer?.Dispose();
        DeviceBrowser.Dispose();
        GlControl.Dispose();
    }

    private void StartRenderProbeTimer()
    {
        _renderProbeTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(40)
        };
        _renderProbeTimer.Tick += (_, _) => GlControl.InvalidateVisual();
        _renderProbeTimer.Start();
    }

    private void StartMachineEvidenceTimer()
    {
        _machineEvidenceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _machineEvidenceTimer.Tick +=
            (_, _) => _viewModel.RefreshSafetyEvidence(
                DateTimeOffset.UtcNow);
        _machineEvidenceTimer.Start();
    }

    private void StartSenderEvidenceMonitor()
    {
        _senderEvidenceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };
        _senderEvidenceTimer.Tick +=
            SenderEvidenceTimer_Tick;
        _senderEvidenceTimer.Start();
    }

    private async void SenderEvidenceTimer_Tick(
        object? sender,
        EventArgs e)
    {
        if (_senderEvidencePollInFlight ||
            _viewModel.IsSenderBusy ||
            !_viewModel.HasAuthenticatedSender ||
            _senderClient is null)
        {
            return;
        }
        _senderEvidencePollInFlight = true;
        try
        {
            var snapshot = await _senderClient.GetMonitorAsync(
                _senderLifetime.Token);
            _viewModel.ApplySenderMonitor(snapshot);
            _viewModel.ApplyRemoteCommissioningOperation(
                snapshot.ControllerProbe?.ActiveOperation);
            _viewModel.ApplyRemoteCommissioningEvidence(
                snapshot.ControllerProbe?.CommissioningEvidence);
        }
        catch (OperationCanceledException) when (
            _senderLifetime.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            // Runtime controls use explicit Check sender for connection
            // failures; this read-only evidence poll stays quiet.
        }
        finally
        {
            _senderEvidencePollInFlight = false;
        }
    }
}
