(function () {
  "use strict";

  var embedMonitor =
    /(?:^|[?&])embed=monitor(?:&|$)/.test(window.location.search || "");
  if (embedMonitor && document.body) {
    document.body.classList.add("embed-monitor");
  }

  var app = {
    section: "overview",
    connection: "connecting",
    connectionError: "",
    snapshot: null,
    diagnostics: null,
    integrity: null,
    diagnosticsError: "",
    diagnosticsLoading: false,
    diagnosticsQueued: false,
    network: null,
    brightness: null,
    battery: null,
    batteryError: "",
    timeoutMinutes: null,
    settingsError: "",
    runtimeControlsEnabled: false,
    commissioningMacrosEnabled: false,
    operator: {
      busy: false,
      error: "",
      confirmAction: "",
      confirmJobId: ""
    },
    camera: {
      status: null,
      error: "",
      loading: false,
      mode: "preview",
      zoom: 1,
      stillRevision: 0,
      streamRevision: 0,
      reconnectTimer: null
    }
  };

  var sections = {
    overview: {label:"Overview", icon:"▦", title:"Overview"},
    jobs: {label:"Jobs", icon:"▶", title:"Jobs and job history"},
    network: {label:"Network", icon:"⌁", title:"Network"},
    diagnostics: {label:"Diagnostics", icon:"◫", title:"Diagnostics"},
    camera: {label:"Camera", icon:"◎", title:"Camera"}
  };

  var content = document.getElementById("content");
  var nav = document.getElementById("desktop-nav");
  var pageTitle = document.getElementById("page-title");
  var batteryPill = document.getElementById("battery-pill");
  var connectionPill = document.getElementById("connection-pill");
  var lastUpdated = document.getElementById("last-updated");
  var runtimePolicyBadge = document.getElementById("runtime-policy-badge");
  var browserPolicyText = document.getElementById("browser-policy-text");
  var toastTimer;
  var livePreview = window.XYThetaLivePreview ?
    window.XYThetaLivePreview.create({
      document:document,
      window:window,
      previewUrl:previewUrl
    }) : null;
  var operatorControls = window.XYThetaOperatorControls || null;

  function previewUrl(job) {
    if (!job || !job.id) return "";
    return "/api/sender/jobs/" + encodeURIComponent(job.id) +
      "/preview.svg?revision=" + encodeURIComponent(job.revision || 0);
  }

  function escapeHtml(value) {
    return String(value === undefined || value === null ? "" : value).replace(/[&<>"']/g, function (c) {
      return {"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c];
    });
  }

  function fetchJson(path) {
    return fetch(path, {cache:"no-store"}).then(function (response) {
      if (!response.ok) throw new Error(path + " returned HTTP " + response.status);
      return response.json();
    });
  }

  function cameraState() {
    if (app.camera.error) return "Fault";
    return app.camera.status && app.camera.status.connectionState ||
      (app.camera.loading ? "Loading" : "Unreachable");
  }

  function cameraStateLabel(value) {
    return {
      Disabled:"Disabled",
      Unreachable:"Unreachable",
      Ready:"Ready",
      Streaming:"Streaming",
      Capturing:"Capturing",
      Stale:"Stale",
      Fault:"Fault",
      Loading:"Checking"
    }[value] || "Unavailable";
  }

  function cameraStateStyle(value) {
    if (value === "Ready" || value === "Streaming" || value === "Capturing") return "good";
    if (value === "Fault" || value === "Stale") return "bad";
    return "waiting";
  }

  function cameraSource() {
    var sources = app.camera.status && app.camera.status.sources;
    return Array.isArray(sources) && sources.length ? sources[0] : null;
  }

  function cameraCanCapture() {
    var state = cameraState();
    return app.camera.status && app.camera.status.enabled &&
      ["Ready", "Streaming", "Capturing"].indexOf(state) >= 0;
  }

  function cameraCanStream() {
    var state = cameraState();
    return app.camera.status && app.camera.status.enabled &&
      ["Ready", "Streaming"].indexOf(state) >= 0;
  }

  function cameraSignature(status, error) {
    if (!status) return "none:" + (error || "");
    var source = (status.sources && status.sources[0]) || {};
    return [
      status.enabled, status.connectionState, status.lastError, error,
      source.currentFrameRate,
      source.currentResolution && source.currentResolution.width,
      source.currentResolution && source.currentResolution.height
    ].join("|");
  }

  function loadCameraStatus(force) {
    if (app.camera.loading) return;
    app.camera.loading = true;
    var previous = cameraSignature(app.camera.status, app.camera.error);
    fetchJson("/api/camera/status").then(function (status) {
      var hadError = !!app.camera.error;
      app.camera.status = status || {};
      app.camera.error = "";
      if (hadError) app.camera.streamRevision += 1;
      clearTimeout(app.camera.reconnectTimer);
      app.camera.reconnectTimer = null;
    }).catch(function (error) {
      app.camera.error = error.message || "Camera adapter unavailable";
      scheduleCameraReconnect();
    }).finally(function () {
      app.camera.loading = false;
      if (force || previous !== cameraSignature(app.camera.status, app.camera.error)) {
        render();
      }
    });
  }

  function scheduleCameraReconnect() {
    if (app.camera.reconnectTimer) return;
    app.camera.reconnectTimer = setTimeout(function () {
      app.camera.reconnectTimer = null;
      if (app.section === "camera") loadCameraStatus(true);
    }, 5000);
  }

  function cameraPlaceholder(message) {
    return '<div class="camera-stage camera-placeholder"><div><b>Camera image unavailable</b><br><span>' +
      escapeHtml(message) + '</span></div></div>';
  }

  function cameraFeedClass() {
    return app.camera.zoom === 10 ? "camera-feed camera-zoom-10" :
      app.camera.zoom === 4 ? "camera-feed camera-zoom-4" :
      app.camera.zoom === 2 ? "camera-feed camera-zoom-2" : "camera-feed";
  }

  function cameraZoomButtons() {
    return '<div class="camera-zoom-buttons" role="group" aria-label="Machine camera digital zoom">' +
      [1, 2, 4, 10].map(function (zoom) {
        return '<button type="button" class="button' + (app.camera.zoom === zoom ? ' active' : '') +
          '" data-camera-zoom="' + zoom + '" aria-pressed="' + (app.camera.zoom === zoom ? 'true' : 'false') +
          '" title="Monitoring zoom only; raw stills are unchanged">' + zoom + '×</button>';
      }).join("") +
      '</div>';
  }

  function refreshCameraZoomStill() {
    if (app.camera.zoom <= 1 || app.camera.mode !== "preview" ||
        !cameraCanStream() || typeof Image !== "function") return;
    var image = content.querySelector && content.querySelector("[data-camera-zoom-still]");
    if (!image || image.dataset.zoomStillBusy === "true") return;
    image.dataset.zoomStillBusy = "true";
    var next = new Image();
    next.onload = function () {
      if (image.parentNode && image.parentNode.querySelector &&
          image.parentNode.querySelector("[data-camera-zoom-still]") === image) {
        image.src = next.src;
      }
      image.dataset.zoomStillBusy = "false";
    };
    next.onerror = function () {
      image.dataset.zoomStillBusy = "false";
    };
    next.src = "/api/camera/still?zoom=" + app.camera.zoom +
      "&capture=" + Date.now();
  }

  function cameraView() {
    var state = cameraState();
    if (state === "Loading") return cameraPlaceholder("Checking the Pi camera adapter.");
    if (state === "Disabled") return cameraPlaceholder("Disabled by root-controlled configuration. No camera request is being made.");
    if (state === "Stale") return cameraPlaceholder("The last device response is stale; this page will not present it as live.");
    if (state === "Fault" || state === "Unreachable") {
      return cameraPlaceholder(app.camera.error ||
        (app.camera.status && app.camera.status.lastError) ||
        "The camera adapter or ESP32-P4 endpoint is unavailable.");
    }
    if (app.camera.mode === "still") {
      if (!app.camera.stillRevision) return cameraPlaceholder("No still has been captured in this session.");
      return '<div class="camera-stage"><img class="' + cameraFeedClass() + '" data-camera-still alt="Latest still from the stationary camera" src="/api/camera/still?capture=' +
        encodeURIComponent(app.camera.stillRevision) + '"><span class="camera-stage-label">Last still · ' +
        escapeHtml(cameraStateLabel(state)) + '</span></div>';
    }
    if (app.camera.mode === "overlay") {
      return cameraPlaceholder("Calibration overlay is unavailable until camera registration is commissioned.");
    }
    if (cameraCanStream() && app.camera.zoom > 1) {
      return '<div class="camera-stage"><img class="' + cameraFeedClass() + '" data-camera-zoom-still alt="High-resolution zoomed view from the stationary camera" src="/api/camera/still?zoom=' +
        encodeURIComponent(app.camera.zoom) + '&capture=' + Date.now() +
        '"><span class="camera-stage-label">HQ capture zoom · ' + app.camera.zoom +
        '× · ~1 fps</span></div>';
    }
    if (cameraCanStream()) {
      return '<div class="camera-stage"><img class="' + cameraFeedClass() + '" data-camera-stream alt="Live MJPEG view from the stationary camera" src="/api/camera/stream?session=' +
        encodeURIComponent(app.camera.streamRevision) + '"><span class="camera-stage-label">Live MJPEG · ' +
        escapeHtml(cameraStateLabel(state)) + '</span></div>';
    }
    return cameraPlaceholder((app.camera.status && app.camera.status.lastError) || "Camera is not ready.");
  }

  function readySnapshot() {
    return app.snapshot || {status:null, activeJob:null, latestJob:null, workQueue:{queue:[],pastPrints:[],maximumPastPrints:10}, sequence:0, timestamp:""};
  }

  function loadRuntimePolicy() {
    fetchJson("/api/sender/runtime-policy").then(function (policy) {
      app.runtimeControlsEnabled = !!(policy && policy.runtimeControlsEnabled === true);
      app.commissioningMacrosEnabled = !!(policy && policy.commissioningMacrosEnabled === true);
      render();
    }).catch(function () {
      app.runtimeControlsEnabled = false;
      app.commissioningMacrosEnabled = false;
      render();
    });
  }

  function canStartOperator() {
    return !!operatorControls &&
      operatorControls.canStart(readySnapshot(), app.runtimeControlsEnabled, app.operator.busy);
  }

  function canReprintOperator(packageId) {
    return !!operatorControls &&
      operatorControls.canReprintPackage(
        readySnapshot(),
        app.runtimeControlsEnabled,
        app.operator.busy,
        packageId
      );
  }

  function canPrintOperator(packageId) {
    return !!operatorControls &&
      operatorControls.canPrintPackage(
        readySnapshot(),
        app.runtimeControlsEnabled,
        app.operator.busy,
        packageId
      );
  }

  function canPauseOperator() {
    return !!operatorControls &&
      operatorControls.canPause(readySnapshot(), app.runtimeControlsEnabled, app.operator.busy);
  }

  function canResumeOperator() {
    return !!operatorControls &&
      operatorControls.canResume(readySnapshot(), app.runtimeControlsEnabled, app.operator.busy);
  }

  function canStopOperator() {
    return !!operatorControls &&
      operatorControls.canStop(readySnapshot(), app.runtimeControlsEnabled, app.operator.busy);
  }

  function canAdjustFeedOperator() {
    return !!operatorControls &&
      operatorControls.canAdjustFeed(readySnapshot(), app.runtimeControlsEnabled, app.operator.busy);
  }

  function canRunCommissioningOperator() {
    return !!operatorControls &&
      app.commissioningMacrosEnabled &&
      operatorControls.canRunCommissioning(
        readySnapshot(),
        app.runtimeControlsEnabled,
        app.operator.busy
      );
  }

  function operatorFeedOverride() {
    return operatorControls ? operatorControls.feedOverride(readySnapshot()) : 100;
  }

  function operatorConfirming(action, job) {
    return !!job && app.operator.confirmAction === action &&
      app.operator.confirmJobId === job.id;
  }

  function operatorControlsMarkup(job) {
    if (!job) return "";
    var feed = operatorFeedOverride();
    var feedEnabled = canAdjustFeedOperator();
    var startable = canStartOperator();
    var resumable = canResumeOperator();
    var pausable = canPauseOperator();
    var stoppable = canStopOperator();
    var runtime = operatorControls ?
      operatorControls.runtime(readySnapshot()) || {} : {};
    var confirmingStart = operatorConfirming("start", job);
    var confirmingStop = operatorConfirming("stop", job);
    var startAction = resumable ? "resume" : "start";
    var startDisabled = resumable ? !resumable : !startable;
    var message = "";
    if (!app.runtimeControlsEnabled) {
      message = "Operator controls are disabled by the Pi HMI service.";
    } else if (!operatorControls) {
      message = "Operator-control client is unavailable.";
    } else if (app.operator.busy) {
      message = "Sending command to the Pi sender…";
    } else if (app.operator.error) {
      message = app.operator.error;
    } else if (confirmingStart) {
      message = "Confirm start after checking the paper, bed, toolhead and physical E-stop.";
    } else if (confirmingStop) {
      message = "Confirm controlled stop. This does not replace the physical E-stop.";
    } else if (runtime.pausedAfterStroke) {
      message = "Paused safely at a P115-confirmed pen-up. Resume continues without a mid-stroke hold.";
    } else if (runtime.pauseAfterStrokePending) {
      message = "Pause queued. Sender will finish this stroke and hold only after the next confirmed pen-clear.";
    } else if (startable) {
      message = job.name + " can be validated, preflighted and started.";
    } else if (resumable) {
      message = "Job is held and ready to resume.";
    } else if (pausable || stoppable) {
      message = "Feed override, safe Pause and Stop are available while the job is active.";
    } else {
      message = "No uploaded or active job is available for operator control.";
    }
    var startLabel = confirmingStart ? "Confirm start" :
      resumable ? "▶ Resume" : "▶ Start";
    var stopLabel = confirmingStop ? "Confirm stop" : "■ Stop";
    var pauseLabel = runtime.pausedAfterStroke ? "Paused at pen-up" :
      runtime.pauseAfterStrokePending ? "Pause queued…" : "Ⅱ Pause";
    return '<div class="operator-deck" data-operator-controls>' +
      '<div class="operator-feed">' +
        '<span class="operator-feed-value"><small>FEED OVERRIDE</small><b data-operator-feed-label>' +
          feed + '%</b></span>' +
        '<button type="button" class="button operator-step" data-operator-action="feed-down"' +
          (feedEnabled ? '' : ' disabled') + ' aria-label="Decrease feed override by 10 percent">−10</button>' +
        '<input type="range" min="10" max="200" step="1" value="' + feed +
          '" data-operator-feed aria-label="Feed override percentage"' +
          (feedEnabled ? '' : ' disabled') + '>' +
        '<button type="button" class="button operator-step" data-operator-action="feed-up"' +
          (feedEnabled ? '' : ' disabled') + ' aria-label="Increase feed override by 10 percent">+10</button>' +
        '<button type="button" class="button operator-step" data-operator-action="feed-reset"' +
          (feedEnabled ? '' : ' disabled') + '>100%</button>' +
      '</div>' +
      '<div class="operator-actions">' +
        '<button type="button" class="button operator-start" data-operator-action="' +
          startAction + '"' + (startDisabled ? ' disabled' : '') + '>' + startLabel + '</button>' +
        '<button type="button" class="button operator-pause" data-operator-action="pause"' +
          (pausable ? '' : ' disabled') + '>' + pauseLabel + '</button>' +
        '<button type="button" class="button operator-stop" data-operator-action="stop"' +
          (stoppable ? '' : ' disabled') + '>' + stopLabel + '</button>' +
      '</div>' +
      '<p class="operator-message' + (app.operator.error ? ' error' : '') +
        '" role="status">' + escapeHtml(message) + '</p>' +
    '</div>';
  }

  function commissioningMarkup() {
    var confirmingHome = app.operator.confirmAction === "commission-home";
    var confirmingPen = app.operator.confirmAction === "commission-pen";
    var enabled = canRunCommissioningOperator();
    var message = "";
    if (!app.runtimeControlsEnabled) {
      message = "Operator controls are disabled by the Pi HMI service.";
    } else if (!app.commissioningMacrosEnabled) {
      message = "Protected commissioning macros are disabled by the Pi HMI service.";
    } else if (!operatorControls) {
      message = "Operator-control client is unavailable.";
    } else if (app.operator.busy) {
      message = "Sending commissioning command to the Pi sender…";
    } else if (app.operator.error) {
      message = app.operator.error;
    } else if (confirmingHome) {
      message = "Confirm the bed is clear and the pen is lifted before running G65 P113 HOME + REGISTER.";
    } else if (confirmingPen) {
      message = "Confirm the bed and travel envelope are clear before running G65 P116 PEN UP + PARK.";
    } else if (enabled) {
      message = "Controller is connected, fresh and Idle. Home & Register includes pen-clear and is sufficient to print; Pen Up & Park is optional full retract/park. Both use a second confirmation click.";
    } else {
      message = "Requires hardware authority, commissioning capability, a connected fresh Idle controller and no active job.";
    }
    return '<div class="operator-deck commissioning-deck" data-commissioning-controls>' +
      '<div class="operator-actions">' +
        '<button type="button" class="button operator-start" data-operator-action="commission-home"' +
          ((enabled || confirmingHome) ? '' : ' disabled') + '>' +
          (confirmingHome ? "Confirm Home &amp; Register" : "Home &amp; Register (G65 P113)") +
        '</button>' +
        '<button type="button" class="button operator-stop" data-operator-action="commission-pen"' +
          ((enabled || confirmingPen) ? '' : ' disabled') + '>' +
          (confirmingPen ? "Confirm Pen Up &amp; Park" : "Pen Up &amp; Park (optional)") +
        '</button>' +
      '</div>' +
      '<p class="operator-message' + (app.operator.error ? ' error' : '') +
        '" role="status">' + escapeHtml(message) + '</p>' +
    '</div>';
  }

  function operatorRequest(operation, successMessage) {
    if (!operatorControls || app.operator.busy) return Promise.resolve(false);
    app.operator.busy = true;
    app.operator.error = "";
    render();
    return Promise.resolve().then(operation).then(function (data) {
      app.operator.busy = false;
      app.operator.confirmAction = "";
      app.operator.confirmJobId = "";
      if (data && typeof data.feedOverridePercent === "number") {
        var snapshot = readySnapshot();
        if (snapshot.status) snapshot.status.runtimeControls = data;
      } else if (data && Array.isArray(data.programs)) {
        var queueSnapshot = readySnapshot();
        if (queueSnapshot.workQueue &&
            Array.isArray(queueSnapshot.workQueue.queue)) {
          var replaced = false;
          queueSnapshot.workQueue.queue =
            queueSnapshot.workQueue.queue.map(function (item) {
              if (item && item.id === data.id) {
                replaced = true;
                return data;
              }
              return item;
            });
          if (!replaced && data.state !== "Completed") {
            queueSnapshot.workQueue.queue.push(data);
          }
        }
      } else if (data && data.id) {
        var snapshot = readySnapshot();
        if (snapshot.latestJob && snapshot.latestJob.id === data.id) {
          snapshot.latestJob = data;
        }
        if (snapshot.activeJob && snapshot.activeJob.id === data.id) {
          snapshot.activeJob = data;
        }
        if (["Starting", "Running", "Held"].indexOf(data.state) >= 0) {
          snapshot.activeJob = data;
        }
      }
      toast(successMessage);
      render();
      return true;
    }).catch(function (error) {
      app.operator.busy = false;
      app.operator.error = error.message || "Operator control unavailable";
      toast(app.operator.error);
      render();
      return false;
    });
  }

  function requestFeedOverride(percent) {
    if (!canAdjustFeedOperator()) return Promise.resolve(false);
    var target = Math.max(10, Math.min(200, Math.round(Number(percent) || 100)));
    return operatorRequest(
      function () { return operatorControls.requestFeedOverride(target); },
      "Feed override set to " + target + "%."
    );
  }

  function handleOperatorAction(action, job) {
    if (action === "commission-home" || action === "commission-pen") {
      if (!canRunCommissioningOperator()) return;
      var confirming = action === "commission-home" ?
        app.operator.confirmAction === "commission-home" :
        app.operator.confirmAction === "commission-pen";
      if (!confirming) {
        app.operator.confirmAction = action;
        app.operator.confirmJobId = "commissioning";
        app.operator.error = "";
        render();
        return;
      }
      operatorRequest(
        function () {
          return operatorControls.requestCommissioningAction(
            action === "commission-home" ?
              "home-register" : "pen-up-park"
          );
        },
        action === "commission-home" ?
          "Home & Register completed with a fresh Idle acknowledgement." :
          "Pen Up & Park completed with a fresh Idle acknowledgement."
      );
      return;
    }
    if (!job) return;
    if (action === "feed-down" || action === "feed-up" || action === "feed-reset") {
      var target = action === "feed-reset" ?
        100 : operatorFeedOverride() + (action === "feed-down" ? -10 : 10);
      requestFeedOverride(target);
      return;
    }
    if (action === "pause") {
      if (!canPauseOperator()) return;
      app.operator.confirmAction = "";
      app.operator.confirmJobId = "";
      operatorRequest(
        function () {
          return operatorControls.requestRuntimeAction("pause-after-stroke");
        },
        "Pause queued: Sender will hold after the next acknowledged pen-up."
      );
      return;
    }
    if (action === "resume") {
      if (!canResumeOperator()) return;
      app.operator.confirmAction = "";
      app.operator.confirmJobId = "";
      operatorRequest(
        function () { return operatorControls.requestRuntimeAction("resume"); },
        "Resume acknowledged by sender."
      );
      return;
    }
    if (action === "start" && canStartOperator()) {
      if (!operatorConfirming("start", job)) {
        app.operator.confirmAction = "start";
        app.operator.confirmJobId = job.id;
        app.operator.error = "";
        render();
        return;
      }
      operatorRequest(
        function () { return operatorControls.requestStartJob(job.id); },
        "Start acknowledged by sender."
      );
      return;
    }
    if (action === "stop" && canStopOperator()) {
      if (!operatorConfirming("stop", job)) {
        app.operator.confirmAction = "stop";
        app.operator.confirmJobId = job.id;
        app.operator.error = "";
        render();
        return;
      }
      operatorRequest(
        function () { return operatorControls.requestRuntimeAction("stop"); },
        "Stop acknowledged by sender."
      );
    }
  }

  function handleReprintPackage(packageId) {
    var packageRecord = workQueueSnapshot().pastPrints.find(function (item) {
      return item && item.id === packageId;
    });
    if (!packageRecord || !canReprintOperator(packageId)) return;
    if (!operatorConfirming("reprint", packageRecord)) {
      app.operator.confirmAction = "reprint";
      app.operator.confirmJobId = packageId;
      app.operator.error = "";
      render();
      return;
    }
    operatorRequest(
      function () { return operatorControls.requestReprintPackage(packageId); },
      "Reprint requested: fresh Y → C → M → K copy for " +
        packageRecord.name + " is validating and starting."
    );
  }

  function handlePrintPackage(packageId) {
    var packageRecord = workQueueSnapshot().queue.find(function (item) {
      return item && item.id === packageId;
    });
    if (!packageRecord || !canPrintOperator(packageId)) return;
    if (!operatorConfirming("print-package", packageRecord)) {
      app.operator.confirmAction = "print-package";
      app.operator.confirmJobId = packageId;
      app.operator.error = "";
      render();
      return;
    }
    operatorRequest(
      function () { return operatorControls.requestPrintPackage(packageId); },
      "Package print requested: Yellow starts first; one Home & Register covers all four channels; Cyan → Magenta → Black advance after verified completion and fresh safety."
    );
  }

  function currentJob() {
    var snapshot = readySnapshot();
    return snapshot.activeJob || snapshot.latestJob;
  }

  function jobList() {
    if (app.diagnostics && Array.isArray(app.diagnostics.jobs)) return app.diagnostics.jobs;
    return [];
  }

  function workQueueSnapshot() {
    var queue=readySnapshot().workQueue;
    if(!queue||!Array.isArray(queue.queue)||!Array.isArray(queue.pastPrints)){
      return {queue:[],pastPrints:[],maximumPastPrints:10};
    }
    return queue;
  }

  function queuePackageLabel(state) {
    return {Queued:"Queued",InProgress:"In progress",Blocked:"Blocked",Completed:"Completed",AwaitingPenChange:"Pen change"}[state] || state;
  }

  function queuePackageStyle(state) {
    return state==="Completed"?"good":state==="Blocked"?"bad":state==="InProgress"||state==="AwaitingPenChange"?"waiting":"";
  }

  function queueProgramStyle(state) {
    return state==="Completed"?" complete":
      state==="Running"||state==="Ready"||state==="Validated"||state==="Starting"?" current":
      state==="Stopped"||state==="Faulted"||state==="Interrupted"?" blocked":
      state==="Held"?" held":"";
  }
  function queueExecutionNote(pkg,isPast,programs) {
    if(isPast)return "";
    if(pkg.state==="AwaitingPenChange"){
      var nextProgram=programs.find(function(program){return program.channel===pkg.currentChannel;});
      return '<small class="queue-mode">Previous channel complete and parked · install '+
        escapeHtml(nextProgram&&nextProgram.label?nextProgram.label:pkg.currentChannel||"next")+
        ' pen · confirm to continue.</small>';
    }
    if(pkg.autoPrintBlockedReason){
      return '<small class="queue-mode blocked">Auto-print blocked: '+escapeHtml(pkg.autoPrintBlockedReason)+'</small>';
    }
    if(pkg.autoPrintArmed){
      return '<small class="queue-mode">Auto-print armed · one registration · clears and parks between channels'+
        (pkg.penChangeMode==="Manual"?" · stops for the next pen change.":" · advances after verified completion and fresh safety.")+'</small>';
    }
    var manual=Number(pkg.completedPrograms||0)>0||programs.some(function(program){
      return program.state!=="Uploaded"&&program.state!=="Completed";
    });
    return '<small class="queue-mode">'+(manual
      ? "Manual start · next channel is not automatic."
      : "Upload only · waiting for a print request.")+'</small>';
  }

  function queuePackageMarkup(pkg,index,isPast) {
    var programs=Array.isArray(pkg.programs)?pkg.programs:[];
    var current=isPast?null:pkg.currentChannel;
    var executionNote=queueExecutionNote(pkg,isPast,programs);
    var steps=programs.map(function(program){
      var active=current&&current===program.channel?" current":"";
      return '<span class="queue-step'+queueProgramStyle(program.state)+active+'"><b>'+
        escapeHtml(program.channel)+'</b><small>'+escapeHtml(stateLabel(program.state))+'</small></span>';
    }).join('<span class="queue-arrow" aria-hidden="true">→</span>');
    var timing=isPast
      ? '<small>Completed '+escapeHtml(dateLabel(pkg.completedAt))+'</small>'
      : '<small>Next '+escapeHtml(current||"—")+' · '+Number(pkg.completedPrograms||0)+' / '+Number(pkg.totalPrograms||4)+' complete</small>';
    var packageEta=isPast?"":'<small class="queue-eta" data-package-eta="'+
      escapeHtml(pkg.id)+'">'+escapeHtml(packageEtaLabel(pkg))+'</small>';
    var packagePrint="";
    if(!isPast){
      var confirmingPrint=operatorConfirming("print-package",pkg);
      var printEnabled=canPrintOperator(pkg.id);
      var printLabel=pkg.state==="Queued"
        ? (confirmingPrint?"Confirm start package print":"▶ Start package print")
        : pkg.state==="AwaitingPenChange"
          ? (confirmingPrint?
              "Confirm "+escapeHtml(pkg.currentChannel||"next")+" pen and start":
              "✓ Confirm pen change · Start "+escapeHtml(pkg.currentChannel||"next"))
        : (confirmingPrint?"Confirm resume package print":"↻ Resume package print");
      var printNote=index>0
        ? "Waiting for the package ahead in the FIFO queue."
        : "Requires enabled operator controls, hardware authority, a fresh connected Idle controller and no active job.";
      packagePrint='<div class="queue-reprint-row queue-print-row"><button type="button" class="button queue-reprint queue-package-action" data-print-package="'+
        escapeHtml(pkg.id)+'"'+(printEnabled?'':' disabled')+'>'+printLabel+'</button></div>'+
        (confirmingPrint
          ? (pkg.state==="AwaitingPenChange"
              ? '<small class="queue-reprint-note queue-action-note">Previous channel is complete, clear, and parked. Install '+
                escapeHtml(pkg.currentChannel||"the next")+' pen, then confirm. Home & Register is not repeated. Physical E-stop remains independent.</small>'
              : '<small class="queue-reprint-note queue-action-note">Yellow first; one Home & Register covers all four channels; each channel clears and parks before the next. C → M → K advance only after verified completion and fresh safety. Physical E-stop remains independent.</small>')
          : (!printEnabled&&printNote
            ? '<small class="queue-reprint-note queue-action-note">'+escapeHtml(printNote)+'</small>'
            : ''));
    }
    var reprint="";
    if(isPast){
      var confirming=app.operator&&app.operator.confirmAction==="reprint"&&
        app.operator.confirmJobId===pkg.id;
      var reprintEnabled=canReprintOperator(pkg.id);
      reprint='<div class="queue-reprint-row"><button type="button" class="button queue-reprint"'+
        ' data-reprint-package="'+escapeHtml(pkg.id)+'"'+(reprintEnabled?'':' disabled')+'>'+
        (confirming?'Confirm reprint':'↻ Reprint')+'</button></div>'+
        (confirming?'<small class="queue-reprint-note">Confirm after checking paper, bed, toolhead and physical E-stop.</small>':'');
    }
    return '<article class="queue-package'+(index===0&&!isPast?' head':'')+'">'+
      '<header><div><strong>'+escapeHtml(pkg.name)+'</strong><small>'+
        escapeHtml((pkg.order||[]).join(" → "))+' · '+escapeHtml(pkg.profileId||"")+'</small></div>'+
        badge(queuePackageLabel(pkg.state),queuePackageStyle(pkg.state))+'</header>'+
      '<div class="queue-steps" aria-label="Print order '+escapeHtml((pkg.order||[]).join(" then "))+'">'+steps+'</div>'+
      timing+executionNote+packageEta+packagePrint+reprint+'</article>';
  }

  function workQueueBody(items,isPast,emptyText) {
    if(!items.length) return '<div class="empty-state"><div><b>No packages</b><br><span>'+emptyText+'</span></div></div>';
    return '<div class="queue-list">'+items.map(function(pkg,index){
      return queuePackageMarkup(pkg,index,isPast);
    }).join("")+'</div>';
  }

  function modeLabel(mode) {
    if (mode === "XYOnly") return "XY only";
    if (mode === "XThetaYTheta") return "Xθ / Yθ";
    return "Unavailable";
  }

  function stateLabel(value) {
    return value ? String(value).replace(/([a-z])([A-Z])/g, "$1 $2") : "Unavailable";
  }

  function dateLabel(value) {
    if (!value) return "Not reported";
    var date = new Date(value);
    return isFinite(date.getTime()) ? date.toLocaleString() : String(value);
  }

  function durationLabel(seconds) {
    if (seconds === null || seconds === undefined || !isFinite(Number(seconds))) return "Unavailable";
    var value = Math.max(0, Math.round(Number(seconds)));
    var hours = Math.floor(value / 3600);
    var minutes = Math.floor((value % 3600) / 60);
    var remaining = value % 60;
    return (hours ? hours + "h " : "") + (minutes ? minutes + "m " : "") + remaining + "s";
  }

  function elapsedSeconds(job) {
    if (!job || !job.startedAt) return null;
    var end = job.finishedAt ? new Date(job.finishedAt).getTime() : Date.now();
    var start = new Date(job.startedAt).getTime();
    if (!isFinite(start) || !isFinite(end)) return null;
    return Math.max(0, Math.floor((end - start) / 1000));
  }

  function bytesLabel(value) {
    if (value === null || value === undefined || !isFinite(Number(value))) return "Unavailable";
    var bytes = Number(value);
    if (bytes >= 1024 * 1024 * 1024) return (bytes / (1024 * 1024 * 1024)).toFixed(2) + " GiB";
    if (bytes >= 1024 * 1024) return (bytes / (1024 * 1024)).toFixed(1) + " MiB";
    if (bytes >= 1024) return (bytes / 1024).toFixed(1) + " KiB";
    return bytes + " B";
  }

  function shortHash(value) {
    return value ? String(value).slice(0, 12) + "…" : "Unavailable";
  }

  function statusLabel() {
    if (app.connection === "connected") return "Live";
    if (app.connection === "reconnecting") return "Reconnecting";
    if (app.connection === "offline") return "Unavailable";
    return "Connecting";
  }

  function statusClass() {
    if (app.connection === "connected") return "good";
    if (app.connection === "offline") return "bad";
    return "waiting";
  }

  function batteryView() {
    var data = app.battery;
    if (!data || data.available !== true || typeof data.percent !== "number") {
      return {
        available: false,
        label: "Battery —",
        detail: app.batteryError || (data && data.error) || "Battery status unavailable",
        kind: "waiting",
        charging: false
      };
    }
    var percent = Math.max(0, Math.min(100, Number(data.percent)));
    var charging = data.charging === true;
    var stale = data.stale === true;
    var kind = stale ? "waiting" : percent < 20 ? "bad" : charging ? "good" :
      percent < 50 ? "waiting" : "good";
    var detail = percent.toFixed(1) + "% · " + (charging ? "charging" : "on battery");
    if (typeof data.voltage_volts === "number") {
      detail += " · " + data.voltage_volts.toFixed(3) + " V";
    }
    if (typeof data.age_seconds === "number") {
      detail += " · updated " + Math.round(data.age_seconds) + " s ago";
    }
    if (stale) detail += " · stale";
    return {
      available: true,
      label: "Battery " + Math.round(percent) + "%" +
        (charging ? " · Charging" : "") + (stale ? " · Stale" : ""),
      detail: detail,
      kind: kind,
      charging: charging
    };
  }

  function card(title, body, classes) {
    return '<section class="card ' + (classes || "") + '"><div class="card-header"><h2>' +
      escapeHtml(title) + '</h2></div>' + body + '</section>';
  }

  function meta(rows) {
    return '<dl class="meta-grid">' + rows.map(function (row) {
      return '<dt>' + escapeHtml(row[0]) + '</dt><dd>' + row[1] + '</dd>';
    }).join("") + '</dl>';
  }

  function badge(label, style) {
    return '<span class="data-badge ' + (style || "") + '">' + escapeHtml(label) + '</span>';
  }

  function progress(value) {
    if (value === null || value === undefined || !isFinite(Number(value))) {
      return '<div class="job-progress unknown"><div></div></div><span class="small muted">Progress not reported by the transport.</span>';
    }
    var normalized = Math.max(0, Math.min(100, Number(value)));
    return '<div class="job-progress" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="' +
      normalized + '"><div style="width:' + normalized + '%"></div></div><span class="small muted">' +
      normalized + '% reported</span>';
  }

  function jobPreview(job, live) {
    if (!job || !job.id) return "";
    if (live) {
      return '<div class="job-preview live-preview" data-live-preview role="group" aria-label="Interactive live toolpath preview for ' +
        escapeHtml(job.name) + '. Use the mouse wheel or pinch to zoom and drag to pan."><div class="live-preview-placeholder">Loading live path…</div></div>';
    }
    return '<img class="job-preview" alt="Toolpath preview for ' +
      escapeHtml(job.name) + '" src="' + escapeHtml(previewUrl(job)) + '">';
  }

  function jobCard(job) {
    if (!job) {
      return '<div class="empty-state"><div><b>No job loaded</b><br><span>The Pi sender has not published a job.</span></div></div>';
    }
    var stateStyle = job.state === "Faulted" || job.state === "Interrupted" ? "bad" :
      job.state === "Held" ? "waiting" : "good";
    return '<div class="job-heading"><div><h3>' + escapeHtml(job.name) + '</h3>' +
      '<span class="small muted">' + escapeHtml(job.profileId) + '</span></div>' +
      badge(stateLabel(job.state), stateStyle) + '</div>' +
      '<div class="metric-strip compact">' +
        metric("Bed motion", modeLabel(job.motionMode)) +
        metric("Estimated", durationLabel(job.estimatedDurationSeconds)) +
        metric("Elapsed", durationLabel(elapsedSeconds(job))) +
        metric("Revision", String(job.revision || 0)) +
      '</div>' +
      progress(job.progressPercent) +
      meta([
        ["File identity", escapeHtml(shortHash(job.sha256))],
        ["Program size", bytesLabel(job.sizeBytes)],
        ["Line count", Number(job.lineCount || 0).toLocaleString()],
        ["Created", escapeHtml(dateLabel(job.createdAt))],
        ["Started", escapeHtml(dateLabel(job.startedAt))],
        ["Finished", escapeHtml(dateLabel(job.finishedAt))]
      ]) +
      jobPreview(job);
  }

  function metric(label, value, attribute) {
    return '<div class="live-metric"><small>' + escapeHtml(label) + '</small><b' +
      (attribute ? " " + attribute : "") + '>' + escapeHtml(value) + '</b></div>';
  }

  function controllerProbe() {
    var snapshot = readySnapshot();
    return snapshot.controllerProbe ||
      (app.diagnostics && app.diagnostics.controllerProbe) || {};
  }

  function remainingLabel(job) {
    if (!job) return "—";
    if (job.state === "Completed") return "Done";
    if (job.state !== "Starting" && job.state !== "Running" &&
        job.state !== "Held") {
      return "—";
    }
    var estimator = window.XYThetaEtaEstimator;
    if (estimator && typeof estimator.estimate === "function") {
      var result = estimator.estimate(
        job,
        controllerProbe(),
        Date.now()
      );
      if (result.remainingSeconds === null ||
          !isFinite(result.remainingSeconds)) {
        return "Unavailable";
      }
      return result.remainingSeconds > 0 ?
        durationLabel(result.remainingSeconds) : "Estimate reached";
    }
    var estimate = Number(job.estimatedDurationSeconds);
    var elapsed = elapsedSeconds(job);
    if (!job.estimatedDurationSeconds || !isFinite(estimate) ||
        estimate <= 0 || elapsed === null) {
      return "Unavailable";
    }
    var remaining = estimate - elapsed;
    return remaining > 0 ? durationLabel(remaining) : "Estimate reached";
  }

  function executionTelemetryLabel(probe) {
    if (!probe) return "";
    var parts = [];
    if (probe.activeJobStreamPhase) {
      parts.push(stateLabel(probe.activeJobStreamPhase));
    }
    if (probe.activeJobCommandKind) {
      parts.push(stateLabel(probe.activeJobCommandKind));
    }
    if (probe.activeJobPausedAfterStroke) {
      parts.push("paused at pen-up");
    } else if (probe.activeJobPauseAfterStrokePending) {
      parts.push("pause after stroke queued");
    }
    if (probe.activeJobCommandIndex !== null &&
        probe.activeJobCommandIndex !== undefined) {
      parts.push(
        "command " + Number(probe.activeJobCommandIndex).toLocaleString() +
        (probe.activeJobTotalCommands ?
          " / " + Number(probe.activeJobTotalCommands).toLocaleString() : "")
      );
    }
    var rate = Number(probe.activeJobCommandsPerSecond);
    if (isFinite(rate) && rate > 0) {
      parts.push(rate.toFixed(1) + " commands/s");
    }
    var latency = Number(probe.activeJobAcknowledgementLatencyMs);
    if (isFinite(latency) && latency > 0) {
      parts.push(Math.round(latency) + " ms acknowledgement");
    }
    return parts.join(" · ");
  }

  function projectedFinishLabel(job) {
    if (!job) return "Unavailable";
    if (job.state === "Completed") return dateLabel(job.finishedAt);
    var estimator = window.XYThetaEtaEstimator;
    if (estimator && typeof estimator.estimate === "function") {
      var result = estimator.estimate(
        job,
        controllerProbe(),
        Date.now()
      );
      if (result.remainingSeconds === null ||
          !isFinite(result.remainingSeconds)) {
        return "Unavailable";
      }
      return new Date(
        Date.now() + (result.remainingSeconds * 1000)
      ).toLocaleTimeString([], {hour:"numeric", minute:"2-digit"});
    }
    if (!job.startedAt || !job.estimatedDurationSeconds) return "Unavailable";
    var started = new Date(job.startedAt).getTime();
    var estimate = Number(job.estimatedDurationSeconds);
    if (!isFinite(started) || !isFinite(estimate) || estimate <= 0) {
      return "Unavailable";
    }
    var finish = new Date(started + (estimate * 1000));
    return finish.toLocaleTimeString([], {hour:"numeric", minute:"2-digit"});
  }

  function etaPhaseLabel(job) {
    var estimator = window.XYThetaEtaEstimator;
    if (!job || !estimator || typeof estimator.estimate !== "function") {
      return "";
    }
    var result = estimator.estimate(job, controllerProbe(), Date.now());
    var breakdown = result.phaseBreakdown || {};
    var order = ["draw", "travel", "tool", "dwell", "other"];
    var labels = {
      draw:"Drawing", travel:"Travel", tool:"Pen",
      dwell:"Dwell", other:"Other"
    };
    var parts = [];
    for (var index = 0; index < order.length; index++) {
      var seconds = Number(breakdown[order[index]]);
      if (isFinite(seconds) && seconds > 0) {
        parts.push(labels[order[index]] + " " + durationLabel(seconds));
      }
    }
    return parts.length ? "Phase ETA · " + parts.join(" · ") : "";
  }

  function packageSecondsPerCommand(pkg) {
    var totalSeconds = 0;
    var totalCommands = 0;
    (pkg.programs || []).forEach(function (program) {
      if (program.state !== "Completed" ||
          !program.startedAt || !program.finishedAt ||
          !(Number(program.lineCount) > 0)) return;
      var start = new Date(program.startedAt).getTime();
      var end = new Date(program.finishedAt).getTime();
      if (!isFinite(start) || !isFinite(end) || end <= start) return;
      totalSeconds += (end - start) / 1000;
      totalCommands += Number(program.lineCount);
    });
    return totalCommands > 0 ? totalSeconds / totalCommands : null;
  }

  function packageEtaLabel(pkg) {
    if (pkg.state === "Completed") return "";
    var estimator = window.XYThetaEtaEstimator;
    var active = currentJob();
    var secondsPerCommand = packageSecondsPerCommand(pkg);
    var remaining = 0;
    var programs = pkg.programs || [];
    for (var index = 0; index < programs.length; index++) {
      var program = programs[index];
      if (program.state === "Completed") continue;
      if (active && active.id === program.jobId &&
          estimator && typeof estimator.estimate === "function") {
        var estimate = estimator.estimate(
          active, controllerProbe(), Date.now());
        if (estimate.remainingSeconds !== null &&
            isFinite(estimate.remainingSeconds)) {
          remaining += Math.max(0, estimate.remainingSeconds);
          continue;
        }
      }
      var planned = Number(program.estimatedDurationSeconds);
      if (isFinite(planned) && planned > 0) {
        remaining += planned;
        continue;
      }
      if (secondsPerCommand !== null && Number(program.lineCount) > 0) {
        remaining += secondsPerCommand * Number(program.lineCount);
        continue;
      }
      return "Motion remaining estimate pending";
    }
    return "Estimated motion remaining " + durationLabel(remaining) +
      (pkg.penChangeMode === "Manual" ?
        " · pen-change waits excluded" : "");
  }

  function overviewProgressLabel(job) {
    if (!job) return "—";
    if (job.state === "Completed") return "Complete";
    if (typeof job.progressPercent === "number") {
      return job.progressPercent + "%";
    }
    if (job.state === "Starting" || job.state === "Running" ||
        job.state === "Held") {
      return "Live path";
    }
    return "Not reported";
  }

  function overviewSummary() {
    var snapshot = readySnapshot();
    var job = currentJob();
    var probe = controllerProbe();
    if (app.connection !== "connected") {
      return {
        style:"warn",
        title:"Monitor connection interrupted",
        message:"The display may be showing the last known state. Reconnecting automatically."
      };
    }
    if (job && job.state === "Faulted") {
      return {
        style:"bad",
        title:"Print stopped with a fault",
        message:job.name + " needs attention at the plotter."
      };
    }
    if (job && job.state === "Interrupted") {
      return {
        style:"bad",
        title:"Print was interrupted",
        message:job.name + " did not finish normally and requires recovery at the plotter."
      };
    }
    if (job && job.state === "Held") {
      return {
        style:"warn",
        title:"Print is paused",
        message:job.name + " is in feed hold and has not completed."
      };
    }
    if (snapshot.activeJob &&
        (job.state === "Starting" || job.state === "Running")) {
      if (probe.controllerState === "Alarm") {
        return {
          style:"bad",
          title:"Controller alarm during print",
          message:job.name + " is still the active job, but the controller reports Alarm."
        };
      }
      if (!probe.isFresh || probe.connectionState === "Disconnected") {
        return {
          style:"warn",
          title:"Print active; telemetry is stale",
          message:job.name + " has not been released by the Sender, but current controller feedback is unavailable."
        };
      }
      return {
        style:"good",
        title:"Printing now",
        message:(probe.activeOperation || ("Running " + job.name)) +
          ". Controller telemetry is fresh."
      };
    }
    if (probe.activeOperation) {
      return {
        style:"waiting",
        title:"Machine operation in progress",
        message:probe.activeOperation + ". No print job is active."
      };
    }
    if (job && job.state === "Completed") {
      return {
        style:"good",
        title:"Latest print completed",
        message:job.name + " finished " + dateLabel(job.finishedAt) + "."
      };
    }
    if (job && (job.state === "Uploaded" || job.state === "Validated" ||
        job.state === "Ready")) {
      return {
        style:"waiting",
        title:"Job is staged, not printing",
        message:job.name + " is " + stateLabel(job.state).toLowerCase() + "."
      };
    }
    if (!job) {
      return {
        style:"",
        title:"No current print",
        message:"The Sender has not published an active or recent job."
      };
    }
    return {
      style:"",
      title:"Machine is not printing",
      message:"Latest job state: " + stateLabel(job.state) + "."
    };
  }

  function overviewMetrics() {
    var job = currentJob();
    var summary = overviewSummary();
    return '<div class="metric-strip">' +
      metric("Print status", summary.title) +
      metric("Job", job ? stateLabel(job.state) : "None") +
      metric("Progress", overviewProgressLabel(job), "data-overview-progress") +
      metric("Elapsed", durationLabel(elapsedSeconds(job)), "data-overview-elapsed") +
      metric("Remaining", remainingLabel(job), "data-overview-remaining") +
    '</div>';
  }

  function overviewBrief() {
    var summary = overviewSummary();
    var telemetry = executionTelemetryLabel(controllerProbe());
    return '<section class="overview-brief ' + summary.style + '">' +
      '<div><small>Operator summary</small><h2>' + escapeHtml(summary.title) +
      '</h2><p>' + escapeHtml(summary.message) +
      (telemetry ? ' <span data-execution-telemetry>' +
        escapeHtml(telemetry) + '</span>' : '') +
      '</p></div>' +
      badge(summary.title, summary.style) + '</section>';
  }

  function overviewProgress(job) {
    if (!job) return "";
    if (job.state === "Completed") {
      return '<p class="small muted">Program completed.</p>';
    }
    if (typeof job.progressPercent === "number") {
      var normalized = Math.max(0, Math.min(100, job.progressPercent));
      return '<div class="job-progress" data-overview-progress-bar role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="' +
        normalized + '"><div data-overview-progress-fill style="width:' +
        normalized + '%"></div></div><span class="small muted" data-overview-progress-note>' +
        normalized + '% reported</span>';
    }
    if (job.state === "Starting" || job.state === "Running" ||
        job.state === "Held") {
      return '<div class="job-progress unknown" data-overview-progress-bar role="progressbar" aria-label="Job progress not reported"><div data-overview-progress-fill></div></div>' +
        '<span class="small muted" data-overview-progress-note>Progress cursor pending.</span>';
    }
    return "";
  }

  function overviewJobCard(job) {
    if (!job) {
      return '<div class="empty-state"><div><b>No current print</b><br><span>Active and most recently uploaded jobs appear here.</span></div></div>';
    }
    var stateStyle = job.state === "Faulted" || job.state === "Interrupted" ? "bad" :
      job.state === "Held" ? "waiting" : "good";
    return '<div class="job-heading"><div><h3>' + escapeHtml(job.name) + '</h3>' +
      '<span class="small muted">' + (job.startedAt
        ? "Started " + escapeHtml(dateLabel(job.startedAt))
        : "Not started") + '</span></div>' +
      badge(stateLabel(job.state), stateStyle) + '</div>' +
      '<div class="metric-strip compact">' +
        metric("Progress", overviewProgressLabel(job), "data-overview-progress") +
        metric("Elapsed", durationLabel(elapsedSeconds(job)), "data-overview-elapsed") +
        metric("Estimated total", durationLabel(job.estimatedDurationSeconds)) +
        metric("Projected finish", projectedFinishLabel(job), "data-overview-finish") +
      '</div>' +
      overviewProgress(job) +
      (etaPhaseLabel(job) ?
        '<p class="small muted" data-eta-phases>' +
          escapeHtml(etaPhaseLabel(job)) + '</p>' : '') +
      jobPreview(job, true) +
      '<p class="small muted overview-context">' +
        escapeHtml(modeLabel(job.motionMode)) + ' · ' +
        escapeHtml(job.profileId) + '</p>';
  }

  function overviewCameraCard() {
    if (!app.camera.status || !app.camera.status.enabled) return "";
    var state = cameraState();
    if (["Ready", "Streaming", "Capturing"].indexOf(state) >= 0) {
      return card("Machine camera",
        '<div class="camera-toolbar camera-overview-toolbar"><span>' +
        escapeHtml(cameraStateLabel(state)) + '</span>' + cameraZoomButtons() +
        '</div>' + cameraView(), "wide");
    }
    return card("Machine camera",
      '<div class="notice"><b>Camera unavailable.</b> ' +
      escapeHtml(app.camera.error || app.camera.status.lastError || cameraStateLabel(state)) +
      '</div>', "wide");
  }

  function controllerCard() {
    var diagnostics = app.diagnostics || {};
    var snapshot = readySnapshot();
    var status = snapshot.status || {};
    var probe = diagnostics.controllerProbe || {};
    return meta([
      ["Job transport controller", escapeHtml(status.controllerState || diagnostics.controllerState || "Unknown")],
      ["Read-only probe", probe.enabled ? escapeHtml(probe.connectionState || "Enabled") : "Disabled"],
      ["Probe endpoint", escapeHtml(probe.endpoint || "Not configured")],
      ["Observed controller", escapeHtml(probe.controllerState || "Unknown")],
      ["Probe fresh", probe.isFresh ? "Yes" : "No"],
      ["Last probe error", escapeHtml(probe.lastError || "None")]
    ]);
  }

  function storageCard() {
    var storage = app.diagnostics && app.diagnostics.storage || {};
    var integrity = app.integrity;
    return meta([
      ["Persisted jobs", String(storage.jobCount === undefined ? "Unknown" : storage.jobCount) + " / " + String(storage.maximumJobs || "?")],
      ["Stored bytes", bytesLabel(storage.storedBytes)],
      ["Storage quota", bytesLabel(storage.maximumStorageBytes)],
      ["Filesystem available", bytesLabel(storage.filesystemAvailableBytes)],
      ["Quarantine", String(storage.quarantineEntryCount === undefined ? "Unknown" : storage.quarantineEntryCount)],
      ["Integrity", integrity ? (integrity.allValid ? "All valid" : "Issues found") : "Not inspected"]
    ]);
  }

  function runtimeCard() {
    var runtime = app.diagnostics && app.diagnostics.runtime || {};
    return meta([
      ["Release", escapeHtml(runtime.buildId || "Unknown")],
      ["Operating system", escapeHtml(runtime.operatingSystem || "Unknown")],
      ["Runtime", escapeHtml(runtime.runtimeVersion || "Unknown")],
      ["Architecture", escapeHtml(runtime.processArchitecture || "Unknown")],
      ["Sender uptime", durationLabel(runtime.uptimeSeconds)],
      ["Process ID", runtime.processId === undefined ? "Unknown" : String(runtime.processId)]
    ]);
  }

  function networkState(network) {
    if (!network) return '<div class="empty-state">Network information is loading.</div>';
    function networkCard(title, info) {
      info = info || {};
      return '<div class="network-card"><header><strong>' + escapeHtml(title) + '</strong>' +
        badge(stateLabel(info.state || "unknown"), info.state === "connected" ? "good" : "waiting") +
        '</header>' + meta([
          ["Interface", escapeHtml(info.interface || "Unavailable")],
          ["Profile", escapeHtml(info.connection || "Unavailable")],
          ["Address mode", escapeHtml(info.mode || "Unknown")],
          ["IPv4 addresses", escapeHtml((info.ipv4 || []).join(", ") || "No address")],
          ["Gateway", escapeHtml(info.gateway || "None")],
          ["Cable carrier", typeof info.carrier === "boolean" ? (info.carrier ? "Connected" : "No cable") : "Unknown"]
        ]) + '</div>';
    }
    return '<div class="network-list">' +
      networkCard("Wi-Fi", network.wifi) +
      networkCard("Ethernet", network.ethernet) +
    '</div>';
  }

  function jobsTable() {
    var jobs = jobList();
    if (!jobs.length) {
      return '<div class="empty-state"><div><b>No persisted program records</b><br><span>Uploads from Converter V2 will appear here.</span></div></div>';
    }
    return '<div class="table-wrap"><table class="jobs-table"><thead><tr>' +
      '<th>Job</th><th>State</th><th>Mode</th><th>Revision</th><th>Lines</th>' +
      '<th>Created</th><th>Started</th><th>Finished</th>' +
      '</tr></thead><tbody>' + jobs.map(function (job) {
        return '<tr><td><b>' + escapeHtml(job.name) + '</b><small>' + escapeHtml(shortHash(job.sha256)) + '</small></td>' +
          '<td>' + badge(stateLabel(job.state), job.state === "Faulted" || job.state === "Interrupted" ? "bad" : "good") + '</td>' +
          '<td>' + escapeHtml(modeLabel(job.motionMode)) + '</td>' +
          '<td>' + String(job.revision || 0) + '</td>' +
          '<td>' + Number(job.lineCount || 0).toLocaleString() + '</td>' +
          '<td>' + escapeHtml(dateLabel(job.createdAt)) + '</td>' +
          '<td>' + escapeHtml(dateLabel(job.startedAt)) + '</td>' +
          '<td>' + escapeHtml(dateLabel(job.finishedAt)) + '</td></tr>';
      }).join("") + '</tbody></table></div>';
  }

  function integrityTable() {
    var entries = app.integrity && app.integrity.entries || [];
    if (!entries.length) return '<div class="empty-state">No persisted entries to inspect.</div>';
    return '<div class="table-wrap"><table class="jobs-table"><thead><tr>' +
      '<th>Job</th><th>Status</th><th>Manifest</th><th>Program</th><th>Size</th><th>SHA-256</th>' +
      '</tr></thead><tbody>' + entries.map(function (entry) {
        return '<tr><td><b>' + escapeHtml(entry.name || entry.jobId) + '</b><small>' + escapeHtml(entry.jobId) + '</small></td>' +
          '<td>' + badge(entry.status, entry.status === "Valid" ? "good" : "bad") + '</td>' +
          '<td>' + (entry.manifestPresent ? "Present" : "Missing") + '</td>' +
          '<td>' + (entry.programPresent ? "Present" : "Missing") + '</td>' +
          '<td>' + bytesLabel(entry.actualSizeBytes) + '</td>' +
          '<td>' + escapeHtml(shortHash(entry.actualSha256)) + '</td></tr>';
      }).join("") + '</tbody></table></div>';
  }

  function renderOverview() {
    var job = currentJob();
    if (embedMonitor) {
      return overviewBrief() + overviewMetrics() +
        (job
          ? card(
              "Live monitor preview",
              jobPreview(job, true),
              "wide"
            )
          : "") +
        overviewCameraCard();
    }
    return overviewBrief() + overviewMetrics() + '<div class="dashboard-grid">' +
      (job ? card("Operator controls", operatorControlsMarkup(job), "wide") : "") +
      card("Protected commissioning", commissioningMarkup(), "wide") +
      card("Current print", overviewJobCard(job), "wide") +
      overviewCameraCard() +
    '</div>';
  }

  function renderJobs() {
    var job = currentJob();
    var workQueue=workQueueSnapshot();
    return '<div class="dashboard-grid">' +
      card("Current sender job", jobCard(job) + operatorControlsMarkup(job), "wide") +
      card("Work queue",
        workQueueBody(workQueue.queue,false,"Converter V2 uploads CMYK sets here in Y → C → M → K order."),
        "wide") +
      card("Past prints · last " + Number(workQueue.maximumPastPrints||10),
        workQueueBody(workQueue.pastPrints,true,"Completed CMYK packages will roll into this last-10 history."),
        "wide") +
      card("Browser policy",
        '<div class="notice">Operator commands use fixed same-origin Pi proxy routes with no browser token. Raw G-code, controller settings, jog commands and owner-lease credentials never enter browser JavaScript.</div>',
        "wide") +
    '</div>';
  }

  function renderNetwork() {
    var battery = batteryView();
    return '<div class="dashboard-grid">' +
      card("Pi network interfaces", networkState(app.network), "wide") +
      card("Pi display settings", meta([
        ["Display brightness", app.brightness === null ? "Unavailable" : String(app.brightness) + " / 31"],
        ["Display timeout", app.timeoutMinutes === null ? "Unavailable" : String(app.timeoutMinutes) + " minutes"],
        ["HMI battery", escapeHtml(battery.detail)],
        ["Battery source", "X728 MAX17043 fuel gauge"],
        ["Settings path", app.settingsError ? escapeHtml(app.settingsError) : "Same-origin via HMI proxy"]
      ]), "third") +
      card("Remote access", meta([
        ["Browser", window.location.host],
        ["Transport", window.location.protocol === "https:" ? "Tailscale Serve HTTPS" : "Local HTTP"],
        ["HMI listener", "Pi loopback 8766"],
        ["Sender listener", "Pi loopback 8767"]
      ]), "third") +
      card("Machine Ethernet", meta([
        ["Planned Pi address", "10.10.10.10/24"],
        ["Controller", "10.10.10.2/24"],
        ["Camera", "10.10.10.20/24"],
        ["Switch status", app.network && app.network.ethernet && app.network.ethernet.state === "connected" ? "Connected" : "Awaiting installation"]
      ]), "third") +
    '</div>';
  }

  function renderDiagnostics() {
    var snapshot = readySnapshot();
    var diagnostics = app.diagnostics || {};
    var configuration = diagnostics.configuration || {};
    return '<div class="dashboard-grid">' +
      card("Monitor stream", meta([
        ["Event stream", escapeHtml(snapshot.streamId || "Not connected")],
        ["Sequence", String(snapshot.sequence || 0)],
        ["Event kind", escapeHtml(snapshot.eventKind || "Unavailable")],
        ["Last update", escapeHtml(dateLabel(snapshot.timestamp))],
        ["Connection error", escapeHtml(app.connectionError || "None")],
        ["Diagnostics refresh", escapeHtml(app.diagnosticsError || "Current")]
      ]), "wide") +
      card("Controller and probe", controllerCard(), "third") +
      card("Sender runtime", runtimeCard(), "third") +
      card("Storage", storageCard(), "third") +
      card("Configuration", meta([
        ["Service URL", escapeHtml(configuration.serviceUrl || "Unknown")],
        ["Maximum upload", bytesLabel(configuration.maximumJobBytes)],
        ["Persisted jobs", String(configuration.maximumPersistedJobs || "Unknown")],
        ["Storage quota", bytesLabel(configuration.maximumPersistedStorageBytes)],
        ["Owner lease TTL", configuration.ownerLeaseTtlSeconds ? configuration.ownerLeaseTtlSeconds + " seconds" : "Unknown"],
        ["Probe enabled", configuration.controllerProbeEnabled ? "Yes" : "No"]
      ]), "wide") +
      card("Persisted program records", jobsTable(), "wide") +
      card("Read-only integrity inspection", integrityTable(), "wide") +
      card("Support workflow",
        '<div class="notice">Converter V2 remains the only support-bundle and job-store repair surface. This browser can display integrity status but cannot quarantine, delete, or alter a job.</div>',
        "wide") +
    '</div>';
  }

  function renderCamera() {
    var state = cameraState();
    var status = app.camera.status;
    var source = cameraSource();
    var resolution = source && source.currentResolution ?
      source.currentResolution.width + "×" + source.currentResolution.height : "Unavailable";
    return '<div class="dashboard-grid">' +
      card("Stationary west-side camera",
        '<div class="camera-toolbar"><span>Status</span>' +
          badge(cameraStateLabel(state), cameraStateStyle(state)) +
          '<div class="camera-mode-buttons">' +
          '<button type="button" class="button' + (app.camera.mode === "preview" ? ' active' : '') +
            '" data-camera-action="preview">Preview</button>' +
          '<button type="button" class="button' + (app.camera.mode === "still" ? ' active' : '') +
            '" data-camera-action="still">Last still</button>' +
          '<button type="button" class="button' + (app.camera.mode === "overlay" ? ' active' : '') +
            '" data-camera-action="overlay">Overlay</button>' +
          '</div>' +
          cameraZoomButtons() + '</div>' +
          cameraView() +
          (app.camera.error || status && status.lastError ?
            '<div class="notice camera-error"><b>Camera error.</b> ' +
            escapeHtml(app.camera.error || status.lastError) + '</div>' : '') +
          '<div class="camera-actions">' +
          '<button type="button" class="button" data-camera-action="refresh">Refresh status</button>' +
          '<button type="button" class="button primary" data-camera-action="capture"' +
            (cameraCanCapture() ? '' : ' disabled') + '>Capture still</button>' +
          '</div>',
        "wide") +
      card("Camera device and stream",
        meta([
          ["Adapter state", badge(cameraStateLabel(state), cameraStateStyle(state))],
          ["Endpoint", escapeHtml(status && status.endpoint || "Configured on Pi")],
          ["Source", escapeHtml(source && source.name || "Source 0")],
          ["Resolution", escapeHtml(resolution)],
          ["Frame rate", source && source.currentFrameRate ? escapeHtml(source.currentFrameRate + " fps") : "Unavailable"],
          ["Last response", escapeHtml(dateLabel(status && status.lastResponseAt))]
        ]), "wide") +
      card("Live-view boundary",
        '<div class="notice">ESP32-P4 MJPEG → Pi loopback camera adapter → this same-origin HMI route through Tailscale Serve. Preview failure cannot affect sender or motion services, and camera readiness never grants machine authority.</div>',
        "wide") +
    '</div>';
  }

  function renderNav() {
    var markup = Object.keys(sections).map(function (key) {
      var section = sections[key];
      return '<button type="button" class="nav-button' + (app.section === key ? ' active' : '') +
        '" data-section="' + key + '"><span aria-hidden="true">' + section.icon +
        '</span><span>' + section.label + '</span></button>';
    }).join("");
    setMarkup(nav, markup);
  }

  function setMarkup(node, markup) {
    if (node.__desktopMarkup === markup) return false;
    node.__desktopMarkup = markup;
    node.innerHTML = markup;
    return true;
  }

  function overviewSnapshotSignature(snapshot) {
    if (!snapshot) return "";
    var job = snapshot.activeJob || snapshot.latestJob;
    var probe = snapshot.controllerProbe || {};
    return JSON.stringify({
      section:app.section,
      job:job?{
        id:job.id,
        name:job.name,
        profileId:job.profileId,
        state:job.state,
        revision:job.revision,
        motionMode:job.motionMode,
        estimatedDurationSeconds:job.estimatedDurationSeconds,
        startedAt:job.startedAt,
        finishedAt:job.finishedAt
      }:null,
      activeJobId:snapshot.activeJob && snapshot.activeJob.id || null,
      status:{
        hasHardwareAuthority:snapshot.status &&
          snapshot.status.hasHardwareAuthority === true,
        capabilities:snapshot.status && snapshot.status.capabilities || null,
        runtimeControls:snapshot.status && snapshot.status.runtimeControls || null
      },
      operator:{
        enabled:app.runtimeControlsEnabled,
        busy:app.operator.busy,
        error:app.operator.error || "",
        confirmAction:app.operator.confirmAction || "",
        confirmJobId:app.operator.confirmJobId || "",
        feed:operatorControls ?
          operatorControls.feedOverride(snapshot) : 100,
        canStart:operatorControls ?
          operatorControls.canStart(snapshot, app.runtimeControlsEnabled, app.operator.busy) : false,
        canPause:operatorControls ?
          operatorControls.canPause(snapshot, app.runtimeControlsEnabled, app.operator.busy) : false,
        canResume:operatorControls ?
          operatorControls.canResume(snapshot, app.runtimeControlsEnabled, app.operator.busy) : false,
        canStop:operatorControls ?
          operatorControls.canStop(snapshot, app.runtimeControlsEnabled, app.operator.busy) : false
      },
      controller:{
        connectionState:probe.connectionState,
        controllerState:probe.controllerState,
        isFresh:probe.isFresh,
        alarm:probe.controllerState === "Alarm",
        activeOperation:probe.activeOperation || null,
        lastError:probe.lastError || null
      },
      cameraEnabled:!!(app.camera.status && app.camera.status.enabled),
      cameraState:cameraState(),
      cameraError:app.camera.error || ""
    });
  }

  function updateOverviewClock() {
    if (app.section !== "overview" ||
        typeof content.querySelectorAll !== "function") return;
    var job = currentJob();
    var elapsed = document.querySelectorAll ?
      content.querySelectorAll("[data-overview-elapsed]") : [];
    var remaining = document.querySelectorAll ?
      content.querySelectorAll("[data-overview-remaining]") : [];
    var finish = document.querySelectorAll ?
      content.querySelectorAll("[data-overview-finish]") : [];
    var progressLabels = document.querySelectorAll ?
      content.querySelectorAll("[data-overview-progress]") : [];
    var progressBars = document.querySelectorAll ?
      content.querySelectorAll("[data-overview-progress-bar]") : [];
    var progressNotes = document.querySelectorAll ?
      content.querySelectorAll("[data-overview-progress-note]") : [];
    var elapsedText = durationLabel(elapsedSeconds(job));
    var remainingText = remainingLabel(job);
    var finishText = projectedFinishLabel(job);
    var execution = executionTelemetryLabel(controllerProbe());
    var executionLabels = document.querySelectorAll ?
      content.querySelectorAll("[data-execution-telemetry]") : [];
    var phaseEta = etaPhaseLabel(job);
    var phaseEtaLabels = document.querySelectorAll ?
      content.querySelectorAll("[data-eta-phases]") : [];
    for (var executionIndex = 0;
         executionIndex < executionLabels.length;
         executionIndex++) {
      executionLabels[executionIndex].textContent = execution;
    }
    for (var phaseIndex = 0;
         phaseIndex < phaseEtaLabels.length; phaseIndex++) {
      phaseEtaLabels[phaseIndex].textContent = phaseEta;
    }
    for (var index = 0; index < elapsed.length; index++) {
      elapsed[index].textContent = elapsedText;
    }
    for (var second = 0; second < remaining.length; second++) {
      remaining[second].textContent = remainingText;
    }
    for (var third = 0; third < finish.length; third++) {
      finish[third].textContent = finishText;
    }
    var rawProgress = job ? job.progressPercent : null;
    var numericProgress = typeof rawProgress === "number" &&
      isFinite(rawProgress);
    var progressText = numericProgress ?
      Math.max(0, Math.min(100, rawProgress)) + "%" : "Not reported";
    for (var fourth = 0; fourth < progressLabels.length; fourth++) {
      progressLabels[fourth].textContent = progressText;
    }
    for (var fifth = 0; fifth < progressBars.length; fifth++) {
      var bar = progressBars[fifth];
      bar.className = numericProgress ? "job-progress" : "job-progress unknown";
      if (numericProgress) {
        bar.setAttribute(
          "aria-valuenow",
          String(Math.max(0, Math.min(100, rawProgress)))
        );
      }
      var fill = bar.querySelector("[data-overview-progress-fill]");
      if (fill) {
        fill.style.width = numericProgress ?
          Math.max(0, Math.min(100, rawProgress)) + "%" : "";
      }
    }
    for (var sixth = 0; sixth < progressNotes.length; sixth++) {
      progressNotes[sixth].textContent = numericProgress ?
        Math.max(0, Math.min(100, rawProgress)) + "% reported" :
        "Progress cursor pending.";
    }
  }

  function syncLivePreview() {
    if (!livePreview || typeof content.querySelector !== "function") return;
    livePreview.update(
      content.querySelector("[data-live-preview]"),
      app.section === "overview" ? currentJob() : null,
      app.section === "overview" ? controllerProbe() : null
    );
  }

  function render() {
    var renderers = {
      overview: renderOverview,
      jobs: renderJobs,
      network: renderNetwork,
      diagnostics: renderDiagnostics,
      camera: renderCamera
    };
    renderNav();
    pageTitle.textContent = sections[app.section].title;
    var battery = batteryView();
    batteryPill.textContent = battery.label;
    batteryPill.className = "status-pill battery-pill " + battery.kind +
      (battery.charging ? " charging" : "");
    batteryPill.setAttribute("title", battery.detail);
    batteryPill.setAttribute("aria-label", "HMI " + battery.detail);
    connectionPill.textContent = statusLabel();
    connectionPill.className = "status-pill " + statusClass();
    runtimePolicyBadge.textContent = app.runtimeControlsEnabled ?
      "Operator controls" : "Monitor only";
    runtimePolicyBadge.className = "read-only-badge " +
      (app.runtimeControlsEnabled ? "enabled" : "");
    browserPolicyText.textContent = app.runtimeControlsEnabled ?
      "Authenticated operator controls use the Pi sender. Physical emergency stop remains independent." :
      "Live monitor only; operator controls are disabled by the Pi HMI service.";
    setMarkup(content, renderers[app.section]());
    updateOverviewClock();
    syncLivePreview();
    lastUpdated.textContent = app.snapshot && app.snapshot.timestamp
      ? "Last sender update " + dateLabel(app.snapshot.timestamp)
      : "Waiting for sender data";
  }

  function toast(message) {
    var element = document.getElementById("toast");
    element.textContent = message;
    element.classList.add("visible");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { element.classList.remove("visible"); }, 3000);
  }

  function loadSettings() {
    app.settingsError = "";
    Promise.all([
      fetchJson("/api/settings/status"),
      fetchJson("/api/settings/timeout")
    ]).then(function (results) {
      app.network = results[0];
      app.brightness = Number(results[0].brightness);
      app.timeoutMinutes = Number(results[1].minutes);
      render();
    }).catch(function (error) {
      app.settingsError = error.message || "Pi settings unavailable";
      render();
    });
  }

  function loadBattery() {
    app.batteryError = "";
    fetchJson("/api/settings/battery").then(function (data) {
      app.battery = data || null;
      render();
    }).catch(function (error) {
      app.batteryError = error.message || "Battery status unavailable";
      render();
    });
  }

  function loadSenderDiagnostics() {
    if (app.diagnosticsLoading) {
      app.diagnosticsQueued = true;
      return;
    }
    app.diagnosticsLoading = true;
    app.diagnosticsError = "";
    Promise.all([
      fetchJson("/api/sender/diagnostics"),
      fetchJson("/api/sender/storage/integrity")
    ]).then(function (results) {
      app.diagnostics = results[0];
      app.integrity = results[1];
    }).catch(function (error) {
      app.diagnosticsError = error.message || "Sender diagnostics unavailable";
    }).finally(function () {
      app.diagnosticsLoading = false;
      render();
      if (app.diagnosticsQueued) {
        app.diagnosticsQueued = false;
        loadSenderDiagnostics();
      }
    });
  }

  nav.addEventListener("click", function (event) {
    var button = event.target.closest("[data-section]");
    if (!button) return;
    app.section = button.dataset.section;
    render();
    if (app.section === "camera") loadCameraStatus(false);
  });

  content.addEventListener("click", function (event) {
    var zoomButton = event.target.closest("[data-camera-zoom]");
    if (zoomButton) {
      app.camera.zoom = Number(zoomButton.dataset.cameraZoom);
      render();
      return;
    }
    var printButton = event.target.closest("[data-print-package]");
    if (printButton) {
      if (!printButton.disabled) {
        handlePrintPackage(printButton.dataset.printPackage);
      }
      return;
    }
    var reprintButton = event.target.closest("[data-reprint-package]");
    if (reprintButton) {
      if (!reprintButton.disabled) {
        handleReprintPackage(reprintButton.dataset.reprintPackage);
      }
      return;
    }
    var operatorButton = event.target.closest("[data-operator-action]");
    if (operatorButton) {
      if (operatorButton.disabled) return;
      handleOperatorAction(operatorButton.dataset.operatorAction, currentJob());
      return;
    }
    var button = event.target.closest("[data-camera-action]");
    if (!button || button.disabled) return;
    var action = button.dataset.cameraAction;
    if (action === "refresh") {
      loadCameraStatus(true);
      return;
    }
    if (action === "capture") {
      if (!cameraCanCapture()) return;
      app.camera.mode = "still";
      app.camera.stillRevision = Date.now();
      render();
      return;
    }
    if (["preview", "still", "overlay"].indexOf(action) >= 0) {
      app.camera.mode = action;
      if (action === "still" && !app.camera.stillRevision && cameraCanCapture()) {
        app.camera.stillRevision = Date.now();
      }
      render();
    }
  });

  content.addEventListener("input", function (event) {
    var input = event.target;
    if (!input || !input.matches || !input.matches("[data-operator-feed]")) return;
    if (typeof content.querySelector !== "function") return;
    var label = content.querySelector("[data-operator-feed-label]");
    if (label) label.textContent = String(input.value) + "%";
  });

  content.addEventListener("change", function (event) {
    var input = event.target;
    if (!input || !input.matches || !input.matches("[data-operator-feed]")) return;
    requestFeedOverride(Number(input.value));
  });

  content.addEventListener("error", function (event) {
    var image = event.target;
    if (!image || typeof image.matches !== "function") return;
    if (image.matches("[data-camera-stream]")) {
      app.camera.error = "Live camera stream disconnected. Waiting for the Pi adapter.";
      scheduleCameraReconnect();
      render();
    } else if (image.matches("[data-camera-still]")) {
      toast("Camera still unavailable. Check the camera state and retry.");
    }
  }, true);

  document.getElementById("refresh-button").addEventListener("click", function () {
    loadSettings();
    loadSenderDiagnostics();
    loadCameraStatus(true);
    toast("Refreshing live monitor data.");
  });

  if (window.XYThetaSenderMonitor) {
    window.XYThetaSenderMonitor.create({
      onConnection: function (state, error) {
        app.connection = state || "offline";
        app.connectionError = error || "";
        render();
      },
      onSnapshot: function (snapshot) {
        if (!snapshot) return;
        var previousJob = currentJob();
        var previousProgress = previousJob ? previousJob.progressPercent : null;
        var previousState = previousJob ? previousJob.state : "";
        [snapshot.activeJob, snapshot.latestJob].forEach(function (job) {
          if (!job || (job.progressPercent !== null &&
              job.progressPercent !== undefined)) return;
          if (job.state === "Completed") {
            job.progressPercent = 100;
            return;
          }
          var activeProgress = snapshot.controllerProbe &&
            snapshot.controllerProbe.activeJobProgressPercent;
          if (typeof activeProgress === "number") {
            job.progressPercent = activeProgress;
          }
        });
        var incomingJob = snapshot.activeJob || snapshot.latestJob;
        var progressChanged =
          (incomingJob ? incomingJob.progressPercent : null) !== previousProgress;
        var previousSignature = overviewSnapshotSignature(app.snapshot);
        app.snapshot = snapshot;
        var nextJob = snapshot.activeJob || snapshot.latestJob;
        var packageConfirmation =
          app.operator.confirmAction === "print-package" ||
          app.operator.confirmAction === "reprint";
        if (packageConfirmation) {
          var queue = snapshot.workQueue || {};
          var packageItems = app.operator.confirmAction === "reprint" ?
            queue.pastPrints : queue.queue;
          if (!Array.isArray(packageItems) ||
              !packageItems.some(function (item) {
                return item && item.id === app.operator.confirmJobId;
              })) {
            app.operator.confirmAction = "";
            app.operator.confirmJobId = "";
          }
        } else if (app.operator.confirmJobId &&
            (!nextJob || nextJob.id !== app.operator.confirmJobId ||
             nextJob.state !== previousState)) {
          app.operator.confirmAction = "";
          app.operator.confirmJobId = "";
        }
        app.connection = "connected";
        app.connectionError = "";
        if (app.section === "overview" && previousSignature &&
            previousSignature === overviewSnapshotSignature(snapshot)) {
          lastUpdated.textContent = snapshot.timestamp
            ? "Last sender update " + dateLabel(snapshot.timestamp)
            : "Waiting for sender data";
          updateOverviewClock();
          syncLivePreview();
          if (progressChanged &&
              typeof content.querySelectorAll !== "function") {
            render();
          }
          return;
        }
        render();
      }
    });
  }

  render();
  loadRuntimePolicy();
  loadSettings();
  loadBattery();
  loadSenderDiagnostics();
  loadCameraStatus(false);
  if (typeof setInterval === "function") {
    setInterval(function () {
      updateOverviewClock();
      if (app.section === "camera" ||
          (app.section === "overview" && app.camera.status &&
           app.camera.status.enabled)) {
        loadCameraStatus(false);
      }
    }, 5000);
    setInterval(function () {
      refreshCameraZoomStill();
    }, 1000);
    setInterval(function () {
      loadBattery();
    }, 30000);
  }
})();
