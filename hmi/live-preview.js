/* Inline live job preview: completed motion trail and current X/Y marker. */
(function (global) {
  "use strict";

  var SVG_NS = "http://www.w3.org/2000/svg";
  var ACTIVE_STATES = { Starting: true, Running: true, Held: true };
  var MAX_TRAIL_POINTS = 50000;
  var MOTOR_DEGREES_PER_BED_REVOLUTION = 4331.97;
  var MAX_ZOOM = 16;

  function finite(value) {
    var number = Number(value);
    return isFinite(number) ? number : null;
  }

  function readTransform(svg) {
    if (!svg || typeof svg.getAttribute !== "function") return null;
    var minX = finite(svg.getAttribute("data-machine-min-x"));
    var maxY = finite(svg.getAttribute("data-machine-max-y"));
    var scale = finite(svg.getAttribute("data-machine-scale"));
    var offsetX = finite(svg.getAttribute("data-offset-x"));
    var offsetY = finite(svg.getAttribute("data-offset-y"));
    var centerX = finite(svg.getAttribute("data-bed-center-x"));
    var centerY = finite(svg.getAttribute("data-bed-center-y"));
    if (minX === null || maxY === null || scale === null || scale <= 0 ||
        offsetX === null || offsetY === null) {
      return null;
    }
    return {
      minX:minX,
      maxY:maxY,
      scale:scale,
      offsetX:offsetX,
      offsetY:offsetY,
      centerX:centerX,
      centerY:centerY
    };
  }

  function validPosition(position) {
    if (!position) return null;
    var x = finite(position.x !== undefined ? position.x : position.X);
    var y = finite(position.y !== undefined ? position.y : position.Y);
    var a = finite(position.a !== undefined ? position.a : position.A);
    return x === null || y === null ? null : {x:x, y:y, a:a};
  }

  function workPosition(probe) {
    if (!probe) return null;
    var direct = validPosition(probe.workPosition || probe.WorkPosition);
    if (direct) return direct;
    var machine = validPosition(probe.machinePosition || probe.MachinePosition);
    var offset = validPosition(
      probe.workCoordinateOffset || probe.WorkCoordinateOffset
    );
    if (!machine || !offset) return null;
    return {
      x:machine.x - offset.x,
      y:machine.y - offset.y,
      a:machine.a === null || offset.a === null ? null : machine.a - offset.a
    };
  }

  function machinePosition(probe) {
    if (!probe) return null;
    return validPosition(
      probe.machinePosition || probe.MachinePosition
    );
  }

  function commissioningOperation(probe) {
    if (!probe) return null;
    var operation = String(
      probe.activeOperation !== undefined ?
        probe.activeOperation :
        probe.ActiveOperation || ""
    );
    if (operation === "Home & Register (G65 P113)" ||
        operation === "Pen Up & Park (G65 P116)") {
      return operation;
    }
    return null;
  }

  function plasmaMotionActive(job, probe) {
    var fresh = !!probe && probe.isFresh !== false;
    return !!(
      fresh &&
      ((job && ACTIVE_STATES[job.state]) ||
        commissioningOperation(probe))
    );
  }

  function bedMotorDegrees(probe) {
    var work = workPosition(probe);
    if (work && work.a !== null) return work.a;
    var machine = machinePosition(probe);
    return machine && machine.a !== null ? machine.a : null;
  }

  function toolOutputState(probe) {
    if (!probe) return null;
    var raw = probe.activeJobToolState !== undefined ?
      probe.activeJobToolState : probe.ActiveJobToolState;
    if (raw === undefined || raw === null || raw === "") return null;
    return String(raw).toLowerCase();
  }

  function mapPosition(transform, position) {
    if (!transform || !position) return null;
    return {
      x: transform.offsetX + ((position.x - transform.minX) * transform.scale),
      y: transform.offsetY + ((transform.maxY - position.y) * transform.scale)
    };
  }

  function units(value) {
    return value.toFixed(2).replace(/\.?0+$/, "");
  }

  function clamp(value, minimum, maximum) {
    return Math.max(minimum, Math.min(maximum, value));
  }

  function createFollower() {
    return {
      initialized: false,
      current: 0,
      target: 0,
      velocity: 0,
      sampledAt: 0,
      observedAt: 0
    };
  }

  function observeFollower(follower, value, observedAt, limits) {
    var options = limits || {};
    var maximumVelocity = Number(options.maximumVelocity) || 1000;
    if (!follower.initialized) {
      follower.initialized = true;
      follower.current = value;
      follower.target = value;
      follower.velocity = 0;
      follower.sampledAt = observedAt;
      follower.observedAt = observedAt;
      return;
    }
    var elapsed = observedAt - follower.sampledAt;
    var measured = 0;
    if (elapsed >= 0.04 && elapsed <= 1.5) {
      measured = (value - follower.target) / elapsed;
    }
    var blend = Number(options.velocityBlend);
    if (!isFinite(blend)) blend = 0.62;
    var velocity =
      (measured * blend) +
      (follower.velocity * (1 - blend));
    follower.velocity = clamp(
      velocity,
      -maximumVelocity,
      maximumVelocity
    );
    follower.target = value;
    follower.sampledAt = observedAt;
    follower.observedAt = observedAt;
  }

  function advanceFollower(follower, now, elapsed, options) {
    var settings = options || {};
    if (!follower.initialized) return 0;
    var maximumPrediction = Number(settings.maximumPrediction) || 0.65;
    var staleAfter = Number(settings.staleAfter) || 1.25;
    var responseSeconds = Number(settings.responseSeconds) || 0.085;
    var age = Math.max(0, now - follower.observedAt);
    if (age > staleAfter) follower.velocity = 0;
    var horizon = Math.min(age, maximumPrediction);
    var predicted = follower.target + (follower.velocity * horizon);
    var alpha = 1 - Math.exp(-Math.max(0, elapsed) / responseSeconds);
    follower.current += (predicted - follower.current) * alpha;
    return follower.current;
  }

  function clampView(view, viewport) {
    var scale = clamp(Number(view && view.scale) || 1, 1, MAX_ZOOM);
    return {
      scale:scale,
      x:clamp(Number(view && view.x) || 0, viewport.width - (viewport.width * scale), 0),
      y:clamp(Number(view && view.y) || 0, viewport.height - (viewport.height * scale), 0)
    };
  }

  function zoomAt(view, viewport, point, factor) {
    var current = clampView(view, viewport);
    var nextScale = clamp(current.scale * factor, 1, MAX_ZOOM);
    var contentX = (point.x - current.x) / current.scale;
    var contentY = (point.y - current.y) / current.scale;
    return clampView({
      scale:nextScale,
      x:point.x - (contentX * nextScale),
      y:point.y - (contentY * nextScale)
    }, viewport);
  }

  function readViewport(svg) {
    var raw = svg && typeof svg.getAttribute === "function" ?
      svg.getAttribute("viewBox") : "";
    var parts = String(raw || "").trim().split(/\s+/);
    if (parts.length === 4) {
      var x = finite(parts[0]), y = finite(parts[1]);
      var width = finite(parts[2]), height = finite(parts[3]);
      if (x !== null && y !== null && width !== null && height !== null &&
          width > 0 && height > 0) {
        return {width:width, height:height};
      }
    }
    return {width:320, height:220};
  }

  function create(options) {
    var settings = options || {};
    var doc = settings.document;
    var win = settings.window || global;
    var fetcher = settings.fetch ||
      (typeof win.fetch === "function" ? win.fetch.bind(win) : null);
    var previewUrl = settings.previewUrl;
    var state = resetState("");
    var interactionHost = null;
    var interactionHandlers = null;

    function resetState(nextKey) {
      if (state) {
        if (state.plasmaFrame !== null &&
            typeof win.cancelAnimationFrame === "function") {
          win.cancelAnimationFrame(state.plasmaFrame);
        }
        if (state.plasmaWebgl &&
            typeof state.plasmaWebgl.dispose === "function") {
          state.plasmaWebgl.dispose();
        }
      }
      return {
        key: nextKey,
        host: null,
        source: "",
        svg: null,
        camera: null,
        viewport: {width:320, height:220},
        zoom: {scale:1, x:0, y:0},
        pointers: [],
        gesture: null,
        zoomControls: null,
        marker: null,
        trail: null,
        trailData: "",
        transform: null,
        plasma: null,
        motionInitialized: false,
        headInitialized: false,
        motionAngle: 0,
        targetBedAngle: 0,
        lastRawBedDegrees: null,
        plasmaFrame: null,
        plasmaLastFrameAt: 0,
        plasmaActive: false,
        plasmaGlowActive: false,
        plasmaToolState: "unknown",
        plasmaVisible: false,
        plasmaCanvas: null,
        plasmaWebgl: null,
        followerX: createFollower(),
        followerY: createFollower(),
        followerAngle: createFollower(),
        points: [],
        lastProbe: null,
        lastJob: null,
        loadingKey: "",
        attemptedKey: ""
      };
    }

    function localPoint(event) {
      var width = state.viewport.width;
      var height = state.viewport.height;
      var rect = interactionHost &&
        typeof interactionHost.getBoundingClientRect === "function" ?
        interactionHost.getBoundingClientRect() : null;
      if (!rect || !rect.width || !rect.height) {
        return {x:width / 2, y:height / 2};
      }
      return {
        x:(Number(event.clientX) - rect.left) * width / rect.width,
        y:(Number(event.clientY) - rect.top) * height / rect.height
      };
    }

    function applyView(next) {
      state.zoom = clampView(next || state.zoom, state.viewport);
      if (state.camera) {
        state.camera.setAttribute(
          "transform",
          "matrix(" + state.zoom.scale.toFixed(6) + " 0 0 " +
            state.zoom.scale.toFixed(6) + " " +
            state.zoom.x.toFixed(3) + " " +
            state.zoom.y.toFixed(3) + ")"
        );
      }
      if (state.host && state.host.classList) {
        state.host.classList[state.zoom.scale > 1.001 ? "add" : "remove"](
          "preview-zoomed"
        );
      }
      if (state.zoomControls && typeof state.zoomControls.querySelector === "function") {
        var reset = state.zoomControls.querySelector("[data-preview-zoom-reset]");
        if (reset) reset.textContent = Math.round(state.zoom.scale * 100) + "%";
      }
    }

    function resetZoom() {
      applyView({scale:1, x:0, y:0});
    }

    function zoomBy(factor, point) {
      var focus = point || {
        x:state.viewport.width / 2,
        y:state.viewport.height / 2
      };
      applyView(zoomAt(state.zoom, state.viewport, focus, factor));
    }

    function zoomButton(label, title, onClick) {
      var button = doc.createElement("button");
      button.type = "button";
      button.textContent = label;
      button.title = title;
      button.setAttribute("aria-label", title);
      button.addEventListener("click", function (event) {
        if (event) {
          event.preventDefault();
          event.stopPropagation();
        }
        onClick();
      });
      return button;
    }

    function createZoomControls() {
      if (typeof doc.createElement !== "function") return;
      var controls = doc.createElement("div");
      controls.className = "preview-zoom-controls";
      controls.setAttribute("role", "group");
      controls.setAttribute("aria-label", "Preview zoom controls");
      controls.appendChild(zoomButton("−", "Zoom out", function () {
        zoomBy(1 / 1.35);
      }));
      var reset = zoomButton("100%", "Fit preview", resetZoom);
      reset.setAttribute("data-preview-zoom-reset", "");
      controls.appendChild(reset);
      controls.appendChild(zoomButton("+", "Zoom in", function () {
        zoomBy(1.35);
      }));
      controls.addEventListener("pointerdown", function (event) {
        event.stopPropagation();
      });
      state.host.appendChild(controls);
      state.zoomControls = controls;
      applyView(state.zoom);
    }

    function wrapCamera(svg) {
      if (typeof doc.createElementNS !== "function") return null;
      var camera = doc.createElementNS(SVG_NS, "g");
      camera.setAttribute("class", "preview-camera");
      var caption = svg.querySelector(".live-preview-caption");
      var geometry = [];
      for (var index = 0; index < svg.children.length; index++) {
        var child = svg.children[index];
        var tag = String(child.nodeName || "").toLowerCase();
        if (tag === "title" || tag === "desc" || tag === "defs" ||
            tag === "text" || tag === "rect") {
          continue;
        }
        geometry.push(child);
      }
      svg.insertBefore(
        camera,
        caption && caption.parentNode === svg ? caption : null
      );
      for (var item = 0; item < geometry.length; item++) {
        camera.appendChild(geometry[item]);
      }
      return camera;
    }

    function pointerIndex(pointerId) {
      for (var index = 0; index < state.pointers.length; index++) {
        if (state.pointers[index].id === pointerId) return index;
      }
      return -1;
    }

    function beginPinch() {
      if (state.pointers.length < 2) {
        state.gesture = null;
        return;
      }
      var first = state.pointers[0].point;
      var second = state.pointers[1].point;
      var distance = Math.hypot(
        second.x - first.x,
        second.y - first.y
      );
      var center = {
        x:(first.x + second.x) / 2,
        y:(first.y + second.y) / 2
      };
      state.gesture = {
        type:"pinch",
        startDistance:Math.max(distance, 0.001),
        startScale:state.zoom.scale,
        contentX:(center.x - state.zoom.x) / state.zoom.scale,
        contentY:(center.y - state.zoom.y) / state.zoom.scale
      };
    }

    function onPointerDown(event) {
      if (!state.camera) return;
      if (event.pointerType === "mouse" && event.button !== 0) return;
      if (event.preventDefault) event.preventDefault();
      var point = localPoint(event);
      var existing = pointerIndex(event.pointerId);
      if (existing >= 0) state.pointers.splice(existing, 1);
      state.pointers.push({id:event.pointerId, point:point});
      if (interactionHost.setPointerCapture) {
        try {
          interactionHost.setPointerCapture(event.pointerId);
        } catch (_error) {
          // Pointer capture is optional for older embedded browsers.
        }
      }
      if (state.pointers.length === 1) {
        state.gesture = {type:"pan", last:point};
      } else {
        beginPinch();
      }
    }

    function onPointerMove(event) {
      var index = pointerIndex(event.pointerId);
      if (index < 0 || !state.gesture) return;
      if (event.preventDefault) event.preventDefault();
      var point = localPoint(event);
      state.pointers[index].point = point;
      if (state.pointers.length >= 2 && state.gesture.type === "pinch") {
        var first = state.pointers[0].point;
        var second = state.pointers[1].point;
        var distance = Math.hypot(
          second.x - first.x,
          second.y - first.y
        );
        var center = {
          x:(first.x + second.x) / 2,
          y:(first.y + second.y) / 2
        };
        var scale = clamp(
          state.gesture.startScale *
            (distance / state.gesture.startDistance),
          1,
          MAX_ZOOM
        );
        applyView({
          scale:scale,
          x:center.x - (state.gesture.contentX * scale),
          y:center.y - (state.gesture.contentY * scale)
        });
        return;
      }
      if (state.pointers.length === 1 && state.gesture.type === "pan" &&
          state.zoom.scale > 1.001) {
        applyView({
          scale:state.zoom.scale,
          x:state.zoom.x + (point.x - state.gesture.last.x),
          y:state.zoom.y + (point.y - state.gesture.last.y)
        });
      }
      state.gesture.last = point;
    }

    function onPointerEnd(event) {
      var index = pointerIndex(event.pointerId);
      if (index >= 0) state.pointers.splice(index, 1);
      if (interactionHost.releasePointerCapture) {
        try {
          interactionHost.releasePointerCapture(event.pointerId);
        } catch (_error) {
          // Ignore capture cleanup when the browser already released it.
        }
      }
      if (state.pointers.length === 1) {
        state.gesture = {
          type:"pan",
          last:state.pointers[0].point
        };
      } else if (!state.pointers.length) {
        state.gesture = null;
      } else {
        beginPinch();
      }
    }

    function onWheel(event) {
      if (!state.camera) return;
      if (event.preventDefault) event.preventDefault();
      var delta = Number(event.deltaY) || 0;
      if (event.deltaMode === 1) delta *= 16;
      if (event.deltaMode === 2) delta *= state.viewport.height;
      var factor = clamp(Math.exp(-delta * 0.0015), 0.25, 4);
      zoomBy(factor, localPoint(event));
    }

    function attachInteraction(host) {
      if (interactionHost === host) return;
      if (interactionHost && interactionHandlers) {
        interactionHost.removeEventListener("wheel", interactionHandlers.wheel);
        interactionHost.removeEventListener("pointerdown", interactionHandlers.down);
        interactionHost.removeEventListener("pointermove", interactionHandlers.move);
        interactionHost.removeEventListener("pointerup", interactionHandlers.up);
        interactionHost.removeEventListener("pointercancel", interactionHandlers.up);
        interactionHost.removeEventListener("dblclick", interactionHandlers.reset);
      }
      interactionHost = host;
      interactionHandlers = {
        wheel:onWheel,
        down:onPointerDown,
        move:onPointerMove,
        up:onPointerEnd,
        reset:resetZoom
      };
      host.addEventListener("wheel", interactionHandlers.wheel, {passive:false});
      host.addEventListener("pointerdown", interactionHandlers.down);
      host.addEventListener("pointermove", interactionHandlers.move);
      host.addEventListener("pointerup", interactionHandlers.up);
      host.addEventListener("pointercancel", interactionHandlers.up);
      host.addEventListener("dblclick", interactionHandlers.reset);
    }

    function caption(svg) {
      var text = svg.querySelector(".live-preview-caption");
      if (text) {
        text.textContent = svg.classList.contains("plasma-preview") ?
          "LIVE PLASMA · pending → completed" :
          "X/Y path · gold pending · red completed · live dot";
      }
    }

    function replayTrail() {
      if (!state.trail || !state.transform) return;
      var data = "";
      for (var index = 0; index < state.points.length; index++) {
        var mapped = mapPosition(state.transform, state.points[index]);
        if (!mapped) continue;
        data += (index === 0 ? "M" : " L") +
          units(mapped.x) + " " + units(mapped.y);
      }
      state.trailData = data;
      state.trail.setAttribute("d", data);
    }

    function mount(source) {
      if (!state.host || typeof doc.importNode !== "function" ||
          typeof win.DOMParser !== "function") {
        return;
      }
      var parsed = new win.DOMParser().parseFromString(
        source,
        "image/svg+xml"
      );
      var root = parsed && parsed.documentElement;
      if (!root || String(root.nodeName).toLowerCase() !== "svg") return;
      var svg = doc.importNode(root, true);
      svg.classList.add("job-preview-svg");
      state.svg = svg;
      state.camera = wrapCamera(svg);
      state.viewport = readViewport(svg);
      state.zoom = {scale:1, x:0, y:0};
      state.pointers = [];
      state.gesture = null;
      state.transform = readTransform(svg);
      state.marker = svg.querySelector(".live-pen-marker");
      state.trail = null;
      state.trailData = "";
      state.plasma = null;
      state.motionInitialized = false;
      state.headInitialized = false;
      state.motionAngle = 0;
      state.targetBedAngle = 0;
      state.lastRawBedDegrees = null;
      if (svg.classList.contains("plasma-preview") &&
          state.transform && state.marker) {
        state.plasma = {
          editable: svg,
          bedLayer: svg.querySelector(".bed-layer"),
          head: svg.querySelector(".plasma-head"),
          caption: svg.querySelector(".live-preview-caption"),
          bands: Array.prototype.slice.call(
            svg.querySelectorAll(".completed-band")
          )
        };
        if (state.plasma.head &&
            typeof doc.createElementNS === "function") {
          var cross = doc.createElementNS(SVG_NS, "g");
          cross.setAttribute("class", "plasma-xy-cross");
          cross.setAttribute("aria-hidden", "true");
          [
            [-1000, 0, 1000, 0],
            [0, -1000, 0, 1000]
          ].forEach(function (segment) {
            var line = doc.createElementNS(SVG_NS, "line");
            line.setAttribute("x1", String(segment[0]));
            line.setAttribute("y1", String(segment[1]));
            line.setAttribute("x2", String(segment[2]));
            line.setAttribute("y2", String(segment[3]));
            line.setAttribute("class", "plasma-xy-cross-axis");
            cross.appendChild(line);
          });
          var stateDot = doc.createElementNS(SVG_NS, "circle");
          stateDot.setAttribute("class", "plasma-state-dot");
          stateDot.setAttribute("r", "2.2");
          stateDot.setAttribute("fill", "currentColor");
          cross.appendChild(stateDot);
          state.plasma.head.appendChild(cross);
        }
        var rendererFactory =
          win.XYThetaPlasmaRenderer || global.XYThetaPlasmaRenderer;
        if (rendererFactory && typeof doc.createElement === "function") {
          var plasmaCanvas = doc.createElement("canvas");
          plasmaCanvas.className = "plasma-webgl";
          plasmaCanvas.setAttribute("aria-hidden", "true");
          var plasmaWebgl = rendererFactory.create(
            plasmaCanvas,
            {window:win}
          );
          if (plasmaWebgl) {
            state.plasmaCanvas = plasmaCanvas;
            state.plasmaWebgl = plasmaWebgl;
            state.plasma.head.style.display = "none";
          }
        }
        svg.classList.add("live-preview-interactive");
        caption(svg);
      } else if (state.transform && state.marker) {
        var trail = doc.createElementNS(SVG_NS, "path");
        trail.setAttribute("class", "live-completed-path");
        trail.setAttribute("fill", "none");
        trail.setAttribute("d", "");
        state.marker.parentNode.insertBefore(trail, state.marker);
        state.trail = trail;
        svg.classList.add("live-preview-interactive");
        caption(svg);
        replayTrail();
      }
      if (state.plasmaCanvas) {
        state.host.replaceChildren(svg, state.plasmaCanvas);
      } else {
        state.host.replaceChildren(svg);
      }
      if (state.host.classList) state.host.classList.add("preview-interactive");
      attachInteraction(state.host);
      createZoomControls();
      applyView(state.zoom);
      if (state.plasma) startPlasmaAnimation();
    }

    function load(key, url) {
      if (state.loadingKey === key || state.attemptedKey === key ||
          typeof fetcher !== "function") {
        return;
      }
      state.loadingKey = key;
      state.attemptedKey = key;
      Promise.resolve(fetcher(url, {cache:"no-store"}))
        .then(function (response) {
          if (!response || !response.ok) {
            throw new Error("Job preview unavailable");
          }
          return response.text();
        })
        .then(function (source) {
          if (state.key !== key || !source) return;
          state.source = source;
          state.loadingKey = "";
          mount(source);
          draw(state.lastProbe, state.lastJob);
        })
        .catch(function () {
          if (state.loadingKey === key) state.loadingKey = "";
        });
    }

    function appendPoint(mapped) {
      if (!state.trail) return;
      var segment = (state.trailData ? " L" : "M") +
        units(mapped.x) + " " + units(mapped.y);
      state.trailData += segment;
      state.trail.setAttribute("d", state.trailData);
    }

    function progressValue(probe, job) {
      if (job && job.state === "Completed") return 100;
      var raw = probe.activeJobProgressPercent !== undefined ?
        probe.activeJobProgressPercent : probe.ActiveJobProgressPercent;
      if (raw === undefined || raw === null) {
        raw = job ? job.progressPercent : null;
      }
      var value = finite(raw);
      return value === null ? 0 : Math.max(0, Math.min(100, value));
    }

    function plasmaClockMilliseconds() {
      if (win.performance &&
          typeof win.performance.now === "function") {
        return win.performance.now();
      }
      return Date.now();
    }

    function startPlasmaAnimation() {
      if (!state.plasma ||
          state.plasmaFrame !== null) {
        return;
      }
      if (typeof win.requestAnimationFrame !== "function") {
        renderPlasmaFrame(plasmaClockMilliseconds());
        return;
      }
      state.plasmaLastFrameAt = plasmaClockMilliseconds();
      state.plasmaFrame = win.requestAnimationFrame(
        renderPlasmaFrame
      );
    }

    function renderPlasmaFrame(timestamp) {
      state.plasmaFrame = null;
      if (!state.plasma) return;
      var frameAt = finite(timestamp);
      if (frameAt === null) frameAt = plasmaClockMilliseconds();
      var now = frameAt / 1000;
      var elapsed = clamp(
        (frameAt - state.plasmaLastFrameAt) / 1000,
        0,
        0.1
      );
      state.plasmaLastFrameAt = frameAt;

      if (state.plasma.bedLayer &&
          state.followerAngle.initialized) {
        state.motionAngle = advanceFollower(
          state.followerAngle,
          now,
          elapsed,
          {maximumVelocity:180, maximumPrediction:0.55}
        );
        state.plasma.bedLayer.style.transition = "none";
        state.plasma.bedLayer.style.transformBox = "view-box";
        state.plasma.bedLayer.style.transformOrigin =
          state.transform.centerX.toFixed(2) + "px " +
          state.transform.centerY.toFixed(2) + "px";
        state.plasma.bedLayer.style.transform =
          "rotate(" + state.motionAngle.toFixed(3) + "deg)";
      }

      var mapped = null;
      if (state.followerX.initialized &&
          state.followerY.initialized) {
        mapped = {
          x:advanceFollower(
            state.followerX,
            now,
            elapsed,
            {maximumVelocity:900, maximumPrediction:0.65}
          ),
          y:advanceFollower(
            state.followerY,
            now,
            elapsed,
            {maximumVelocity:900, maximumPrediction:0.65}
          )
        };
      }
      var visible = state.plasmaActive && mapped &&
        mapped.x >= -2 && mapped.x <= 322 &&
        mapped.y >= -2 && mapped.y <= 222;

      if (state.plasmaWebgl && state.plasmaCanvas) {
        var pixelRatio = Math.min(
          2,
          Math.max(1, Number(win.devicePixelRatio) || 1)
        );
        state.plasmaWebgl.resize(
          state.viewport.width * pixelRatio,
          state.viewport.height * pixelRatio
        );
        state.plasmaWebgl.render({
          x:mapped ? mapped.x : 0,
          y:mapped ? mapped.y : 0,
          active:state.plasmaGlowActive,
          visible:visible,
          zoom:state.zoom,
          viewport:state.viewport,
          now:now,
          toolState:state.plasmaToolState
        });
      } else if (state.plasma.head && mapped) {
        state.plasma.head.setAttribute(
          "visibility",
          visible ? "visible" : "hidden"
        );
        state.plasma.head.classList[
          state.plasmaGlowActive ? "remove" : "add"
        ]("pen-clear");
        state.plasma.head.classList[
          state.plasmaGlowActive ? "add" : "remove"
        ]("active");
        state.plasma.head.setAttribute(
          "data-tool-state",
          state.plasmaToolState
        );
        state.plasma.head.style.transition = "none";
        state.plasma.head.style.transformBox = "view-box";
        state.plasma.head.style.transform =
          "translate(" + mapped.x.toFixed(2) + "px," +
          mapped.y.toFixed(2) + "px)";
      }

      if (state.plasma &&
          typeof win.requestAnimationFrame === "function") {
        state.plasmaFrame = win.requestAnimationFrame(
          renderPlasmaFrame
        );
      }
    }

    function drawPlasma(probe, job) {
      var position = workPosition(probe);
      var transform = state.transform;
      var plasma = state.plasma;
      var fresh = probe.isFresh !== false;
      var commissioning = commissioningOperation(probe);
      var active = plasmaMotionActive(job, probe);
      var toolState = toolOutputState(probe);
      var glowActive = active &&
        !commissioning &&
        (toolState === null ||
          toolState === "engaged" ||
          toolState === "clearing");
      var sampledAt = plasmaClockMilliseconds() / 1000;
      var bedA = bedMotorDegrees(probe);

      if (fresh && plasma.bedLayer &&
          transform.centerX !== null &&
          transform.centerY !== null &&
          bedA !== null) {
        var bedDegrees =
          bedA * 360 / MOTOR_DEGREES_PER_BED_REVOLUTION;
        var firstBedTransform = !state.motionInitialized;
        if (firstBedTransform) {
          state.targetBedAngle =
            ((bedDegrees % 360) + 360) % 360;
          state.motionAngle = state.targetBedAngle;
          state.motionInitialized = true;
        } else if (state.lastRawBedDegrees !== null) {
          state.targetBedAngle +=
            bedDegrees - state.lastRawBedDegrees;
        }
        state.lastRawBedDegrees = bedDegrees;
        observeFollower(
          state.followerAngle,
          state.targetBedAngle,
          sampledAt,
          {maximumVelocity:180, velocityBlend:0.68}
        );
      }

      var mapped = mapPosition(transform, position);
      if (fresh && mapped) {
        observeFollower(
          state.followerX,
          mapped.x,
          sampledAt,
          {maximumVelocity:900, velocityBlend:0.64}
        );
        observeFollower(
          state.followerY,
          mapped.y,
          sampledAt,
          {maximumVelocity:900, velocityBlend:0.64}
        );
      }
      if (!active) {
        state.followerX.velocity = 0;
        state.followerY.velocity = 0;
        state.followerAngle.velocity = 0;
      }
      state.plasmaActive = active;
      state.plasmaGlowActive = glowActive;
      state.plasmaToolState = commissioning ?
        "commissioning" :
        (toolState === null ? "engaged" : toolState);
      if (plasma.caption) {
        plasma.caption.textContent = commissioning ?
          "LIVE COMMISSIONING · bed + gantry position" :
          "LIVE PLASMA · pending → completed";
      }

      var percent = progressValue(probe, job);
      var completedCommands = probe.activeJobCompletedCommands !== undefined ?
        finite(probe.activeJobCompletedCommands) :
        finite(probe.ActiveJobCompletedCommands);
      for (var index = 0; index < plasma.bands.length; index++) {
        var band = Number(
          plasma.bands[index].getAttribute("data-progress-band")
        );
        var commandEnd = finite(
          plasma.bands[index].getAttribute("data-command-end")
        );
        var revealed = completedCommands !== null && commandEnd !== null ?
          completedCommands >= commandEnd : percent > band;
        if (revealed) plasma.bands[index].classList.add("revealed");
        else plasma.bands[index].classList.remove("revealed");
      }
      startPlasmaAnimation();
    }

    function draw(probe, job) {
      state.lastProbe = probe || null;
      state.lastJob = job || null;
      if (!state.svg || !state.transform || !state.marker || !probe) return;
      if (state.plasma) {
        drawPlasma(probe, job);
        return;
      }
      var active = job && ACTIVE_STATES[job.state] &&
        probe.isFresh !== false;
      var position = active ? workPosition(probe) : null;
      var mapped = mapPosition(state.transform, position);
      if (!active && state.points.length) {
        position = state.points[state.points.length - 1];
        mapped = mapPosition(state.transform, position);
      }
      if (!mapped) {
        state.marker.setAttribute("visibility", "hidden");
        return;
      }
      var visible = mapped.x >= -4 && mapped.x <= 324 &&
        mapped.y >= -4 && mapped.y <= 224;
      state.marker.setAttribute("visibility", visible ? "visible" : "hidden");
      state.marker.setAttribute("cx", units(mapped.x));
      state.marker.setAttribute("cy", units(mapped.y));
      if (!active || !position || state.points.length >= MAX_TRAIL_POINTS) {
        return;
      }
      var last = state.points.length ?
        state.points[state.points.length - 1] : null;
      if (last) {
        var dx = position.x - last.x;
        var dy = position.y - last.y;
        if (Math.sqrt((dx * dx) + (dy * dy)) < 0.03) return;
      }
      state.points.push(position);
      appendPoint(mapped);
    }

    function update(host, job, probe) {
      if (!doc || !host || !job || !job.id) return;
      var key = String(job.id) + "@" + String(job.revision);
      if (key !== state.key) {
        state = resetState(key);
      }
      if (host !== state.host) {
        state.host = host;
        if (state.source) {
          mount(state.source);
          draw(probe, job);
          return;
        }
      }
      if (!state.source && typeof previewUrl === "function") {
        load(key, previewUrl(job));
      }
      draw(probe, job);
    }

    return {update: update};
  }

  global.XYThetaLivePreview = {
    create: create,
    _test: {
      readTransform: readTransform,
      workPosition: workPosition,
      machinePosition: machinePosition,
      commissioningOperation: commissioningOperation,
      plasmaMotionActive: plasmaMotionActive,
      bedMotorDegrees: bedMotorDegrees,
      mapPosition: mapPosition,
      readViewport: readViewport,
      clampView: clampView,
      zoomAt: zoomAt,
      createFollower: createFollower,
      observeFollower: observeFollower,
      advanceFollower: advanceFollower,
      toolOutputState: toolOutputState
    }
  };
})(window);
