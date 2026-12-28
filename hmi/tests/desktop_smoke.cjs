const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(
  path.join(__dirname, "..", "desktop", "desktop.js"),
  "utf8"
);
const operatorSource = fs.readFileSync(
  path.join(__dirname, "..", "operator-controls.js"),
  "utf8"
);
const etaEstimatorSource = fs.readFileSync(
  path.join(__dirname, "..", "eta-estimator.js"),
  "utf8"
);
const desktopStyles = fs.readFileSync(
  path.join(__dirname, "..", "desktop", "desktop.css"),
  "utf8"
);
new vm.Script(source, {filename:"desktop.js"});
new vm.Script(operatorSource, {filename:"operator-controls.js"});
new vm.Script(etaEstimatorSource, {filename:"eta-estimator.js"});
assert.match(source, /embed=monitor/);
assert.match(source, /body\.classList\.add\("embed-monitor"\)/);
assert.match(
  desktopStyles,
  /\.camera-stage\s*\{[^}]*container-type:\s*size/,
  "The camera stage must expose its own size so the rotated feed can fit it"
);
assert.match(
  desktopStyles,
  /--desktop-monitor-aspect:\s*320\s*\/\s*220/,
  "Live plasma and the machine camera must share one responsive stage aspect ratio"
);
assert.match(
  desktopStyles,
  /\.job-preview\.live-preview\s*\{[^}]*width:\s*100%[^}]*aspect-ratio:\s*var\(--desktop-monitor-aspect\)/,
  "The live plasma stage must fill the available monitor width using the shared ratio"
);
assert.match(
  desktopStyles,
  /\.camera-stage\s*\{[^}]*aspect-ratio:\s*var\(--desktop-monitor-aspect\)/,
  "The machine camera stage must use the same responsive ratio as live plasma"
);
assert.match(
  desktopStyles,
  /\.camera-stage\s+\.camera-feed\s*\{[^}]*width:\s*100%[^}]*height:\s*100%[^}]*object-fit:\s*contain[^}]*transform:\s*translate\(-50%,\s*-50%\)\s*;/,
  "The physically rolled IMX477 must fit the stage directly as upright landscape without rotation"
);
assert.doesNotMatch(
  desktopStyles,
  /\.camera-stage\s+\.camera-feed[^}]*(?:scaleX\(\s*-1\s*\)|rotate\()/,
  "The desktop machine-camera stage must not mirror or rotate the already-upright IMX477 feed"
);
assert.match(source, /zoom:\s*1/, "Machine camera zoom must default to 1x");
assert.match(source, /data-camera-zoom/, "Machine camera must expose digital zoom controls");
assert.match(
  desktopStyles,
  /\.camera-stage\s+\.camera-feed\.camera-zoom-2\s*\{[^}]*scale\(2\)/,
  "The machine camera must support 2x monitoring zoom"
);
assert.match(
  desktopStyles,
  /\.camera-stage\s+\.camera-feed\.camera-zoom-4\s*\{[^}]*scale\(4\)/,
  "The machine camera must support 4x monitoring zoom"
);
assert.match(source, /\[1,\s*2,\s*4,\s*10\]/, "Machine camera must expose 10x zoom");
assert.match(
  desktopStyles,
  /\.camera-stage\s+\.camera-feed\.camera-zoom-10\s*\{[^}]*scale\(10\)/,
  "The machine camera must support 10x monitoring zoom"
);
assert.match(
  source,
  /data-camera-zoom-still/,
  "Zoom above 1x must use refreshed full-resolution still captures instead of enlarging MJPEG preview pixels"
);
assert.match(source, /refreshCameraZoomStill/, "Zoomed still capture must be periodically refreshed");
assert.match(
  desktopStyles,
  /\.live-preview\s*>\s*\.plasma-webgl\s*\{[^}]*position:\s*absolute[^}]*width:\s*100%[^}]*height:\s*100%/,
  "The plasma WebGL layer must resize with the live preview stage"
);

const nodes = {};
const events = {};
let monitorCallbacks = null;
const requests = [];
let runtimeControlsEnabled = true;
let commissioningMacrosEnabled = true;

