/* Normalize coarse-pointer devices that are laid out with a wide mobile viewport. */
(function (global) {
  "use strict";

  var TARGET_WIDTH = 480;

  function planFor(
    layoutWidth,
    layoutHeight,
    coarsePointer,
    visibleWidth,
    visibleHeight
  ) {
    var width = Number(visibleWidth) || layoutWidth;
    var height = Number(visibleHeight) || layoutHeight;
    if (!coarsePointer || width <= 0 || height <= 0) {
      return null;
    }
    if (layoutWidth > 600 && width <= 600 &&
        layoutWidth - width > 4) {
      return {
        mode:"visible",
        scale:1,
        width:Math.round(width),
        height:height
      };
    }
    if (width <= 600 || width > 1200 || height <= width * 1.1) {
      return null;
    }
    if (layoutWidth >= 700 && layoutWidth <= 720 &&
        layoutHeight >= 1200) {
      return null;
    }
    var scale = Math.min(width / TARGET_WIDTH, height / 600);
    if (scale <= 1.001) return null;
    return {
      mode:"scaled",
      scale:scale,
      width:TARGET_WIDTH,
      height:height / scale
    };
  }

  function clear(doc) {
    var root = doc && doc.documentElement;
    if (!root) return;
    root.classList.remove("phone-fit-active");
    root.removeAttribute("data-phone-fit-mode");
    root.style.removeProperty("--phone-fit-scale");
    root.style.removeProperty("--phone-fit-width");
    root.style.removeProperty("--phone-fit-height");
  }

  function diagnostic(env, values) {
    var doc = env.document;
    var node = doc.getElementById ?
      doc.getElementById("viewport-fit-diagnostics") : null;
    if (!node && doc.createElement) {
      node = doc.createElement("pre");
      node.id = "viewport-fit-diagnostics";
      node.style.cssText =
        "position:fixed;inset:0;z-index:9999;margin:0;padding:16px;" +
        "background:#000;color:#9fffb0;font:16px/1.35 monospace;" +
        "white-space:pre-wrap;overflow:auto";
      (doc.body || doc.documentElement).appendChild(node);
    }
    if (node) {
      node.textContent = JSON.stringify(values, null, 2);
    }
  }

  function reportClient(env, values) {
    if (typeof env.fetch !== "function") return;
    try {
      var pending = env.fetch("/api/client-diagnostics", {
        method:"POST",
        cache:"no-store",
        keepalive:true,
        headers:{"Content-Type":"application/json"},
        body:JSON.stringify(values)
      });
      if (pending && typeof pending.catch === "function") {
        pending.catch(function () {});
      }
    } catch (_error) {
      // Diagnostics must never interfere with the HMI.
    }
  }

  function reportAfterLayout(env, values) {
    if (typeof env.setTimeout !== "function" ||
        typeof env.getComputedStyle !== "function") return;
    env.setTimeout(function () {
      var doc = env.document;
      var body = doc.body;
      var shell = doc.querySelector ?
        doc.querySelector(".app-shell") : null;
      if (!body || !shell) return;
      var bodyStyle = env.getComputedStyle(body);
      var shellStyle = env.getComputedStyle(shell);
      var bodyRect = body.getBoundingClientRect();
      var shellRect = shell.getBoundingClientRect();
      var rootRect = doc.documentElement.getBoundingClientRect();
      function childRect(selector) {
        var node = doc.querySelector ? doc.querySelector(selector) : null;
        if (!node) return [0, 0];
        var rect = node.getBoundingClientRect();
        return [rect.width, rect.height];
      }
      var visualAfter = env.visualViewport || {};
      reportClient(env, {
        applied:true,
        mode:values.plan && values.plan.mode,
        innerAfter:[
          Number(env.innerWidth) || 0,
          Number(env.innerHeight) || 0
        ],
        visualAfter:[
          Number(visualAfter.width) || 0,
          Number(visualAfter.height) || 0,
          Number(visualAfter.scale) || 0
        ],
        bodyZoom:bodyStyle.zoom,
        bodyTransform:bodyStyle.transform,
        shellZoom:shellStyle.zoom,
        rootRect:[rootRect.width, rootRect.height],
        bodyRect:[bodyRect.width, bodyRect.height],
        shellRect:[shellRect.width, shellRect.height],
        shellScroll:[shell.scrollWidth, shell.clientWidth],
        appBarRect:childRect(".app-bar"),
        droRect:childRect(".dro"),
        transportRect:childRect(".transport")
      });
    }, 250);
  }

  function apply(environment) {
    var env = environment || global;
    var doc = env.document;
    if (!doc || !doc.documentElement) return null;
    var coarse = typeof env.matchMedia === "function" &&
      env.matchMedia("(pointer: coarse)").matches;
    var layoutWidth = Number(env.innerWidth) || 0;
    var layoutHeight = Number(env.innerHeight) || 0;
    var visual = env.visualViewport || {};
    var screen = env.screen || {};
    var screenWidth = Number(screen.width) || 0;
    var screenHeight = Number(screen.height) || 0;
    var locationText = String(
      env.location && (env.location.href || env.location.search) || ""
    );
    var diagnosticRequested =
      /[?&#]hmiDiag=1(?:[&#]|$)/.test(locationText);
    var plan = planFor(
      layoutWidth,
      layoutHeight,
      coarse,
      Number(visual.width) || layoutWidth,
      Number(visual.height) || layoutHeight
    );
    var reportData = {
      plan:plan,
      inner:[layoutWidth, layoutHeight],
      outer:[Number(env.outerWidth) || 0, Number(env.outerHeight) || 0],
      screen:[screenWidth, screenHeight],
      available:[Number(screen.availWidth) || 0, Number(screen.availHeight) || 0],
      visual:[Number(visual.width) || 0, Number(visual.height) || 0, Number(visual.scale) || 0],
      visualOffset:[Number(visual.offsetLeft) || 0, Number(visual.offsetTop) || 0],
      dpr:Number(env.devicePixelRatio) || 0,
      client:[Number(doc.documentElement.clientWidth) || 0, Number(doc.documentElement.clientHeight) || 0],
      coarse:coarse,
      hoverNone:typeof env.matchMedia === "function" &&
        env.matchMedia("(hover: none)").matches,
      touchPoints:Number(env.navigator && env.navigator.maxTouchPoints) || 0
    };
    if (coarse || diagnosticRequested) {
      reportClient(env, reportData);
    }
    if (!plan) {
      clear(doc);
      if (diagnosticRequested) {
        diagnostic(env, reportData);
      }
      return null;
    }
    if (diagnosticRequested) {
      clear(doc);
      diagnostic(env, reportData);
      return plan;
    }
    var root = doc.documentElement;
    root.style.setProperty("--phone-fit-scale", plan.scale.toFixed(6));
    root.style.setProperty("--phone-fit-width", plan.width + "px");
    root.style.setProperty(
      "--phone-fit-height",
      plan.height.toFixed(3) + "px"
    );
    root.classList.add("phone-fit-active");
    root.setAttribute("data-phone-fit-mode", plan.mode);
    reportAfterLayout(env, reportData);
    return plan;
  }

  if (typeof global.addEventListener === "function") {
    global.addEventListener("resize", function () { apply(global); });
    global.addEventListener("orientationchange", function () { apply(global); });
  }
  apply(global);

  global.XYThetaViewportFit = {
    apply: apply,
    _test: {planFor: planFor}
  };
})(window);
