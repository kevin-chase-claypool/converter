using ConverterV2.Preview.Camera;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace ConverterV2.Preview.Rendering;

public sealed record GpuInfo(
    string Vendor,
    string Renderer,
    string Version,
    string ShadingLanguageVersion);

public sealed record RenderProbeResult(
    bool FramebufferComplete,
    int Red,
    int Green,
    int Blue,
    int Alpha,
    string Error);

public sealed class OpenGlSceneRenderer : IDisposable
{
    private const int VertexStride = 6 * sizeof(float);
    public const int TemporalSampleGridSize = 8;
    public const int TemporalSampleCount =
        TemporalSampleGridSize *
        TemporalSampleGridSize;

    private GpuScene _scene;
    private readonly List<DrawRange> _drawRanges = [];
    private readonly int _program;
    private readonly int _vertexArray;
    private readonly int _vertexBuffer;
    private readonly int _projectionLocation;
    private readonly int _diagnosticProgram;
    private readonly int _diagnosticVertexArray;
    private readonly int _diagnosticVertexBuffer;
    private readonly int _presentProgram;
    private readonly int _presentVertexArray;
    private readonly int _presentVertexBuffer;
    private readonly int _presentSceneLocation;
    private readonly int _presentWeightLocation;
    private int _sampleFramebuffer;
    private int _sampleTexture;
    private int _accumulationFramebuffer;
    private int _accumulationTexture;
    private int _targetWidth;
    private int _targetHeight;
    private int _accumulatedSamples;
    private Matrix4 _lastProjection;
    private bool _hasProjection;
    private bool _disposed;

    public OpenGlSceneRenderer(GpuScene scene)
    {
        _scene = scene;
        GpuInfo = new GpuInfo(
            GL.GetString(StringName.Vendor) ?? "unknown",
            GL.GetString(StringName.Renderer) ?? "unknown",
            GL.GetString(StringName.Version) ?? "unknown",
            GL.GetString(StringName.ShadingLanguageVersion) ?? "unknown");

        _program = CreateProgram(LineVertexShader, LineFragmentShader);
        _projectionLocation = GL.GetUniformLocation(_program, "uProjection");
        _vertexArray = GL.GenVertexArray();
        _vertexBuffer = GL.GenBuffer();
        UploadPaths();

        _diagnosticProgram = CreateProgram(DiagnosticVertexShader, DiagnosticFragmentShader);
        _diagnosticVertexArray = GL.GenVertexArray();
        _diagnosticVertexBuffer = GL.GenBuffer();
        UploadDiagnosticTriangle();

        _presentProgram = CreateProgram(
            PresentVertexShader,
            PresentFragmentShader);
        _presentSceneLocation = GL.GetUniformLocation(
            _presentProgram,
            "uScene");
        _presentWeightLocation = GL.GetUniformLocation(
            _presentProgram,
            "uWeight");
        _presentVertexArray = GL.GenVertexArray();
        _presentVertexBuffer = GL.GenBuffer();
        UploadPresentQuad();

        var error = GL.GetError();
        if (error != ErrorCode.NoError)
        {
            throw new InvalidOperationException($"OpenGL initialization failed: {error}.");
        }
    }

    public GpuInfo GpuInfo { get; }

    public int VertexCount => _scene.VertexCount;

    public int PathCount => _scene.Paths.Count;

    public int AccumulatedTemporalSamples => _accumulatedSamples;

    public void ReplaceScene(GpuScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _scene = scene;
        _drawRanges.Clear();
        UploadPaths();
        ResetTemporalAccumulation();
    }

