// Dependency-free contract test for the WebGL plasma point-sprite renderer.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(
  path.join(__dirname, "..", "plasma-renderer.js"),
  "utf8"
);

function createFakeGl() {
  const calls = {
    draws: [],
    bufferUploads: [],
    shaders: []
  };
  let nextId = 1;
  const gl = {
    VERTEX_SHADER: 1,
    FRAGMENT_SHADER: 2,
    COMPILE_STATUS: 3,
    LINK_STATUS: 4,
    ARRAY_BUFFER: 5,
    DYNAMIC_DRAW: 6,
    DEPTH_TEST: 7,
    BLEND: 8,
    SRC_ALPHA: 9,
    ONE: 10,
    COLOR_BUFFER_BIT: 11,
    FLOAT: 12,
    POINTS: 13,
    LINES: 14,
    createShader(type) {
      return {id: nextId++, type};
    },
    shaderSource(shader, text) {
      shader.source = text;
      calls.shaders.push(text);
    },
    compileShader() {},
    getShaderParameter() {
      return true;
    },
    deleteShader() {},
    createProgram() {
      return {id: nextId++};
    },
    attachShader() {},
    linkProgram() {},
    deleteProgram() {},
    getProgramParameter() {
      return true;
    },
    createBuffer() {
      return {id: nextId++};
    },
    getAttribLocation(_program, name) {
      return [
        "a_position",
        "a_size",
        "a_color",
        "a_seed",
        "a_position",
        "a_color"
      ].filter((candidate, index, all) =>
        all.indexOf(candidate) === index
      ).indexOf(name);
    },
    getUniformLocation() {
      return {id: nextId++};
    },
    bindBuffer() {},
    bufferData() {},
    bufferSubData(_target, _offset, data) {
      calls.bufferUploads.push(Array.from(data));
    },
    disable() {},
    enable() {},
    blendFunc() {},
    viewport() {},
    clearColor() {},
    clear() {},
    useProgram() {},
    uniform2f() {},
    enableVertexAttribArray() {},
    vertexAttribPointer() {},
    drawArrays(mode, first, count) {
      calls.draws.push({mode, first, count});
    },
    deleteBuffer() {}
  };
  return {gl, calls};
}

const fake = createFakeGl();
const canvas = {
  width: 0,
  height: 0,
  getContext(name) {
    return name === "webgl" ? fake.gl : null;
  }
};
const context = vm.createContext({window:{}});
vm.runInContext(source, context, {filename: "plasma-renderer.js"});
const renderer = context.window.XYThetaPlasmaRenderer.create(canvas);
assert.ok(renderer, "WebGL renderer must initialize with a compatible context");
renderer.resize(640, 440);
renderer.render({
  x: 160,
  y: 110,
  active: true,
  visible: true,
  zoom: {scale: 2, x: -160, y: -110},
  viewport: {width: 320, height: 220},
  now: 1.25,
  toolState: "engaged"
});

assert.equal(canvas.width, 640);
assert.equal(canvas.height, 440);
assert.equal(fake.calls.draws.length, 2);
assert.equal(fake.calls.draws[0].mode, fake.gl.LINES);
assert.equal(fake.calls.draws[0].count, 4);
assert.equal(fake.calls.draws[1].mode, fake.gl.POINTS);
assert.equal(fake.calls.draws[1].count, 17);
assert.equal(fake.calls.bufferUploads[0].length, 4 * 6);
assert.equal(fake.calls.bufferUploads[1].length, 17 * 8);
assert.ok(
  fake.calls.bufferUploads.flat().every(Number.isFinite),
  "all plasma point attributes must be finite"
);
assert.equal(fake.calls.bufferUploads[1][0], 320);
assert.equal(fake.calls.bufferUploads[1][1], 220);

renderer.render({
  x: 160,
  y: 110,
  active: false,
  visible: true,
  zoom: {scale: 1, x: 0, y: 0},
  viewport: {width: 320, height: 220},
  now: 1.5,
  toolState: "clear"
});
assert.equal(fake.calls.draws.length, 4);
assert.equal(fake.calls.draws[2].mode, fake.gl.LINES);
assert.equal(fake.calls.draws[2].count, 4);
assert.equal(fake.calls.draws[3].mode, fake.gl.POINTS);
assert.equal(fake.calls.draws[3].count, 1);
const clearMarker = fake.calls.bufferUploads[3];
[0.55, 0.84, 1.0, 0.90].forEach((expected, index) => {
  assert.ok(Math.abs(clearMarker[3 + index] - expected) < 1e-6);
});
renderer.render({
  x: 160,
  y: 110,
  active: false,
  visible: false,
  zoom: {scale: 1, x: 0, y: 0},
  viewport: {width: 320, height: 220},
  now: 1.6,
  toolState: "clear"
});
assert.equal(fake.calls.draws.length, 4, "hidden pen must suppress glow and cross");
const palettes = context.window.XYThetaPlasmaRenderer._test.paletteFor;
assert.notDeepEqual(palettes("clear").marker, palettes("engaging").marker);
assert.notDeepEqual(palettes("engaging").marker, palettes("engaged").marker);
assert.notDeepEqual(palettes("engaged").marker, palettes("clearing").marker);
assert.notDeepEqual(palettes("clearing").marker, palettes("clear").marker);
renderer.dispose();

console.log("WebGL plasma renderer checks passed.");
