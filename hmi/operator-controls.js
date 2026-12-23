/* Shared operator-control policy and same-origin requests for both HMI views. */
(function (global) {
  "use strict";

  var startableStates = ["Uploaded", "Validated", "Ready", "Stopped"];
  var packagePrintStates = [
    "Queued", "Blocked", "InProgress", "AwaitingPenChange"
  ];
  var runtimeActions = [
    "hold", "pause-after-stroke", "resume", "stop"
  ];
  var commissioningPaths = {
    "home-register":"/api/sender/controller/commissioning/home-register",
    "pen-up-park":"/api/sender/controller/commissioning/pen-up-park"
  };

  function status(snapshot) {
    return snapshot && snapshot.status && typeof snapshot.status === "object" ?
      snapshot.status : {};
  }

  function runtime(snapshot) {
    var value = status(snapshot).runtimeControls;
    return value && typeof value === "object" ? value : null;
  }

  function job(snapshot) {
    if (!snapshot) return null;
    return snapshot.activeJob || snapshot.latestJob || null;
  }

  function available(snapshot, enabled, busy) {
    if (!enabled || busy) return false;
    var service = status(snapshot);
    var capabilities = service.capabilities || {};
    return service.hasHardwareAuthority === true &&
      capabilities.canUseRuntimeControls === true &&
      runtime(snapshot) !== null;
  }

  function canStart(snapshot, enabled, busy) {
    if (!available(snapshot, enabled, busy) || snapshot.activeJob) return false;
    var service = status(snapshot);
    var capabilities = service.capabilities || {};
    var candidate = job(snapshot);
    var probe = snapshot.controllerProbe || {};
    return capabilities.canStartMotion === true &&
      candidate !== null &&
      startableStates.indexOf(candidate.state) >= 0 &&
      probe.connectionState === "Connected" &&
      probe.isFresh === true &&
      probe.controllerState === "Idle";
  }

  function canReprintPackage(snapshot, enabled, busy, packageId) {
    if (!available(snapshot, enabled, busy) || snapshot.activeJob) return false;
    var service = status(snapshot);
    var capabilities = service.capabilities || {};
    var probe = snapshot.controllerProbe || {};
    if (capabilities.canStartMotion !== true ||
        probe.connectionState !== "Connected" ||
        probe.isFresh !== true ||
        probe.controllerState !== "Idle") {
      return false;
    }
    var queue = snapshot.workQueue || {};
    var past = Array.isArray(queue.pastPrints) ? queue.pastPrints : [];
    var completed = past.some(function (item) {
      return item && item.id === packageId && item.state === "Completed";
    });
    if (!completed) return false;
    var pending = Array.isArray(queue.queue) ? queue.queue : [];
    if (pending.length === 0) return true;
    var head = pending[0];
    return !!head && head.reprintOfPackageId === packageId &&
      (head.state === "Queued" || head.state === "Blocked");
  }

  function canPrintPackage(snapshot, enabled, busy, packageId) {
    if (!available(snapshot, enabled, busy) || snapshot.activeJob) return false;
    var service = status(snapshot);
    var capabilities = service.capabilities || {};
    var probe = snapshot.controllerProbe || {};
    if (capabilities.canStartMotion !== true ||
        probe.connectionState !== "Connected" ||
        probe.isFresh !== true ||
        probe.controllerState !== "Idle" ||
        probe.activeOperation) {
      return false;
    }
    var queue = snapshot.workQueue || {};
    var pending = Array.isArray(queue.queue) ? queue.queue : [];
    var head = pending[0];
    var value = String(packageId || "");
    return !!head &&
      head.id === value &&
      packagePrintStates.indexOf(head.state) >= 0;
  }

  function canPause(snapshot, enabled, busy) {
    var controls = runtime(snapshot);
    return available(snapshot, enabled, busy) &&
      !!controls && controls.canPause === true;
  }

  function canPauseAfterStroke(snapshot, enabled, busy) {
    var controls = runtime(snapshot);
    return available(snapshot, enabled, busy) &&
      !!controls && controls.canPauseAfterStroke === true;
  }

  function canResume(snapshot, enabled, busy) {
    var controls = runtime(snapshot);
    return available(snapshot, enabled, busy) &&
      !!controls && controls.canResume === true;
  }

  function canStop(snapshot, enabled, busy) {
    var controls = runtime(snapshot);
    return available(snapshot, enabled, busy) &&
      !!controls && controls.canStop === true;
  }

  function canAdjustFeed(snapshot, enabled, busy) {
    var controls = runtime(snapshot);
    return available(snapshot, enabled, busy) &&
      !!controls && controls.canAdjustFeedOverride === true;
  }

  function canRunCommissioning(snapshot, enabled, busy) {
    if (!available(snapshot, enabled, busy) || snapshot.activeJob) return false;
    var service = status(snapshot);
    var capabilities = service.capabilities || {};
    var probe = snapshot.controllerProbe || {};
    return capabilities.canRunCommissioningActions === true &&
      probe.connectionState === "Connected" &&
      probe.isFresh === true &&
      probe.controllerState === "Idle" &&
      !probe.activeOperation;
  }

  function feedOverride(snapshot) {
    var controls = runtime(snapshot);
    var value = controls ? Number(controls.feedOverridePercent) : 100;
    if (!isFinite(value)) value = 100;
    return Math.max(10, Math.min(200, Math.round(value)));
  }

  function post(path, body) {
    var options = {
      method:"POST",
      cache:"no-store",
      headers:{Accept:"application/json"}
    };
    if (body !== null && body !== undefined) {
      options.headers["Content-Type"] = "application/json";
      options.body = JSON.stringify(body);
    }
    return global.fetch(path, options).then(function (response) {
      return response.text().then(function (text) {
        var data = {};
        try {
          data = text ? JSON.parse(text) : {};
        } catch (_error) {
          data = {};
        }
        if (!response.ok) {
          throw new Error(
            data.error || data.message ||
            "Operator control failed (" + response.status + ")"
          );
        }
        return data;
      });
    });
  }

  function requestFeedOverride(percent) {
    var target = Math.max(10, Math.min(200, Math.round(Number(percent) || 100)));
    return post(
      "/api/sender/controller/runtime/feed-override",
      {percent:target}
    );
  }

  function requestRuntimeAction(action) {
    if (runtimeActions.indexOf(action) < 0) {
      return Promise.reject(new Error("Unsupported runtime action"));
    }
    return post("/api/sender/controller/runtime/" + action);
  }

  function requestCommissioningAction(action) {
    if (!Object.prototype.hasOwnProperty.call(commissioningPaths, action)) {
      return Promise.reject(new Error("Unsupported commissioning action"));
    }
    return post(commissioningPaths[action]);
  }

  function requestStartJob(jobId) {
    var value = String(jobId || "");
    if (!/^[A-Za-z0-9._-]{1,128}$/.test(value)) {
      return Promise.reject(new Error("Invalid job identifier"));
    }
    return post("/api/sender/jobs/" + encodeURIComponent(value) + "/start");
  }

  function requestReprintPackage(packageId) {
    var value = String(packageId || "");
    if (!/^[A-Za-z0-9._-]{1,128}$/.test(value)) {
      return Promise.reject(new Error("Invalid package identifier"));
    }
    return post(
      "/api/sender/work-queue/packages/" +
      encodeURIComponent(value) + "/reprint"
    );
  }

  function requestPrintPackage(packageId) {
    var value = String(packageId || "");
    if (!/^[A-Za-z0-9._-]{1,128}$/.test(value)) {
      return Promise.reject(new Error("Invalid package identifier"));
    }
    return post(
      "/api/sender/work-queue/packages/" +
      encodeURIComponent(value) + "/print"
    );
  }

  global.XYThetaOperatorControls = {
    job: job,
    runtime: runtime,
    available: available,
    canStart: canStart,
    canReprintPackage: canReprintPackage,
    canPrintPackage: canPrintPackage,
    canPause: canPause,
    canPauseAfterStroke: canPauseAfterStroke,
    canResume: canResume,
    canStop: canStop,
    canAdjustFeed: canAdjustFeed,
    canRunCommissioning: canRunCommissioning,
    feedOverride: feedOverride,
    requestFeedOverride: requestFeedOverride,
    requestRuntimeAction: requestRuntimeAction,
    requestCommissioningAction: requestCommissioningAction,
    requestStartJob: requestStartJob,
    requestReprintPackage: requestReprintPackage,
    requestPrintPackage: requestPrintPackage
  };
})(window);
