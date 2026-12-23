/* WebGL point-sprite plasma head. Motion remains display-only. */
(function (global) {
  "use strict";

  var FLOATS_PER_POINT = 8;
  var MAX_POINTS = 24;
  var TOOL_PALETTES = {
    unknown: {
      cross:[0.55, 0.66, 0.74, 0.16],
      marker:[0.70, 0.78, 0.84, 0.86],
      outer:[0.45, 0.58, 0.68, 0.22],
      inner:[0.68, 0.78, 0.86, 0.42],
      spark:[0.76, 0.84, 0.90, 0.50]
    },
    commissioning: {
      cross:[0.32, 0.78, 0.93, 0.38],
      marker:[0.78, 0.94, 1.00, 0.96],
      outer:[0.20, 0.64, 0.82, 0.24],
      inner:[0.42, 0.84, 0.96, 0.48],
      spark:[0.58, 0.90, 1.00, 0.52]
    },
    clear: {
      cross:[0.34, 0.72, 1.00, 0.18],
      marker:[0.55, 0.84, 1.00, 0.90],
      outer:[0.22, 0.62, 1.00, 0.22],
      inner:[0.48, 0.80, 1.00, 0.42],
      spark:[0.64, 0.88, 1.00, 0.46]
    },
    engaging: {
      cross:[1.00, 0.70, 0.24, 0.22],
      marker:[1.00, 0.80, 0.34, 0.96],
      outer:[1.00, 0.52, 0.12, 0.28],
      inner:[1.00, 0.74, 0.24, 0.58],
      spark:[1.00, 0.84, 0.42, 0.72]
    },
    engaged: {
      cross:[0.48, 0.84, 1.00, 0.22],
      marker:[1.00, 1.00, 1.00, 1.00],
      outer:[0.22, 0.70, 1.00, 0.28],
      inner:[0.52, 0.88, 1.00, 0.58],
      spark:[0.66, 0.91, 1.00, 0.78]
    },
    clearing: {
      cross:[1.00, 0.48, 0.22, 0.22],
      marker:[1.00, 0.64, 0.32, 0.96],
      outer:[1.00, 0.34, 0.12, 0.30],
      inner:[1.00, 0.58, 0.24, 0.60],
      spark:[1.00, 0.72, 0.38, 0.76]
    }
  };

  function paletteFor(state) {
    var key = String(state || "unknown").toLowerCase();
    return TOOL_PALETTES[key] || TOOL_PALETTES.unknown;
  }

  var VERTEX_SHADER = [
    "attribute vec2 a_position;",
    "attribute float a_size;",
    "attribute vec4 a_color;",
    "attribute float a_seed;",
    "uniform vec2 u_viewport;",
    "varying vec4 v_color;",
    "varying float v_seed;",
    "void main() {",
    "  vec2 clip = (a_position / u_viewport) * 2.0 - 1.0;",
    "  gl_Position = vec4(clip.x, -clip.y, 0.0, 1.0);",
    "  gl_PointSize = a_size;",
    "  v_color = a_color;",
    "  v_seed = a_seed;",
    "}"
  ].join("\n");

  var FRAGMENT_SHADER = [
    "precision mediump float;",
    "varying vec4 v_color;",
    "varying float v_seed;",
    "void main() {",
    "  vec2 p = gl_PointCoord * 2.0 - 1.0;",
    "  float radius = length(p);",
    "  if (radius > 1.0) discard;",
    "  float glow = pow(max(0.0, 1.0 - radius), 2.2);",
    "  float core = smoothstep(0.44, 0.0, radius);",
    "  float flicker = 0.88 + 0.12 * sin(v_seed * 19.0 + radius * 9.0);",
    "  vec3 rgb = mix(v_color.rgb, vec3(1.0), core * 0.8);",
    "  float alpha = v_color.a * (glow * 0.78 + core) * flicker;",
    "  gl_FragColor = vec4(rgb, alpha);",
    "}"
  ].join("\n");

  var CROSS_VERTEX_SHADER = [
    "attribute vec2 a_position;",
    "attribute vec4 a_color;",
    "uniform vec2 u_viewport;",
    "varying vec4 v_color;",
    "void main() {",
    "  vec2 clip = (a_position / u_viewport) * 2.0 - 1.0;",
    "  gl_Position = vec4(clip.x, -clip.y, 0.0, 1.0);",
    "  v_color = a_color;",
    "}"
  ].join("\n");

  var CROSS_FRAGMENT_SHADER = [
    "precision mediump float;",
    "varying vec4 v_color;",
    "void main() {",
    "  gl_FragColor = v_color;",
    "}"
  ].join("\n");

  function compile(gl, type, source) {
    var shader = gl.createShader(type);
    if (!shader) return null;
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) {
      gl.deleteShader(shader);
      return null;
    }
    return shader;
  }

  function createProgram(gl, vertexSource, fragmentSource) {
    var vertex = compile(gl, gl.VERTEX_SHADER, vertexSource);
    var fragment = compile(gl, gl.FRAGMENT_SHADER, fragmentSource);
    if (!vertex || !fragment) {
      if (vertex) gl.deleteShader(vertex);
      if (fragment) gl.deleteShader(fragment);
      return null;
    }
    var program = gl.createProgram();
    if (!program) return null;
    gl.attachShader(program, vertex);
    gl.attachShader(program, fragment);
    gl.linkProgram(program);
    gl.deleteShader(vertex);
    gl.deleteShader(fragment);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) {
      gl.deleteProgram(program);
      return null;
    }
    return program;
  }

  function writePoint(data, index, x, y, size, red, green, blue, alpha, seed) {
    var offset = index * FLOATS_PER_POINT;
    data[offset] = x;
    data[offset + 1] = y;
    data[offset + 2] = size;
    data[offset + 3] = red;
    data[offset + 4] = green;
    data[offset + 5] = blue;
    data[offset + 6] = alpha;
    data[offset + 7] = seed;
  }

  function create(canvas, options) {
    if (!canvas || typeof canvas.getContext !== "function") return null;
    var settings = options || {};
    var contextOptions = {
      alpha: true,
      antialias: true,
      depth: false,
      premultipliedAlpha: false,
      preserveDrawingBuffer: false
    };
    var gl = canvas.getContext("webgl", contextOptions) ||
      canvas.getContext("experimental-webgl", contextOptions);
    if (!gl) return null;
    var program = createProgram(gl, VERTEX_SHADER, FRAGMENT_SHADER);
    if (!program) return null;
    var crossProgram = createProgram(
      gl,
      CROSS_VERTEX_SHADER,
      CROSS_FRAGMENT_SHADER
    );
    if (!crossProgram) {
      gl.deleteProgram(program);
      return null;
    }

    var buffer = gl.createBuffer();
    var crossBuffer = gl.createBuffer();
    var position = gl.getAttribLocation(program, "a_position");
    var size = gl.getAttribLocation(program, "a_size");
    var color = gl.getAttribLocation(program, "a_color");
    var seed = gl.getAttribLocation(program, "a_seed");
    var viewportUniform = gl.getUniformLocation(program, "u_viewport");
    var crossPosition = gl.getAttribLocation(crossProgram, "a_position");
    var crossColor = gl.getAttribLocation(crossProgram, "a_color");
    var crossViewportUniform =
      gl.getUniformLocation(crossProgram, "u_viewport");
    var data = new Float32Array(MAX_POINTS * FLOATS_PER_POINT);
    var crossData = new Float32Array(4 * 6);
    var disposed = false;

    gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
    gl.bufferData(
      gl.ARRAY_BUFFER,
      data.byteLength,
      gl.DYNAMIC_DRAW
    );
    gl.bindBuffer(gl.ARRAY_BUFFER, crossBuffer);
    gl.bufferData(
      gl.ARRAY_BUFFER,
      crossData.byteLength,
      gl.DYNAMIC_DRAW
    );
    gl.disable(gl.DEPTH_TEST);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE);

    function resize(width, height) {
      if (disposed) return;
      var nextWidth = Math.max(1, Math.ceil(Number(width) || 1));
      var nextHeight = Math.max(1, Math.ceil(Number(height) || 1));
      if (canvas.width !== nextWidth) canvas.width = nextWidth;
      if (canvas.height !== nextHeight) canvas.height = nextHeight;
    }

    function render(frame) {
      if (disposed) return;
      gl.viewport(0, 0, canvas.width, canvas.height);
      gl.clearColor(0, 0, 0, 0);
      gl.clear(gl.COLOR_BUFFER_BIT);
      if (!frame || !frame.visible) return;
      var zoom = frame.zoom || {scale: 1, x: 0, y: 0};
      var viewport = frame.viewport || {
        width: Math.max(1, canvas.width),
        height: Math.max(1, canvas.height)
      };
      var scaleX = canvas.width / viewport.width;
      var scaleY = canvas.height / viewport.height;
      var x = (frame.x * zoom.scale + zoom.x) * scaleX;
      var y = (frame.y * zoom.scale + zoom.y) * scaleY;
      var zoomScale = Math.sqrt(Math.max(0.01, zoom.scale));
      var pixelScale = Math.min(scaleX, scaleY) * zoomScale;
      var time = Number(frame.now) || 0;
      var palette = paletteFor(frame.toolState);
      var count = 0;
      var crossCount = 0;

      function crossVertex(px, py, red, green, blue, alpha) {
        var offset = crossCount * 6;
        crossData[offset] = px;
        crossData[offset + 1] = py;
        crossData[offset + 2] = red;
        crossData[offset + 3] = green;
        crossData[offset + 4] = blue;
        crossData[offset + 5] = alpha;
        crossCount++;
      }

      crossVertex(0, y, palette.cross[0], palette.cross[1],
        palette.cross[2], palette.cross[3]);
      crossVertex(canvas.width, y, palette.cross[0], palette.cross[1],
        palette.cross[2], palette.cross[3]);
      crossVertex(x, 0, palette.cross[0], palette.cross[1],
        palette.cross[2], palette.cross[3]);
      crossVertex(x, canvas.height, palette.cross[0], palette.cross[1],
        palette.cross[2], palette.cross[3]);

      gl.useProgram(crossProgram);
      gl.uniform2f(crossViewportUniform, canvas.width, canvas.height);
      gl.bindBuffer(gl.ARRAY_BUFFER, crossBuffer);
      gl.bufferSubData(gl.ARRAY_BUFFER, 0, crossData);
      gl.enableVertexAttribArray(crossPosition);
      gl.vertexAttribPointer(
        crossPosition,
        2,
        gl.FLOAT,
        false,
        6 * 4,
        0
      );
      gl.enableVertexAttribArray(crossColor);
      gl.vertexAttribPointer(
        crossColor,
        4,
        gl.FLOAT,
        false,
        6 * 4,
        2 * 4
      );
      gl.drawArrays(gl.LINES, 0, crossCount);
      if (!frame.active) {
        writePoint(data, count++, x, y, 6 * pixelScale,
          palette.marker[0], palette.marker[1],
          palette.marker[2], palette.marker[3], 0.9);
      } else {
        writePoint(data, count++, x, y, 42 * pixelScale,
          palette.outer[0], palette.outer[1],
          palette.outer[2], palette.outer[3], 0.1);
        writePoint(data, count++, x, y, 21 * pixelScale,
          palette.inner[0], palette.inner[1],
          palette.inner[2], palette.inner[3], 0.4);
        writePoint(data, count++, x, y, 9 * pixelScale,
          palette.marker[0], palette.marker[1],
          palette.marker[2], palette.marker[3], 0.9);

        for (var index = 0; index < 14; index++) {
          var phase =
            time * (1.7 + (index % 5) * 0.23) + index * 2.399;
          var radius = (4.5 + (index % 4) * 2.1) * pixelScale;
          var sparkX = x + Math.cos(phase) * radius;
          var sparkY = y + Math.sin(phase * 1.31) * radius;
          var sparkSize =
            (2.0 + ((index * 7) % 5) * 0.42) * pixelScale;
          var alpha =
            palette.spark[3] - (((index * 3) % 5) * 0.04);
          writePoint(data, count++, sparkX, sparkY, sparkSize,
            palette.spark[0], palette.spark[1],
            palette.spark[2], alpha, 1.0 + index * 0.37);
        }
      }

      gl.useProgram(program);
      gl.uniform2f(viewportUniform, canvas.width, canvas.height);
      gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
      gl.bufferSubData(
        gl.ARRAY_BUFFER,
        0,
        data.subarray(0, count * FLOATS_PER_POINT)
      );
      var stride = FLOATS_PER_POINT * 4;
      gl.enableVertexAttribArray(position);
      gl.vertexAttribPointer(position, 2, gl.FLOAT, false, stride, 0);
      gl.enableVertexAttribArray(size);
      gl.vertexAttribPointer(size, 1, gl.FLOAT, false, stride, 8);
      gl.enableVertexAttribArray(color);
      gl.vertexAttribPointer(color, 4, gl.FLOAT, false, stride, 12);
      gl.enableVertexAttribArray(seed);
      gl.vertexAttribPointer(seed, 1, gl.FLOAT, false, stride, 28);
      gl.drawArrays(gl.POINTS, 0, count);
    }

    function dispose() {
      if (disposed) return;
      disposed = true;
      gl.deleteBuffer(buffer);
      gl.deleteBuffer(crossBuffer);
      gl.deleteProgram(program);
      gl.deleteProgram(crossProgram);
    }

    return {
      resize: resize,
      render: render,
      dispose: dispose
    };
  }

  global.XYThetaPlasmaRenderer = {
    create: create,
    _test: {
      vertexShader: VERTEX_SHADER,
      fragmentShader: FRAGMENT_SHADER,
      crossVertexShader: CROSS_VERTEX_SHADER,
      crossFragmentShader: CROSS_FRAGMENT_SHADER,
      paletteFor: paletteFor
    }
  };
})(window);