function makeNode(id) {
  return {
    id,
    innerHTML:"",
    textContent:"",
    className:"",
    attributes:{},
    classList:{add(){},remove(){}},
    setAttribute(name, value){this.attributes[name]=String(value);},
    getAttribute(name){return this.attributes[name] ?? null;},
    addEventListener(name, callback){events[id+":"+name]=callback;}
  };
}

function queuePackage(name, state, completedPrograms, options) {
  options=options||{};
  const order=["Y","C","M","K"];
  return {
    id:"package-"+name,
    name,
    profileId:"desktop-profile",
    manifestName:name+"-set.json",
    state,
    order,
    programs:order.map(function(channel,index){
      return {
        channel,
        label:channel,
        jobId:name+"-"+channel,
        name:name+"-"+channel+".gcode",
        sha256:"a".repeat(64),
        state:state==="Completed"||index<completedPrograms?"Completed":
          state==="AwaitingPenChange"?"Uploaded":
          state==="Queued"?"Uploaded":
          state==="Blocked"&&index===completedPrograms?"Validated":
          index===completedPrograms?"Running":"Uploaded",
        startedAt:null,
        finishedAt:null,
        estimatedDurationSeconds:options.estimatedDurationSeconds===undefined?60:options.estimatedDurationSeconds,
        lineCount:options.lineCount||100
      };
    }),
    currentChannel:state==="Completed"?null:order[Math.min(completedPrograms,3)],
    currentJobId:null,
    completedPrograms,
    totalPrograms:4,
    enqueuedAt:"2026-12-17T15:00:00Z",
    updatedAt:"2026-12-17T15:01:00Z",
    startedAt:null,
    completedAt:state==="Completed"?"2026-12-17T16:00:00Z":null,
    autoPrintArmed:!!options.autoPrintArmed,
    autoPrintBlockedReason:options.autoPrintBlockedReason||null,
    penChangeMode:options.penChangeMode||"Automatic"
  };
}

for (const id of [
  "content", "desktop-nav", "page-title", "battery-pill", "connection-pill",
  "last-updated", "refresh-button", "toast", "runtime-policy-badge",
  "browser-policy-text"
]) {
  nodes[id] = makeNode(id);
}

const window = {
  location:{host:"rpi4-hmi.tail9c7564.ts.net", protocol:"https:"},
  XYThetaSenderMonitor: {
    create(callbacks) {
      monitorCallbacks = callbacks;
      return {};
    }
  }
};

