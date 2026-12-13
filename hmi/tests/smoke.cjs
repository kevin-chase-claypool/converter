// Dependency-free smoke test for the HMI routing and demo gating.
// Run: node hmi/tests/smoke.cjs
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const monitorSource = fs.readFileSync(path.join(__dirname, "..", "sender-client.js"), "utf8");
const source = fs.readFileSync(path.join(__dirname, "..", "app.js"), "utf8");
new vm.Script(monitorSource, {filename:"sender-client.js"});
new vm.Script(source, {filename:"app.js"});

function boot(search, hash, cameraStatus) {
  const events = {};
  const nodes = {};
  const timers = [];
  const intervals = [];
  let eventSource = null;
  class FakeEventSource {
    constructor(url, options) {
      this.url=url; this.options=options; this.readyState=0; this.listeners={};
      eventSource=this;
    }
    addEventListener(name, callback) {
      (this.listeners[name] ||= []).push(callback);
    }
    close() {this.readyState=2;}
    emit(name, event) {
      for (const callback of this.listeners[name] || []) callback(event || {});
    }
  }
  ["app-bar", "dro", "view", "transport", "dialog-root", "splash-overlay", "splash-title", "splash-message", "splash-mode", "toast"].forEach((id) => {
    nodes[id] = {
      innerHTML: "", textContent: "", scrollTop: 0, hidden: false, focus() {}, addEventListener(event, callback) {events[id+":"+event]=callback;},
      classList:{add(){},remove(){}}, querySelector(){return {focus(){}}}
    };
  });
  const location = {search:search||"",hash:hash||""};
  const historyItems=[{hash:location.hash,state:{page:"home",depth:0}}];
  let at=0;
  const window={
    location,
    EventSource:FakeEventSource,
    history:{
      get state(){return historyItems[at].state;},
      pushState(state,unused,next){
        historyItems.splice(at+1);
        historyItems.push({hash:next,state});
        at++;
        location.hash=next;
      },
      replaceState(state,unused,next){historyItems[at]={hash:next,state};location.hash=next;},
      back(){
        if(at>0){at--;location.hash=historyItems[at].hash;events["window:popstate"]();}
      }
    },
    addEventListener(name,callback){events["window:"+name]=callback;}
  };
  const document={
    getElementById(id){return nodes[id];},
    addEventListener(name,callback){events["document:"+name]=callback;},
    querySelectorAll(){return [];}
  };
  const context=vm.createContext({
    window,document,URLSearchParams,
    fetch:cameraStatus?function(url){
      if(url==="/api/camera/status")return Promise.resolve({ok:true,text(){return Promise.resolve(JSON.stringify(cameraStatus));}});
      return Promise.reject(new Error("Unexpected fetch "+url));
    }:undefined,
    setTimeout(callback, milliseconds){timers.push({callback,milliseconds});return timers.length;},
    clearTimeout(){},
    setInterval(callback, milliseconds){intervals.push({callback,milliseconds});return intervals.length;}
  });
  vm.runInContext(monitorSource,context,{filename:"sender-client.js"});
  vm.runInContext(source,context,{filename:"app.js"});
  function click(id, attr, value){
    const element={disabled:false,dataset:{[attr]:value}};
    const callback=events[id+":click"];
    assert.ok(callback, "Missing click handler "+id);
    callback({target:{closest(){return element;}}});
  }
  function page(to){click("view","page",to);}
  function action(what,region){click(region||"view","action",what);}
  function emitSnapshot(snapshot) {
    assert.ok(eventSource,"No sender EventSource in this boot");
    eventSource.readyState=1;
    eventSource.emit("open");
    eventSource.emit("sender-state",{
      data:JSON.stringify(snapshot),
      lastEventId:snapshot.streamId+":"+snapshot.sequence
    });
  }
  return {nodes,window,page,action,timers,intervals,events,emitSnapshot,eventSource:()=>eventSource};
}
function senderSnapshot(options) {
  options=options||{};
  const state=options.state||"Uploaded";
  const active=options.active===undefined?(state==="Running"||state==="Held"||state==="Starting"):options.active;
  const job={
    id:options.id||"abc12345-profile1",
    name:options.name||"plotter-art.gcode",
    profileId:options.profileId||"plotter-profile",
    sha256:"a".repeat(64),
    lineCount:42,
    sizeBytes:512,
    state:state,
    createdAt:"2026-12-12T10:00:00Z",
    updatedAt:"2026-12-12T10:01:00Z",
    revision:options.revision||7,
    motionMode:options.motionMode||"XYOnly",
    startedAt:active||options.startedAt?"2026-12-12T10:01:00Z":null,
    finishedAt:options.finishedAt||null,
    estimatedDurationSeconds:options.estimatedDurationSeconds===undefined?125:options.estimatedDurationSeconds,
    progressPercent:options.progressPercent===undefined?null:options.progressPercent
  };
  return {
    streamId:"stream-a",
    sequence:options.sequence||10,
    eventKind:options.eventKind||("job-"+state.toLowerCase()),
    timestamp:"2026-12-12T10:01:00Z",
    status:{
      serviceMode:"mock",
      hasHardwareAuthority:false,
      controllerState:state==="Running"?"Run":state==="Held"?"Hold":"Idle",
      activeJobId:active?job.id:null,
      updatedAt:"2026-12-12T10:01:00Z"
    },
    activeJob:active?job:null,
    latestJob:job
  };
}
{
  const s=boot("");
  assert.match(s.nodes.view.innerHTML,/Machine overview/);
  assert.match(s.nodes.view.innerHTML,/CONNECTING TO PI SENDER/);
  assert.match(s.nodes.transport.innerHTML,/>Start<\/button>/);
  assert.match(s.nodes.transport.innerHTML,/data-action="start"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="hold"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="stop"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="feed-down"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="feed-up"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-input="override"[^>]+disabled/);
  for (const axis of ["X","Y","A","Z","B"]) {
    assert.match(s.nodes.dro.innerHTML,new RegExp("<small>"+axis+"(?: °| mm)</small>"),"Missing "+axis+" axis in the persistent DRO");
  }
}
{
  const s=boot("","#/home");
  s.emitSnapshot(senderSnapshot({state:"Uploaded",motionMode:"XYOnly",sequence:11}));
  assert.equal(s.window.location.hash,"#/home","Upload must not open the run view");
  assert.match(s.nodes.view.innerHTML,/plotter-art\.gcode/);
  s.page("register");
  assert.match(s.nodes.view.innerHTML,/XY only · center registration/);
  assert.match(s.nodes.view.innerHTML,/P111 \+ P100 Q3/);
  assert.match(s.nodes.view.innerHTML,/Outer A index<\/small><b>Not required/);

  s.emitSnapshot(senderSnapshot({state:"Running",motionMode:"XYOnly",sequence:12}));
  assert.equal(s.window.location.hash,"#/run");
  assert.match(s.nodes.view.innerHTML,/plotter-art\.gcode/);
  assert.match(s.nodes.view.innerHTML,/READ-ONLY MONITOR/);
  assert.match(s.nodes.view.innerHTML,/data-elapsed/);
  assert.match(s.nodes.view.innerHTML,/2m 5s/);
  assert.match(s.nodes.transport.innerHTML,/data-action="hold"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="stop"[^>]+disabled/);

  s.page("home");
  s.emitSnapshot(senderSnapshot({state:"Held",motionMode:"XYOnly",sequence:13}));
  assert.equal(s.window.location.hash,"#/home","The same active job must not repeatedly steal navigation");

  s.emitSnapshot(senderSnapshot({
    state:"Running",motionMode:"XThetaYTheta",sequence:14,id:"theta-job",name:"rotary-art.gcode"
  }));
  assert.equal(s.window.location.hash,"#/run");
  s.page("register");
  assert.match(s.nodes.view.innerHTML,/Xθ \/ Yθ · full registration/);
  assert.match(s.nodes.view.innerHTML,/P113 → P111 \+ P100 Q0/);
  assert.match(s.nodes.view.innerHTML,/Outer A index<\/small><b>Required/);
}
{
  const s=boot("?demo=1");
  assert.equal(s.nodes["splash-overlay"].hidden,false);
  const startupTimer=s.timers.find((timer)=>timer.milliseconds===4000);
  assert.ok(startupTimer,"Missing startup splash timer");
  startupTimer.callback();
  assert.equal(s.nodes["splash-overlay"].hidden,true);
  const idleTimer=s.timers.find((timer)=>timer.milliseconds===300000);
  assert.ok(idleTimer,"Missing five-minute idle timer");
  idleTimer.callback();
  assert.equal(s.nodes["splash-overlay"].hidden,false);
  assert.equal(s.nodes["splash-title"].textContent,"DISPLAY INACTIVITY TIMEOUT");
  s.events["document:pointerdown"]({preventDefault(){},stopPropagation(){}});
  assert.equal(s.nodes["splash-overlay"].hidden,true);
}
{
  const s=boot("?demo=1");
  const cases={
    home:"Machine overview",run:"Current job",jog:"Manual positioning",
    tools:"Machine tools",register:"Registration sequence",
    fiducials:"Permanent ring",camera:"Stationary west camera",pen:"Protected operations",
    frames:"Coordinate references",settings:"Display brightness",inspect:"Post-print workflow",
    scan:"Capture workflow",sync:"Inspection package",results:"Artwork comparison",
    profiles:"Approved profiles",system:"Connection health"
  };
  const expectedFeaturePages=[
    "home","run","jog","tools","register","fiducials","camera","pen",
    "frames","settings","inspect","scan","sync","results","profiles","system"
  ];
  assert.deepEqual(Object.keys(cases).sort(),expectedFeaturePages.slice().sort(),"Feature inventory page set changed");
  assert.equal(Object.keys(cases).length,16,"Expected 16 production HMI views");
  for(const [page,text] of Object.entries(cases)){
    s.page(page);
    assert.ok(s.nodes.view.innerHTML.includes(text),"Failed page "+page);
    assert.match(s.nodes.transport.innerHTML,/data-action="start"/,"Missing global Start on "+page);
    assert.match(s.nodes.transport.innerHTML,/data-action="hold"[^>]+>Pause</,"Missing global Pause on "+page);
    assert.match(s.nodes.transport.innerHTML,/data-action="stop"[^>]+>Stop</,"Missing global Stop on "+page);
    assert.match(s.nodes.transport.innerHTML,/data-action="feed-down"/,"Missing global feed decrease on "+page);
    assert.match(s.nodes.transport.innerHTML,/data-action="feed-up"/,"Missing global feed increase on "+page);
    assert.match(s.nodes.transport.innerHTML,/data-input="override"/,"Missing global feed slider on "+page);
  }
  s.page("home");
  assert.equal((s.nodes.view.innerHTML.match(/class="tile"/g)||[]).length,4,"Home workflow tile count changed");
  assert.match(s.nodes.view.innerHTML,/System status/);
  assert.match(s.nodes.view.innerHTML,/calibration_test\.gcode/);
  s.page("tools");
  assert.equal((s.nodes.view.innerHTML.match(/class="tool-section"/g)||[]).length,3);
  assert.equal((s.nodes.view.innerHTML.match(/class="nav-item"/g)||[]).length,7);
  assert.match(s.nodes.view.innerHTML,/Inspection & alignment/);
  assert.match(s.nodes.view.innerHTML,/Machine setup/);
  assert.match(s.nodes.view.innerHTML,/Host & diagnostics/);
  s.page("settings");
  assert.match(s.nodes.view.innerHTML,/Network information/);
  assert.equal((s.nodes.view.innerHTML.match(/class="network-block /g)||[]).length,2);
  assert.match(s.nodes.view.innerHTML,/Wi-Fi address/);
  assert.match(s.nodes.view.innerHTML,/Ethernet address/);
  assert.match(s.nodes.view.innerHTML,/SSH target/);
  assert.match(s.nodes.view.innerHTML,/Display brightness/);
  assert.match(s.nodes.view.innerHTML,/Display inactivity/);
  assert.match(s.nodes.view.innerHTML,/System power/);
  s.action("feed-up","transport");
  assert.match(s.nodes.transport.innerHTML,/110%/);
  s.action("feed-reset","transport");
  assert.match(s.nodes.transport.innerHTML,/100%/);
  s.page("system");
  s.action("start","transport");
  assert.doesNotMatch(s.nodes.transport.innerHTML,/data-action="hold"[^>]+disabled/);
  s.action("hold","transport");
  assert.match(s.nodes.transport.innerHTML,/data-action="resume"[^>]*>Resume</);
  assert.doesNotMatch(s.nodes.transport.innerHTML,/data-action="resume"[^>]+disabled/);
  s.action("resume","transport");
  s.page("tools");
  s.action("stop","transport");
  assert.match(s.nodes["dialog-root"].innerHTML,/Stop the current job/);
  s.action("dialog-cancel","dialog-root");
  assert.equal(s.nodes["dialog-root"].innerHTML,"");
  s.page("system");
  s.action("sim-complete");
  assert.match(s.nodes["dialog-root"].innerHTML,/Simulate verified completion/);
  s.action("dialog-confirm","dialog-root");
  s.page("register");
  for(let i=0;i<5;i++)s.action("advance-register");
  assert.match(s.nodes.view.innerHTML,/20 \/ 20/);
  s.page("scan");
  for(let i=0;i<4;i++)s.action("advance-scan");
  assert.match(s.nodes.view.innerHTML,/100%/);
  s.page("home");
  assert.match(s.nodes.view.innerHTML,/Machine authority<\/span><span>Simulation/);
  s.page("sync");
  assert.match(s.nodes.view.innerHTML,/1 \(demo\)/);
  s.action("retry-sync");
  s.action("finish-evaluation");
  s.page("home");
  assert.match(s.nodes.view.innerHTML,/Machine authority<\/span><span>Simulation/);
}
{
  const s=boot("?demo=1","#/settings");
  assert.match(s.nodes.view.innerHTML,/System power/);
  s.action("reboot-pi");
  assert.match(s.nodes["dialog-root"].innerHTML,/Restart the Raspberry Pi/);
  s.action("dialog-cancel","dialog-root");
  assert.equal(s.nodes["dialog-root"].innerHTML,"");
}
{
  const s=boot("?demo=1","#/sync");
  s.action("back","app-bar");
  assert.match(s.nodes.view.innerHTML,/Post-print workflow/);
  assert.equal(s.window.location.hash,"#/inspect");
}
{
  const s=boot("?demo=1","#/feed");
  assert.equal(s.window.location.hash,"#/run");
  assert.match(s.nodes.view.innerHTML,/Current job/);
}

(async function(){
  const disabled=boot("","#/camera",{
    enabled:false,connectionState:"Disabled",endpoint:"10.10.10.20:80",
    sources:[],updatedAt:"2026-12-13T14:00:00Z",lastResponseAt:null,
    isFresh:false,lastError:null
  });
  await new Promise(setImmediate);
  assert.match(disabled.nodes.view.innerHTML,/DISABLED/);
  assert.match(disabled.nodes.view.innerHTML,/Camera disabled by root-controlled configuration/);
  assert.doesNotMatch(disabled.nodes.view.innerHTML,/data-camera-stream/);

  const ready=boot("","#/camera",{
    enabled:true,connectionState:"Ready",endpoint:"10.10.10.20:80",
    sources:[{
      index:0,name:"OV5647",
      currentResolution:{width:1920,height:1080},
      currentFrameRate:30,currentImageFormat:1,currentQuality:80,
      imageFormats:[],previewUri:"/api/v1/stream"
    }],
    updatedAt:"2026-12-13T14:00:00Z",
    lastResponseAt:"2026-12-13T14:00:00Z",isFresh:true,lastError:null
  });
  await new Promise(setImmediate);
  assert.match(ready.nodes.view.innerHTML,/READY/);
  assert.match(ready.nodes.view.innerHTML,/data-camera-stream/);
  assert.match(ready.nodes.view.innerHTML,/src="\/api\/camera\/stream\?session=0"/);
  assert.doesNotMatch(ready.nodes.view.innerHTML,/src="http:\/\/10\.10\.10\.20/);

  const unreachable=boot("","#/camera",{
    enabled:true,connectionState:"Unreachable",endpoint:"10.10.10.20:80",
    sources:[],updatedAt:"2026-12-13T14:00:00Z",lastResponseAt:null,
    isFresh:false,lastError:"Connection refused"
  });
  await new Promise(setImmediate);
  assert.match(unreachable.nodes.view.innerHTML,/UNREACHABLE/);
  assert.match(unreachable.nodes.view.innerHTML,/Connection refused/);
  assert.doesNotMatch(unreachable.nodes.view.innerHTML,/data-camera-stream/);

  console.log("HMI smoke checks passed: read-only sender monitor, automatic Run navigation, registration modes, offline gates, 16 views, persistent transport, network/address settings, camera disabled/ready/unreachable states, splash/timeout, Back fallback and demo lifecycle.");
})().catch(function(error){
  console.error(error);
  process.exitCode=1;
});