    public void Render(
        Viewport2D viewport,
        int framebufferWidth,
        int framebufferHeight,
        int logicalWidth,
        int logicalHeight)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        framebufferWidth = Math.Max(framebufferWidth, 1);
        framebufferHeight = Math.Max(framebufferHeight, 1);
        var projection = viewport.CreateProjection(
            logicalWidth,
            logicalHeight);
        var previousDrawFramebuffer =
            GL.GetInteger(GetPName.DrawFramebufferBinding);
        var previousReadFramebuffer =
            GL.GetInteger(GetPName.ReadFramebufferBinding);
        if (EnsureTemporalTargets(
                framebufferWidth,
                framebufferHeight))
        {
            if (!_hasProjection ||
                !projection.Equals(_lastProjection))
            {
                ResetTemporalAccumulation();
                _lastProjection = projection;
                _hasProjection = true;
            }
            if (_accumulatedSamples < TemporalSampleCount)
            {
                var sampleIndex = _accumulatedSamples;
                var gridX = sampleIndex % TemporalSampleGridSize;
                var gridY = sampleIndex / TemporalSampleGridSize;
                var rowOffset =
                    (gridY & 1) == 0
                        ? 0.0f
                        : 0.5f;
                var gridCellX =
                    (gridX + 0.5f + rowOffset) %
                    TemporalSampleGridSize;
                var jitterX =
                    (((gridCellX /
                       TemporalSampleGridSize) -
                      0.5f) *
                     (2.0f / framebufferWidth));
                var jitterY =
                    ((((gridY + 0.5f) / TemporalSampleGridSize) -
                      0.5f) *
                     (2.0f / framebufferHeight));
                var jitteredProjection =
                    Matrix4.CreateTranslation(
                        jitterX,
                        jitterY,
                        0.0f) *
                    projection;
                GL.BindFramebuffer(
                    FramebufferTarget.DrawFramebuffer,
                    _sampleFramebuffer);
                GL.BindFramebuffer(
                    FramebufferTarget.ReadFramebuffer,
                    _sampleFramebuffer);
                RenderScene(
                    jitteredProjection,
                    framebufferWidth,
                    framebufferHeight);

                GL.BindFramebuffer(
                    FramebufferTarget.DrawFramebuffer,
                    _accumulationFramebuffer);
                GL.BindFramebuffer(
                    FramebufferTarget.ReadFramebuffer,
                    _accumulationFramebuffer);
                GL.Viewport(
                    0,
                    0,
                    framebufferWidth,
                    framebufferHeight);
                if (sampleIndex == 0)
                {
                    GL.ClearColor(0.0f, 0.0f, 0.0f, 0.0f);
                    GL.Clear(ClearBufferMask.ColorBufferBit);
                }
                PresentTexture(
                    _sampleTexture,
                    1.0f / TemporalSampleCount,
                    additive: true);
                _accumulatedSamples++;
            }
            GL.BindFramebuffer(
                FramebufferTarget.DrawFramebuffer,
                previousDrawFramebuffer);
            GL.BindFramebuffer(
                FramebufferTarget.ReadFramebuffer,
                previousReadFramebuffer);
            var accumulationComplete =
                _accumulatedSamples >= TemporalSampleCount;
            PresentTexture(
                accumulationComplete
                    ? _accumulationTexture
                    : _sampleTexture,
                1.0f,
                additive: false);
            GL.Viewport(
                0,
                0,
                framebufferWidth,
                framebufferHeight);
            GL.GetError();
            return;
        }

