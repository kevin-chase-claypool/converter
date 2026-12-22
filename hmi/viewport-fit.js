/* Normalize coarse-pointer devices that are laid out with a wide mobile viewport. */
(function (global) {
  "use strict";

  var TARGET_WIDTH = 480;

  function planFor(width, height, coarsePointer) {
    if (!coarsePointer || width <= 600 || width > 1200 || height <= 0 ||
        height <= width * 1.1) {
      return null;
    }
    if (width >= 700 && width <= 720 && height >= 1200) {
      return null;
    }
    var scale = Math.min(width / TARGET_WIDTH, height / 600);
    if (scale <= 1.001) return null;
    return {
      scale:scale,
      width:TARGET_WIDTH,
      height:height / scale
    };
  }

  function clear(doc) {
    var root = doc && doc.documentElement;
    if (!root) return;
    root.classList.remove("phone-fit-active");
    root.style.removeProperty("--phone-fit-scale");
    root.style.removeProperty("--phone-fit-width");
    root.style.removeProperty("--phone-fit-height");
  }

  function apply(environment) {
    var env = environment || global;
    var doc = env.document;
    if (!doc || !doc.documentElement) return null;
    var coarse = typeof env.matchMedia === "function" &&
      env.matchMedia("(pointer: coarse)").matches;
    var plan = planFor(
      Number(env.innerWidth) || 0,
      Number(env.innerHeight) || 0,
      coarse
    );
    if (!plan) {
      clear(doc);
      return null;
    }
    var root = doc.documentElement;
    root.style.setProperty("--phone-fit-scale", plan.scale.toFixed(6));
    root.style.setProperty("--phone-fit-width", plan.width + "px");
    root.style.setProperty(
      "--phone-fit-height",
      plan.height.toFixed(3) + "px"
    );
    root.classList.add("phone-fit-active");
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