const context = vm.createContext({
  window,
  document:{
    getElementById(id){return nodes[id];}
  },
  fetch(url, options){
    options=options||{};
    requests.push({
      url,
      method:options.method||"GET",
      body:options.body||"",
      headers:options.headers||{}
    });
    if (url === "/api/sender/runtime-policy") {
      return Promise.resolve({
        ok:true,
        json(){return Promise.resolve({
          runtimeControlsEnabled,
          commissioningMacrosEnabled
        });}
      });
    }
    if (url === "/api/settings/battery") {
      return Promise.resolve({
        ok:true,
        json(){return Promise.resolve({
          available:true,ok:true,percent:17.5,voltage_volts:3.865,
          charging:true,stale:false,age_seconds:12,updated_at:1234,error:null
        });}
      });
    }
    if (url.indexOf("/api/sender/controller/commissioning/") === 0) {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          action:url.endsWith("/home-register") ?
            "HomeAndRegister" : "PenUpAndPark",
          command:url.endsWith("/home-register") ?
            "G65 P113" : "G65 P116",
          controllerState:"Idle",
          observedAt:new Date().toISOString(),
          responses:["ok"]
        }));}
      });
    }
    if (url === "/api/sender/controller/runtime/feed-override") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          feedOverridePercent:JSON.parse(options.body).percent,
          canAdjustFeedOverride:true,
          canPause:true,
          canPauseAfterStroke:true,
          pauseAfterStrokePending:false,
          pausedAfterStroke:false,
          canResume:false,
          canStop:true,
          isPersistent:false
        }));}
      });
    }
    if (url === "/api/sender/controller/runtime/hold") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          feedOverridePercent:100,
          canAdjustFeedOverride:true,
          canPause:false,
          canResume:true,
          canStop:true
        }));}
      });
    }
    if (url === "/api/sender/controller/runtime/pause-after-stroke") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          feedOverridePercent:100,
          canAdjustFeedOverride:true,
          canPause:true,
          canPauseAfterStroke:false,
          pauseAfterStrokePending:true,
          pausedAfterStroke:false,
          canResume:false,
          canStop:true,
          isPersistent:false,
          updatedAt:new Date().toISOString()
        }));}
      });
    }
    if (url === "/api/sender/controller/runtime/resume") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          feedOverridePercent:100,
          canAdjustFeedOverride:true,
          canPause:true,
          canResume:false,
          canStop:true
        }));}
      });
    }
    if (url === "/api/sender/controller/runtime/stop") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          feedOverridePercent:100,
          canAdjustFeedOverride:false,
          canPause:false,
          canResume:false,
          canStop:false
        }));}
      });
    }
    if (url === "/api/sender/jobs/job-1/start") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          id:"job-1",
          name:"ready-job.gcode",
          profileId:"desktop-profile",
          state:"Running",
          revision:4,
          lineCount:42,
          motionMode:"XThetaYTheta",
          startedAt:new Date().toISOString()
        }));}
      });
    }
    if (url === "/api/sender/work-queue/packages/package-portrait/reprint") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify({
          id:"reprint-package",
          name:"portrait",
          state:"InProgress",
          reprintOfPackageId:"package-portrait"
        }));}
      });
    }
    if (url === "/api/sender/work-queue/packages/package-fresh/print") {
      return Promise.resolve({
        ok:true,
        text(){return Promise.resolve(JSON.stringify(
          queuePackage("fresh","InProgress",0,{autoPrintArmed:true})
        ));}
      });
    }
    let body;
    if (url === "/api/sender/diagnostics") {
      body = {
        serviceMode:"mock",
        hasHardwareAuthority:false,
        controllerState:"Idle",
        monitor:{streamId:"desktop-stream",sequence:7},
        controllerProbe:{
          enabled:false,
          connectionState:"Disabled",
          endpoint:"10.10.10.2:23",
          controllerState:"Unknown",
          isFresh:false,
          lastError:null
        },
        storage:{
          jobCount:0,storedBytes:0,maximumJobs:64,maximumStorageBytes:268435456,
          quarantineEntryCount:0,filesystemAvailableBytes:1048576
        },
        runtime:{
          buildId:"test-build",processId:123,uptimeSeconds:60,
          operatingSystem:"Linux",runtimeVersion:".NET 10",processArchitecture:"Arm64"
        },
        configuration:{
          serviceUrl:"http://127.0.0.1:8767",maximumJobBytes:8388608,
          maximumPersistedJobs:64,maximumPersistedStorageBytes:268435456,
          ownerLeaseTtlSeconds:60,controllerProbeEnabled:false,
          controllerProbeEndpoint:"10.10.10.2:23"
        },
        jobs:[]
      };
    }
    else if (url === "/api/sender/storage/integrity") {
      body = {allValid:true,entries:[]};
    }
    else if (url === "/api/settings/timeout") {
      body = {minutes:5};
    }
    else if (url === "/api/settings/screen-off") {
      body = {minutes:30};
    }
    else if (url === "/api/camera/status") {
      body = {
        enabled:false,
        connectionState:"Disabled",
        endpoint:"10.10.10.20:80",
        sources:[],
        updatedAt:"2026-12-13T14:00:00Z",
        lastResponseAt:null,
        isFresh:false,
        lastError:null
      };
    }
    else {
      body = {
        brightness:16,
        wifi:{interface:"wlan0",state:"connected",ipv4:["192.168.7.188/22"],mode:"auto",carrier:null},
        ethernet:{interface:"eth0",state:"unavailable",ipv4:[],mode:"manual",carrier:false}
      };
    }
    return Promise.resolve({ok:true,json(){return Promise.resolve(body);}});
  },
  Promise,
  Date,
  Number,
  String,
  setTimeout(){return 1;},
  clearTimeout(){}
});
window.fetch=context.fetch;