        GL.BindFramebuffer(
            FramebufferTarget.DrawFramebuffer,
            previousDrawFramebuffer);
        GL.BindFramebuffer(
            FramebufferTarget.ReadFramebuffer,
            previousReadFramebuffer);
        GL.Viewport(
            0,
            0,
            framebufferWidth,
            framebufferHeight);
        RenderScene(
            projection,
            framebufferWidth,
            framebufferHeight);
        GL.GetError();
    }

    private void RenderScene(
        Matrix4 projection,
        int framebufferWidth,
        int framebufferHeight)
    {
        GL.Viewport(
            0,
            0,
            framebufferWidth,
            framebufferHeight);
        var background = _scene.BackgroundColor;
        GL.ClearColor(
            background.X,
            background.Y,
            background.Z,
            1.0f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        GL.Enable(EnableCap.Blend);
        GL.UseProgram(_program);
        GL.UniformMatrix4(_projectionLocation, false, ref projection);
        GL.BindVertexArray(_vertexArray);

        var activeBlend = GpuBlendMode.Alpha;
        GL.BlendFunc(
            BlendingFactor.SrcAlpha,
            BlendingFactor.OneMinusSrcAlpha);
        foreach (var range in _drawRanges)
        {
            if (range.BlendMode != activeBlend)
            {
                activeBlend = range.BlendMode;
                if (activeBlend == GpuBlendMode.Multiply)
                {
                    GL.BlendFunc(
                        BlendingFactor.DstColor,
                        BlendingFactor.Zero);
                }
                else
                {
                    GL.BlendFunc(
                        BlendingFactor.SrcAlpha,
                        BlendingFactor.OneMinusSrcAlpha);
                }
            }
            GL.DrawArrays(
                range.Primitive,
                range.First,
                range.Count);
        }
        GL.BlendFunc(
            BlendingFactor.SrcAlpha,
            BlendingFactor.OneMinusSrcAlpha);

        GL.BindVertexArray(0);
        GL.UseProgram(0);
    }

    public RenderProbeResult CaptureOffscreenRenderProbe()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var previousDrawFramebuffer = GL.GetInteger(GetPName.DrawFramebufferBinding);
        var previousReadFramebuffer = GL.GetInteger(GetPName.ReadFramebufferBinding);
        var previousViewport = new int[4];
        GL.GetInteger(GetPName.Viewport, previousViewport);

        var framebuffer = GL.GenFramebuffer();
        var texture = GL.GenTexture();
        var complete = false;
        var error = ErrorCode.NoError;
        var pixel = new byte[4];

        try
        {
            GL.BindTexture(TextureTarget.Texture2D, texture);
            GL.TexImage2D(
                TextureTarget.Texture2D,
                0,
                PixelInternalFormat.Rgba8,
                64,
                64,
                0,
                PixelFormat.Rgba,
                PixelType.UnsignedByte,
                IntPtr.Zero);
            GL.TexParameter(
                TextureTarget.Texture2D,
                TextureParameterName.TextureMinFilter,
                (int)TextureMinFilter.Nearest);
            GL.TexParameter(
                TextureTarget.Texture2D,
                TextureParameterName.TextureMagFilter,
                (int)TextureMagFilter.Nearest);

            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, framebuffer);
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, framebuffer);
            GL.FramebufferTexture2D(
                FramebufferTarget.Framebuffer,
                FramebufferAttachment.ColorAttachment0,
                TextureTarget.Texture2D,
                texture,
                0);

            complete =
                GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) ==
                FramebufferErrorCode.FramebufferComplete;

            GL.Viewport(0, 0, 64, 64);
            GL.ClearColor(0.02f, 0.03f, 0.05f, 1.0f);
            GL.Clear(ClearBufferMask.ColorBufferBit);
            GL.UseProgram(_diagnosticProgram);
            GL.BindVertexArray(_diagnosticVertexArray);
            GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
            GL.BindVertexArray(0);
            GL.UseProgram(0);
            GL.Finish();
            GL.ReadPixels(
                32,
                32,
                1,
                1,
                PixelFormat.Rgba,
                PixelType.UnsignedByte,
                pixel);
            error = GL.GetError();
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, previousDrawFramebuffer);
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, previousReadFramebuffer);
            GL.Viewport(
                previousViewport[0],
                previousViewport[1],
                previousViewport[2],
                previousViewport[3]);
            GL.DeleteFramebuffer(framebuffer);
            GL.DeleteTexture(texture);
        }

        return new RenderProbeResult(
            complete,
            pixel[0],
            pixel[1],
            pixel[2],
            pixel[3],
            error.ToString());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GL.DeleteBuffer(_vertexBuffer);
        GL.DeleteVertexArray(_vertexArray);
        GL.DeleteProgram(_program);
        GL.DeleteBuffer(_diagnosticVertexBuffer);
        GL.DeleteVertexArray(_diagnosticVertexArray);
        GL.DeleteProgram(_diagnosticProgram);
        GL.DeleteBuffer(_presentVertexBuffer);
        GL.DeleteVertexArray(_presentVertexArray);
        GL.DeleteProgram(_presentProgram);
        DeleteTemporalTargets();
        _disposed = true;
    }

    private void ResetTemporalAccumulation()
    {
        _accumulatedSamples = 0;
    }

    private bool EnsureTemporalTargets(
        int width,
        int height)
    {
        if (_sampleFramebuffer != 0 &&
            _accumulationFramebuffer != 0 &&
            _targetWidth == width &&
            _targetHeight == height)
        {
            return true;
        }
        DeleteTemporalTargets();
        _sampleTexture = CreateTargetTexture(
            width,
            height,
            PixelInternalFormat.Rgba8,
            PixelType.UnsignedByte);
        _sampleFramebuffer = CreateTargetFramebuffer(
            _sampleTexture);
        _accumulationTexture = CreateTargetTexture(
            width,
            height,
            PixelInternalFormat.Rgba16f,
            PixelType.Float);
        _accumulationFramebuffer = CreateTargetFramebuffer(
            _accumulationTexture);
        if (!IsComplete(_sampleFramebuffer) ||
            !IsComplete(_accumulationFramebuffer))
        {
            DeleteTemporalTargets();
            return false;
        }
        _targetWidth = width;
        _targetHeight = height;
        ResetTemporalAccumulation();
        return true;
    }

    private static int CreateTargetTexture(
        int width,
        int height,
        PixelInternalFormat internalFormat,
        PixelType pixelType)
    {
        var texture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, texture);
        GL.TexImage2D(
            TextureTarget.Texture2D,
            0,
            internalFormat,
            width,
            height,
            0,
            PixelFormat.Rgba,
            pixelType,
            IntPtr.Zero);
        GL.TexParameter(
            TextureTarget.Texture2D,
            TextureParameterName.TextureMinFilter,
            (int)TextureMinFilter.Nearest);
        GL.TexParameter(
            TextureTarget.Texture2D,
            TextureParameterName.TextureMagFilter,
            (int)TextureMagFilter.Nearest);
        return texture;
    }

    private static int CreateTargetFramebuffer(
        int texture)
    {
        var framebuffer = GL.GenFramebuffer();
        GL.BindFramebuffer(
            FramebufferTarget.DrawFramebuffer,
            framebuffer);
        GL.FramebufferTexture2D(
            FramebufferTarget.Framebuffer,
            FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D,
            texture,
            0);
        return framebuffer;
    }

    private static bool IsComplete(int framebuffer)
    {
        GL.BindFramebuffer(
            FramebufferTarget.ReadFramebuffer,
            framebuffer);
        return GL.CheckFramebufferStatus(
                FramebufferTarget.Framebuffer) ==
            FramebufferErrorCode.FramebufferComplete;
    }

    private void DeleteTemporalTargets()
    {
        if (_sampleFramebuffer != 0)
        {
            GL.DeleteFramebuffer(_sampleFramebuffer);
            _sampleFramebuffer = 0;
        }
        if (_sampleTexture != 0)
        {
            GL.DeleteTexture(_sampleTexture);
            _sampleTexture = 0;
        }
        if (_accumulationFramebuffer != 0)
        {
            GL.DeleteFramebuffer(_accumulationFramebuffer);
            _accumulationFramebuffer = 0;
        }
        if (_accumulationTexture != 0)
        {
            GL.DeleteTexture(_accumulationTexture);
            _accumulationTexture = 0;
        }
        _targetWidth = 0;
        _targetHeight = 0;
        ResetTemporalAccumulation();
    }

    private void PresentTexture(
        int texture,
        float weight,
        bool additive)
    {
        if (additive)
        {
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(
                BlendingFactor.One,
                BlendingFactor.One);
        }
        else
        {
            GL.Disable(EnableCap.Blend);
        }
        GL.UseProgram(_presentProgram);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(
            TextureTarget.Texture2D,
            texture);
        GL.Uniform1(_presentSceneLocation, 0);
        GL.Uniform1(_presentWeightLocation, weight);
        GL.BindVertexArray(_presentVertexArray);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
        GL.BindVertexArray(0);
        GL.BindTexture(TextureTarget.Texture2D, 0);
        GL.UseProgram(0);
    }

    private void UploadPaths()
    {
        var vertices = new List<float>(VertexCount * 6);
        var firstVertex = 0;

        foreach (var path in _scene.Paths)
        {
            foreach (var vertex in path.Vertices)
            {
                vertices.Add(vertex.X);
                vertices.Add(vertex.Y);
                vertices.Add(path.Color.X);
                vertices.Add(path.Color.Y);
                vertices.Add(path.Color.Z);
                vertices.Add(path.Opacity);
            }

            _drawRanges.Add(
                new DrawRange(
                    firstVertex,
                    path.Vertices.Length,
                    ToOpenGlPrimitive(path.Primitive),
                    path.BlendMode));
            firstVertex += path.Vertices.Length;
        }
        foreach (var overlay in _scene.Overlays)
        {
            foreach (var vertex in overlay.Vertices)
            {
                vertices.Add(vertex.X);
                vertices.Add(vertex.Y);
                vertices.Add(overlay.Color.X);
                vertices.Add(overlay.Color.Y);
                vertices.Add(overlay.Color.Z);
                vertices.Add(overlay.Opacity);
            }
            _drawRanges.Add(
                new DrawRange(
                    firstVertex,
                    overlay.Vertices.Length,
                    ToOpenGlPrimitive(overlay.Primitive),
                    overlay.BlendMode));
            firstVertex += overlay.Vertices.Length;
        }
        foreach (var guide in
                 PreviewMachineGeometry.CreateGuides(
                     _scene.GuideCenter))
        {
            foreach (var vertex in guide.Vertices)
            {
                vertices.Add(vertex.X);
                vertices.Add(vertex.Y);
                vertices.Add(guide.Color.X);
                vertices.Add(guide.Color.Y);
                vertices.Add(guide.Color.Z);
                vertices.Add(guide.Opacity);
            }
            _drawRanges.Add(
                new DrawRange(
                    firstVertex,
                    guide.Vertices.Length,
                    PrimitiveType.LineStrip,
                    GpuBlendMode.Alpha));
            firstVertex += guide.Vertices.Length;
        }

        GL.BindVertexArray(_vertexArray);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vertexBuffer);
        GL.BufferData(
            BufferTarget.ArrayBuffer,
            vertices.Count * sizeof(float),
            vertices.ToArray(),
            BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(
            0,
            2,
            VertexAttribPointerType.Float,
            false,
            VertexStride,
            0);
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(
            1,
            4,
            VertexAttribPointerType.Float,
            false,
            VertexStride,
            2 * sizeof(float));
        GL.BindVertexArray(0);
    }

    private void UploadDiagnosticTriangle()
    {
        float[] vertices =
        [
            -1.0f, -1.0f,
            3.0f, -1.0f,
            -1.0f, 3.0f
        ];

        GL.BindVertexArray(_diagnosticVertexArray);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _diagnosticVertexBuffer);
        GL.BufferData(
            BufferTarget.ArrayBuffer,
            vertices.Length * sizeof(float),
            vertices,
            BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(
            0,
            2,
            VertexAttribPointerType.Float,
            false,
            2 * sizeof(float),
            0);
        GL.BindVertexArray(0);
    }

    private void UploadPresentQuad()
    {
        float[] vertices =
        [
            -1.0f, -1.0f,
            1.0f, -1.0f,
            -1.0f, 1.0f,
            -1.0f, 1.0f,
            1.0f, -1.0f,
            1.0f, 1.0f
        ];
        GL.BindVertexArray(_presentVertexArray);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _presentVertexBuffer);
        GL.BufferData(
            BufferTarget.ArrayBuffer,
            vertices.Length * sizeof(float),
            vertices,
            BufferUsageHint.StaticDraw);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(
            0,
            2,
            VertexAttribPointerType.Float,
            false,
            2 * sizeof(float),
            0);
        GL.BindVertexArray(0);
    }

    private static int CreateProgram(string vertexSource, string fragmentSource)
    {
        var vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
        var fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);
        var program = GL.CreateProgram();

        GL.AttachShader(program, vertexShader);
        GL.AttachShader(program, fragmentShader);
        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out var linked);

        GL.DetachShader(program, vertexShader);
        GL.DetachShader(program, fragmentShader);
        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);

        if (linked == 0)
        {
            var log = GL.GetProgramInfoLog(program);
            GL.DeleteProgram(program);
            throw new InvalidOperationException($"OpenGL program link failed: {log}");
        }

        return program;
    }

    private static int CompileShader(ShaderType type, string source)
    {
        var shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);
        GL.GetShader(shader, ShaderParameter.CompileStatus, out var compiled);

        if (compiled == 0)
        {
            var log = GL.GetShaderInfoLog(shader);
            GL.DeleteShader(shader);
            throw new InvalidOperationException($"{type} compilation failed: {log}");
        }

        return shader;
    }

    private static PrimitiveType ToOpenGlPrimitive(
        GpuPrimitive primitive)
    {
        return primitive switch
        {
            GpuPrimitive.LineStrip =>
                PrimitiveType.LineStrip,
            GpuPrimitive.LineList =>
                PrimitiveType.Lines,
            GpuPrimitive.Triangles =>
                PrimitiveType.Triangles,
            _ => throw new ArgumentOutOfRangeException(
                nameof(primitive))
        };
    }

    private readonly record struct DrawRange(
        int First,
        int Count,
        PrimitiveType Primitive,
        GpuBlendMode BlendMode);

    private const string LineVertexShader = """
        #version 330 core
        layout (location = 0) in vec2 aPosition;
        layout (location = 1) in vec4 aColor;
        uniform mat4 uProjection;
        out vec4 vColor;
        void main()
        {
            gl_Position = uProjection * vec4(aPosition, 0.0, 1.0);
            vColor = aColor;
        }
        """;

    private const string LineFragmentShader = """
        #version 330 core
        in vec4 vColor;
        out vec4 FragColor;
        void main()
        {
            FragColor = vColor;
        }
        """;

    private const string DiagnosticVertexShader = """
        #version 330 core
        layout (location = 0) in vec2 aPosition;
        void main()
        {
            gl_Position = vec4(aPosition, 0.0, 1.0);
        }
        """;

    private const string DiagnosticFragmentShader = """
        #version 330 core
        out vec4 FragColor;
        void main()
        {
            FragColor = vec4(0.12, 0.78, 0.92, 1.0);
        }
        """;

    private const string PresentVertexShader = """
        #version 330 core
        layout (location = 0) in vec2 aPosition;
        void main()
        {
            gl_Position = vec4(aPosition, 0.0, 1.0);
        }
        """;

    private const string PresentFragmentShader = """
        #version 330 core
        uniform sampler2D uScene;
        uniform float uWeight;
        out vec4 FragColor;
        void main()
        {
            FragColor = texelFetch(
                uScene,
                ivec2(gl_FragCoord.xy),
                0) * uWeight;
        }
        """;
}
