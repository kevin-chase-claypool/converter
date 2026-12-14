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
    private const int VertexStride = 5 * sizeof(float);

    private GpuScene _scene;
    private readonly List<DrawRange> _drawRanges = [];
    private readonly int _program;
    private readonly int _vertexArray;
    private readonly int _vertexBuffer;
    private readonly int _projectionLocation;
    private readonly int _diagnosticProgram;
    private readonly int _diagnosticVertexArray;
    private readonly int _diagnosticVertexBuffer;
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

        var error = GL.GetError();
        if (error != ErrorCode.NoError)
        {
            throw new InvalidOperationException($"OpenGL initialization failed: {error}.");
        }
    }

    public GpuInfo GpuInfo { get; }

    public int VertexCount => _scene.VertexCount;

    public int PathCount => _scene.Paths.Count;

    public void ReplaceScene(GpuScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(_disposed, this);
        _scene = scene;
        _drawRanges.Clear();
        UploadPaths();
    }

    public void Render(
        Viewport2D viewport,
        int framebufferWidth,
        int framebufferHeight,
        int logicalWidth,
        int logicalHeight)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var projection = viewport.CreateProjection(logicalWidth, logicalHeight);
        GL.Viewport(0, 0, Math.Max(framebufferWidth, 1), Math.Max(framebufferHeight, 1));
        GL.ClearColor(0.012f, 0.023f, 0.038f, 1.0f);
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
        GL.GetError();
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
        _disposed = true;
    }

    private void UploadPaths()
    {
        var vertices = new List<float>(VertexCount * 5);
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
            }

            _drawRanges.Add(
                new DrawRange(
                    firstVertex,
                    path.Vertices.Length,
                    ToOpenGlPrimitive(path.Primitive),
                    path.BlendMode));
            firstVertex += path.Vertices.Length;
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
            3,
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
        layout (location = 1) in vec3 aColor;
        uniform mat4 uProjection;
        out vec3 vColor;
        void main()
        {
            gl_Position = uProjection * vec4(aPosition, 0.0, 1.0);
            vColor = aColor;
        }
        """;

    private const string LineFragmentShader = """
        #version 330 core
        in vec3 vColor;
        out vec4 FragColor;
        void main()
        {
            FragColor = vec4(vColor, 1.0);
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
}
