/* XY-Theta portrait HMI — navigation/UI with typed operator proxy routes.
 * Live controls cover job runtime and explicitly enabled protected macros.
 * Any simulation is visibly labeled and never calls a hardware endpoint.
 */
(function () {
  "use strict";
  var pages = {
    home: ["Home", null],
    run: ["Run", "home"],
    jog: ["Jog", "home"],
    tools: ["Tools", "home"], register: ["Optical registration", "tools"],
    fiducials: ["Fiducial diagnostics", "tools"], camera: ["Camera", "tools"],
    pen: ["Pen tools", "tools"], frames: ["Coordinates", "tools"],
    settings: ["Pi settings", "tools"],
    inspect: ["Inspection", "home"], scan: ["Scan progress", "inspect"],
    sync: ["Windows sync", "inspect"], results: ["Results", "inspect"],
    profiles: ["Calibration profiles", "inspect"], system: ["System status", "home"]
  };
  var q = new URLSearchParams(window.location.search);
  var app = {
    demo: q.get("demo") === "1",
    page: "home",
    machine: "idle",
    stage: "ready",
    loaded: true,
    done: false,
    progress: 0,
    scanProgress: 0,
    regIndex: 0,
    positions: {X:0,Y:0,A:0,Z:0,B:0},
    override: 100,
    jogSystem: "pen",
    jogStep: 1,
    cameraMode: "preview",
    camera: {
      status: null,
      loading: false,
      error: "",
      stillRevision: 0,
      streamRevision: 0,
      reconnectAttempts: 0,
      reconnectTimer: null
    },
    dialog: null,
    brightness: null,
    battery: {
      data: null,
      loading: false,
      attempted: false,
      error: ""
    },
    timeoutMinutes: 5,
    screenOffMinutes: 30,
    networkWifi: unavailableNetworkInterface(),
    networkEthernet: unavailableNetworkInterface(),
    settingsAttempted: false,
    settingsLoading: false,
    settingsError: "",
    systemActionPending: false,
    splashMode: "startup",
    senderMonitor: null,
    sender: {
      connection: "offline",
      connectionError: "",
      streamId: "",
      sequence: 0,
      eventKind: "",
      timestamp: "",
      status: null,
      controllerProbe: null,
      activeJob: null,
      latestJob: null,
      workQueue: { queue: [], pastPrints: [], maximumPastPrints: 10 },
      autoOpenedJobId: "",
      runtimeControlsEnabled: false,
      commissioningMacrosEnabled: false,
      runtimeBusy: false,
      runtimeError: "",
      controllerSettings: {
        data: null,
        loading: false,
        attempted: false,
        error: ""
      }
    }
  };
  if (!app.demo) app.loaded = false;
  var root = document.getElementById("view");
  var livePreview = window.XYThetaLivePreview ?
    window.XYThetaLivePreview.create({
      document:document,
      window:window,
      previewUrl:previewUrl
    }) : null;
  var statusNames = {
    ready:"Ready",drawing:"Drawing",held:"Feed hold",registering:"Registering",
    scanning:"Scanning",awaiting_windows:"Awaiting Windows",evaluating:"Evaluating"
  };
  function status() {
    if (app.demo) return statusNames[app.stage];
    var job = senderJob();
    if (job && jobStateNames[job.state]) return jobStateNames[job.state];
    if (app.sender.connection === "connected" && app.sender.status) {
      var controller = app.sender.status.controllerState || "Disconnected";
      return controller === "Idle" ? "Monitor ready" : controller;
    }
    return app.sender.connection === "connecting" ? "Connecting" : "Not connected";
  }
  function locked() { return !app.demo || app.stage !== "ready"; }
  var jobStateNames = {
    Uploaded:"Uploaded",Validated:"Validated",Ready:"Ready",
    Starting:"Starting",Running:"Running",Held:"Feed hold",
    Interrupted:"Interrupted",Completed:"Completed",Stopped:"Stopped",Faulted:"Fault"
  };
  function senderConnected() { return app.sender.connection === "connected"; }
  function senderJob() { return app.sender.activeJob || app.sender.latestJob; }
  function senderActiveJob() { return app.sender.activeJob; }
  function senderControllerProbe() {
    return app.sender.controllerProbe || null;
  }
  function controllerStatusView() {
    if (app.demo) {
      return {label:"SIMULATION",kind:"blue",state:app.machine,connection:"Simulated",fresh:true,operation:"",position:app.positions,authority:"Simulation"};
    }
    var probe = senderControllerProbe();
    var status = app.sender.status || {};
    if (!senderConnected()) {
      return {label:"OFFLINE",kind:"warn",state:status.controllerState||"Unknown",connection:"Sender monitor offline",fresh:false,operation:"",position:probe&&probe.machinePosition,authority:status.hasHardwareAuthority?"Reported true":"Unknown"};
    }
    if (!probe) {
      return {label:(status.controllerState||"MONITOR").toUpperCase(),kind:"warn",state:status.controllerState||"Unknown",connection:"Controller state only",fresh:false,operation:"",position:null,authority:status.hasHardwareAuthority?"Reported true":"Locked / false"};
    }
    var operation = String(probe.activeOperation||"");
    var state = String(probe.controllerState||"Unknown");
    var fresh = !!probe.isFresh;
    var label = operation ? ("BUSY · " + operation.replace(/ \(G65.*$/,"")) : (state.toUpperCase() + " · " + (fresh?"LIVE":"STALE"));
    var kind = state === "Alarm" ? "danger" : operation || state === "Run" || state === "Hold" ? "blue" : fresh && state === "Idle" ? "good" : "warn";
    var connection = String(probe.connectionState||"Unknown") + (fresh?" · fresh":" · stale");
    return {label:label,kind:kind,state:state,connection:connection,fresh:fresh,operation:operation,position:probe.machinePosition,authority:status.hasHardwareAuthority?"Reported true":"Locked / false",error:probe.lastError||""};
  }
  function persistentStatusView() {
    if(app.demo){
      var demoLabel=statusNames[app.stage]||"Ready";
      var demoKind=app.machine==="hold"||app.stage==="held"?"warn":
        app.stage==="ready"?"good":"blue";
      return {
        label:demoLabel.toUpperCase(),
        kind:demoKind,
        detail:"Simulation",
        aria:"Current status: "+demoLabel+" in simulation. Open Run details."
      };
    }
    if(!senderConnected()){
      var connecting=app.sender.connection==="connecting"||
        app.sender.connection==="reconnecting";
      var connectionLabel=connecting?"CONNECTING":"OFFLINE";
      return {
        label:connectionLabel,
        kind:"warn",
        detail:"Pi sender monitor",
        aria:"Current status: "+connectionLabel+". Open Run details."
      };
    }
    var machine=controllerStatusView();
    var active=senderActiveJob();
    var state=String(machine.state||"Unknown");
    if(state==="Alarm"||machine.kind==="danger"){
      var alarmDetail=active&&active.name?active.name:(machine.error||"Controller alarm");
      return {
        label:"ALARM",
        kind:"danger",
        detail:alarmDetail,
        aria:"Current status: ALARM — "+alarmDetail+". Open Run details."
      };
    }
    if(active){
      var jobLabel=jobStateNames[active.state]||active.state||"Active";
      jobLabel=String(jobLabel).toUpperCase();
      var rawProgress=active.progressPercent;
      if((active.state==="Running"||active.state==="Held")&&
         typeof rawProgress==="number"&&isFinite(rawProgress)){
        jobLabel+=" · "+Math.round(Math.max(0,Math.min(100,rawProgress)))+"%";
      }
      var jobKind=active.state==="Held"?"warn":
        active.state==="Faulted"||active.state==="Interrupted"?"danger":"blue";
      var jobDetail=active.name||"Active job";
      return {
        label:jobLabel,
        kind:jobKind,
        detail:jobDetail,
        aria:"Current status: "+jobLabel+" — "+jobDetail+". Open Run details."
      };
    }
    if(machine.operation){
      return {
        label:"BUSY",
        kind:"blue",
        detail:machine.operation,
        aria:"Current status: BUSY — "+machine.operation+". Open Run details."
      };
    }
    var machineState=state==="Run"?"RUNNING":state.toUpperCase();
    var label=machine.fresh?
      (state==="Idle"?"IDLE · READY":machineState+" · LIVE"):
      (machine.label&&machine.label.indexOf("·")>=0?
        machine.label:machineState+" · MONITOR");
    var kind=machine.kind||(state==="Idle"&&machine.fresh?"good":"warn");
    var latest=app.sender.latestJob;
    var detail=latest&&latest.name?"Latest job: "+latest.name:"No active job";
    return {
      label:label,
      kind:kind,
      detail:detail,
      aria:"Current status: "+label+". "+detail+". Open Run details."
    };
  }
  function batteryView() {
    var data=app.battery && app.battery.data;
    if(!data||data.available!==true||typeof data.percent!=="number"){
      var message=app.battery&&app.battery.error?
        app.battery.error:
        data&&data.error?data.error:"Battery status unavailable";
      return {
        available:false,
        percent:null,
        level:0,
        text:"—",
        detail:message,
        aria:"HMI battery status unavailable. "+message,
        kind:"warn",
        charging:false,
        stale:true
      };
    }
    var percent=Math.max(0,Math.min(100,Number(data.percent)));
    var rounded=Math.round(percent);
    var charging=data.charging===true;
    var stale=data.stale===true;
    var kind=stale?"warn":percent<20?"danger":charging?"good":percent<50?"warn":"good";
    var detail=percent.toFixed(1)+"% · "+(charging?"charging":"on battery");
    if(typeof data.voltage_volts==="number")detail+=" · "+data.voltage_volts.toFixed(3)+" V";
    if(typeof data.age_seconds==="number")detail+=" · updated "+Math.round(data.age_seconds)+" s ago";
    if(stale)detail+=" · stale";
    return {
      available:true,
      percent:percent,
      level:percent,
      text:rounded+"%"+(charging?" · CHG":"")+(stale?" · STALE":""),
      detail:detail,
      aria:"HMI battery "+percent.toFixed(1)+" percent, "+
        (charging?"charging":"not charging")+(stale?", stale reading":""),
      kind:kind,
      charging:charging,
      stale:stale
    };
  }
  function batteryPillMarkup() {
    var view=batteryView();
    return '<span class="battery-pill '+escapeHtml(view.kind)+
      (view.charging?" charging":"")+'" style="--battery-level:'+(view.level/100)+'"'+
      ' role="status" aria-label="'+escapeHtml(view.aria)+'" title="'+escapeHtml(view.detail)+'">'+
      '<span class="battery-shell" aria-hidden="true"><i></i></span>'+
      '<span class="battery-copy"><small>BATTERY</small><strong data-battery-label>'+
      escapeHtml(view.text)+'</strong></span></span>';
  }
  function updateAppBar() {
    var page=pages[app.page]?app.page:"home";
    var bar='<div class="brand-mark" aria-hidden="true">XYθ</div>';
    if(page!=="home")bar='<button class="back" type="button" data-action="back" aria-label="Go back">‹</button>';
    var runtimeMode=!app.demo&&runtimeChannelAvailable();
    var monitorMode=app.demo?"SIMULATION":senderConnected()?(runtimeMode?"RUNTIME + MONITOR":"READ-ONLY MONITOR"):
      app.sender.connection==="connecting"||app.sender.connection==="reconnecting"?"MONITOR CONNECTING":"MONITOR OFFLINE";
    var barMarkup=bar+
      '<div class="bar-title">'+pages[page][0]+'<div class="bar-sub">Theta Turnstone · '+monitorMode+'</div></div>'+
      badge(app.demo?"DEMO":senderConnected()?(runtimeMode?"RUNTIME CONTROL":"READ ONLY"):"OFFLINE",app.demo||senderConnected()?"blue":"warn")+
      batteryPillMarkup()+
      statusLinkMarkup();
    setMarkup(document.getElementById("app-bar"),barMarkup);
  }
  function statusLinkMarkup() {
    var view=persistentStatusView();
    return '<button type="button" class="status-link '+escapeHtml(view.kind)+
      '" data-action="status-run" aria-label="'+escapeHtml(view.aria)+
      '" title="Open Run details">'+
      '<span class="status-link-dot" aria-hidden="true"></span>'+
      '<span class="status-link-copy"><small>STATUS</small>'+
      '<strong data-persistent-status>'+escapeHtml(view.label)+'</strong></span>'+
      '<span class="status-link-chevron" aria-hidden="true">›</span></button>';
  }
  function updatePersistentStatus() {
    if(typeof document.querySelector!=="function")return;
    var link=document.querySelector("#app-bar .status-link");
    if(!link)return;
    var view=persistentStatusView();
    link.className="status-link "+view.kind;
    link.setAttribute("aria-label",view.aria);
    var label=link.querySelector("[data-persistent-status]");
    if(label)label.textContent=view.label;
  }
  function machinePositionValue(axis) {
    var view = controllerStatusView();
    var value = view.position && (view.position[String(axis).toLowerCase()] !== undefined ? view.position[String(axis).toLowerCase()] : view.position[String(axis).toUpperCase()]);
    return typeof value === "number" ? value : null;
  }
  function formatMachinePosition() {
    var view = controllerStatusView();
    var p = view.position;
    if (!p) return "Unavailable";
    return ["x","y","z","a"].map(function(axis){
      var value = p[axis] !== undefined ? p[axis] : p[axis.toUpperCase()];
      return axis.toUpperCase()+(typeof value === "number" ? " "+(axis==="a"?value.toFixed(1):value.toFixed(3)) : " —");
    }).join(" · ");
  }
  function senderJobPresentation(job) {
    if (!job) return null;
    return {
      id:job.id,
      name:job.name,
      profileId:job.profileId,
      sha256:job.sha256,
      lineCount:job.lineCount,
      sizeBytes:job.sizeBytes,
      state:job.state,
      createdAt:job.createdAt,
      startedAt:job.startedAt,
      finishedAt:job.finishedAt,
      motionMode:job.motionMode,
      revision:job.revision,
      estimatedDurationSeconds:job.estimatedDurationSeconds
    };
  }
  function senderPresentationSignature() {
    var sender=app.sender;
    var status=sender.status||{};
    var probe=sender.controllerProbe;
    var runtime=status.runtimeControls;
    var machine=controllerStatusView();
    return JSON.stringify({
      page:app.page,
      connection:sender.connection,
      connectionError:sender.connectionError||"",
      machine:{
        label:machine.label,
        kind:machine.kind,
        connection:machine.connection,
        fresh:machine.fresh,
        operation:machine.operation,
        authority:machine.authority,
        error:machine.error||""
      },
      status:{
        hasHardwareAuthority:status.hasHardwareAuthority===true,
        capabilities:status.capabilities||null,
        runtimeControls:runtime?{
          feedOverridePercent:runtime.feedOverridePercent,
          canAdjustFeedOverride:runtime.canAdjustFeedOverride,
          canPause:runtime.canPause,
          canPauseAfterStroke:runtime.canPauseAfterStroke,
          pauseAfterStrokePending:runtime.pauseAfterStrokePending,
          pausedAfterStroke:runtime.pausedAfterStroke,
          canResume:runtime.canResume,
          canStop:runtime.canStop,
          isPersistent:runtime.isPersistent
        }:null
      },
      controllerProbe:probe?{
        mode:probe.mode,
        enabled:probe.enabled,
        connectionState:probe.connectionState,
        endpoint:probe.endpoint,
        isFresh:probe.isFresh===true,
        lastError:probe.lastError||null,
        activeOperation:probe.activeOperation||null,
        operationStartedAt:probe.operationStartedAt||null
      }:null,
      activeJob:senderJobPresentation(sender.activeJob),
      latestJob:senderJobPresentation(sender.latestJob),
      workQueue:sender.workQueue||null,
      runtimeControlsEnabled:sender.runtimeControlsEnabled===true,
      runtimeError:sender.runtimeError||"",
      override:app.override,
      system:app.page==="system"?{
        streamId:sender.streamId
      }:null
    });
  }
  function senderWorkQueue() {
    var queue=app.sender.workQueue;
    if(!queue||!Array.isArray(queue.queue)||!Array.isArray(queue.pastPrints)){
      return {queue:[],pastPrints:[],maximumPastPrints:10};
    }
    return queue;
  }
  function queuePackageStyle(state) {
    return state==="Completed"?"good":state==="Blocked"?"danger":
      state==="InProgress"?"blue":state==="AwaitingPenChange"?"warn":"warn";
  }
  function queueProgramStyle(state) {
    return state==="Completed"?" complete":state==="Running"||state==="Ready"||state==="Validated"?" current":
      state==="Stopped"||state==="Faulted"||state==="Interrupted"?" blocked":
      state==="Held"?" held":"";
  }
  function queueExecutionNote(pkg,isPast,programs) {
    if(isPast)return "";
    if(pkg.state==="AwaitingPenChange"){
      var nextProgram=programs.find(function(program){return program.channel===pkg.currentChannel;});
      return '<p class="small queue-mode">Previous channel complete and parked · install '+
        escapeHtml(nextProgram&&nextProgram.label?nextProgram.label:pkg.currentChannel||"next")+
        ' pen · confirm to continue.</p>';
    }
    if(pkg.autoPrintBlockedReason){
      return '<p class="small queue-mode blocked">Auto-print blocked: '+escapeHtml(pkg.autoPrintBlockedReason)+'</p>';
    }
    if(pkg.autoPrintArmed){
      return '<p class="small queue-mode">Auto-print armed · one registration · clears and parks between channels'+
        (pkg.penChangeMode==="Manual"?" · stops for the next pen change.":" · advances after verified completion and fresh safety.")+'</p>';
    }
    var manual=Number(pkg.completedPrograms||0)>0||programs.some(function(program){
      return program.state!=="Uploaded"&&program.state!=="Completed";
    });
    return '<p class="small queue-mode">'+(manual
      ? "Manual start · next channel is not automatic."
      : "Upload only · waiting for a print request.")+'</p>';
  }
  function queuePackageMarkup(pkg,index,isPast) {
    var programs=Array.isArray(pkg.programs)?pkg.programs:[];
    var current=isPast?null:pkg.currentChannel;
    var executionNote=queueExecutionNote(pkg,isPast,programs);
    var packageEta=isPast?"":'<p class="small queue-eta">'+escapeHtml(packageEtaLabel(pkg))+'</p>';
    var channels=programs.map(function(program){
      var active=current&&current===program.channel?" current":"";
      return '<span class="queue-channel'+queueProgramStyle(program.state)+active+'">'+
        '<b>'+escapeHtml(program.channel)+'</b><small>'+escapeHtml(jobStateNames[program.state]||program.state)+'</small></span>';
    }).join('<span class="queue-arrow" aria-hidden="true">→</span>');
    var stateLabel=pkg.state==="InProgress"?"In progress":
      pkg.state==="AwaitingPenChange"?"Pen change":pkg.state;
    var timing=isPast
      ? '<span>Completed</span><span>'+escapeHtml(pkg.completedAt||"—")+'</span>'
      : '<span>Current / next</span><span>'+escapeHtml(current||"—")+'</span>';
    var packagePrint="";
    if(!isPast){
      var printEnabled=canPrintPackage(pkg.id);
      var printLabel=pkg.state==="Queued"?"▶ Start package print":
        pkg.state==="AwaitingPenChange"?
          "✓ Confirm pen change · Start "+(pkg.currentChannel||"next"):
          "↻ Resume package print";
      var printNote=index>0
        ? "Waiting for the package ahead in the FIFO queue."
        : "Requires enabled operator controls, hardware authority, a fresh connected Idle controller and no active job.";
      packagePrint='<div class="queue-reprint-row queue-print-row"><button type="button" class="btn ghost queue-package-action" data-print-package="'+
        escapeHtml(pkg.id)+'"'+(printEnabled?'':' disabled')+'>'+printLabel+'</button></div>'+
        (!printEnabled&&printNote?'<p class="small queue-action-note">'+escapeHtml(printNote)+'</p>':'');
    }
    var reprint="";
    if(isPast){
      var reprintEnabled=canReprintPackage(pkg.id);
      reprint='<div class="queue-reprint-row"><button type="button" class="btn ghost queue-reprint" data-reprint="'+
        escapeHtml(pkg.id)+'" data-reprint-name="'+escapeHtml(pkg.name||"package")+'"'+
        (reprintEnabled?'':' disabled')+' aria-label="Reprint '+escapeHtml(pkg.name||"package")+
        '">↻ Reprint</button></div>';
    }
    return '<div class="queue-item'+(index===0&&!isPast?' head':'')+'">'+
      '<div class="split"><b>'+escapeHtml(pkg.name)+'</b>'+badge(stateLabel,queuePackageStyle(pkg.state))+'</div>'+
      '<div class="queue-order" aria-label="Print order '+escapeHtml((pkg.order||[]).join(" then "))+'">'+channels+'</div>'+
      '<div class="meta"><span>Queue order</span><span>'+escapeHtml((pkg.order||[]).join(" → "))+'</span>'+
        '<span>Complete</span><span>'+Number(pkg.completedPrograms||0)+' / '+Number(pkg.totalPrograms||4)+'</span>'+
        timing+'</div>'+executionNote+packageEta+packagePrint+reprint+
      '</div>';
  }
  function renderWorkQueueCards() {
    var data=senderWorkQueue();
    var queue=data.queue||[];
    var past=data.pastPrints||[];
    var maximum=Number(data.maximumPastPrints||10);
    var queueBody=queue.length
      ? queue.map(function(pkg,index){return queuePackageMarkup(pkg,index,false);}).join("")
      : '<p class="small muted">No CMYK package is queued. Converter V2 uploads all four programs together in Y → C → M → K order.</p>';
    var pastBody=past.length
      ? past.map(function(pkg,index){return queuePackageMarkup(pkg,index,true);}).join("")
      : '<p class="small muted">No completed CMYK packages in the last '+maximum+' prints.</p>';
    return card('<div class="split"><h2>Work queue</h2>'+badge(queue.length?queue.length+' queued':"EMPTY",queue.length?"blue":"warn")+'</div>'+
        '<div class="queue-list">'+queueBody+'</div>',false)+
      card('<div class="split"><h2>Past prints</h2>'+badge('Last '+maximum,"blue")+'</div>'+
        '<div class="queue-list past">'+pastBody+'</div>',false);
  }
  function senderRuntimeControls() {
    return app.sender.status && app.sender.status.runtimeControls || null;
  }
  function operatorSnapshot() {
    return {
      status:app.sender.status,
      activeJob:app.sender.activeJob,
      latestJob:app.sender.latestJob,
      controllerProbe:app.sender.controllerProbe,
      workQueue:app.sender.workQueue
    };
  }
  function operatorControls() {
    return window.XYThetaOperatorControls || null;
  }
  function refreshControllerSettings(force) {
    if(app.demo||typeof fetch!=="function")return;
    var state=app.sender.controllerSettings;
    if(state.loading||(state.attempted&&!force))return;
    state.loading=true;
    state.attempted=true;
    state.error="";
    if(app.page==="system")render();
    fetch("/api/sender/controller/settings",{
      method:"GET",
      cache:"no-store",
      headers:{Accept:"application/json"}
    }).then(function(response){
      return response.json().catch(function(){return {};}).then(function(data){
        if(!response.ok)throw new Error(data.error||("Controller settings unavailable ("+response.status+")"));
        return data;
      });
    }).then(function(data){
      if(!data||!Array.isArray(data.settings))throw new Error("Malformed controller settings snapshot");
      state.data=data;
      state.error="";
      state.loading=false;
      if(app.page==="system")render();
    }).catch(function(error){
      state.error=error.message||"Controller settings unavailable";
      state.loading=false;
      if(app.page==="system")render();
    });
  }
  function runtimeChannelAvailable() {
    if(app.demo || !senderConnected() || !app.sender.runtimeControlsEnabled) return false;
    var capabilities = app.sender.status && app.sender.status.capabilities;
    if(capabilities && capabilities.canUseRuntimeControls === false) return false;
    return !!senderRuntimeControls();
  }
  function canFeedOverride() {
    if(app.demo) return true;
    var runtime = senderRuntimeControls();
    return runtimeChannelAvailable() && !app.sender.runtimeBusy &&
      !!runtime && runtime.canAdjustFeedOverride === true;
  }
  function isAutoRunState(job) {
    return !!job && ["Starting","Running","Held"].indexOf(job.state) >= 0;
  }
  function motionModeLabel(mode) {
    if (mode === "XYOnly") return "XY only";
    if (mode === "XThetaYTheta") return "Xθ / Yθ";
    return "Mode unavailable";
  }
  function registrationPlan(job) {
    if (!job || job.motionMode === "Unknown") {
      return {
        title:"Registration mode unavailable",
        summary:"Upload a converter program with a recognized bed-motion header before registration.",
        steps:[],
        macros:"—"
      };
    }
    if (job.motionMode === "XYOnly") {
      return {
        title:"XY only · center registration",
        summary:"The bed remains parked. The existing center-only path is P111 followed by P100 Q3; the outer A-index registration is deliberately skipped.",
        steps:["G65 P111: M5, settle, then home X/Y","G65 P100 Q3: center-magnet raster and G54 X/Y registration","Verify G54 X0 Y0 and keep the bed parked; do not run the outer-index stage"],
        macros:"P111 + P100 Q3"
      };
    }
    return {
      title:"Xθ / Yθ · full registration",
      summary:"The program rotates the bed. The existing production wrapper performs P111, the center-magnet raster, and the outer A-index survey in one reviewed sequence.",
      steps:["G65 P113: M5, settle, and physical X/Y home through P111","P100 Q0: center-magnet centroid and two-pass outer A-index surveys","Write G54 X0 Y0 and A0 only after both surveys pass","Recheck the registered center and A reference before motion"],
      macros:"P113 → P111 + P100 Q0"
    };
  }
  function formatDuration(seconds) {
    if (seconds === null || seconds === undefined || !isFinite(Number(seconds))) return "Unavailable";
    var value=Math.max(0,Math.round(Number(seconds)));
    var hours=Math.floor(value/3600), minutes=Math.floor((value%3600)/60), remainder=value%60;
    return (hours?hours+"h ":"")+(minutes?minutes+"m ":"")+remainder+"s";
  }
  function elapsedSeconds(job) {
    if (!job || !job.startedAt) return null;
    var end=job.finishedAt?new Date(job.finishedAt).getTime():Date.now();
    var start=new Date(job.startedAt).getTime();
    if (!isFinite(start)||!isFinite(end)) return null;
    return Math.max(0,Math.floor((end-start)/1000));
  }
  function etaPhaseLabel(job){
    var estimator=window.XYThetaEtaEstimator;
    if(!job||!estimator||typeof estimator.estimate!=="function")return "";
    var result=estimator.estimate(job,app.sender.controllerProbe||{},Date.now());
    var breakdown=result.phaseBreakdown||{};
    var order=["draw","travel","tool","dwell","other"];
    var names={draw:"Drawing",travel:"Travel",tool:"Pen",dwell:"Dwell",other:"Other"};
    var parts=[];
    for(var i=0;i<order.length;i++){
      var seconds=Number(breakdown[order[i]]);
      if(isFinite(seconds)&&seconds>0)parts.push(names[order[i]]+" "+formatDuration(seconds));
    }
    return parts.length?"Phase ETA · "+parts.join(" · "):"";
  }
  function packageSecondsPerCommand(pkg){
    var seconds=0,commands=0;
    (pkg.programs||[]).forEach(function(program){
      if(program.state!=="Completed"||!program.startedAt||!program.finishedAt||
         !(Number(program.lineCount)>0))return;
      var start=new Date(program.startedAt).getTime();
      var end=new Date(program.finishedAt).getTime();
      if(!isFinite(start)||!isFinite(end)||end<=start)return;
      seconds+=(end-start)/1000;
      commands+=Number(program.lineCount);
    });
    return commands>0?seconds/commands:null;
  }
  function packageEtaLabel(pkg){
    if(pkg.state==="Completed")return "";
    var estimator=window.XYThetaEtaEstimator;
    var active=senderActiveJob();
    var rate=packageSecondsPerCommand(pkg);
    var remaining=0;
    var programs=pkg.programs||[];
    for(var i=0;i<programs.length;i++){
      var program=programs[i];
      if(program.state==="Completed")continue;
      if(active&&active.id===program.jobId&&estimator&&typeof estimator.estimate==="function"){
        var result=estimator.estimate(active,app.sender.controllerProbe||{},Date.now());
        if(result.remainingSeconds!==null&&isFinite(result.remainingSeconds)){
          remaining+=Math.max(0,result.remainingSeconds);
          continue;
        }
      }
      var planned=Number(program.estimatedDurationSeconds);
      if(isFinite(planned)&&planned>0){remaining+=planned;continue;}
      if(rate!==null&&Number(program.lineCount)>0){
        remaining+=rate*Number(program.lineCount);continue;
      }
      return "Motion remaining estimate pending";
    }
    return "Estimated motion remaining "+formatDuration(remaining)+
      (pkg.penChangeMode==="Manual"?" · pen-change waits excluded":"");
  }
  function previewUrl(job) {
    if (!job||!job.id) return "";
    return "/api/sender/jobs/"+encodeURIComponent(job.id)+"/preview.svg?revision="+encodeURIComponent(job.revision);
  }
  function normalizePage(value) {
    return pages[value] ? value : (value === "feed" ? "run" : "home");
  }
  function canJog() { return app.demo && app.machine === "idle" && app.stage === "ready"; }
  function canRunCommissioningMacro() {
    if(app.demo) return canJog();
    if(!app.sender.commissioningMacrosEnabled) return false;
    var controls=operatorControls();
    return runtimeChannelAvailable() && !!controls &&
      controls.canRunCommissioning(
        operatorSnapshot(),
        app.sender.runtimeControlsEnabled,
        app.sender.runtimeBusy
      );
  }
  function canStart() {
    if(app.demo) return app.loaded && app.stage === "ready" && app.machine === "idle";
    var controls=operatorControls();
    return runtimeChannelAvailable() && !!controls &&
      controls.canStart(operatorSnapshot(),app.sender.runtimeControlsEnabled,app.sender.runtimeBusy);
  }
  function canReprintPackage(packageId) {
    if(app.demo)return false;
    var controls=operatorControls();
    return runtimeChannelAvailable()&&!!controls&&
      controls.canReprintPackage(
        operatorSnapshot(),
        app.sender.runtimeControlsEnabled,
        app.sender.runtimeBusy,
        packageId
      );
  }
  function canPrintPackage(packageId) {
    if(app.demo)return false;
    var controls=operatorControls();
    return runtimeChannelAvailable()&&!!controls&&
      controls.canPrintPackage(
        operatorSnapshot(),
        app.sender.runtimeControlsEnabled,
        app.sender.runtimeBusy,
        packageId
      );
  }
  function canPause() {
    if(app.demo) return app.machine === "run";
    var runtime = senderRuntimeControls();
    return runtimeChannelAvailable() && !app.sender.runtimeBusy &&
      !!runtime && runtime.canPauseAfterStroke === true;
  }
  function canResume() {
    if(app.demo) return app.machine === "hold";
    var runtime = senderRuntimeControls();
    return runtimeChannelAvailable() && !app.sender.runtimeBusy &&
      !!runtime && runtime.canResume === true;
  }
  function canStop() {
    if(app.demo) return app.machine === "run" || app.machine === "hold";
    var runtime = senderRuntimeControls();
    return runtimeChannelAvailable() && !app.sender.runtimeBusy &&
      !!runtime && runtime.canStop === true;
  }
  function escapeHtml(value) {
    return String(value === undefined || value === null ? "" : value).replace(/[&<>"']/g,function(c) {
      return {"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c];
    });
  }
  function unavailableNetworkInterface() {
    return {interface:"—",state:"reading",connection:"Reading…",mode:"unknown",ipv4:[],gateway:"",carrier:null};
  }
  function normalizeNetworkInterface(value) {
    value=value||{};
    return {
      interface:value.interface||"—",
      state:value.state||"unknown",
      connection:value.connection||"Not connected",
      mode:value.mode||"unknown",
      ipv4:Array.isArray(value.ipv4)?value.ipv4.filter(function(item){return typeof item==="string"&&item;}):[],
      gateway:value.gateway||"",
      carrier:typeof value.carrier==="boolean"?value.carrier:null
    };
  }
  function networkAddress(info) {
    if(info.state==="reading")return "Reading…";
    if(!info.ipv4.length)return "No IPv4 address";
    return info.ipv4.map(escapeHtml).join("<br>");
  }
  function networkModeLabel(mode) {
    return {"auto":"DHCP","manual":"Static","infrastructure":"Infrastructure","ap":"Access point"}[mode]||mode||"Unknown";
  }
  function networkLinkLabel(info) {
    if(info.state==="reading")return "Reading…";
    if(info.carrier===true)return "Cable connected";
    if(info.carrier===false)return "No cable";
    return "Unknown";
  }
  function renderNetworkBlock(title,info,kind) {
    var connected=info.state==="connected";
    var label=kind==="ethernet"&&info.carrier===false?"NO LINK":connected?"CONNECTED":String(info.state||"UNKNOWN").toUpperCase();
    var rows=kind==="wifi"?[
      ["Wi-Fi address",'<span class="network-address">'+networkAddress(info)+"</span>"],
      ["Network",escapeHtml(info.connection)],
      ["Interface",escapeHtml(info.interface)],
      ["State",escapeHtml(info.state)],
      ["SSH target",info.ipv4.length?"rpi@"+escapeHtml(info.ipv4[0].split("/")[0]):"—"]
    ]:[
      ["Ethernet address",'<span class="network-address">'+networkAddress(info)+"</span>"],
      ["Profile",escapeHtml(info.connection)],
      ["Interface",escapeHtml(info.interface)],
      ["Link",networkLinkLabel(info)],
      ["Address mode",escapeHtml(networkModeLabel(info.mode))]
    ];
    return '<div class="network-block '+kind+'">'+
      '<div class="split"><h3>'+title+'</h3>'+badge(label,connected?"good":"warn")+'</div>'+
      meta(rows)+
    '</div>';
  }
  function badge(label,kind) { return '<span class="badge '+(kind||"")+'">'+label+"</span>"; }
  function button(label,action,style,enabled) {
    return '<button type="button" class="btn '+(style||"")+'" data-action="'+action+'"'+(enabled?"":' disabled title="Unavailable in this state"')+'>'+label+"</button>";
  }
  function nav(page,icon,label,desc) {
    return '<button type="button" class="nav-item" data-page="'+page+'"><span class="nav-icon" aria-hidden="true">'+icon+'</span><span class="nav-info"><b>'+label+'</b><small>'+desc+'</small></span><span class="chevron" aria-hidden="true">›</span></button>';
  }
  function tile(page,icon,label,desc) {
    return '<button type="button" class="tile" data-page="'+page+'"><span class="nav-icon" aria-hidden="true">'+icon+'</span><b>'+label+'</b><small>'+desc+'</small></button>';
  }
  function card(content,compact) { return '<section class="card'+(compact?' compact':'')+'">'+content+'</section>'; }
  function strip(message,kind) { return '<div class="info-strip '+(kind||"")+'">'+message+'</div>'; }
  function metric(label,value,attribute) { return '<div class="metric"><small>'+label+'</small><b'+(attribute?' '+attribute:'')+'>'+value+'</b></div>'; }
  function meta(pairs) {
    var s='<div class="meta">';
    pairs.forEach(function(p){ s+='<span>'+p[0]+'</span><span>'+p[1]+'</span>'; });
    return s+"</div>";
  }
  function choose(type,value,label,current,enabled) {
    return '<button type="button" class="choice'+(current===value?' active':'')+'" data-choose="'+type+'" data-value="'+value+'" aria-pressed="'+(current===value)+'"'+(enabled===false?' disabled':'')+'>'+label+"</button>";
  }
  function motionBanner() {
    if(app.demo)return strip("<b>DEMO MODE.</b> These controls simulate state only. No commands are sent to hardware.","warn");
    if(runtimeChannelAvailable()){
      var protectedControls=app.sender.commissioningMacrosEnabled?
        " Home & Register (G65 P113) and Pen Up & Park (G65 P116) use fixed commissioning routes only when the controller is connected, fresh and Idle with no active job.":
        " Protected homing and park macros are disabled by this HMI proxy.";
      return strip("<b>LIVE MONITOR + OPERATOR CONTROLS.</b> Feed override, Start, Pause/Resume and Stop use the single Pi sender. Start still requires an uploaded job, current preflight and Idle controller."+protectedControls+" Persistent settings, jog, optical registration and recovery remain unavailable here.","");
    }
    if(senderConnected()){
      var authority=app.sender.status&&app.sender.status.hasHardwareAuthority?
        "The sender reports hardware authority enabled; this HMI proxy is monitor-only.":
        "Hardware authority remains false.";
      return strip("<b>LIVE READ-ONLY MONITOR.</b> Job and controller state are coming from the Pi sender. "+authority+" Browser print, jog, registration and system-motion controls stay disabled.","warn");
    }
    if(app.sender.connection==="connecting"||app.sender.connection==="reconnecting")return strip("<b>CONNECTING TO PI SENDER.</b> No machine command is available while the monitor is reconnecting.","warn");
    return strip("<b>Sender monitor unavailable.</b> The HMI is not receiving a verified job snapshot. Motion, homing, scanning and approval actions are disabled.","danger");
  }
  var CAMERA_API = "/api/camera";
  function cameraState() {
    if (app.camera.error) return "Fault";
    return app.camera.status && app.camera.status.connectionState || (app.camera.loading ? "Loading" : "Unreachable");
  }
  function cameraStateLabel(value) {
    return {
      Disabled:"DISABLED",
      Unreachable:"UNREACHABLE",
      Ready:"READY",
      Streaming:"STREAMING",
      Capturing:"CAPTURING",
      Stale:"STALE",
      Fault:"FAULT",
      Loading:"CHECKING"
    }[value] || String(value || "UNAVAILABLE").toUpperCase();
  }
  function cameraStateKind(value) {
    if (value === "Ready" || value === "Streaming" || value === "Capturing") return "good";
    if (value === "Fault" || value === "Stale") return "danger";
    return "warn";
  }
  function cameraBadge() {
    var state = cameraState();
    return badge(cameraStateLabel(state), cameraStateKind(state));
  }
  function cameraSource() {
    var sources = app.camera.status && app.camera.status.sources;
    return Array.isArray(sources) && sources.length ? sources[0] : null;
  }
  function cameraCanCapture() {
    var state = cameraState();
    return !app.demo && app.camera.status && app.camera.status.enabled &&
      (state === "Ready" || state === "Streaming" || state === "Capturing");
  }
  function cameraCanStream() {
    var state = cameraState();
    return !app.demo && app.camera.status && app.camera.status.enabled &&
      (state === "Ready" || state === "Streaming");
  }
  function cameraModeName() {
    return app.cameraMode === "preview" ? "Live preview" :
      app.cameraMode === "still" ? "Last captured image" : "Calibration overlay";
  }
  function cameraRequest(path) {
    if (typeof fetch !== "function") {
      return Promise.reject(new Error("Camera adapter unavailable"));
    }
    return fetch(CAMERA_API + path, {cache:"no-store"}).then(function(response) {
      return response.text().then(function(text) {
        var data = text ? JSON.parse(text) : {};
        if (!response.ok) throw new Error(data.message || data.error || "Camera adapter unavailable");
        return data;
      });
    });
  }
  function cameraSignature(status, error) {
    if (!status) return "none:" + (error || "");
    var sources = status.sources || [];
    var source = sources[0] || {};
    return [status.enabled,status.connectionState,status.lastError,
      error,source.index,source.currentFrameRate,
      source.currentResolution && source.currentResolution.width,
      source.currentResolution && source.currentResolution.height].join("|");
  }
  function refreshCameraStatus(force) {
    if (app.demo || typeof fetch !== "function" || app.camera.loading) return;
    app.camera.loading = true;
    var previous = cameraSignature(app.camera.status, app.camera.error);
    cameraRequest("/status").then(function(status) {
      var hadError = !!app.camera.error;
      app.camera.status = status || {};
      app.camera.error = "";
      if (hadError) app.camera.streamRevision += 1;
      clearTimeout(app.camera.reconnectTimer);
      app.camera.reconnectTimer = null;
    }).catch(function(error) {
      app.camera.error = error.message || "Camera adapter unavailable";
      app.camera.reconnectAttempts += 1;
      scheduleCameraReconnect();
    }).finally(function() {
      app.camera.loading = false;
      if (force || previous !== cameraSignature(app.camera.status, app.camera.error)) {
        if (app.page === "camera" || app.page === "run" || app.page === "system") render();
      }
    });
  }
  function scheduleCameraReconnect() {
    if (app.demo || app.camera.reconnectTimer) return;
    var delay = Math.min(30000, 2000 * Math.pow(2, Math.min(4, app.camera.reconnectAttempts)));
    app.camera.reconnectTimer = setTimeout(function() {
      app.camera.reconnectTimer = null;
      refreshCameraStatus(true);
    }, delay);
  }
  function cameraStreamLoaded() {
    app.camera.reconnectAttempts = 0;
  }
  function cameraStreamFailed() {
    if (app.demo) return;
    app.camera.error = "Live stream disconnected. Reconnecting…";
    app.camera.reconnectAttempts += 1;
    scheduleCameraReconnect();
    if (app.page === "camera" || app.page === "run") render();
  }
  function cameraStillFailed() {
    app.camera.error = "Still capture failed. Check camera status.";
    toast("Camera still unavailable.");
    if (app.page === "camera") render();
  }
  function cameraUnavailable(detail) {
    return '<div class="camera" role="img" aria-label="'+escapeHtml(cameraModeName())+' unavailable"><div class="crosshair"></div><div class="camera-label"><b>◎ '+escapeHtml(cameraModeName())+'</b><div class="small">'+escapeHtml(detail)+'</div></div></div>';
  }
  function cameraView(){
    if (app.demo) return cameraUnavailable("Simulation only; no image source connected");
    if (app.cameraMode === "overlay") return cameraUnavailable("Calibration overlay unavailable until camera registration is commissioned");
    var state = cameraState();
    if (state === "Loading") return cameraUnavailable("Checking the Pi camera adapter");
    if (state === "Disabled") return cameraUnavailable("Camera disabled by root-controlled configuration");
    if (state === "Stale") return cameraUnavailable("Camera status is stale; no live frame is being claimed");
    if (state === "Fault" || state === "Unreachable") {
      return cameraUnavailable(app.camera.error || app.camera.status && app.camera.status.lastError || "Camera unreachable");
    }
    if (app.cameraMode === "still") {
      if (!app.camera.stillRevision) return cameraUnavailable(cameraCanCapture()?"Ready to capture a full-resolution still":"No still captured");
      return '<div class="camera camera-live"><img class="camera-feed" data-camera-still src="'+escapeHtml(CAMERA_API+'/still?capture='+app.camera.stillRevision)+'" alt="Latest still from the stationary camera"><div class="camera-live-label"><b>◎ '+escapeHtml(cameraStateLabel(state))+'</b><span>Last captured image</span></div></div>';
    }
    if (cameraCanStream()) {
      var source = cameraSource();
      var resolution = source && source.currentResolution ?
        source.currentResolution.width+"×"+source.currentResolution.height : "resolution pending";
      return '<div class="camera camera-live"><img class="camera-feed" data-camera-stream src="'+escapeHtml(CAMERA_API+'/stream?session='+app.camera.streamRevision)+'" alt="Live MJPEG view from the stationary camera"><div class="camera-live-label"><b>◎ '+escapeHtml(cameraStateLabel(state))+'</b><span>'+escapeHtml(resolution)+'</span></div></div>';
    }
    return cameraUnavailable(app.camera.status && app.camera.status.lastError || "Camera is not ready");
  }
  function progress(value) {
    return '<div class="progress" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="'+value+'"><div style="width:'+value+'%"></div></div>';
  }
  function jobProgressMarkup(value,label) {
    if(value===null||value===undefined||!isFinite(Number(value))){
      return '<div class="progress unknown" data-job-progress-bar role="progressbar" aria-label="Job progress not reported"><div data-job-progress-fill></div></div>'+
        '<span class="small muted" data-job-progress-note>Exact percentage is not reported; the plasma view shows completed commands.</span>';
    }
    var normalized=Math.max(0,Math.min(100,Number(value)));
    return '<div class="progress" data-job-progress-bar role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="'+normalized+'"><div data-job-progress-fill style="width:'+normalized+'%"></div></div>'+
      '<span class="small muted" data-job-progress-note>'+normalized+'% reported</span>';
  }
  var SETTINGS_API = "/api/settings";
  function settingsRequest(path, payload) {
    if (typeof fetch !== "function") {
      return Promise.reject(new Error("Local settings service unavailable"));
    }
    var options = {method: payload === undefined ? "GET" : "POST", headers:{}, cache:"no-store"};
    if (payload !== undefined) {
      options.headers["Content-Type"] = "application/json";
      options.body = JSON.stringify(payload);
    }
    return fetch(SETTINGS_API + path, options).then(function(response) {
      return response.json().then(function(data) {
        if (!response.ok) throw new Error(data.error || "Settings request failed");
        return data;
      });
    });
  }
  function refreshPiSettings(force) {
    if (app.settingsLoading || (!force && app.settingsAttempted)) return;
    app.settingsAttempted = true;
    app.settingsLoading = true;
    app.settingsError = "";
    Promise.all([
      settingsRequest("/status"),
      settingsRequest("/timeout"),
      settingsRequest("/screen-off")
    ]).then(function(results) {
      var network = results[0];
      app.brightness = Number(network.brightness);
      app.networkWifi = normalizeNetworkInterface(network.wifi);
      app.networkEthernet = normalizeNetworkInterface(network.ethernet);
      app.timeoutMinutes = Number(results[1].minutes);
      app.screenOffMinutes = Number(results[2].minutes);
      resetIdleTimer();
    }).catch(function(error) {
      app.settingsError = error.message || "Local settings service unavailable";
      app.networkWifi = unavailableNetworkInterface();
      app.networkEthernet = unavailableNetworkInterface();
      app.networkWifi.connection = "Settings service unavailable";
      app.networkEthernet.connection = "Settings service unavailable";
    }).finally(function() {
      app.settingsLoading = false;
      if (app.page === "settings") render();
    });
  }
  function refreshBatteryStatus(force) {
    var state=app.battery;
    if(state.loading||(!force&&state.attempted))return;
    state.attempted=true;
    state.loading=true;
    state.error="";
    settingsRequest("/battery").then(function(data) {
      state.data=data||null;
    }).catch(function(error) {
      state.error=error.message||"Battery status service unavailable";
    }).finally(function() {
      state.loading=false;
      updateAppBar();
      if(app.page==="settings")render();
    });
  }
  function saveBrightness(value) {
    value = Math.max(1, Math.min(31, Number(value)));
    app.brightness = value;
    settingsRequest("/brightness", {value:value}).then(function() {
      toast("Display brightness set to " + Math.round(value * 100 / 31) + "%.");
    }).catch(function(error) {
      toast("Brightness unavailable: " + error.message);
    });
  }
  function saveTimeout(value) {
    var minutes = Number(value);
    settingsRequest("/timeout", {minutes:minutes}).then(function() {
      app.timeoutMinutes = minutes;
      resetIdleTimer();
      render();
      toast(minutes ? "Splash timeout set to " + minutes + " minutes." : "Splash timeout disabled.");
    }).catch(function(error) {
      toast("Splash timeout unavailable: " + error.message);
    });
  }
  function saveScreenOff(value) {
    var minutes = Number(value);
    settingsRequest("/screen-off", {minutes:minutes}).then(function() {
      app.screenOffMinutes = minutes;
      render();
      toast(minutes ? "Screen power-off set to " + minutes + " minutes." : "Screen power-off disabled.");
    }).catch(function(error) {
      toast("Screen power-off unavailable: " + error.message);
    });
  }
  function splashChoiceAllowed(value) {
    var minutes = Number(value);
    return !minutes || !app.screenOffMinutes || minutes <= app.screenOffMinutes;
  }
  function screenOffChoiceAllowed(value) {
    var minutes = Number(value);
    return !minutes || !app.timeoutMinutes || minutes >= app.timeoutMinutes;
  }
  function requestSystemAction(action) {
    var path = action === "reboot" ? "/reboot" : "/poweroff";
    var confirmation = action === "reboot" ? "RESTART" : "POWER OFF";
    app.systemActionPending = true;
    render();
    settingsRequest(path, {confirm:confirmation}).then(function(result) {
      toast(result.message || (action === "reboot" ? "Restart requested." : "Power off requested."));
    }).catch(function(error) {
      app.systemActionPending = false;
      toast("System action failed: " + error.message);
      render();
    });
  }
  function renderMachineStatusCard(){
    var view=controllerStatusView();
    var active=app.demo?null:senderActiveJob();
    var operation=view.operation||(active?jobStateNames[active.state]+" · "+active.name:"None");
    return card('<div class="split"><h2>Machine status</h2>'+badge(escapeHtml(view.label),view.kind)+'</div>'+
      meta([
        ["Controller",'<span data-controller-state>'+escapeHtml(view.state)+'</span>'],
        ["Connection",escapeHtml(view.connection)],
        ["Current operation",escapeHtml(operation)],
        ["Position",'<span data-machine-position>'+escapeHtml(formatMachinePosition())+'</span>'],
        ["Hardware authority",escapeHtml(view.authority)]
      ])+
      (view.error?strip('<b>Controller error.</b> '+escapeHtml(view.error),"danger"):""),true);
  }
  function renderHome(){
    var job=senderJob();
    var jobName=app.demo?"calibration_test.gcode":(job?job.name:"No job loaded");
    var machineView=controllerStatusView();
    var motion=app.demo?(app.machine==="idle"?"Idle":app.machine):machineView.label;
    var role=app.sender.activeJob?"Active job":app.sender.latestJob?"Latest job":"Job";
    return '<div class="stack">'+
      '<div class="section-head"><h1>Machine overview</h1>'+badge(status(),app.demo||senderConnected()?"blue":"warn")+'</div>'+
      (!app.demo?motionBanner():strip("Simulation enabled. The interface is interactive; no machine is being controlled."))+
      renderMachineStatusCard()+
      card('<div class="split"><h2>XY-Theta</h2>'+badge(app.demo?"Controller (demo)":senderConnected()?(runtimeChannelAvailable()?"OPERATOR CONTROL":"READ ONLY"):"Controller offline",app.demo?"good":senderConnected()?"blue":"warn")+'</div>'+
        meta([[role,app.demo?"calibration_test.gcode":jobName],["Bed motion",app.demo?"Xθ / Yθ":motionModeLabel(job&&job.motionMode)],["State",status()],["Machine authority",app.demo?"Simulation":senderConnected()?(controllerStatusView().authority||"Reported"):"Unknown"]]),true)+
      '<div class="home-grid">'+
        tile("run","▶","Run","Plot, pause, stop & feed")+
        tile("jog","✥","Jog","Pen, camera & rotary")+
        tile("tools","⚙","Tools","Optical registration & setup")+
        tile("inspect","▧","Inspect","Scan, sync & calibration")+
      '</div>'+
      nav("system","ℹ","System status","Controller, camera, Windows and diagnostic preview")+
      '</div>';
  }
  function renderRun(){
    if(app.demo){
      return '<div class="stack">'+motionBanner()+
        card('<div class="split"><h2>Current job</h2>'+badge(app.machine.toUpperCase(),"blue")+'</div>'+
          meta([["File","calibration_test.gcode"],["Bed motion","Xθ / Yθ"],["Progress",app.progress+"%"],["ETA","Unavailable"]])+
          progress(app.progress),true)+
        card('<div class="split"><h2>Camera</h2>'+cameraBadge()+'</div>'+cameraView()+
          button("Open camera views","camera-page","ghost",true),true)+
        strip("Simulation state only. Physical emergency stop remains separate.","")+
        '</div>';
    }

    var job=senderJob();
    if(!job){
      return '<div class="stack">'+motionBanner()+
        card('<div class="split"><h2>Current job</h2>'+badge("NO JOB",senderConnected()?"blue":"warn")+'</div>'+
          '<p class="muted">The Pi sender has not published an uploaded or active job.</p>',true)+
        renderWorkQueueCards()+
        card('<div class="split"><h2>Camera</h2>'+cameraBadge()+'</div>'+cameraView()+
          button("Open camera views","camera-page","ghost",true),true)+
        '</div>';
    }

    var active=app.sender.activeJob&&app.sender.activeJob.id===job.id;
    var jobBadge=active?"ACTIVE":"LATEST";
    var stateBadge=job.state==="Faulted"?"danger":job.state==="Held"?"warn":"blue";
    var progressValue=typeof job.progressPercent==="number"?Math.max(0,Math.min(100,job.progressPercent)):null;
    var progressLabel=progressValue===null?"Not reported":progressValue+"%";
    var elapsed=elapsedSeconds(job);
    var registration=registrationPlan(job);
    var etaPhase=etaPhaseLabel(job);
    var stateNotice="";
    var runtime=senderRuntimeControls();
    if(active&&runtime&&runtime.pausedAfterStroke)
      stateNotice=strip("<b>Paused safely at pen-up.</b> The toolhead is clear and the next drawing move has not been sent. Resume continues from that boundary.","warn");
    else if(active&&runtime&&runtime.pauseAfterStrokePending)
      stateNotice=strip("<b>Pause queued.</b> Sender will finish the current stroke and hold only after the next P115-confirmed pen-clear.","warn");
    else if(job.state==="Held")stateNotice=strip("<b>Feed hold.</b> "+(runtimeChannelAvailable()?"Resume becomes available when the sender reports a resumable job.":"The job is active but paused. Resume remains locked until the sender reports runtime-control availability."),"warn");
    else if(job.state==="Faulted")stateNotice=strip("<b>Faulted job.</b> Inspect the sender and controller state before recovery. This screen cannot clear or restart it.","danger");
    else if(job.state==="Interrupted")stateNotice=strip("<b>Interrupted job.</b> Review the physical machine before the explicit reviewed-safe recovery flow. The sender never auto-resumes.","danger");
    else if(job.state==="Stopped")stateNotice=strip("<b>Job stopped.</b> The active-job pointer is clear. Validate and preflight are required before another start.","warn");
    else if(job.state==="Starting")stateNotice=strip("<b>Starting.</b> Waiting for the sender to acknowledge the running state.","");

    return '<div class="stack">'+motionBanner()+
      card('<div class="split"><h2>'+escapeHtml(job.name)+'</h2><span>'+badge(jobBadge,"blue")+badge(jobStateNames[job.state]||job.state,stateBadge)+'</span></div>'+
        '<div class="job-preview live-preview" data-live-preview role="group" aria-label="Interactive live preview generated from '+escapeHtml(job.name)+'. Use the mouse wheel or pinch to zoom and drag to pan."><div class="live-preview-placeholder">Loading live path…</div></div>'+
        meta([["Profile",escapeHtml(job.profileId)],["Bed motion",motionModeLabel(job.motionMode)],["Revision",String(job.revision)],["Lines",String(job.lineCount)]])+
        '<div class="metrics">'+
          metric("Progress",progressLabel,"data-job-progress-value")+
          metric("Estimated",formatDuration(job.estimatedDurationSeconds))+
          metric("Elapsed",'<span data-elapsed>'+formatDuration(elapsed)+'</span>')+
          metric("State",jobStateNames[job.state]||escapeHtml(job.state))+
        '</div>'+
        jobProgressMarkup(progressValue,progressLabel)+
        (etaPhase?'<p class="small muted">'+escapeHtml(etaPhase)+'</p>':'')+
        '<p class="small muted">Elapsed time is measured from the sender Running transition. Progress and duration appear only when the transport or converter supplies them; the mock sender does not fabricate either.</p>',false)+
      stateNotice+
      renderWorkQueueCards()+
      card('<div class="split"><h2>Pre-print registration</h2>'+badge(job.motionMode==="XYOnly"?"CENTER ONLY":job.motionMode==="XThetaYTheta"?"CENTER + INDEX":"UNKNOWN",job.motionMode==="Unknown"?"warn":"blue")+'</div>'+
        '<p class="small">'+escapeHtml(registration.summary)+'</p>'+
        button("Open registration requirements","open-register","ghost",true),false)+
      card('<div class="split"><h2>Camera</h2>'+cameraBadge()+'</div>'+cameraView()+
        button("Open camera views","camera-page","ghost",true),true)+
      strip(runtimeChannelAvailable()?"Feed override, Start, Pause/Resume and Stop follow sender-reported authority and state. Start validates and preflights the uploaded job before motion. Registration, jog and recovery actions remain disabled. Physical emergency stop remains independent.":"Transport, registration and recovery actions remain disabled. Physical emergency stop remains independent.","")+
      '</div>';
  }
  function renderJog(){
    var axisHint = app.jogSystem==="pen"?"Pen X/Y axes":
      app.jogSystem==="camera"?"Raw grblHAL Z/B axes — do not assume Cartesian camera X/Y":"Controller A axis (motor-shaft degrees until conversion is commissioned)";
    function jog(label,direction,active) {
      return '<button class="btn ghost" type="button" data-jog="'+direction+'"'+(active&&canJog()?'':' disabled')+' aria-label="Jog '+label+'">'+label+"</button>";
    }
    return '<div class="stack">'+motionBanner()+
      card('<h2>Motion system</h2><div class="choice-row">'+
        choose("jogSystem","pen","Pen XY",app.jogSystem)+
        choose("jogSystem","camera","Camera ZB",app.jogSystem)+
        choose("jogSystem","rotary","Rotary A",app.jogSystem)+'</div>'+
        '<p class="small muted">'+axisHint+'</p>'+
        '<div class="split"><span class="field-label">Jog increment</span>'+badge(app.jogStep+(app.jogSystem==="rotary"?"°":" mm"),"blue")+'</div>'+
        '<div class="choice-row">'+choose("jogStep","0.1","0.1",String(app.jogStep))+
        choose("jogStep","1","1",String(app.jogStep))+
        choose("jogStep","10","10",String(app.jogStep))+'</div>',false)+
      card('<div class="split"><h2>Manual positioning</h2>'+badge(canJog()?"Jog permitted (demo)":"JOG LOCKED",canJog()?"good":"warn")+'</div>'+
        '<div class="jog-pad"><span></span>'+jog("↑","up",app.jogSystem!=="rotary")+'<span></span>'+
          jog("←","left",true)+'<span class="center">'+(app.jogSystem==="rotary"?"A":app.jogSystem==="camera"?"Z / B":"X / Y")+'</span>'+jog("→","right",true)+
          '<span></span>'+jog("↓","down",app.jogSystem!=="rotary")+'<span></span></div>'+
        '<p class="small muted">Jog controls are locked during drawing, inspection, faults or uncertain controller state. Camera Z/B kinematics and limits must be commissioned first.</p>',false)+
      nav("tools","⚙","Homing and protected macros","Home & Register, Pen Lift & Park")+
      '</div>';
  }
  function renderTools(){
    function toolSection(title,caption,items){
      return '<section class="tool-section"><div class="tool-section-head"><h2>'+title+'</h2><span>'+caption+'</span></div><div class="nav-list">'+items+'</div></section>';
    }
    return '<div class="stack"><div class="section-head"><h1>Machine tools</h1>'+badge("3 groups","blue")+'</div>'+
      toolSection("Inspection & alignment","Optical reference and camera",
        nav("register","◎","Optical registration","Bed center first, then B00 Theta zero")+
        nav("fiducials","▦","Fiducial diagnostics","20 permanent outer-ring AprilTags")+
        nav("camera","▣","Camera inspection station","Preview, last image, and overlays"))+
      toolSection("Machine setup","Motion, macros, and coordinates",
        nav("pen","✎","Pen, homing & macros","Protected operations and controller-owned sequences")+
        nav("frames","⌖","Coordinates & work zero","Five-axis coordinates and reference frames"))+
      toolSection("Host & diagnostics","Pi services and connection health",
        nav("settings","⏻","Pi settings & power","Display, network and safe system actions")+
        nav("system","ℹ","System diagnostics","Connection health and demo controls"))+
      '</div>';
  }
  function regSteps(labels){
    return '<div class="steps">'+labels.map(function(t,i){
      var k=app.demo&&app.regIndex>i?"done":app.demo&&app.stage==="registering"&&app.regIndex===i?"active":"";
      return '<div class="step '+k+'"><span class="step-number">'+(k==="done"?"✓":i+1)+'</span><span>'+t+'</span></div>';
    }).join("")+'</div>';
  }
  function renderRegister(){
    if(!app.demo){
      var job=senderJob();
      var plan=registrationPlan(job);
      var mode=job?job.motionMode:"Unknown";
      var modeBadge=mode==="XYOnly"?"CENTER ONLY":mode==="XThetaYTheta"?"CENTER + OUTER INDEX":"MODE UNKNOWN";
      return '<div class="stack">'+motionBanner()+
        card('<div class="split"><h2>Registration selection</h2>'+badge(modeBadge,mode==="Unknown"?"warn":"blue")+'</div>'+
          meta([["Job",job?escapeHtml(job.name):"No job"],["Bed motion",motionModeLabel(mode)],["Source","G-code header"],["Revision",job?String(job.revision):"—"]])+
          meta([["Existing macro path",escapeHtml(plan.macros)]])+
          '<p class="small">'+escapeHtml(plan.summary)+'</p>',false)+
        card('<div class="split"><h2>'+escapeHtml(plan.title)+'</h2>'+badge("REQUIRED",mode==="Unknown"?"warn":"blue")+'</div>'+
          (plan.steps.length?regSteps(plan.steps):strip("No registration sequence is selected until a recognized bed-motion mode is present.","warn"))+
          '<div class="metrics">'+
            metric("Bed center / G54",plan.steps.length?"Required":"Unknown")+
            metric("Outer A index",mode==="XThetaYTheta"?"Required":mode==="XYOnly"?"Not required":"Unknown")+
          '</div>',false)+
        card('<h2>Execution boundary</h2>'+
          (mode==="XYOnly"?strip("P100 Q3 exists in the installed macro source but is still deliberately locked pending center-only production review. This screen selects the correct procedure; it does not unlock the macro.","warn"):'')+
          '<p class="small muted">This page derives the correct pre-print registration plan from the uploaded program. The actual controller-owned center and index procedures remain locked until the real sender/safety authority is integrated.</p>'+
          button("Registration execution locked","registration-locked","primary",false),false)+
        '</div>';
    }

    var labels=["Home CoreZB and verify geometry","Fit bed center from rotating fiducials","Align B00 to calibrated east-side θ=0°","Check outer fiducial ring","Save registration evidence"];
    return '<div class="stack">'+motionBanner()+
      strip("Leave the completed artwork taped in place. Keep all permanent outer-ring AprilTags unobstructed.")+
      card('<div class="split"><h2>Registration sequence</h2>'+badge(app.stage==="registering"?"In progress (demo)":"Not running",app.stage==="registering"?"blue":"")+'</div>'+
        regSteps(labels)+
        button(app.stage==="registering"?"Advance simulation":"Run registration",app.stage==="registering"?"advance-register":"start-register","primary",app.demo&&(app.machine==="idle")&&(app.stage==="ready"||app.stage==="registering")),false)+
      card('<h2>Measured references</h2><div class="metrics">'+
        metric("Rotation center X",app.demo&&app.regIndex>=2?"0.00 mm (demo)":"— mm")+
        metric("Rotation center Y",app.demo&&app.regIndex>=2?"0.00 mm (demo)":"— mm")+
        metric("Optical θ zero",app.demo&&app.regIndex>=3?"B00 (demo)":"Unverified")+
        metric("Fiducials",app.demo&&app.regIndex>=4?"20 / 20 (demo)":"— / 20")+
      '</div><p class="small muted">No numerical measurement is shown until a calibrated camera and motion supervisor provide evidence.</p>',true)+
      '</div>';
  }
  function renderFiducials(){
    var count=app.demo&&app.regIndex>=4?20:0;
    var tags=Array.from({length:20},function(_,i){ var id="B"+String(i).padStart(2,"0");return '<div class="tag '+(i<count?"found":"")+'" title="'+id+'">'+id+'</div>';}).join("");
    return '<div class="stack">'+card('<div class="split"><h2>Permanent ring</h2>'+badge(count?(count+"/20 detected · DEMO"):"No scan","blue")+'</div>'+
      '<div class="tag-grid">'+tags+'</div>'+
      strip("These are nominal tag IDs, not detected live markers. Actual positions/orientations are measured during commissioning.")+
      button("Open optical registration","open-register","primary",true),false)+
      nav("camera","▣","Inspect camera image","Verify field of view and fiducial visibility")+'</div>';
  }
  function renderCamera(){
    var status=app.camera.status;
    var source=cameraSource();
    var resolution=source&&source.currentResolution?source.currentResolution.width+"×"+source.currentResolution.height:"Unavailable";
    return '<div class="stack">'+motionBanner()+
      card('<div class="split"><h2>Stationary west camera</h2>'+cameraBadge()+'</div>'+
        '<div class="choice-row">'+
        choose("cameraMode","preview","Preview",app.cameraMode)+
        choose("cameraMode","still","Last still",app.cameraMode)+
        choose("cameraMode","overlay","Overlay",app.cameraMode)+'</div>'+
        cameraView()+
        meta([["Camera state",escapeHtml(cameraStateLabel(cameraState()))],["Endpoint",escapeHtml(status&&status.endpoint||"Configured on Pi")],["Resolution",escapeHtml(resolution)],["Last response",escapeHtml(status&&status.lastResponseAt||"None")]])+
        (app.camera.error||status&&status.lastError?strip('<b>Camera error.</b> '+escapeHtml(app.camera.error||status.lastError),"danger"):"")+
        '<div class="btn-row two">'+
        button("Refresh camera status","refresh-camera","ghost",!app.demo&&typeof fetch==="function")+
        button("Capture full-resolution still","capture-camera","primary",cameraCanCapture())+'</div>'+
        '<p class="small muted">MJPEG preview is proxied through the Pi. Captures remain separate from preview compression. This surface cannot start a scan or unlock motion.</p>',false)+
      strip("Camera availability never grants machine authority. The ESP32-P4 is reachable only on the isolated machine Ethernet path after switch commissioning.","warn")+
      nav("fiducials","▦","Fiducial visibility","View expected tag IDs and registration status")+'</div>';
  }
  function renderPen(){
    return '<div class="stack">'+motionBanner()+
      card('<h2>Protected operations</h2><p class="small muted">Home & Register includes the M5 pen-clear dwell and is sufficient to print. Pen Up & Park is optional full GP2 retract and off-bed park. These actions require a verified Idle state and use established controller macros and toolhead handshakes — never generic homing G-code.</p>'+
      button("Home & Register","home-park","primary",canRunCommissioningMacro())+
      button("Pen Up & Park (optional)","pen-park","ghost",canRunCommissioningMacro()),false)+
      strip("M5 is PEN_CLEAR, not proof of full retract. Controller-owned P100/P116 and the verified park contract must be honored.","warn")+
      '</div>';
  }
  function renderFrames(){
    return '<div class="stack">'+card('<h2>Coordinate references</h2>'+
      meta([["Work offset","G54 (when supplied)"],["Pen","X / Y"],["Bed controller axis","A — motor-shaft degrees"],["CoreZB raw axes","Z / B"],["Optical rotary center","Unverified"],["Optical zero","Unverified"]])+
      strip("Optical θ=0° and the controller A-axis coordinate must be explicitly reconciled. A commanded angle is not itself an optical measurement."),false)+'</div>';
  }
  function renderPiSettings(){
    var brightness = app.brightness === null ? "Reading…" :
      (app.brightness + " / 31 · " + Math.round(app.brightness * 100 / 31) + "%");
    var brightnessValue = app.brightness === null ? 1 : app.brightness;
    var settingsReady = app.brightness !== null && !app.settingsError;
    var powerEnabled = settingsReady && !app.systemActionPending && app.machine === "idle";
    var battery=batteryView();
    var batteryData=app.battery.data||{};
    var batteryPercent=battery.available?Number(batteryData.percent).toFixed(1)+"%":"Unavailable";
    var batteryCharge=battery.available?(batteryData.charging?"Charging":"On battery"):"—";
    var batteryVoltage=battery.available&&typeof batteryData.voltage_volts==="number"?
      Number(batteryData.voltage_volts).toFixed(3)+" V":"—";
    var batteryAge=battery.available&&typeof batteryData.age_seconds==="number"?
      Math.round(batteryData.age_seconds)+" s ago":"—";
    return '<div class="stack">'+
      strip("<b>LOCAL PI CONTROLS.</b> Brightness, timeout and power actions affect this Raspberry Pi immediately. They are not simulation controls.","warn")+
      (app.settingsError?strip("<b>Settings service unavailable.</b> "+escapeHtml(app.settingsError),"danger"):'')+
      card('<div class="split"><h2>Display brightness</h2>'+badge(settingsReady?"LOCAL":"CHECKING",settingsReady?"good":"warn")+'</div>'+
        '<div class="split"><span class="field-label">Panel brightness</span><b id="brightness-label">'+brightness+'</b></div>'+
        '<input type="range" class="slider" min="1" max="31" step="1" value="'+brightnessValue+'" data-input="brightness" aria-label="Display brightness"'+(settingsReady?'':' disabled')+'>'+
        '<div class="choice-row">'+
          button("25%","brightness-8","ghost",settingsReady)+
          button("50%","brightness-16","ghost",settingsReady)+
          button("75%","brightness-23","ghost",settingsReady)+
          button("100%","brightness-31","ghost",settingsReady)+
        '</div>',false)+
      card('<div class="split"><h2>HMI battery</h2>'+badge(battery.stale?"STALE":battery.available?"LIVE":"CHECKING",battery.kind)+'</div>'+
        meta([["Charge",batteryPercent],["Power",batteryCharge],["Cell voltage",batteryVoltage],["Last reading",batteryAge],["Source","X728 MAX17043 fuel gauge"]])+
        '<p class="small muted">Read-only charge state from the HMI battery guard. While Linux is running, the guard keeps the pack between 75% and 80%.</p>',false)+
      card('<h2>Touch-resume splash</h2>'+
        '<p class="small muted">After this idle period, the branded splash appears over the current page. Touch returns to that page.</p>'+
        '<div class="choice-row">'+
          choose("timeout","0","Off",String(app.timeoutMinutes),settingsReady&&splashChoiceAllowed(0))+
          choose("timeout","1","1 min",String(app.timeoutMinutes),settingsReady&&splashChoiceAllowed(1))+
          choose("timeout","5","5 min",String(app.timeoutMinutes),settingsReady&&splashChoiceAllowed(5))+
          choose("timeout","10","10 min",String(app.timeoutMinutes),settingsReady&&splashChoiceAllowed(10))+
          choose("timeout","30","30 min",String(app.timeoutMinutes),settingsReady&&splashChoiceAllowed(30))+
        '</div>',false)+
      card('<h2>Screen power off</h2>'+
        '<p class="small muted">After this idle period, the panel and backlight turn off. Touch wakes the current page directly, without another splash.</p>'+
        '<div class="choice-row">'+
          choose("screenOff","0","Off",String(app.screenOffMinutes),settingsReady&&screenOffChoiceAllowed(0))+
          choose("screenOff","1","1 min",String(app.screenOffMinutes),settingsReady&&screenOffChoiceAllowed(1))+
          choose("screenOff","5","5 min",String(app.screenOffMinutes),settingsReady&&screenOffChoiceAllowed(5))+
          choose("screenOff","15","15 min",String(app.screenOffMinutes),settingsReady&&screenOffChoiceAllowed(15))+
          choose("screenOff","30","30 min",String(app.screenOffMinutes),settingsReady&&screenOffChoiceAllowed(30))+
          choose("screenOff","60","60 min",String(app.screenOffMinutes),settingsReady&&screenOffChoiceAllowed(60))+
        '</div>',false)+
      card('<div class="split"><h2>Network information</h2>'+button("Refresh","refresh-settings","ghost",!app.settingsLoading)+'</div>'+
        renderNetworkBlock("Wi-Fi",app.networkWifi,"wifi")+
        renderNetworkBlock("Ethernet",app.networkEthernet,"ethernet")+
        '<p class="small muted">Addresses and link state are read-only. Network-changing controls remain unavailable here until an on-screen keyboard and a safe wired-network profile are configured.</p>',false)+
      card('<h2>System power</h2>'+
        meta([["Cutting power",app.machine==="idle"?"Machine state is idle":"Stop or hold before proceeding"],["Scope","The Raspberry Pi only"]])+
        '<div class="btn-row two">'+
          button("Restart Pi","reboot-pi","primary",powerEnabled)+
          button("Power off Pi","poweroff-pi","red",powerEnabled)+
        '</div>'+
        strip("Restart and power off always require confirmation. Ensure any plot or inspection is stopped and the pen is safely parked.","warn"),false)+
      '</div>';
  }
  function renderInspect(){
    var s=app.demo?status():"Service unavailable";
    return '<div class="stack">'+motionBanner()+
      card('<div class="split"><h2>Post-print workflow</h2>'+badge(s,app.demo?"blue":"warn")+'</div>'+
      meta([["Inspection",s],["Submission gate",locked()?"Locked":"Ready (demo)"],["Completed job",app.demo&&app.done?"Verified (demo)":"Unverified"],["Capture queue",app.demo&&app.stage==="awaiting_windows"?"1 pending (demo)":"—"]])+
      progress(app.demo?app.scanProgress:0)+
      '<p class="small muted">Automatic inspection starts only after a confirmed normal program end, Idle, full pen retract and park. Not just 100% of lines sent.</p>',false)+
      '<div class="nav-list">'+
        nav("scan","▤","Scan progress","Center → Theta zero → ring → artwork")+
        nav("sync","⇄","Windows synchronization","Pending packages and safe recovery")+
        nav("results","◎","Inspection results","Executed strokes versus observed ink")+
        nav("profiles","◴","Approved calibration","Current generation and two previous")+
      '</div>'+
      '</div>';
  }
  function renderScan(){
    var steps=["Verify normal job end and pen park","Register bed center optically","Establish B00 optical Theta zero","Inspect bed fiducials","Capture artwork tiles","Queue images for Windows"];
    return '<div class="stack">'+card('<div class="split"><h2>Capture workflow</h2>'+badge(status(),app.demo?"blue":"warn")+'</div>'+
      '<div class="steps">'+steps.map(function(t,i){var complete=app.demo&&app.stage==="awaiting_windows";return '<div class="step '+(complete?"done":"")+'"><span class="step-number">'+(complete?"✓":i+1)+'</span><span>'+t+'</span></div>';}).join("")+'</div>'+
      '<div class="split"><span class="muted">Scan coverage (simulation)</span><b>'+(app.demo?app.scanProgress+"%":"—")+'</b></div>'+
      progress(app.demo?app.scanProgress:0)+
      button("Advance scan simulation","advance-scan","primary",app.demo&&app.stage==="scanning")+
      button("Start manual scan (after verified completion)","manual-scan","ghost",app.demo&&app.machine==="idle"&&app.done&&app.stage==="ready"),false)+
      strip("The scan does not move the pen to correct this drawing. Still images are acquired one at a time and queued for Windows analysis.")+'</div>';
  }
  function renderSync(){
    var pending=app.demo&&(app.stage==="awaiting_windows"||app.stage==="evaluating");
    return '<div class="stack">'+motionBanner()+
      card('<h2>Inspection package</h2>'+
        meta([["Windows",app.demo?"Offline (demo)":"Not connected"],["Queued jobs",pending?"1 (demo)":"None available"],["Transfer",pending?"Pending / evaluating":"Not started"],["Approved profile",app.demo?"CAL-003 (demo)":"Unknown"]])+
        '<p class="small muted">JPEG tiles are retained until a successful committed result or acknowledged cancellation. G-code submissions remain locked while unresolved.</p>',false)+
      card('<h2>Recovery</h2><div class="btn-row two">'+
        button("Retry Sync","retry-sync","primary",app.demo&&app.stage==="awaiting_windows")+
        button("Cancel & Revert","cancel-sync","red",pending)+'</div>'+
        button("Finalize evaluation (demo)","finish-evaluation","ghost",app.demo&&app.stage==="evaluating")+
        strip("Cancellation requires confirmation and preserves the last approved profile; it cannot erase an unresolved transaction without an acknowledgment.","warn"),false)+
      '</div>';
  }
  function renderResults(){
    return '<div class="stack">'+card('<h2>Artwork comparison</h2>'+
      strip("No verified results. Windows must match captured ink against the executed G-code stroke manifest and validate any candidate compensation.")+
      meta([["Missing strokes","—"],["Extra marks","—"],["Path deviation","—"],["Validation","Not available"]])+
      '<p class="small muted">Do not apply a free best-fit alignment that erases global placement errors. Without optional paper markers, some paper slips are ambiguous.</p>',false)+
      nav("profiles","◴","Calibration history","View approved rolling generations")+'</div>';
  }
  function renderProfiles(){
    var names=app.demo?["CAL-003 — approved (demo)","CAL-002 — previous (demo)","CAL-001 — oldest retained (demo)"]:[];
    return '<div class="stack">'+card('<h2>Approved profiles</h2>'+
      (names.length?names.map(function(n,i){return '<div class="split profile-row"><span class="strong">'+n+'</span>'+badge(i===0?"ACTIVE":"ARCHIVED",i===0?"good":"")+'</div>';}).join(""):'<p class="muted">No calibration store connected.</p>')+
      strip("Keep exactly three approved generations: current, N−1, N−2. Failed or canceled candidates do not consume a generation.")+
      '<p class="small muted">Windows fits and validates candidates. The Pi stores only committed approvals and enforces profile/hash checks before accepting new G-code.</p>',false)+'</div>';
  }
  function controllerSettingValue(snapshot,id) {
    if(!snapshot||!Array.isArray(snapshot.settings))return "Unavailable";
    var setting=snapshot.settings.find(function(item){return item&&item.id===id;});
    if(!setting)return "Unavailable";
    if(setting.decodedValue)return setting.decodedValue;
    return String(setting.rawValue)+(setting.unit?" "+setting.unit:"");
  }
  function controllerSettingRows(snapshot) {
    var ids=[20,22,100,101,110,111,120,121];
    var pairs=[];
    ids.forEach(function(id){
      var setting=snapshot&&Array.isArray(snapshot.settings)?
        snapshot.settings.find(function(item){return item&&item.id===id;}):null;
      var label=setting&&setting.label?setting.label:("$"+id);
      pairs.push(["$"+id+" · "+escapeHtml(label),escapeHtml(controllerSettingValue(snapshot,id))]);
    });
    return pairs;
  }
  function renderControllerSettingsCard(){
    if(app.demo){
      return card('<div class="split"><h2>Controller settings · read only</h2>'+badge("DEMO","blue")+'</div>'+
        '<p class="small muted">Live controller settings are not fabricated in demo mode. The live sender exposes a small read-only subset here; full read-only settings remain in Converter V2.</p>',false);
    }
    var state=app.sender.controllerSettings;
    var snapshot=state.data;
    var kind=state.error?"warn":snapshot&&snapshot.isFresh?"good":"warn";
    var label=state.loading?"LOADING":state.error?"ERROR":snapshot?(snapshot.isFresh?"FRESH":"STALE"):"NOT LOADED";
    var body="";
    if(state.loading&&!snapshot){
      body='<p class="small muted">Reading controller settings…</p>';
    }else if(state.error&&!snapshot){
      body=strip('<b>Controller settings unavailable.</b> '+escapeHtml(state.error),"warn");
    }else if(snapshot){
      var captured=snapshot.capturedAt?String(snapshot.capturedAt):"Unavailable";
      body=meta([
        ["Controller",escapeHtml(snapshot.identity||"Unidentified controller")],
        ["Firmware",escapeHtml(snapshot.firmware||"Unknown")],
        ["Snapshot",badge(label,kind)],
        ["Captured",escapeHtml(captured)],
        ["Fingerprint",escapeHtml(snapshot.fingerprint||"Unavailable")]
      ])+
      meta(controllerSettingRows(snapshot))+
      (state.error?strip('<b>Refresh failed.</b> '+escapeHtml(state.error),"warn"):"")+
      '<p class="small muted">Read-only subset. Full controller settings remain read-only in Converter V2; persistent edits and raw controller commands are unavailable in this HMI.</p>';
    }else{
      body='<p class="small muted">Refresh after the sender connection is verified to read the controller snapshot.</p>';
    }
    return card('<div class="split"><h2>Controller settings · read only</h2>'+badge(label,kind)+'</div>'+
      body+
      button("Refresh controller settings","refresh-controller-settings","ghost",!state.loading),false);
  }
  function renderSystem(){
    var senderState=app.demo?"Simulation":app.sender.connection;
    var streamId=app.sender.streamId?app.sender.streamId.slice(0,12)+"…":"—";
    return '<div class="stack">'+card('<h2>Connection health</h2>'+
      meta([["Sender monitor",senderState],["Event stream",streamId],["Sequence",'<span data-sender-sequence>'+(app.demo?"—":String(app.sender.sequence))+'</span>'],["Controller state",'<span data-controller-state>'+escapeHtml(controllerStatusView().state)+'</span>'],["Controller link",escapeHtml(controllerStatusView().connection)],["Current operation",escapeHtml(controllerStatusView().operation||"None")],["Position",'<span data-machine-position>'+escapeHtml(formatMachinePosition())+'</span>'],["ESP32-P4 camera",app.demo?"Simulated endpoint":cameraStateLabel(cameraState())],["Hardware authority",escapeHtml(controllerStatusView().authority)],["Emergency stop","External physical circuit"]])+
      (app.demo?strip("This frontend does not send G-code or control motors. Demo transitions are synthetic.","warn"):motionBanner()),false)+
      renderControllerSettingsCard()+
      card('<h2>Preview controls</h2>'+
        (app.demo?
          button("Exit demo","exit-demo","ghost",true)+
          button("Simulate verified job completion","sim-complete","primary",app.machine==="run"||app.machine==="hold")+
          button("Reset simulation","reset-demo","ghost",true)
          :button("Try interactive demo","enter-demo","primary",true))+
        '<p class="small muted">Demo transitions are synthetic and do not prove park sensing, machine homing or image accuracy. No demonstration action talks to hardware.</p>',false)+'</div>';
  }
  var renderers = {
    home:renderHome,run:renderRun,jog:renderJog,tools:renderTools,
    register:renderRegister,fiducials:renderFiducials,camera:renderCamera,pen:renderPen,
    frames:renderFrames,settings:renderPiSettings,inspect:renderInspect,scan:renderScan,sync:renderSync,
    results:renderResults,profiles:renderProfiles,system:renderSystem
  };
  function clampFeedOverride(value) {
    return Math.max(10,Math.min(200,Math.round(Number(value)||100)));
  }
  function applyRuntimeSnapshot(runtime) {
    if(!runtime||typeof runtime!=="object")return;
    if(app.sender.status)app.sender.status.runtimeControls=runtime;
    if(typeof runtime.feedOverridePercent==="number")
      app.override=clampFeedOverride(runtime.feedOverridePercent);
  }
  function refreshSenderRuntimePolicy() {
    if(app.demo||typeof fetch!=="function")return;
    fetch("/api/sender/runtime-policy",{cache:"no-store"}).then(function(response){
      if(!response.ok)throw new Error("Runtime policy unavailable");
      return response.json();
    }).then(function(policy){
      app.sender.runtimeControlsEnabled=!!(policy&&policy.runtimeControlsEnabled===true);
      app.sender.commissioningMacrosEnabled=!!(policy&&policy.commissioningMacrosEnabled===true);
      if(senderConnected())render();
    }).catch(function(){
      app.sender.runtimeControlsEnabled=false;
      app.sender.commissioningMacrosEnabled=false;
      if(senderConnected())renderTransport();
    });
  }
  function applyOperatorResult(data) {
    if(data&&typeof data.feedOverridePercent==="number"){
      applyRuntimeSnapshot(data);
      return;
    }
    if(data&&Array.isArray(data.programs)){
      var workQueue=app.sender.workQueue;
      if(workQueue&&Array.isArray(workQueue.queue)){
        var replaced=false;
        workQueue.queue=workQueue.queue.map(function(item){
          if(item&&item.id===data.id){replaced=true;return data;}
          return item;
        });
        if(!replaced&&data.state!=="Completed")workQueue.queue.push(data);
      }
      return;
    }
    if(!data||!data.id)return;
    if(app.sender.activeJob&&app.sender.activeJob.id===data.id){
      app.sender.activeJob=data;
    }
    if(app.sender.latestJob&&app.sender.latestJob.id===data.id){
      app.sender.latestJob=data;
    }
    if(["Starting","Running","Held"].indexOf(data.state)>=0){
      app.sender.activeJob=data;
    }
  }
  function senderOperatorRequest(operation,successMessage) {
    if(!runtimeChannelAvailable()||app.sender.runtimeBusy)return Promise.resolve(null);
    if(typeof fetch!=="function")return Promise.resolve(null);
    var controls=operatorControls();
    if(!controls)return Promise.resolve(null);
    app.sender.runtimeBusy=true;
    app.sender.runtimeError="";
    if(app.page==="pen")render();else renderTransport();
    return Promise.resolve().then(operation).then(function(data){
      applyOperatorResult(data);
      app.sender.runtimeBusy=false;
      if(successMessage)toast(successMessage);
      render();
      return data;
    }).catch(function(error){
      app.sender.runtimeBusy=false;
      app.sender.runtimeError=error.message||"Runtime control unavailable";
      toast(app.sender.runtimeError);
      if(app.page==="pen")render();else renderTransport();
      return null;
    });
  }
  function senderRuntimeRequest(action,payload,successMessage) {
    var controls=operatorControls();
    if(!controls)return Promise.resolve(null);
    return senderOperatorRequest(function(){
      return action==="feed-override"?
        controls.requestFeedOverride(payload&&payload.percent):
        controls.requestRuntimeAction(action);
    },successMessage);
  }
  function requestFeedOverride(percent) {
    if(!canFeedOverride())return Promise.resolve(null);
    var target=clampFeedOverride(percent);
    return senderRuntimeRequest(
      "feed-override",
      {percent:target},
      "Feed override set to "+target+"%."
    );
  }
  function requestActiveJobAction(action,successMessage) {
    return senderRuntimeRequest(action,null,successMessage);
  }
  function requestCommissioningMacro(name) {
    var controls=operatorControls();
    if(!controls||!canRunCommissioningMacro())return Promise.resolve(null);
    var home=name==="home-park";
    return senderOperatorRequest(function(){
      return controls.requestCommissioningAction(home?"home-register":"pen-up-park");
    },home?
      "Home & Register (G65 P113) completed with fresh Idle acknowledgement.":
      "Pen Up & Park (G65 P116) completed with fresh Idle acknowledgement.");
  }
  function requestStartJob(job,successMessage) {
    var controls=operatorControls();
    if(!controls||!job||!canStart())return Promise.resolve(null);
    return senderOperatorRequest(function(){
      return controls.requestStartJob(job.id);
    },successMessage);
  }
  function requestReprintPackage(packageId,packageName) {
    var controls=operatorControls();
    if(!controls||!canReprintPackage(packageId))return Promise.resolve(null);
    return senderOperatorRequest(function(){
      return controls.requestReprintPackage(packageId);
    },"Reprint requested: fresh Y → C → M → K copy for "+
      (packageName||"history package")+" is validating and starting.");
  }
  function requestPrintPackage(packageId,packageName) {
    var controls=operatorControls();
    if(!controls||!canPrintPackage(packageId))return Promise.resolve(null);
    return senderOperatorRequest(function(){
      return controls.requestPrintPackage(packageId);
    },"Package print requested for "+(packageName||"package")+
      ": Sender is starting the next channel in Y → C → M → K order; one Home & Register covers all four channels.");
  }
  function applySenderConnection(state,error){
    if(app.demo)return;
    var previous=app.sender.connection;
    app.sender.connection=state||"offline";
    app.sender.connectionError=error||"";
    if(state==="connected"&&previous!=="connected"&&app.sender.sequence){
      toast("Sender monitor connected; latest snapshot restored.");
    }
    render();
  }
  function applySenderSnapshot(snapshot){
    if(app.demo||!snapshot)return;
    if(snapshot.streamId===app.sender.streamId&&
       Number(snapshot.sequence)<Number(app.sender.sequence))return;
    var previousJob=senderJob();
    var previousProgress=previousJob?previousJob.progressPercent:null;
    [snapshot.activeJob,snapshot.latestJob].forEach(function(job){
      if(!job||(job.progressPercent!==null&&job.progressPercent!==undefined))return;
      if(job.state==="Completed"){job.progressPercent=100;return;}
      var activeProgress=snapshot.controllerProbe&&
        snapshot.controllerProbe.activeJobProgressPercent;
      if(typeof activeProgress==="number")job.progressPercent=activeProgress;
    });
    var incomingJob=snapshot.activeJob||snapshot.latestJob;
    var progressChanged=(incomingJob?incomingJob.progressPercent:null)!==previousProgress;
    var previousPresentation=senderPresentationSignature();
    app.sender.streamId=String(snapshot.streamId||"");
    app.sender.sequence=Number(snapshot.sequence)||0;
    app.sender.eventKind=String(snapshot.eventKind||"");
    app.sender.timestamp=String(snapshot.timestamp||"");
    app.sender.status=snapshot.status||null;
    app.sender.controllerProbe=snapshot.controllerProbe||null;
    app.sender.activeJob=snapshot.activeJob||null;
    app.sender.latestJob=snapshot.latestJob||null;
    app.sender.workQueue=snapshot.workQueue||{queue:[],pastPrints:[],maximumPastPrints:10};
    var runtime=snapshot.status&&snapshot.status.runtimeControls;
    if(runtime)applyRuntimeSnapshot(runtime);
    app.sender.runtimeError="";
    app.sender.connection="connected";
    app.sender.connectionError="";
    refreshControllerSettings(false);
    var active=senderActiveJob();
    if(isAutoRunState(active)&&app.sender.autoOpenedJobId!==active.id){
      app.sender.autoOpenedJobId=active.id;
      toast("Print received. Opening the live run monitor.");
      if(app.page==="run"){
        render();
        return;
      }
      go("run");
      return;
    }
    if(senderPresentationSignature()!==previousPresentation)render();
    else if(progressChanged&&typeof root.querySelectorAll!=="function")render();
    else updateMachineReadout();
  }
  function connectSenderMonitor(){
    if(app.demo||!window.XYThetaSenderMonitor)return;
    app.senderMonitor=window.XYThetaSenderMonitor.create({
      onConnection:applySenderConnection,
      onSnapshot:applySenderSnapshot
    });
  }
  function updateRunClock(){
    if(app.demo||app.page!=="run"||typeof document.querySelectorAll!=="function")return;
    var labels=document.querySelectorAll("[data-elapsed]");
    var text=formatDuration(elapsedSeconds(senderJob()));
    for(var i=0;i<labels.length;i++)labels[i].textContent=text;
  }
  function droValueText(a){
    var ax=app.positions;
    var value=app.demo?ax[a]:machinePositionValue(a);
    return value!==null?value.toFixed(a==="A"?1:3):"—";
  }
  function updateDro(){
    var axes=["X","Y","A","Z","B"];
    var cells=typeof document.querySelectorAll==="function"?
      document.querySelectorAll("[data-axis-value]"):[];
    if(cells&&cells.length===axes.length){
      for(var i=0;i<cells.length;i++){
        var axis=cells[i].getAttribute("data-axis-value");
        cells[i].textContent=droValueText(axis);
      }
      return;
    }
    document.getElementById("dro").innerHTML=axes.map(function(a){
      return '<div class="axis"><small>'+a+(a==="A"?" °":" mm")+'</small><strong data-axis-value="'+a+'">'+droValueText(a)+'</strong></div>';
    }).join("");
  }
  function updateMachineReadout(){
    updatePersistentStatus();
    updateDro();
    if(typeof root.querySelectorAll==="function"){
      var labels=root.querySelectorAll("[data-machine-position]");
      var text=formatMachinePosition();
      for(var i=0;i<labels.length;i++)labels[i].textContent=text;
      var sequences=root.querySelectorAll("[data-sender-sequence]");
      var sequence=String(app.sender.sequence);
      for(var j=0;j<sequences.length;j++)sequences[j].textContent=sequence;
      var controllers=root.querySelectorAll("[data-controller-state]");
      var controllerState=controllerStatusView().state;
      for(var k=0;k<controllers.length;k++)controllers[k].textContent=controllerState;
      var job=senderJob();
      var rawProgress=job?job.progressPercent:null;
      var numericProgress=typeof rawProgress==="number"&&isFinite(rawProgress);
      var progressText=numericProgress?Math.max(0,Math.min(100,rawProgress))+"%":"Not reported";
      var progressLabels=root.querySelectorAll("[data-job-progress-value]");
      for(var p=0;p<progressLabels.length;p++)progressLabels[p].textContent=progressText;
      var progressBars=root.querySelectorAll("[data-job-progress-bar]");
      for(var b=0;b<progressBars.length;b++){
        var bar=progressBars[b];
        bar.className=numericProgress?"progress":"progress unknown";
        if(numericProgress)bar.setAttribute("aria-valuenow",String(Math.max(0,Math.min(100,rawProgress))));
        var fill=bar.querySelector("[data-job-progress-fill]");
        if(fill)fill.style.width=numericProgress?Math.max(0,Math.min(100,rawProgress))+"%":"";
      }
      var progressNotes=root.querySelectorAll("[data-job-progress-note]");
      for(var n=0;n<progressNotes.length;n++){
        progressNotes[n].textContent=numericProgress?
          Math.max(0,Math.min(100,rawProgress))+"% reported":
          "Exact percentage is not reported; the plasma view shows completed commands.";
      }
    }
    syncLivePreview();
  }
  function setMarkup(node,markup){
    if(node.__hmiMarkup===markup)return false;
    node.__hmiMarkup=markup;
    node.innerHTML=markup;
    return true;
  }
  function renderTransport(){
    var feedEnabled=canFeedOverride();
    var feedTitle=app.sender.runtimeError?' title="'+escapeHtml(app.sender.runtimeError)+'"':"";
    var runtime=senderRuntimeControls();
    var pauseLabel=runtime&&runtime.pauseAfterStrokePending?"Pause queued…":
      runtime&&runtime.pausedAfterStroke?"Paused at pen-up":"Pause";
    setMarkup(document.getElementById("transport"),
      '<div class="transport-feed"'+feedTitle+'>'+
        '<span class="transport-feed-copy"><small>FEED</small><b id="override-label">'+app.override+'%</b></span>'+
        '<button type="button" class="transport-step" data-action="feed-down"'+(feedEnabled?'':' disabled')+' aria-label="Decrease feed override by 10 percent">−10</button>'+
        '<input type="range" class="transport-slider" min="10" max="200" step="'+(app.demo?'10':'1')+'" value="'+app.override+'" data-input="override" aria-label="Reported feed override"'+(feedEnabled?'':' disabled')+'>'+
        '<button type="button" class="transport-step" data-action="feed-up"'+(feedEnabled?'':' disabled')+' aria-label="Increase feed override by 10 percent">+10</button>'+
        '<button type="button" class="transport-reset" data-action="feed-reset"'+(feedEnabled?'':' disabled')+' aria-label="Reset feed override to 100 percent">100%</button>'+
      '</div>'+
      '<div class="transport-actions">'+
        button(canResume()?"Resume":"Start",canResume()?"resume":"start","green",canResume()||canStart())+
        button(pauseLabel,"pause","amber",canPause())+
        button("Stop","stop","red",canStop())+
      '</div>');
  }
  function render(resetScroll){
    var previousScroll=root.scrollTop||0;
    var page=pages[app.page]?app.page:"home";
    updateAppBar();
    updateDro();
    var pageChanged=setMarkup(root,renderers[page]());
    if(pageChanged)bindCameraMedia();
    renderTransport();
    if(pageChanged||resetScroll===true)root.scrollTop=resetScroll===true?0:previousScroll;
    syncLivePreview();
    if(page==="settings"||!app.settingsAttempted)refreshPiSettings(false);
    if(!app.battery.attempted)refreshBatteryStatus(false);
  }
  function bindCameraMedia(){
    if(typeof root.querySelector!=="function")return;
    var stream=root.querySelector("[data-camera-stream]");
    if(stream&&typeof stream.addEventListener==="function"){
      stream.addEventListener("error",cameraStreamFailed);
      stream.addEventListener("load",cameraStreamLoaded);
    }
    var still=root.querySelector("[data-camera-still]");
    if(still&&typeof still.addEventListener==="function"){
      still.addEventListener("error",cameraStillFailed);
    }
  }
  function syncLivePreview(){
    if(!livePreview||typeof root.querySelector!=="function")return;
    var host=root.querySelector("[data-live-preview]");
    livePreview.update(
      host,
      app.page==="run"?senderJob():null,
      app.page==="run"?senderControllerProbe():null
    );
  }
  function go(page) {
    if(!pages[page])return;
    app.page=page;
    var depth=(window.history.state&&window.history.state.depth||0)+1;
    window.history.pushState({page:page,depth:depth},"","#/"+page);
    render(true);
    root.focus({preventScroll:true});
  }
  function back(){
    if(app.page==="home")return;
    if(window.history.state&&window.history.state.depth>0)window.history.back();
    else {
      app.page=pages[app.page][1]||"home";
      window.history.replaceState({page:app.page,depth:0},"","#/"+app.page);
      render(true);root.focus({preventScroll:true});
    }
  }
  window.addEventListener("popstate",function(){
    var requested=window.location.hash.replace(/^#\//,"");
    var next=normalizePage(requested);
    app.page=next;
    if(next!==requested)window.history.replaceState({page:next,depth:0},"","#/"+next);
    render(true);
  });
  document.addEventListener("keydown",function(e){
    if(app.splashMode){
      dismissSplash();
      e.preventDefault();
      return;
    }
    resetIdleTimer();
    if(e.key==="Escape"){
      if(app.dialog){app.dialog=null;drawDialog();e.preventDefault();}
      else if(app.page!=="home"){back();e.preventDefault();}
    }
    if(e.key==="Backspace"&&!["INPUT","TEXTAREA"].includes(document.activeElement.tagName)&&app.page!=="home"){
      back();e.preventDefault();
    }
  });
  document.addEventListener("pointerdown",function(e){
    if(app.splashMode){
      e.preventDefault();
      e.stopPropagation();
      dismissSplash();
      return;
    }
    resetIdleTimer();
  });
  var toastTimeout;
  function toast(msg){
    var t=document.getElementById("toast");t.textContent=msg;t.classList.add("visible");
    clearTimeout(toastTimeout);toastTimeout=setTimeout(function(){t.classList.remove("visible");},3000);
  }
  var idleTimer;
  var startupSplashTimer;
  var splashOverlay=document.getElementById("splash-overlay");
  var splashTitle=document.getElementById("splash-title");
  var splashMessage=document.getElementById("splash-message");
  var splashMode=document.getElementById("splash-mode");
  function setSplash(mode) {
    app.splashMode=mode;
    splashOverlay.hidden=false;
    splashOverlay.classList[mode==="timeout"?"add":"remove"]("timeout");
    splashTitle.textContent=mode==="timeout"?"DISPLAY INACTIVITY TIMEOUT":"INITIALIZING OPERATOR INTERFACE";
    splashMessage.textContent=mode==="timeout"?"No controller connection is configured. Motion remains locked.":"Preparing local console";
    splashMode.textContent=app.demo?"SIMULATION · NO HARDWARE CONTROL":"UI PREVIEW · MOTION LOCKED";
    splashOverlay.focus();
  }
  function dismissSplash() {
    clearTimeout(startupSplashTimer);
    app.splashMode=null;
    splashOverlay.hidden=true;
    splashOverlay.classList.remove("timeout");
    resetIdleTimer();
  }
  function showIdle() {
    if (app.dialog || app.systemActionPending) {
      resetIdleTimer();
      return;
    }
    setSplash("timeout");
  }
  function resetIdleTimer() {
    clearTimeout(idleTimer);
    if(app.splashMode==="startup")return;
    if (app.timeoutMinutes > 0) {
      idleTimer=setTimeout(showIdle,app.timeoutMinutes*60000);
    }
  }
  function ask(title,message,proceed,confirmLabel){
    app.dialog={title:title,message:message,proceed:proceed,confirmLabel:confirmLabel||"Confirm"};
    drawDialog();
  }
  function drawDialog(){
    var area=document.getElementById("dialog-root");
    if(!app.dialog){area.innerHTML="";return;}
    area.innerHTML='<div class="scrim" role="presentation"><section class="dialog" role="alertdialog" aria-modal="true" aria-labelledby="dialog-title" aria-describedby="dialog-body">'+
      '<h2 id="dialog-title">'+app.dialog.title+'</h2><p id="dialog-body">'+app.dialog.message+'</p>'+
      '<div class="btn-row two">'+button("Cancel — Do Nothing","dialog-cancel","ghost",true)+button(app.dialog.confirmLabel,"dialog-confirm","red",true)+'</div></section></div>';
    area.querySelector('[data-action="dialog-cancel"]').focus();
  }
  function nextRegister(){
    if(app.stage!=="registering")return;
    app.regIndex+=1;
    if(app.regIndex>=5){app.regIndex=5;app.stage=app.done?"scanning":"ready";toast("Registration sequence finished (simulation only).");}
  }
  function action(name){
    if(name==="back"){back();return;}
    if(name==="status-run"){
      if(app.page==="run")render(true);
      else go("run");
      return;
    }
    if(name==="camera-page"){go("camera");return;}
    if(name==="refresh-camera"){refreshCameraStatus(true);return;}
    if(name==="refresh-controller-settings"){refreshControllerSettings(true);return;}
    if(name==="capture-camera"){
      if(!cameraCanCapture()){toast("Camera still capture is unavailable.");return;}
      app.camera.error="";
      app.camera.stillRevision=Date.now();
      app.cameraMode="still";
      render();
      return;
    }
    if(name==="open-register"){go("register");return;}
    if(name==="enter-demo"){window.location.search="?demo=1";return;}
    if(name==="exit-demo"){window.location.search="";return;}
    if(name==="refresh-settings"){refreshPiSettings(true);return;}
    if(name.indexOf("brightness-")===0){saveBrightness(Number(name.split("-")[1]));return;}
    if(name==="reboot-pi"){
      if(app.machine!=="idle"){toast("Stop or safely hold the machine before restarting the Pi.");return;}
      ask("Restart the Raspberry Pi?","All local processes will stop and the display will disconnect. Ensure any plot or inspection is stopped, the pen is safely parked, and there is no active machine motion.",function(){requestSystemAction("reboot");},"Restart Pi");
      return;
    }
    if(name==="poweroff-pi"){
      if(app.machine!=="idle"){toast("Stop or safely hold the machine before powering off the Pi.");return;}
      ask("Power off the Raspberry Pi?","The HMI and all local services will stop, and the Touch Display will go dark. Ensure any plot or inspection is stopped and the pen is safely parked.",function(){requestSystemAction("poweroff");},"Power off");
      return;
    }
    if(name==="dialog-cancel"){app.dialog=null;drawDialog();return;}
    if(name==="dialog-confirm"){var f=app.dialog&&app.dialog.proceed;app.dialog=null;drawDialog();if(f)f();render();return;}
    if(!app.demo){
      if(name==="feed-down"||name==="feed-up"||name==="feed-reset"){
        if(!canFeedOverride()){toast("Feed override is unavailable until the job is Running or Held.");return;}
        var feedTarget=name==="feed-reset"?100:clampFeedOverride(app.override+(name==="feed-down"?-10:10));
        requestFeedOverride(feedTarget);
        return;
      }
      if(name==="pause"){
        if(!canPause()){
          toast("Pause requires a running job with a P115 pen-clear boundary. Use Stop for an immediate controlled stop.");
          return;
        }
        requestActiveJobAction(
          "pause-after-stroke",
          "Pause queued: Sender will hold after the next acknowledged pen-up."
        );
        return;
      }
      if(name==="resume"){
        if(!canResume()){toast("Resume is not available from the current sender state.");return;}
        requestActiveJobAction("resume","Resume acknowledged by sender.");
        return;
      }
      if(name==="stop"){
        if(!canStop()){toast("Stop is not available from the current sender state.");return;}
        ask("Stop the current job?","The Pi sender will request a controlled stop. This is separate from the physical emergency stop and does not mark the job complete.",function(){
          requestActiveJobAction("stop","Stop acknowledged by sender.");
        },"Stop job");
        return;
      }
      if(name==="start"){
        var startJob=senderJob();
        if(!canStart()||!startJob){
          toast("Start requires an uploaded job, fresh Idle controller and current preflight.");
          return;
        }
        ask("Start "+startJob.name+"?","The Pi sender will validate and preflight this job, then start motion. Confirm the paper, bed and toolhead are clear and the physical emergency stop is ready.",function(){
          requestStartJob(startJob,"Start acknowledged by sender.");
        },"Start job");
        return;
      }
      if(name==="home-park"||name==="pen-park"){
        if(!canRunCommissioningMacro()){
          toast("Protected macros require an enabled commissioning proxy and a connected, fresh, Idle controller with no active job.");
          return;
        }
        var homeMacro=name==="home-park";
        ask(
          homeMacro?"Home & Register (G65 P113)?":"Pen Up & Park (G65 P116)?",
          homeMacro?
            "The carriage will home X/Y and perform the magnetic registration raster. Confirm the bed and travel envelope are clear, the pen is lifted, and the physical emergency stop is ready.":
            "The toolhead will confirm pen-clear, retract to GP2, home X/Y, and park off-bed. Confirm the bed and travel envelope are clear and the physical emergency stop is ready.",
          function(){requestCommissioningMacro(name);},
          homeMacro?"Run Home & Register":"Run Pen Up & Park"
        );
        return;
      }
      toast("Unavailable: this action is not exposed through the HMI runtime channel.");
      return;
    }
    if(name==="start"&&canStart()){
      app.machine="run";app.stage="drawing";app.done=false;toast("Simulated drawing started.");
    }else if(name==="pause"&&canPause()){
      app.machine="hold";app.stage="held";toast("Simulated pause at next pen-up.");
    }else if(name==="resume"&&canResume()){
      app.machine="run";app.stage="drawing";toast("Simulated run resumed.");
    }else if(name==="stop"&&canStop()){
      ask("Stop the current job?","This is a simulation. A real job stop would require sender acknowledgment and would not count as a completed print.",function(){
        app.machine="idle";app.stage="ready";app.done=false;app.progress=0;toast("Simulated job stopped.");
      });
    }else if(name==="feed-down"||name==="feed-up"||name==="feed-reset"){
      app.override=name==="feed-reset"?100:Math.max(10,Math.min(200,app.override+(name==="feed-down"?-10:10)));
      toast("Override preview: "+app.override+"% (not sent)");
    }else if(name==="home-park"||name==="pen-park"){
      if(canJog())ask(name==="home-park"?"Home & Register?":"Lift & Park Pen?","Controller-owned macros and toolhead clearance must be verified before this can operate real hardware. Demo will not move anything.",function(){toast("Protected operation simulated only.");});
    }else if(name==="start-register"&&app.machine==="idle"&&app.stage==="ready"){
      ask("Begin optical registration?","The bed and camera would move. Completed artwork must remain installed, with the outer fiducial ring uncovered. In demo, no motion occurs.",function(){app.stage="registering";app.regIndex=0;toast("Registration simulation started.");});
    }else if(name==="advance-register"){
      nextRegister();
    }else if(name==="advance-scan"&&app.stage==="scanning"){
      app.scanProgress=Math.min(100,app.scanProgress+25);
      if(app.scanProgress===100){app.stage="awaiting_windows";toast("Image package queued (simulation only).");}
    }else if(name==="manual-scan"&&app.done&&app.machine==="idle"&&app.stage==="ready"){
      ask("Inspect finished artwork?","Only safe after the entire program ends normally, full pen retract is confirmed, and the controller is Idle. Cancel does nothing.",function(){app.stage="registering";app.regIndex=0;app.scanProgress=0;});
    }else if(name==="retry-sync"&&app.stage==="awaiting_windows"){
      app.stage="evaluating";toast("Simulated Windows evaluation started.");
    }else if(name==="finish-evaluation"&&app.stage==="evaluating"){
      app.stage="ready";app.done=false;toast("Simulated outcome acknowledged; job gate released.");
    }else if(name==="cancel-sync"&&(app.stage==="awaiting_windows"||app.stage==="evaluating")){
      ask("Cancel sync & revert?","Discard this unresolved inspection transaction only after explicit acknowledgment. Preserve the last approved calibration profile. In demo, this changes simulated state only.",function(){app.stage="ready";app.done=false;app.scanProgress=0;toast("Simulated cancellation acknowledged.");});
    }else if(name==="sim-complete"&&(app.machine==="run"||app.machine==="hold")){
      ask("Simulate verified completion?","This test bypasses hardware validation ONLY in demo mode. A real completed print requires successful M2, drained sender, Idle, pen full-retract and park acknowledgments.",function(){
        app.machine="idle";app.done=true;app.progress=100;app.stage="registering";app.regIndex=0;app.scanProgress=0;toast("Post-print optical registration simulation started.");
      });
    }else if(name==="reset-demo"){
      window.location.search="?demo=1";return;
    }
    render();
  }
  root.addEventListener("click",function(e){
    var b=e.target.closest("[data-page], [data-action], [data-choose], [data-jog], [data-reprint], [data-print-package]");
    if(!b||b.disabled)return;
    if(b.dataset.page){go(b.dataset.page);return;}
    if(b.dataset.printPackage){
      var printPackageId=b.dataset.printPackage;
      var printPackage=senderWorkQueue().queue.find(function(item){
        return item&&item.id===printPackageId;
      });
      if(!printPackage||!canPrintPackage(printPackageId)){
        toast("Package print requires the FIFO-head package, enabled operator controls, a fresh connected Idle controller and no active job.");
        return;
      }
      var penChange=printPackage.state==="AwaitingPenChange";
      var resuming=printPackage.state!=="Queued";
      var nextProgram=(printPackage.programs||[]).find(function(program){
        return program.channel===printPackage.currentChannel;
      });
      var nextLabel=nextProgram&&nextProgram.label?nextProgram.label:
        printPackage.currentChannel||"next";
      ask(penChange?
          "Confirm "+escapeHtml(nextLabel)+" pen and start "+escapeHtml(printPackage.currentChannel||"next")+"?":
          (resuming?"Resume":"Start")+" package print for "+escapeHtml(printPackage.name||"package")+"?",
        penChange?
          "The previous channel is complete, clear, and parked. Install the "+escapeHtml(nextLabel)+" pen, then confirm to start "+(printPackage.currentChannel||"the next channel")+". Home & Register does not need to be repeated. Physical E-stop remains independent.":
          "The package order is Yellow → Cyan → Magenta → Black. One Home & Register covers the full package; each channel clears and parks before the next. The Sender starts Yellow (Y) first and resumes at the next incomplete channel. C → M → K advance only after verified completion and fresh safety checks. Physical E-stop remains independent.",
        function(){requestPrintPackage(printPackageId,printPackage.name);},
        penChange?"Start "+nextLabel+" pen":resuming?"Resume package print":"Start package print");
      return;
    }
    if(b.dataset.reprint){
      var packageId=b.dataset.reprint;
      var packageName=b.dataset.reprintName||"this package";
      if(!canReprintPackage(packageId)){
        toast("Reprint requires an empty queue, a fresh Idle controller and enabled operator controls.");
        return;
      }
      ask("Reprint "+escapeHtml(packageName)+"?",
        "This creates a fresh Y → C → M → K queue copy and starts it after validation, preflight and a fresh Idle controller check. Confirm the paper, bed, toolhead and physical emergency stop are ready.",
        function(){requestReprintPackage(packageId,packageName);},
        "Reprint package");
      return;
    }
    if(b.dataset.choose){
      var type=b.dataset.choose,val=b.dataset.value;
      if(type==="jogSystem")app.jogSystem=val;
      else if(type==="jogStep")app.jogStep=Number(val);
      else if(type==="cameraMode"){
        app.cameraMode=val;
        if(val==="still"&&!app.camera.stillRevision&&cameraCanCapture())app.camera.stillRevision=Date.now();
      }
      else if(type==="timeout"){saveTimeout(val);}
      else if(type==="screenOff"){saveScreenOff(val);}
      render();return;
    }
    if(b.dataset.jog){
      if(!canJog())return;
      var dir=b.dataset.jog,axis=app.jogSystem==="pen"?(dir==="left"||dir==="right"?"X":"Y"):
        app.jogSystem==="camera"?(dir==="left"||dir==="right"?"Z":"B"):"A";
      var sign=(dir==="left"||dir==="down")?-1:1;
      app.positions[axis]+=sign*app.jogStep;
      toast("Simulated "+axis+" jog only; no motor movement.");
      render();return;
    }
    if(b.dataset.action)action(b.dataset.action);
  });
  document.getElementById("app-bar").addEventListener("click",function(e){
    var b=e.target.closest("[data-action]");
    if(b)action(b.dataset.action);
  });
  document.getElementById("transport").addEventListener("click",function(e){
    var b=e.target.closest("[data-action]");
    if(b&&!b.disabled)action(b.dataset.action);
  });
  document.getElementById("transport").addEventListener("input",function(e){
    if(e.target.dataset.input==="override"&&app.demo){
      app.override=Number(e.target.value);
      var label=document.getElementById("override-label");if(label)label.textContent=app.override+"%";
    }
  });
  document.getElementById("transport").addEventListener("change",function(e){
    if(e.target.dataset.input!=="override")return;
    if(app.demo){toast("Override preview: "+app.override+"% (not sent)");return;}
    if(canFeedOverride())requestFeedOverride(Number(e.target.value));
  });
  document.getElementById("dialog-root").addEventListener("click",function(e){
    var b=e.target.closest("[data-action]");
    if(b)action(b.dataset.action);
  });
  root.addEventListener("input",function(e){
    if(e.target.dataset.input==="brightness"){
      app.brightness=Number(e.target.value);
      var brightnessLabel=document.getElementById("brightness-label");
      if(brightnessLabel)brightnessLabel.textContent=app.brightness+" / 31 · "+Math.round(app.brightness*100/31)+"%";
    }
  });
  root.addEventListener("change",function(e){
    if(e.target.dataset.input==="brightness")saveBrightness(app.brightness);
  });
  var initial=window.location.hash.replace(/^#\//,"");
  app.page=normalizePage(initial);
  window.history.replaceState({page:app.page,depth:0},"","#/"+app.page);
  render();
  refreshSenderRuntimePolicy();
  connectSenderMonitor();
  refreshCameraStatus(false);
  if(typeof setInterval==="function")setInterval(function(){refreshCameraStatus(false);},5000);
  if(typeof setInterval==="function")setInterval(function(){refreshBatteryStatus(true);},30000);
  if(typeof setInterval==="function")setInterval(updateRunClock,1000);
  setSplash("startup");
  startupSplashTimer=setTimeout(function(){
    if(app.splashMode==="startup")dismissSplash();
  },4000);
})();