vm.runInContext(operatorSource, context, {filename:"operator-controls.js"});
vm.runInContext(etaEstimatorSource, context, {filename:"eta-estimator.js"});
vm.runInContext(source, context, {filename:"desktop.js"});

async function verify() {
  await new Promise(setImmediate);

  assert.match(nodes.content.innerHTML, /Operator summary/);
  assert.match(nodes.content.innerHTML, /No current print/);
  assert.match(nodes.content.innerHTML, /Current print/);
  assert.doesNotMatch(nodes.content.innerHTML, /Hardware authority/);
  assert.doesNotMatch(nodes.content.innerHTML, /Sender runtime|Storage|Controller and probe|Monitoring boundary/);
  assert.doesNotMatch(nodes.content.innerHTML, /<button type="button" disabled>Start<\/button>/);
  assert.doesNotMatch(nodes.content.innerHTML, /data-action="start"/);
  assert.equal((nodes["desktop-nav"].innerHTML.match(/class="nav-button/g)||[]).length,5);

  monitorCallbacks.onConnection("connected", "");
  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:7,
    eventKind:"job-uploaded",
    timestamp:"2026-12-13T03:00:00Z",
    status:{
      serviceMode:"mock",
      hasHardwareAuthority:false,
      controllerState:"Idle"
    },
    activeJob:null,
    latestJob:{
      id:"job-1",
      name:"browser-test.gcode",
      profileId:"desktop-profile",
      state:"Uploaded",
      revision:2,
      lineCount:42,
      motionMode:"XThetaYTheta"
    },
    workQueue:{
      queue:[
        queuePackage("sunset","InProgress",1,{autoPrintArmed:true}),
        queuePackage("night","Blocked",1,{autoPrintBlockedReason:"Safety snapshot unavailable."}),
        queuePackage("draft","Queued",0)
      ],
      pastPrints:[queuePackage("portrait","Completed",4)],
      maximumPastPrints:10
    }
  });
  await new Promise(setImmediate);

  assert.match(nodes.content.innerHTML, /browser-test\.gcode/);
  assert.match(nodes.content.innerHTML, /Xθ \/ Yθ/);
  assert.equal(nodes["connection-pill"].textContent, "Live");
  assert.match(nodes["battery-pill"].textContent, /Battery 18% · Charging/);

  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:8,
    eventKind:"controller-position",
    timestamp:"2026-12-13T03:00:02Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Run",
      capabilities:{
        canUseRuntimeControls:true,
        canStartMotion:true,
        canRunCommissioningActions:true
      },
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:true,
        canPause:true,
        canPauseAfterStroke:true,
        pauseAfterStrokePending:false,
        pausedAfterStroke:false,
        canResume:false,
        canStop:true,
        isPersistent:false
      }
    },
    activeJob:{
      id:"job-1",
      name:"browser-test.gcode",
      profileId:"desktop-profile",
      state:"Running",
      revision:3,
      lineCount:42,
      motionMode:"XThetaYTheta",
      estimatedDurationSeconds:600,
      progressPercent:null,
      startedAt:new Date().toISOString()
    },
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Run",
      isFresh:true,
      activeOperation:"Running browser-test.gcode",
      activeJobCommandPhases:[
        {kind:"Draw",totalCommands:1000,completedCommands:900,sampleCount:900,averageAcknowledgementMs:100},
        {kind:"Travel",totalCommands:200,completedCommands:100,sampleCount:100,averageAcknowledgementMs:50}
      ]
    },
    workQueue:{
      queue:[
        queuePackage("sunset","InProgress",1,{autoPrintArmed:true}),
        queuePackage("night","Blocked",1,{autoPrintBlockedReason:"Safety snapshot unavailable."}),
        queuePackage("draft","Queued",0)
      ],
      pastPrints:[queuePackage("portrait","Completed",4)],
      maximumPastPrints:10
    }
  });
  assert.match(nodes.content.innerHTML, /Printing now/);
  assert.match(nodes.content.innerHTML, /Estimated total/);
  assert.match(nodes.content.innerHTML, /Projected finish/);
  assert.match(nodes.content.innerHTML, /Phase ETA · Drawing/);
  assert.match(nodes.content.innerHTML, /data-live-preview/);
  assert.match(nodes.content.innerHTML, /Operator controls/);
  assert.match(nodes.content.innerHTML, /Protected commissioning/);
  assert.match(nodes.content.innerHTML, /data-operator-action="commission-home"/);
  assert.match(nodes.content.innerHTML, /data-operator-action="commission-pen"/);
  assert.match(nodes.content.innerHTML, /data-operator-action="pause"/);
  assert.doesNotMatch(nodes.content.innerHTML, /data-operator-action="pause"[^>]+disabled/);
  assert.doesNotMatch(nodes.content.innerHTML, /data-operator-action="pause-after-stroke"/);
  assert.equal(nodes["runtime-policy-badge"].textContent, "Operator controls");

  const contentClick = function(action) {
    events["content:click"]({
      target:{
        closest(selector){
          return selector === "[data-operator-action]" ?
            {disabled:false,dataset:{operatorAction:action}} : null;
        }
      }
    });
  };
  contentClick("feed-up");
  await new Promise(setImmediate);
  assert.equal(requests.at(-1).url, "/api/sender/controller/runtime/feed-override");
  assert.equal(requests.at(-1).body, '{"percent":110}');

  contentClick("pause");
  await new Promise(setImmediate);
  assert.equal(requests.at(-1).url, "/api/sender/controller/runtime/pause-after-stroke");
  assert.equal(requests.at(-1).method, "POST");
  assert.equal(requests.at(-1).body, "");
  assert.match(nodes.content.innerHTML, /Pause queued/);

  contentClick("stop");
  assert.match(nodes.content.innerHTML, /Confirm stop/);
  const beforeStop = requests.length;
  contentClick("stop");
  await new Promise(setImmediate);
  assert.equal(requests.length, beforeStop + 1);
  assert.equal(requests.at(-1).url, "/api/sender/controller/runtime/stop");

  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:9,
    eventKind:"job-validated",
    timestamp:"2026-12-13T03:00:04Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Idle",
      capabilities:{
        canUseRuntimeControls:true,
        canStartMotion:true,
        canRunCommissioningActions:true
      },
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:false,
        canPause:false,
        canResume:false,
        canStop:false,
        isPersistent:false
      }
    },
    activeJob:null,
    latestJob:{
      id:"job-1",
      name:"ready-job.gcode",
      profileId:"desktop-profile",
      state:"Validated",
      revision:4,
      lineCount:42,
      motionMode:"XThetaYTheta"
    },
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Idle",
      isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[
        queuePackage("sunset","InProgress",1,{autoPrintArmed:true}),
        queuePackage("night","Blocked",1,{autoPrintBlockedReason:"Safety snapshot unavailable."}),
        queuePackage("draft","Queued",0)
      ],
      pastPrints:[queuePackage("portrait","Completed",4)],
      maximumPastPrints:10
    }
  });
  await new Promise(setImmediate);
  assert.match(nodes.content.innerHTML, /Can be validated, preflighted and started/i);
  assert.doesNotMatch(
    nodes.content.innerHTML,
    /data-operator-action="commission-home"[^>]+disabled/
  );
  assert.doesNotMatch(
    nodes.content.innerHTML,
    /data-operator-action="commission-pen"[^>]+disabled/
  );
  contentClick("commission-home");
  assert.match(nodes.content.innerHTML, /Confirm Home &amp; Register/);
  contentClick("commission-home");
  await new Promise(setImmediate);
  assert.equal(
    requests.at(-1).url,
    "/api/sender/controller/commissioning/home-register"
  );
  contentClick("commission-pen");
  assert.match(nodes.content.innerHTML, /Confirm Pen Up &amp; Park/);
  contentClick("commission-pen");
  await new Promise(setImmediate);
  assert.equal(
    requests.at(-1).url,
    "/api/sender/controller/commissioning/pen-up-park"
  );
  contentClick("start");
  assert.match(nodes.content.innerHTML, /Confirm start/);
  contentClick("start");
  await new Promise(setImmediate);
  assert.equal(requests.at(-1).url, "/api/sender/jobs/job-1/start");
  assert.equal(requests.at(-1).method, "POST");

  const navEvent = events["desktop-nav:click"];
  assert.ok(navEvent, "Desktop navigation handler is missing");
  navEvent({
    target:{
      closest(){
        return {dataset:{section:"network"}};
      }
    }
  });
  assert.match(nodes.content.innerHTML, /Pi network interfaces/);
  assert.match(nodes.content.innerHTML, /192\.168\.7\.188\/22/);
  assert.match(nodes.content.innerHTML, /Awaiting installation/);

  const sectionCases = {
    overview:[/Operator summary/, /Current print/, /Print status/, /Printing now/, /data-live-preview/],
    jobs:[/Work queue/, /Past prints · last 10/, /Y → C → M → K/, /sunset/, /portrait/, /Auto-print armed/, /Auto-print blocked: Safety snapshot unavailable/, /Upload only · waiting for a print request/, /Browser policy/],
    network:[/Pi network interfaces/, /Pi display settings/, /Remote access/, /Machine Ethernet/],
    diagnostics:[/Monitor stream/, /Configuration/, /Persisted program records/, /Read-only integrity inspection/, /Support workflow/],
    camera:[/Stationary west-side camera/, /Camera device and stream/, /Live-view boundary/, /Disabled/]
  };
  for (const [section, patterns] of Object.entries(sectionCases)) {
    navEvent({
      target:{
        closest(){
          return {dataset:{section}};
        }
      }
    });
    if (section === "camera") await new Promise(setImmediate);
    for (const pattern of patterns) {
      assert.match(nodes.content.innerHTML, pattern, "Missing "+section+" feature");
    }
  }

  navEvent({
    target:{closest(){return {dataset:{section:"jobs"}};}}
  });
  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:10,
    eventKind:"job-completed",
    timestamp:"2026-12-13T03:05:00Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Idle",
      capabilities:{canUseRuntimeControls:true,canStartMotion:true},
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:false,
        canPause:false,
        canResume:false,
        canStop:false,
        isPersistent:false
      }
    },
    activeJob:null,
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Idle",
      isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[],
      pastPrints:[queuePackage("portrait","Completed",4)],
      maximumPastPrints:10
    }
  });
  await new Promise(setImmediate);
  assert.match(nodes.content.innerHTML, /data-reprint-package="package-portrait"/);
  assert.doesNotMatch(
    nodes.content.innerHTML,
    /data-reprint-package="package-portrait"[^>]+disabled/
  );
  const reprintClick = function() {
    events["content:click"]({
      target:{
        closest(selector){
          return selector === "[data-reprint-package]" ?
            {disabled:false,dataset:{reprintPackage:"package-portrait"}} : null;
        }
      }
    });
  };
  reprintClick();
  assert.match(nodes.content.innerHTML, /Confirm reprint/);
  const beforeReprint = requests.length;
  reprintClick();
  await new Promise(setImmediate);
  assert.equal(requests.length, beforeReprint + 1);
  assert.equal(
    requests.at(-1).url,
    "/api/sender/work-queue/packages/package-portrait/reprint"
  );
  assert.equal(requests.at(-1).method, "POST");
  assert.equal(requests.at(-1).body, "");

  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:11,
    eventKind:"package-queued",
    timestamp:"2026-12-13T03:06:00Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Idle",
      capabilities:{canUseRuntimeControls:true,canStartMotion:true},
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:false,
        canPause:false,
        canResume:false,
        canStop:false,
        isPersistent:false
      }
    },
    activeJob:null,
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Idle",
      isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[
        queuePackage("fresh","Queued",0),
        queuePackage("later","Queued",0)
      ],
      pastPrints:[],
      maximumPastPrints:10
    }
  });
  await new Promise(setImmediate);
  assert.match(nodes.content.innerHTML, /data-print-package="package-fresh"/);
  assert.doesNotMatch(
    nodes.content.innerHTML,
    /data-print-package="package-fresh"[^>]+disabled/
  );
  assert.match(
    nodes.content.innerHTML,
    /data-print-package="package-later"[^>]+disabled/
  );
  assert.match(nodes.content.innerHTML, /Start package print/);

  const packagePrintClick = function(packageId) {
    events["content:click"]({
      target:{
        closest(selector){
          return selector === "[data-print-package]" ?
            {disabled:false,dataset:{printPackage:packageId}} : null;
        }
      }
    });
  };
  packagePrintClick("package-fresh");
  assert.match(nodes.content.innerHTML, /Confirm start package print/);
  assert.match(nodes.content.innerHTML, /one Home & Register covers all four channels/i);
  assert.match(nodes.content.innerHTML, /each channel clears and parks before the next/i);
  assert.match(nodes.content.innerHTML, /Yellow first/);
  assert.match(nodes.content.innerHTML, /C → M → K/);
  assert.match(nodes.content.innerHTML, /verified completion and fresh safety/);
  assert.match(nodes.content.innerHTML, /Physical E-stop remains independent/);
  const beforePackagePrint = requests.length;
  packagePrintClick("package-fresh");
  await new Promise(setImmediate);
  assert.equal(requests.length, beforePackagePrint + 1);
  assert.equal(
    requests.at(-1).url,
    "/api/sender/work-queue/packages/package-fresh/print"
  );
  assert.equal(requests.at(-1).method, "POST");
  assert.equal(requests.at(-1).body, "");
  assert.match(nodes.content.innerHTML, /Auto-print armed/);
  assert.match(nodes.content.innerHTML, /Resume package print/);

  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:12,
    eventKind:"job-running",
    timestamp:"2026-12-13T03:06:05Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Run",
      capabilities:{canUseRuntimeControls:true,canStartMotion:true},
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:true,
        canPause:true,
        canResume:false,
        canStop:true,
        isPersistent:false
      }
    },
    activeJob:{
      id:"fresh-Y",
      name:"fresh-Y.gcode",
      profileId:"desktop-profile",
      state:"Running",
      revision:1,
      lineCount:42,
      motionMode:"XThetaYTheta"
    },
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Run",
      isFresh:true,
      activeOperation:"Running fresh-Y.gcode"
    },
    workQueue:{
      queue:[queuePackage("fresh","InProgress",0,{autoPrintArmed:true})],
      pastPrints:[],
      maximumPastPrints:10
    }
  });
  await new Promise(setImmediate);
  assert.match(
    nodes.content.innerHTML,
    /data-print-package="package-fresh"[^>]+disabled/
  );

  const changedPackage=queuePackage("change","AwaitingPenChange",1,{
    penChangeMode:"Manual"
  });
  changedPackage.programs[0].label="Yellow";
  changedPackage.programs[1].label="Cyan";
  changedPackage.programs[0].startedAt="2026-12-13T03:00:00Z";
  changedPackage.programs[0].finishedAt="2026-12-13T03:02:00Z";
  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:13,
    eventKind:"package-awaiting-pen-change",
    timestamp:"2026-12-13T03:06:10Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Idle",
      capabilities:{canUseRuntimeControls:true,canStartMotion:true},
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:false,
        canPause:false,
        canResume:false,
        canStop:false,
        isPersistent:false
      }
    },
    activeJob:null,
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Idle",
      isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[changedPackage],
      pastPrints:[],
      maximumPastPrints:10
    }
  });
  await new Promise(setImmediate);
  assert.match(nodes.content.innerHTML, /Pen change/);
  assert.match(nodes.content.innerHTML, /install Cyan pen/);
  assert.match(nodes.content.innerHTML, /Confirm pen change · Start C/);
  assert.match(nodes.content.innerHTML, /Estimated motion remaining 3m 0s · pen-change waits excluded/);
  assert.doesNotMatch(
    nodes.content.innerHTML,
    /data-print-package="package-change"[^>]+disabled/
  );
  const penChangeClick = function() {
    events["content:click"]({
      target:{
        closest(selector){
          return selector === "[data-print-package]" ?
            {disabled:false,dataset:{printPackage:"package-change"}} : null;
        }
      }
    });
  };
  penChangeClick();
  assert.match(nodes.content.innerHTML, /Confirm C pen and start/);
  assert.match(nodes.content.innerHTML, /Install C pen/);
  assert.match(nodes.content.innerHTML, /Home & Register is not repeated/);

  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:14,
    eventKind:"job-running",
    timestamp:"2026-12-13T03:06:20Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Run",
      capabilities:{canUseRuntimeControls:true,canStartMotion:true},
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:true,
        canPause:true,
        canPauseAfterStroke:true,
        pauseAfterStrokePending:false,
        pausedAfterStroke:false,
        canResume:false,
        canStop:true,
        isPersistent:false
      }
    },
    activeJob:{
      id:"job-stroke",name:"stroke.gcode",profileId:"desktop-profile",
      state:"Running",revision:1,lineCount:42,motionMode:"XThetaYTheta"
    },
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Run",isFresh:true,
      activeOperation:"Running stroke.gcode",activeJobToolState:"Engaged",
      activeJobCommandPhases:[
        {kind:"Draw",totalCommands:100,completedCommands:50,sampleCount:50,averageAcknowledgementMs:100}
      ]
    },
    workQueue:{queue:[],pastPrints:[],maximumPastPrints:10}
  });
  await new Promise(setImmediate);
  assert.doesNotMatch(nodes.content.innerHTML, /data-operator-action="pause"[^>]+disabled/);
  assert.doesNotMatch(nodes.content.innerHTML, /data-operator-action="pause-after-stroke"/);
  contentClick("pause");
  await new Promise(setImmediate);
  assert.equal(
    requests.at(-1).url,
    "/api/sender/controller/runtime/pause-after-stroke"
  );
  assert.equal(requests.at(-1).method, "POST");
  assert.equal(requests.at(-1).body, "");
  assert.match(nodes.content.innerHTML, /Pause queued/);

  monitorCallbacks.onSnapshot({
    streamId:"desktop-stream",
    sequence:15,
    eventKind:"job-held",
    timestamp:"2026-12-13T03:06:21Z",
    status:{
      serviceMode:"grblhal-telnet",
      hasHardwareAuthority:true,
      controllerState:"Idle",
      capabilities:{canUseRuntimeControls:true,canStartMotion:true},
      runtimeControls:{
        feedOverridePercent:100,
        canAdjustFeedOverride:false,
        canPause:false,
        canPauseAfterStroke:false,
        pauseAfterStrokePending:false,
        pausedAfterStroke:true,
        canResume:true,
        canStop:true,
        isPersistent:false
      }
    },
    activeJob:{
      id:"job-stroke",name:"stroke.gcode",profileId:"desktop-profile",
      state:"Held",revision:2,lineCount:42,motionMode:"XThetaYTheta"
    },
    latestJob:null,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:true,
      activeOperation:"Running stroke.gcode",activeJobToolState:"Clear",
      activeJobPausedAfterStroke:true
    },
    workQueue:{queue:[],pastPrints:[],maximumPastPrints:10}
  });
  await new Promise(setImmediate);
  assert.match(nodes.content.innerHTML, /Paused safely at a P115-confirmed pen-up/);
  assert.doesNotMatch(
    nodes.content.innerHTML,
    /data-operator-action="resume"[^>]+disabled/
  );

  console.log("Desktop browser smoke checks passed: laptop operator controls with feed/Start/Pause/Resume/Stop confirmations, away-operator overview, five-section feature inventory, YCMK work queue, last-10 past prints, job detail, network data, diagnostics, camera state, and integrity state.");
}

verify().catch(function (error) {
  console.error(error);
  process.exitCode = 1;
});
