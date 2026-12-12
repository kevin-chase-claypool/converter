using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ConverterV2.Domain.Scene;
using ConverterV2.Host.ViewModels;
using ConverterV2.Preview.Camera;
using ConverterV2.Preview.Rendering;
using ConverterV2.Svg;
using Microsoft.Win32;
using OpenTK.Mathematics;
using OpenTK.Wpf;

namespace ConverterV2.Host;

public partial class MainWindow : Window
{
    private readonly StartupOptions _startupOptions;
    private readonly MainViewModel _viewModel = new();
    private readonly Viewport2D _viewport = new();

    private OpenGlSceneRenderer? _renderer;
    private GpuScene? _pendingScene;
    private GpuScene? _activeScene;
    private DispatcherTimer? _renderProbeTimer;
    private Point _lastMousePosition;
    private bool _isDragging;
    private bool _viewportInitialized;
    private int _renderedFrames;
    private bool _renderEvidenceWritten;

    public MainWindow(StartupOptions startupOptions)
    {
        _startupOptions = startupOptions;
        InitializeComponent();
        DataContext = _viewModel;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
        _viewModel.OpenSvgRequested += ViewModel_OpenSvgRequested;
        _viewModel.ResetViewRequested += ViewModel_ResetViewRequested;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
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
        }
        catch (Exception exception)
        {
            CompleteRenderFailure(exception);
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
                _renderer?.Dispose();
                _renderer = new OpenGlSceneRenderer(_pendingScene);
                _activeScene = _pendingScene;
                _pendingScene = null;
                _viewportInitialized = false;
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
            if (_startupOptions.IsRenderSelfTest && _renderedFrames >= 8)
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
        var scene = SvgSceneReader.ReadFile(path);
        var gpuScene = GpuSceneBuilder.Build(scene, curveTolerance: 0.10);

        _pendingScene = gpuScene;
        _viewModel.SetScene(scene, gpuScene.Paths.Count, gpuScene.VertexCount);
        ResetView();
        GlControl.InvalidateVisual();
    }

    private void GlControl_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _lastMousePosition = e.GetPosition(GlControl);
        _isDragging = GlControl.CaptureMouse();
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
        _viewport.PanByPixels(ToBottomOrigin(position) - ToBottomOrigin(_lastMousePosition));
        _lastMousePosition = position;
        UpdateViewportStatus();
        GlControl.InvalidateVisual();
        e.Handled = true;
    }

    private void GlControl_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _isDragging = false;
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

    private void ViewModel_ResetViewRequested(object? sender, EventArgs e)
    {
        ResetView();
        GlControl.InvalidateVisual();
    }

    private void ResetView()
    {
        var scene = _pendingScene ?? _activeScene;
        if (scene is null || GlControl.ActualWidth <= 0.0 || GlControl.ActualHeight <= 0.0)
        {
            _viewportInitialized = false;
            return;
        }

        var radius = Math.Max(scene.Bounds.Width, scene.Bounds.Height) / 2.0;
        _viewport.Reset(new ViewportExtent(
            scene.Bounds.Center.X,
            scene.Bounds.Center.Y,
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
        _renderProbeTimer?.Stop();
        _renderer?.Dispose();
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
}
