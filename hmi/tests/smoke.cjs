// Dependency-free smoke test for the HMI routing and demo gating.
// Run: node hmi/tests/smoke.cjs
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");
const monitorSource = fs.readFileSync(path.join(__dirname, "..", "sender-client.js"), "utf8");
const livePreviewSource = fs.readFileSync(path.join(__dirname, "..", "live-preview.js"), "utf8");
const plasmaRendererSource = fs.readFileSync(path.join(__dirname, "..", "plasma-renderer.js"), "utf8");
const operatorSource = fs.readFileSync(path.join(__dirname, "..", "operator-controls.js"), "utf8");
const etaEstimatorSource = fs.readFileSync(path.join(__dirname, "..", "eta-estimator.js"), "utf8");
const viewportFitSource = fs.readFileSync(path.join(__dirname, "..", "viewport-fit.js"), "utf8");
const source = fs.readFileSync(path.join(__dirname, "..", "app.js"), "utf8");
new vm.Script(monitorSource, {filename:"sender-client.js"});
new vm.Script(livePreviewSource, {filename:"live-preview.js"});
new vm.Script(plasmaRendererSource, {filename:"plasma-renderer.js"});
new vm.Script(operatorSource, {filename:"operator-controls.js"});
new vm.Script(etaEstimatorSource, {filename:"eta-estimator.js"});
new vm.Script(viewportFitSource, {filename:"viewport-fit.js"});
new vm.Script(source, {filename:"app.js"});

function boot(search, hash, cameraStatus, runtimeOptions) {
  const events = {};
  const nodes = {};
  const timers = [];
  const intervals = [];
  const requests = [];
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
      classList:{add(){},remove(){}}, querySelector(selector){return selector==="[data-live-preview]" ? null : {focus(){}};}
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
  const runtime = runtimeOptions || {};
  let runtimeState = Object.assign({
    feedOverridePercent:100,
    canAdjustFeedOverride:true,
    canPause:true,
    canPauseAfterStroke:false,
    pauseAfterStrokePending:false,
    pausedAfterStroke:false,
    canResume:false,
    canStop:true,
    isPersistent:false
  }, runtime.initialRuntime || {});
  function jsonResponse(status, data) {
    const text=JSON.stringify(data);
    return Promise.resolve({
      ok:status>=200&&status<300,
      status,
      text(){return Promise.resolve(text);},
      json(){return Promise.resolve(JSON.parse(text));}
    });
  }
  const context=vm.createContext({
    window,document,URLSearchParams,
    fetch:(cameraStatus||runtimeOptions)?function(url, options){
      options=options||{};
      requests.push({url,method:options.method||"GET",body:options.body||"",headers:options.headers||{}});
      if(url==="/api/settings/status"){
        return jsonResponse(200,runtime.settingsStatus||{
          brightness:23,
          wifi:{interface:"wlan0",state:"connected",connection:"Home",mode:"infrastructure",ipv4:["192.168.7.188/22"],gateway:"192.168.4.1",carrier:true},
          ethernet:{interface:"eth0",state:"connected",connection:"converter-machine-eth0",mode:"manual",ipv4:["10.10.10.10/24"],gateway:"",carrier:true}
        });
      }
      if(url==="/api/settings/battery"){
        return jsonResponse(200,runtime.batteryStatus||{
          available:true,ok:true,percent:17.5,voltage_volts:3.865,
          charging:true,stale:false,age_seconds:12,updated_at:1234,error:null
        });
      }
      if(url==="/api/settings/timeout"){
        return jsonResponse(200,{minutes:runtime.timeoutMinutes===undefined?5:runtime.timeoutMinutes});
      }
      if(url==="/api/settings/screen-off"){
        return jsonResponse(200,{minutes:runtime.screenOffMinutes===undefined?30:runtime.screenOffMinutes});
      }
      if(url==="/api/camera/status"){
        return cameraStatus?jsonResponse(200,cameraStatus):jsonResponse(404,{error:"No camera"});
      }
      if(url==="/api/sender/runtime-policy"){
        return jsonResponse(200,{
          runtimeControlsEnabled:runtime.runtimeControlsEnabled===true,
          commissioningMacrosEnabled:runtime.commissioningMacrosEnabled===true
        });
      }
      if(url==="/api/sender/controller/settings"){
        if(runtime.controllerSettingsError){
          return jsonResponse(503,{error:runtime.controllerSettingsError});
        }
        return jsonResponse(200,runtime.controllerSettings||controllerSettingsSnapshot());
      }
      if(url.startsWith("/api/sender/jobs/")&&url.endsWith("/start")){
        if(runtime.failStatus){
          return jsonResponse(runtime.failStatus,{error:runtime.failMessage||"Operator control rejected"});
        }
        const job=senderSnapshot({state:"Running",sequence:25,active:true,hasHardwareAuthority:true,controllerProbe:{
          connectionState:"Connected",controllerState:"Run",isFresh:true,activeOperation:"Running plotter-art.gcode"
        }}).latestJob;
        return jsonResponse(200,job);
      }
      if(url.startsWith("/api/sender/work-queue/packages/")&&url.endsWith("/reprint")){
        if(runtime.failStatus){
          return jsonResponse(runtime.failStatus,{error:runtime.failMessage||"Reprint rejected"});
        }
        return jsonResponse(200,{
          id:"reprint-package",
          name:"portrait",
          state:"InProgress",
          reprintOfPackageId:"package-past"
        });
      }
      if(url.startsWith("/api/sender/work-queue/packages/")&&url.endsWith("/print")){
        if(runtime.failStatus){
          return jsonResponse(runtime.failStatus,{error:runtime.failMessage||"Package print rejected"});
        }
        return jsonResponse(200,queuePackageSummary({
          id:"package-head",
          name:"sunset",
          state:"InProgress",
          autoPrintArmed:true
        }));
      }
      if(url.startsWith("/api/sender/controller/commissioning/")){
        if(runtime.failStatus){
          return jsonResponse(runtime.failStatus,{error:runtime.failMessage||"Commissioning macro rejected"});
        }
        const home=url.endsWith("/home-register");
        return jsonResponse(200,{
          action:home?"HomeAndRegister":"PenUpAndPark",
          command:home?"G65 P113":"G65 P116",
          controllerState:"Idle",
          observedAt:"2026-12-22T17:30:00Z",
          responses:[home?"[MSG:P113 HOME + REGISTER wrapper complete]":"[MSG:P116 pen-up, home, and park complete]"]
        });
      }
      const prefix="/api/sender/controller/runtime/";
      if(url.startsWith(prefix)){
        if(runtime.failStatus){
          return jsonResponse(runtime.failStatus,{error:runtime.failMessage||"Runtime control rejected"});
        }
        const action=url.slice(prefix.length);
        if(action==="feed-override"){
          runtimeState=Object.assign({},runtimeState,{feedOverridePercent:JSON.parse(options.body).percent});
        }else if(action==="hold"){
          runtimeState=Object.assign({},runtimeState,{canPause:false,canResume:true,canStop:true});
        }else if(action==="pause-after-stroke"){
          runtimeState=Object.assign({},runtimeState,{canPauseAfterStroke:false,pauseAfterStrokePending:true,pausedAfterStroke:false});
        }else if(action==="resume"){
          runtimeState=Object.assign({},runtimeState,{canPause:true,canResume:false,canStop:true,canPauseAfterStroke:true,pauseAfterStrokePending:false,pausedAfterStroke:false});
        }else if(action==="stop"){
          runtimeState=Object.assign({},runtimeState,{feedOverridePercent:100,canAdjustFeedOverride:false,canPause:false,canResume:false,canStop:false});
        }
        return jsonResponse(200,runtimeState);
      }
      return Promise.reject(new Error("Unexpected fetch "+url));
    }:undefined,
    setTimeout(callback, milliseconds){timers.push({callback,milliseconds});return timers.length;},
    clearTimeout(){},
    setInterval(callback, milliseconds){intervals.push({callback,milliseconds});return intervals.length;}
  });
  window.document=document;
  window.navigator={userAgent:"test"};
  window.matchMedia=()=>({matches:false});
  window.innerWidth=390;
  window.innerHeight=844;
  window.fetch=context.fetch;
  vm.runInContext(monitorSource,context,{filename:"sender-client.js"});
  vm.runInContext(plasmaRendererSource,context,{filename:"plasma-renderer.js"});
  vm.runInContext(livePreviewSource,context,{filename:"live-preview.js"});
  vm.runInContext(operatorSource,context,{filename:"operator-controls.js"});
  vm.runInContext(etaEstimatorSource,context,{filename:"eta-estimator.js"});
  vm.runInContext(viewportFitSource,context,{filename:"viewport-fit.js"});
  vm.runInContext(source,context,{filename:"app.js"});
  function click(id, attr, value){
    const element={disabled:false,dataset:{[attr]:value}};
    const callback=events[id+":click"];
    assert.ok(callback, "Missing click handler "+id);
    callback({target:{closest(){return element;}}});
  }
  function page(to){click("view","page",to);}
  function action(what,region){click(region||"view","action",what);}
  function reprint(packageId,name){
    events["view:click"]({target:{closest(){
      return {disabled:false,dataset:{reprint:packageId,reprintName:name||"portrait"}};
    }}});
  }
  function printPackage(packageId){
    events["view:click"]({target:{closest(selector){
      return selector.indexOf("[data-print-package]")>=0?
        {disabled:false,dataset:{printPackage:packageId}}:null;
    }}});
  }
  function emitSnapshot(snapshot) {
    assert.ok(eventSource,"No sender EventSource in this boot");
    eventSource.readyState=1;
    eventSource.emit("open");
    eventSource.emit("sender-state",{
      data:JSON.stringify(snapshot),
      lastEventId:snapshot.streamId+":"+snapshot.sequence
    });
  }
  return {nodes,window,page,action,reprint,printPackage,timers,intervals,events,emitSnapshot,requests,eventSource:()=>eventSource};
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
  const runtimeControls=options.runtimeControls||{
    feedOverridePercent:options.feedOverridePercent===undefined?100:options.feedOverridePercent,
    canAdjustFeedOverride:state==="Running"||state==="Held",
    canPause:state==="Running",
    canPauseAfterStroke:state==="Running",
    pauseAfterStrokePending:false,
    pausedAfterStroke:false,
    canResume:state==="Held",
    canStop:state==="Running"||state==="Held",
    isPersistent:false,
    updatedAt:"2026-12-12T10:01:00Z"
  };
  return {
    streamId:"stream-a",
    sequence:options.sequence||10,
    eventKind:options.eventKind||("job-"+state.toLowerCase()),
    timestamp:"2026-12-12T10:01:00Z",
    status:{
      serviceMode:"mock",
      hasHardwareAuthority:options.hasHardwareAuthority===true,
      controllerState:state==="Running"?"Run":state==="Held"?"Hold":"Idle",
      activeJobId:active?job.id:null,
      updatedAt:"2026-12-12T10:01:00Z",
      capabilities:{
        canObserveController:true,
        canReadSettings:true,
        canWriteSettings:false,
        canUseRuntimeControls:true,
        canStartMotion:options.canStartMotion===true,
        canRunCommissioningActions:options.canRunCommissioningActions===true
      },
      runtimeControls
    },
    activeJob:active?job:null,
    latestJob:job,
    workQueue:options.workQueue||null,
    controllerProbe:options.controllerProbe===undefined?null:options.controllerProbe
  };
}
function queuePackageSummary(options) {
  options=options||{};
  const state=options.state||"Queued";
  const order=["Y","C","M","K"];
  const complete=options.completedPrograms||0;
  const programs=order.map(function(channel,index){
    return {
      channel,
      label:{Y:"Yellow",C:"Cyan",M:"Magenta",K:"Black"}[channel],
      jobId:(options.id||"package-a")+"-"+channel,
      name:(options.name||"poster")+"-"+channel+".gcode",
      sha256:"a".repeat(64),
      state:state==="Completed"||index<complete?"Completed":
        state==="AwaitingPenChange"?"Uploaded":
        state==="Queued"?"Uploaded":
        state==="Blocked"&&index===complete?"Validated":
        index===complete?"Running":"Uploaded",
      startedAt:null,
      finishedAt:null,
      estimatedDurationSeconds:options.estimatedDurationSeconds===undefined?60:options.estimatedDurationSeconds,
      lineCount:options.lineCount||100
    };
  });
  return {
    id:options.id||"package-a",
    name:options.name||"poster",
    profileId:"plotter-profile",
    manifestName:(options.name||"poster")+"-set.json",
    state,
    order,
    programs,
    currentChannel:state==="Completed"?null:order[Math.min(complete,3)],
    currentJobId:state==="Completed"?null:(options.id||"package-a")+"-"+order[Math.min(complete,3)],
    completedPrograms:complete,
    totalPrograms:4,
    enqueuedAt:"2026-12-17T15:00:00Z",
    updatedAt:"2026-12-17T15:01:00Z",
    startedAt:null,
    completedAt:state==="Completed"?"2026-12-17T16:00:00Z":null,
    autoPrintArmed:!!options.autoPrintArmed,
    autoPrintBlockedReason:options.autoPrintBlockedReason||null,
    reprintOfPackageId:options.reprintOfPackageId||null,
    penChangeMode:options.penChangeMode||"Automatic"
  };
}
function controllerSettingsSnapshot(options) {
  options=options||{};
  const values={
    20:options.homingEnable||"3",
    22:options.homingCycle||"1",
    100:options.xSteps||"80.000",
    101:options.ySteps||"80.000",
    110:options.xRate||"1000.000",
    111:options.yRate||"1000.000",
    120:options.xAccel||"500.000",
    121:options.yAccel||"500.000"
  };
  const labels={
    20:"Homing enable mask",22:"Homing cycle enable",
    100:"X-axis steps/mm",101:"Y-axis steps/mm",
    110:"X-axis max rate",111:"Y-axis max rate",
    120:"X-axis acceleration",121:"Y-axis acceleration"
  };
  const units={
    100:"steps/mm",101:"steps/mm",110:"mm/min",111:"mm/min",
    120:"mm/s²",121:"mm/s²"
  };
  return {
    mode:"mock",
    identity:options.identity||"RP23CNC mock controller",
    firmware:options.firmware||"grblHAL simulation",
    capturedAt:options.capturedAt||"2026-12-15T09:00:00Z",
    revision:options.revision===undefined?1:options.revision,
    fingerprint:options.fingerprint||"abcdef123456",
    isFresh:options.isFresh===undefined?true:options.isFresh,
    error:options.error||null,
    settings:Object.keys(values).map(function(key){
      const id=Number(key);
      return {id,label:labels[id],rawValue:values[id],group:"Test",unit:units[id]||null,decodedValue:null,isReadOnly:true};
    })
  };
}
{
  const s=boot("");
  assert.match(s.nodes.view.innerHTML,/Machine overview/);
  assert.match(s.nodes.view.innerHTML,/CONNECTING TO PI SENDER/);
  assert.match(s.nodes["app-bar"].innerHTML,/class="status-link /);
  assert.match(s.nodes["app-bar"].innerHTML,/data-action="status-run"/);
  assert.match(s.nodes["app-bar"].innerHTML,/data-persistent-status/);
  assert.match(s.nodes.transport.innerHTML,/>Start<\/button>/);
  assert.match(s.nodes.transport.innerHTML,/data-action="start"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="pause"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="stop"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="feed-down"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-action="feed-up"[^>]+disabled/);
  assert.match(s.nodes.transport.innerHTML,/data-input="override"[^>]+disabled/);
  for (const axis of ["X","Y","A","Z","B"]) {
    assert.match(s.nodes.dro.innerHTML,new RegExp("<small>"+axis+"(?: °| mm)</small>"),"Missing "+axis+" axis in the persistent DRO");
  }
}
{
  const viewportFitApi=boot("").window.XYThetaViewportFit;
  const viewportFit=viewportFitApi._test;
  assert.equal(viewportFit.planFor(390,844,true),null);
  const widePhone=viewportFit.planFor(980,1740,true);
  assert.ok(widePhone);
  assert.equal(widePhone.width,480);
  assert.equal(widePhone.scale,980/480);
  assert.equal(widePhone.height,1740/(980/480));
  const zoomedLayout=viewportFit.planFor(606,1080,true,480,900);
  assert.deepEqual(JSON.parse(JSON.stringify(zoomedLayout)),{
    mode:"visible",
    scale:1,
    width:480,
    height:900
  });
  assert.equal(viewportFit.planFor(980,1740,false),null);
  assert.equal(viewportFit.planFor(720,1280,true),null);
  assert.equal(viewportFit.planFor(1280,720,true),null);
  assert.equal(viewportFit.planFor(800,360,true),null);
  const cssProperties={};
  const attributes={};
  const classes=new Set();
  let reported=null;
  const fakeDocument={documentElement:{
    classList:{add:name=>classes.add(name),remove:name=>classes.delete(name)},
    style:{
      setProperty:(name,value)=>{cssProperties[name]=value;},
      removeProperty:name=>{delete cssProperties[name];}
    },
    setAttribute:(name,value)=>{attributes[name]=value;},
    removeAttribute:name=>{delete attributes[name];}
  }};
  const applied=viewportFitApi.apply({
    document:fakeDocument,
    location:{search:"?hmiFit=1"},
    fetch:(url,options)=>{
      reported={url,body:JSON.parse(options.body)};
      return Promise.resolve({ok:true});
    },
    matchMedia:()=>({matches:true}),
    innerWidth:606,
    innerHeight:1080,
    visualViewport:{width:480,height:900}
  });
  assert.equal(applied.mode,"visible");
  assert.equal(applied.scale,1);
  assert.equal(cssProperties["--phone-fit-scale"],"1.000000");
  assert.equal(cssProperties["--phone-fit-width"],"480px");
  assert.equal(cssProperties["--phone-fit-height"],"900.000px");
  assert.equal(attributes["data-phone-fit-mode"],"visible");
  assert.equal(classes.has("phone-fit-active"),true);
  assert.equal(reported.url,"/api/client-diagnostics");
  assert.equal(reported.body.inner[0],606);
  assert.equal(reported.body.visual[0],480);
  const measuredPhone=viewportFitApi.apply({
    document:fakeDocument,
    matchMedia:()=>({matches:true}),
    innerWidth:980,
    innerHeight:1783,
    visualViewport:{width:979.81,height:1782.71,scale:0.4199},
    outerWidth:412,
    outerHeight:919,
    screen:{width:412,height:919}
  });
  assert.equal(measuredPhone.mode,"scaled");
  assert.equal(measuredPhone.width,480);
  assert.ok(Math.abs(measuredPhone.scale-(980/480))<0.001);
  assert.equal(cssProperties["--phone-fit-width"],"480px");
  assert.equal(attributes["data-phone-fit-mode"],"scaled");
  viewportFitApi.apply({
    document:fakeDocument,
    matchMedia:()=>({matches:true}),
    innerWidth:390,
    innerHeight:844,
    visualViewport:{width:390,height:844,scale:1},
    outerWidth:390,
    outerHeight:844,
    screen:{width:390,height:844}
  });
  assert.equal(classes.has("phone-fit-active"),false);
  assert.equal(attributes["data-phone-fit-mode"],undefined);
  const diagnosticNode={id:"",style:{cssText:""},textContent:""};
  const diagnosticDocument={
    documentElement:{
      classList:{add(){},remove(){}},
      style:{setProperty(){},removeProperty(){}},
      setAttribute(){},removeAttribute(){},
      clientWidth:1280,clientHeight:720
    },
    body:{appendChild(node){diagnosticNode.id=node.id;}},
    getElementById(){return null;},
    createElement(){return diagnosticNode;}
  };
  viewportFitApi.apply({
    document:diagnosticDocument,
    location:{href:"https://example/?hmiDiag=1#/run",search:"?hmiDiag=1"},
    matchMedia:()=>({matches:false}),
    innerWidth:1280,
    innerHeight:720
  });
  assert.equal(diagnosticNode.id,"viewport-fit-diagnostics");
  assert.match(diagnosticNode.textContent,/"inner"/);
  assert.match(diagnosticNode.textContent,/"plan": null/);
}
{
  const api=boot("").window.XYThetaLivePreview._test;
  const attributes={
    "data-machine-min-x":"-100",
    "data-machine-max-y":"50",
    "data-machine-scale":"2",
    "data-offset-x":"10",
    "data-offset-y":"20"
  };
  const transform=api.readTransform({getAttribute:(name)=>attributes[name]});
  const mapped=api.mapPosition(transform,{x:0,y:5});
  assert.equal(mapped.x,210);
  assert.equal(mapped.y,110);
  const work=api.workPosition({
    machinePosition:{x:-50,y:30},
    workCoordinateOffset:{x:-230,y:-190}
  });
  assert.equal(work.x,180);
  assert.equal(work.y,220);
  assert.equal(api.workPosition({
    workPosition:{x:7,y:8},
    machinePosition:{x:999,y:999}
  }).x,7);
  const viewport=api.readViewport({getAttribute:()=>"0 0 320 220"});
  const zoomed=api.zoomAt(
    {scale:1,x:0,y:0},
    viewport,
    {x:160,y:110},
    2
  );
  assert.equal(zoomed.scale,2);
  assert.equal(zoomed.x,-160);
  assert.equal(zoomed.y,-110);
  const bounded=api.clampView(
    {scale:2,x:500,y:-999},
    viewport
  );
  assert.equal(bounded.x,0);
  assert.equal(bounded.y,-220);
  assert.equal(
    api.zoomAt(zoomed,viewport,{x:160,y:110},100).scale,
    16
  );
  assert.equal(api.workPosition({
    machinePosition:{x:10,y:20,a:4331.97},
    workCoordinateOffset:{x:0,y:0,a:0}
  }).a,4331.97);

  const follower=api.createFollower();
  api.observeFollower(follower,0,0,{maximumVelocity:900});
  assert.equal(api.advanceFollower(follower,0.1,0.016),0);
  api.observeFollower(follower,100,0.5,{maximumVelocity:900});
  const first=api.advanceFollower(follower,0.508,0.008);
  const second=api.advanceFollower(follower,0.524,0.016);
  assert.ok(first>0,"first interpolated plasma frame must advance");
  assert.ok(second>first,"plasma motion must continue between telemetry samples");
  assert.ok(second<130,"velocity prediction must remain bounded");
  api.observeFollower(follower,100,1.0,{maximumVelocity:900});
  const settled=api.advanceFollower(follower,1.2,0.016);
  assert.ok(Number.isFinite(settled));
  assert.equal(api.toolOutputState({activeJobToolState:"Engaged"}),"engaged");
  assert.equal(api.toolOutputState({ActiveJobToolState:"Clear"}),"clear");
  assert.equal(api.toolOutputState({}),null);
  const completedJob={state:"Completed"};
  const commissioningProbe={
    isFresh:true,
    activeOperation:"Home & Register (G65 P113)",
    machinePosition:{x:-180,y:-180,z:0,a:4331.97},
    workCoordinateOffset:{x:-230,y:-190,z:0,a:0}
  };
  assert.equal(
    api.commissioningOperation(commissioningProbe),
    "Home & Register (G65 P113)"
  );
  assert.equal(api.plasmaMotionActive(completedJob,commissioningProbe),true);
  assert.equal(api.plasmaMotionActive(completedJob,{isFresh:true}),false);
  assert.equal(api.bedMotorDegrees(commissioningProbe),4331.97);
  assert.equal(
    api.bedMotorDegrees({
      isFresh:true,
      machinePosition:{x:1,y:2,z:0,a:2165.985}
    }),
    2165.985
  );
}
{
  const s=boot("","#/home");
  s.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:31,
    controllerProbe:{
      mode:"grblhal-telnet-controller",enabled:true,connectionState:"Connected",
      controllerState:"Idle",isFresh:true,lastError:null,activeOperation:""
    }
  }));
  assert.match(s.nodes["app-bar"].innerHTML,/IDLE · READY/);
  s.action("status-run","app-bar");
  assert.equal(s.window.location.hash,"#/run","Persistent status must open Run details");

  const live=boot("","#/home");
  live.emitSnapshot(senderSnapshot({
    state:"Running",sequence:32,progressPercent:42,
    controllerProbe:{
      mode:"grblhal-telnet-controller",enabled:true,connectionState:"Connected",
      controllerState:"Run",isFresh:true,lastError:null,
      activeOperation:"Running plotter-art.gcode"
    }
  }));
  assert.match(live.nodes["app-bar"].innerHTML,/RUNNING · 42%/);
  assert.match(live.nodes["app-bar"].innerHTML,/class="status-link blue"/);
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
  assert.match(s.nodes.transport.innerHTML,/data-action="pause"[^>]+disabled/);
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
  const s=boot("","#/home");
  s.emitSnapshot(senderSnapshot({
    state:"Completed",
    active:false,
    sequence:41,
    controllerProbe:{
      mode:"grblhal-telnet-controller",
      enabled:true,
      connectionState:"Disconnected",
      endpoint:"10.10.10.2:23",
      banner:"GrblHAL 1.1f",
      controllerState:"Idle",
      rawControllerState:"Idle",
      machinePosition:{x:-229.825,y:-193.45,z:0,a:8662.959,b:null},
      updatedAt:"2026-12-21T22:31:45Z",
      lastStatusAt:"2026-12-21T22:31:39Z",
      isFresh:false,
      lastError:null,
      activeOperation:"Home & Register (G65 P113)",
      operationStartedAt:"2026-12-21T22:31:40Z"
    }
  }));
  assert.match(s.nodes["app-bar"].innerHTML,/data-persistent-status>BUSY</);
  assert.match(s.nodes.view.innerHTML,/Machine status/);
  assert.match(s.nodes.view.innerHTML,/Current operation/);
  assert.match(s.nodes.view.innerHTML,/Home &amp; Register \(G65 P113\)/);
  assert.match(s.nodes.view.innerHTML,/X -229\.825 · Y -193\.450/);
  assert.match(s.nodes.dro.innerHTML,/<small>X mm<\/small><strong[^>]*>-229\.825<\/strong>/);
}
{
  const s=boot("","#/home");
  s.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:42,hasHardwareAuthority:true
  }));
  assert.match(s.nodes.view.innerHTML,/hardware authority enabled; this HMI proxy is monitor-only/);
  assert.doesNotMatch(s.nodes.view.innerHTML,/Hardware authority remains false/);
}
{
  const probe=(x,stamp,state)=>({
    mode:"grblhal-telnet-controller",enabled:true,connectionState:"Connected",
    endpoint:"10.10.10.2:23",controllerState:state||"Run",rawControllerState:state||"Run",
    machinePosition:{x:x,y:-193.45,z:0,a:8662.959,b:null},
    updatedAt:stamp,lastStatusAt:stamp,isFresh:true,lastError:null,
    activeOperation:"Running plotter-art.gcode",operationStartedAt:"2026-12-21T22:31:40Z"
  });
  const s=boot("","#/run");
  s.emitSnapshot(senderSnapshot({
    state:"Running",sequence:50,controllerProbe:probe(-229.825,"2026-12-21T22:31:45Z")
  }));
  s.nodes.view.scrollTop=180;
  const rendered=s.nodes.view.innerHTML;
  s.emitSnapshot(senderSnapshot({
    state:"Running",sequence:51,controllerProbe:probe(-180.125,"2026-12-21T22:31:46Z")
  }));
  assert.equal(s.nodes.view.scrollTop,180,"Position-only updates must preserve view scroll");
  assert.equal(s.nodes.view.innerHTML,rendered,"Position-only updates must not rebuild the page");
  assert.match(s.nodes.dro.innerHTML,/<small>X mm<\/small><strong[^>]*>-180\.125<\/strong>/);
  s.emitSnapshot(senderSnapshot({
    state:"Running",sequence:52,
    controllerProbe:probe(-179.75,"2026-12-21T22:31:47Z","Idle")
  }));
  assert.equal(s.nodes.view.scrollTop,180,"Controller Run/Idle transitions must preserve scroll");
  assert.equal(s.nodes.view.innerHTML,rendered,"Controller Run/Idle transitions must not rebuild the page");
  assert.match(s.nodes.dro.innerHTML,/<small>X mm<\/small><strong[^>]*>-179\.750<\/strong>/);
  s.emitSnapshot(senderSnapshot({
    state:"Running",sequence:53,progressPercent:40,
    controllerProbe:probe(-179.75,"2026-12-21T22:31:48Z")
  }));
  assert.equal(s.nodes.view.scrollTop,180,"Live state changes must preserve view scroll");
  assert.notEqual(s.nodes.view.innerHTML,rendered);
  assert.match(s.nodes.view.innerHTML,/40%/);
  s.page("home");
  assert.equal(s.nodes.view.scrollTop,0,"Navigation must reset view scroll");
}
{
  const s=boot("","#/run");
  s.emitSnapshot(senderSnapshot({
    state:"Running",sequence:60,progressPercent:null,
    controllerProbe:{
      mode:"grblhal-telnet-controller",enabled:true,connectionState:"Connected",
      endpoint:"10.10.10.2:23",controllerState:"Run",isFresh:true,lastError:null,
      machinePosition:{x:-100,y:-200,z:0,a:1203.324,b:null},
      workCoordinateOffset:{x:-230,y:-190,z:0,a:0,b:null},
      workPosition:{x:130,y:-10,z:0,a:1203.324,b:null},
      activeOperation:"Running plotter-art.gcode",activeJobProgressPercent:37,
      activeJobCompletedCommands:37,activeJobTotalCommands:100
    }
  }));
  assert.match(s.nodes.view.innerHTML,/37%/);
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
    assert.match(s.nodes.transport.innerHTML,/data-action="pause"[^>]+>Pause</,"Missing global Pause on "+page);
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
  assert.match(s.nodes.view.innerHTML,/Touch-resume splash/);
  assert.match(s.nodes.view.innerHTML,/Screen power off/);
  assert.match(s.nodes.view.innerHTML,/data-choose="screenOff" data-value="30"[^>]+aria-pressed="true"/);
  assert.match(s.nodes.view.innerHTML,/System power/);
  s.action("feed-up","transport");
  assert.match(s.nodes.transport.innerHTML,/110%/);
  s.action("feed-reset","transport");
  assert.match(s.nodes.transport.innerHTML,/100%/);
  s.page("system");
  s.action("start","transport");
  assert.doesNotMatch(s.nodes.transport.innerHTML,/data-action="pause"[^>]+disabled/);
  s.action("pause","transport");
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
  const batteryUi=boot("","",null,{runtimeControlsEnabled:false});
  await new Promise(setImmediate);
  assert.match(batteryUi.nodes["app-bar"].innerHTML,/battery-pill danger charging/);
  assert.match(batteryUi.nodes["app-bar"].innerHTML,/18% · CHG/);
  batteryUi.page("settings");
  await new Promise(setImmediate);
  assert.match(batteryUi.nodes.view.innerHTML,/HMI battery/);
  assert.match(batteryUi.nodes.view.innerHTML,/17\.5%/);
  assert.match(batteryUi.nodes.view.innerHTML,/3\.865 V/);
  assert.match(batteryUi.nodes.view.innerHTML,/Charging/);

  const macroReady=boot("","#/pen",null,{
    runtimeControlsEnabled:true,
    commissioningMacrosEnabled:true
  });
  await new Promise(setImmediate);
  macroReady.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:20,hasHardwareAuthority:true,
    canStartMotion:true,canRunCommissioningActions:true,
    controllerProbe:{
      mode:"grblhal-telnet-controller",enabled:true,connectionState:"Connected",
      controllerState:"Idle",isFresh:true,activeOperation:null
    }
  }));
  macroReady.page("pen");
  assert.match(macroReady.nodes["app-bar"].innerHTML,/IDLE · READY/);
  assert.doesNotMatch(macroReady.nodes.view.innerHTML,/data-action="home-park"[^>]+disabled/);
  assert.doesNotMatch(macroReady.nodes.view.innerHTML,/data-action="pen-park"[^>]+disabled/);
  assert.match(macroReady.nodes.view.innerHTML,/G65 P113/);
  const beforeHomeMacro=macroReady.requests.length;
  macroReady.action("home-park");
  assert.match(macroReady.nodes["dialog-root"].innerHTML,/Home & Register \(G65 P113\)/);
  assert.equal(macroReady.requests.length,beforeHomeMacro);
  macroReady.action("dialog-confirm","dialog-root");
  await new Promise(setImmediate);
  assert.equal(macroReady.requests.at(-1).url,"/api/sender/controller/commissioning/home-register");
  assert.equal(macroReady.requests.at(-1).method,"POST");
  assert.equal(macroReady.requests.at(-1).body,"");
  assert.match(macroReady.nodes.toast.textContent,/G65 P113/);
  macroReady.action("pen-park");
  assert.match(macroReady.nodes["dialog-root"].innerHTML,/Pen Up & Park \(G65 P116\)/);
  macroReady.action("dialog-confirm","dialog-root");
  await new Promise(setImmediate);
  assert.equal(macroReady.requests.at(-1).url,"/api/sender/controller/commissioning/pen-up-park");
  assert.equal(macroReady.requests.at(-1).method,"POST");
  assert.equal(macroReady.requests.at(-1).body,"");
  assert.match(macroReady.nodes.toast.textContent,/G65 P116/);

  const macroPolicyOff=boot("","#/pen",null,{
    runtimeControlsEnabled:true,
    commissioningMacrosEnabled:false
  });
  await new Promise(setImmediate);
  macroPolicyOff.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:21,hasHardwareAuthority:true,
    canRunCommissioningActions:true,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:true,
      activeOperation:null
    }
  }));
  macroPolicyOff.page("pen");
  assert.match(macroPolicyOff.nodes.view.innerHTML,/data-action="home-park"[^>]+disabled/);
  assert.match(macroPolicyOff.nodes.view.innerHTML,/disabled by this HMI proxy/);

  const macroStale=boot("","#/pen",null,{
    runtimeControlsEnabled:true,
    commissioningMacrosEnabled:true
  });
  await new Promise(setImmediate);
  macroStale.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:22,hasHardwareAuthority:true,
    canRunCommissioningActions:true,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:false,
      activeOperation:null
    }
  }));
  macroStale.page("pen");
  assert.match(macroStale.nodes.view.innerHTML,/data-action="home-park"[^>]+disabled/);

  const settingsUi=boot("","#/settings",null,{timeoutMinutes:5,screenOffMinutes:30});
  await new Promise(setImmediate);
  assert.match(settingsUi.nodes.view.innerHTML,/Touch-resume splash/);
  assert.match(settingsUi.nodes.view.innerHTML,/Screen power off/);
  assert.match(settingsUi.nodes.view.innerHTML,/data-choose="timeout" data-value="30"[^>]+aria-pressed="false"[^>]*>30 min/);
  assert.match(settingsUi.nodes.view.innerHTML,/data-choose="screenOff" data-value="1"[^>]*disabled/);
  assert.ok(settingsUi.requests.some((item)=>item.url==="/api/settings/screen-off"));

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

  const live=boot("","#/home",null,{
    runtimeControlsEnabled:true,
    initialRuntime:{
      feedOverridePercent:75,
      canAdjustFeedOverride:true,
      canPause:true,
      canPauseAfterStroke:true,
      canResume:false,
      canStop:true,
      isPersistent:false
    }
  });
  await new Promise(setImmediate);
  live.emitSnapshot(senderSnapshot({state:"Running",sequence:21,feedOverridePercent:75}));
  assert.match(live.nodes["app-bar"].innerHTML,/RUNTIME \+ MONITOR/);
  assert.match(live.nodes["app-bar"].innerHTML,/RUNTIME CONTROL/);
  assert.match(live.nodes.transport.innerHTML,/75%/);
  assert.doesNotMatch(live.nodes.transport.innerHTML,/data-action="pause"[^>]+disabled/);
  assert.doesNotMatch(live.nodes.transport.innerHTML,/data-action="pause-after-stroke"/);
  assert.doesNotMatch(live.nodes.transport.innerHTML,/data-action="stop"[^>]+disabled/);
  assert.doesNotMatch(live.nodes.transport.innerHTML,/data-action="feed-up"[^>]+disabled/);
  assert.match(live.nodes.transport.innerHTML,/data-action="start"[^>]+disabled/);

  live.action("feed-up","transport");
  await new Promise(setImmediate);
  assert.equal(live.requests.at(-1).url,"/api/sender/controller/runtime/feed-override");
  assert.equal(live.requests.at(-1).method,"POST");
  assert.equal(live.requests.at(-1).body,'{"percent":85}');
  assert.match(live.nodes.transport.innerHTML,/85%/);

  live.action("pause","transport");
  await new Promise(setImmediate);
  assert.equal(live.requests.at(-1).url,"/api/sender/controller/runtime/pause-after-stroke");
  assert.equal(live.requests.at(-1).body,"");
  assert.match(live.nodes.transport.innerHTML,/Pause queued/);
  live.emitSnapshot(senderSnapshot({
    state:"Held",sequence:22,hasHardwareAuthority:true,
    runtimeControls:{
      feedOverridePercent:75,canAdjustFeedOverride:false,
      canPause:false,canPauseAfterStroke:false,
      pauseAfterStrokePending:false,pausedAfterStroke:true,
      canResume:true,canStop:true,isPersistent:false
    },
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:true,
      activeOperation:"Running plotter-art.gcode",activeJobToolState:"Clear",
      activeJobPausedAfterStroke:true
    }
  }));
  assert.match(live.nodes.view.innerHTML,/Paused safely at pen-up/);
  assert.match(live.nodes.transport.innerHTML,/data-action="resume"[^>]*>Resume</);
  assert.doesNotMatch(live.nodes.transport.innerHTML,/data-action="resume"[^>]+disabled/);

  live.action("resume","transport");
  await new Promise(setImmediate);
  assert.equal(live.requests.at(-1).url,"/api/sender/controller/runtime/resume");
  assert.doesNotMatch(live.nodes.transport.innerHTML,/data-action="pause"[^>]+disabled/);

  const beforeStop=live.requests.length;
  live.action("stop","transport");
  assert.match(live.nodes["dialog-root"].innerHTML,/Stop the current job/);
  assert.equal(live.requests.length,beforeStop);
  live.action("dialog-confirm","dialog-root");
  await new Promise(setImmediate);
  assert.equal(live.requests.at(-1).url,"/api/sender/controller/runtime/stop");
  assert.equal(live.requests.at(-1).method,"POST");

  const noSafePause=boot("","#/run",null,{runtimeControlsEnabled:true});
  await new Promise(setImmediate);
  noSafePause.emitSnapshot(senderSnapshot({
    state:"Running",sequence:22,hasHardwareAuthority:true,
    runtimeControls:{
      feedOverridePercent:100,canAdjustFeedOverride:true,
      canPause:true,canPauseAfterStroke:false,
      pauseAfterStrokePending:false,pausedAfterStroke:false,
      canResume:false,canStop:true,isPersistent:false
    },
    controllerProbe:{
      connectionState:"Connected",controllerState:"Run",
      isFresh:true,activeOperation:"Running plotter-art.gcode",
      activeJobToolState:"Engaged"
    }
  }));
  assert.match(
    noSafePause.nodes.transport.innerHTML,
    /data-action="pause"[^>]+disabled/
  );
  assert.doesNotMatch(noSafePause.nodes.transport.innerHTML,/data-action="pause-after-stroke"/);
  assert.doesNotMatch(noSafePause.nodes.transport.innerHTML,/After stroke/);

  const startReady=boot("","#/home",null,{runtimeControlsEnabled:true});
  await new Promise(setImmediate);
  startReady.emitSnapshot(senderSnapshot({
    state:"Validated",
    sequence:24,
    hasHardwareAuthority:true,
    canStartMotion:true,
    controllerProbe:{
      connectionState:"Connected",
      controllerState:"Idle",
      isFresh:true,
      activeOperation:null
    }
  }));
  assert.match(startReady.nodes.transport.innerHTML,/data-action="start"[^>]*>Start</);
  assert.doesNotMatch(startReady.nodes.transport.innerHTML,/data-action="start"[^>]+disabled/);
  const beforeStart=startReady.requests.length;
  startReady.action("start","transport");
  assert.match(startReady.nodes["dialog-root"].innerHTML,/Start plotter-art\.gcode/);
  assert.equal(startReady.requests.length,beforeStart);
  startReady.action("dialog-confirm","dialog-root");
  await new Promise(setImmediate);
  assert.equal(startReady.requests.at(-1).url,"/api/sender/jobs/abc12345-profile1/start");
  assert.equal(startReady.requests.at(-1).method,"POST");
  assert.equal(startReady.requests.at(-1).body,"");

  const policyOff=boot("","#/home",null,{runtimeControlsEnabled:false});
  await new Promise(setImmediate);
  policyOff.emitSnapshot(senderSnapshot({state:"Running",sequence:22,feedOverridePercent:65}));
  assert.match(policyOff.nodes["app-bar"].innerHTML,/READ-ONLY MONITOR/);
  assert.match(policyOff.nodes.transport.innerHTML,/65%/);
  assert.match(policyOff.nodes.transport.innerHTML,/data-action="pause"[^>]+disabled/);
  assert.match(policyOff.nodes.transport.innerHTML,/data-action="feed-up"[^>]+disabled/);

  const rejected=boot("","#/home",null,{
    runtimeControlsEnabled:true,
    failStatus:403,
    failMessage:"Runtime controls are disabled by the HMI proxy"
  });
  await new Promise(setImmediate);
  rejected.emitSnapshot(senderSnapshot({state:"Running",sequence:23}));
  rejected.action("feed-up","transport");
  await new Promise(setImmediate);
  assert.equal(rejected.requests.at(-1).url,"/api/sender/controller/runtime/feed-override");
  assert.equal(rejected.nodes.toast.textContent,"Runtime controls are disabled by the HMI proxy");

  const settingsView=boot("","#/system",null,{
    controllerSettings:controllerSettingsSnapshot({
      identity:"RP23CNC live controller",
      firmware:"grblHAL test build",
      fingerprint:"987654abcdef",
      homingEnable:"7"
    })
  });
  await new Promise(setImmediate);
  settingsView.emitSnapshot(senderSnapshot({state:"Uploaded",sequence:24}));
  await new Promise(setImmediate);
  await new Promise(setImmediate);
  assert.ok(settingsView.requests.some((item)=>item.url==="/api/sender/controller/settings"));
  assert.match(settingsView.nodes.view.innerHTML,/Controller settings · read only/);
  assert.match(settingsView.nodes.view.innerHTML,/RP23CNC live controller/);
  assert.match(settingsView.nodes.view.innerHTML,/grblHAL test build/);
  assert.match(settingsView.nodes.view.innerHTML,/987654abcdef/);
  assert.match(settingsView.nodes.view.innerHTML,/Homing enable mask/);
  assert.match(settingsView.nodes.view.innerHTML,/80\.000 steps\/mm/);
  assert.match(settingsView.nodes.view.innerHTML,/Read-only subset/);
  const settingsRequestsBeforeRefresh=settingsView.requests.filter((item)=>item.url==="/api/sender/controller/settings").length;
  settingsView.action("refresh-controller-settings","view");
  await new Promise(setImmediate);
  await new Promise(setImmediate);
  assert.equal(
    settingsView.requests.filter((item)=>item.url==="/api/sender/controller/settings").length,
    settingsRequestsBeforeRefresh+1
  );

  const staleSettings=boot("","#/system",null,{
    controllerSettings:controllerSettingsSnapshot({isFresh:false})
  });
  await new Promise(setImmediate);
  staleSettings.emitSnapshot(senderSnapshot({state:"Uploaded",sequence:25}));
  await new Promise(setImmediate);
  await new Promise(setImmediate);
  assert.match(staleSettings.nodes.view.innerHTML,/STALE/);

  const failedSettings=boot("","#/system",null,{
    controllerSettingsError:"Controller settings proxy unavailable"
  });
  await new Promise(setImmediate);
  failedSettings.emitSnapshot(senderSnapshot({state:"Uploaded",sequence:26}));
  await new Promise(setImmediate);
  await new Promise(setImmediate);
  assert.match(failedSettings.nodes.view.innerHTML,/Controller settings unavailable/);
  assert.match(failedSettings.nodes.view.innerHTML,/Controller settings proxy unavailable/);

  const queueView=boot("","#/run");
  queueView.emitSnapshot(senderSnapshot({
    state:"Uploaded",
    sequence:27,
    workQueue:{
      queue:[
        queuePackageSummary({id:"package-active",name:"sunset",state:"InProgress",completedPrograms:1,autoPrintArmed:true}),
        queuePackageSummary({id:"package-blocked",name:"night",state:"Blocked",completedPrograms:1,autoPrintBlockedReason:"Safety snapshot unavailable."}),
        queuePackageSummary({id:"package-upload-only",name:"draft",state:"Queued"})
      ],
      pastPrints:[queuePackageSummary({id:"package-past",name:"portrait",state:"Completed",completedPrograms:4})],
      maximumPastPrints:10
    }
  }));
  assert.match(queueView.nodes.view.innerHTML,/Work queue/);
  assert.match(queueView.nodes.view.innerHTML,/sunset/);
  assert.match(queueView.nodes.view.innerHTML,/Y → C → M → K/);
  assert.match(queueView.nodes.view.innerHTML,/Past prints/);
  assert.match(queueView.nodes.view.innerHTML,/Last 10/);
  assert.match(queueView.nodes.view.innerHTML,/portrait/);
  assert.match(queueView.nodes.view.innerHTML,/queue-channel complete/);
  assert.match(queueView.nodes.view.innerHTML,/Auto-print armed/);
  assert.match(queueView.nodes.view.innerHTML,/Auto-print blocked: Safety snapshot unavailable/);
  assert.match(queueView.nodes.view.innerHTML,/Upload only · waiting for a print request/);
  assert.match(queueView.nodes.view.innerHTML,/queue-channel current/);
  assert.match(queueView.nodes.view.innerHTML,/data-print-package="package-active"[^>]+disabled/);
  assert.match(queueView.nodes.view.innerHTML,/data-print-package="package-upload-only"[^>]+disabled/);
  assert.match(queueView.nodes.view.innerHTML,/Waiting for the package ahead in the FIFO queue/);
  assert.match(queueView.nodes.view.innerHTML,/data-reprint="package-past"[^>]+disabled/);

  const reprintReady=boot("","#/run",null,{runtimeControlsEnabled:true});
  await new Promise(setImmediate);
  reprintReady.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:33,hasHardwareAuthority:true,
    canStartMotion:true,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[],
      pastPrints:[queuePackageSummary({id:"package-past",name:"portrait",state:"Completed",completedPrograms:4})],
      maximumPastPrints:10
    }
  }));
  assert.match(reprintReady.nodes.view.innerHTML,/data-reprint="package-past"/);
  assert.doesNotMatch(reprintReady.nodes.view.innerHTML,/data-reprint="package-past"[^>]+disabled/);
  reprintReady.reprint("package-past","portrait");
  assert.match(reprintReady.nodes["dialog-root"].innerHTML,/Reprint portrait/);
  const beforeReprint=reprintReady.requests.length;
  reprintReady.action("dialog-confirm","dialog-root");
  await new Promise(setImmediate);
  assert.equal(reprintReady.requests.length,beforeReprint+1);
  assert.equal(
    reprintReady.requests.at(-1).url,
    "/api/sender/work-queue/packages/package-past/reprint"
  );
  assert.equal(reprintReady.requests.at(-1).method,"POST");
  assert.equal(reprintReady.requests.at(-1).body,"");

  const printReady=boot("","#/run",null,{runtimeControlsEnabled:true});
  await new Promise(setImmediate);
  const queuedPackage=queuePackageSummary({id:"package-head",name:"sunset",state:"Queued"});
  const waitingPackage=queuePackageSummary({id:"package-waiting",name:"night",state:"Queued"});
  printReady.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:34,hasHardwareAuthority:true,
    canStartMotion:true,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[queuedPackage,waitingPackage],
      pastPrints:[],
      maximumPastPrints:10
    }
  }));
  assert.match(printReady.nodes.view.innerHTML,/data-print-package="package-head"/);
  assert.doesNotMatch(printReady.nodes.view.innerHTML,/data-print-package="package-head"[^>]+disabled/);
  assert.match(printReady.nodes.view.innerHTML,/data-print-package="package-waiting"[^>]+disabled/);
  assert.match(printReady.nodes.view.innerHTML,/Start package print/);
  assert.match(printReady.nodes.view.innerHTML,/Waiting for the package ahead in the FIFO queue/);
  printReady.printPackage("package-head");
  assert.match(printReady.nodes["dialog-root"].innerHTML,/Start package print for sunset/);
  assert.match(printReady.nodes["dialog-root"].innerHTML,/One Home & Register covers the full package/);
  assert.match(printReady.nodes["dialog-root"].innerHTML,/each channel clears and parks before the next/);
  assert.match(printReady.nodes["dialog-root"].innerHTML,/Yellow \(Y\) first/);
  assert.match(printReady.nodes["dialog-root"].innerHTML,/C → M → K/);
  assert.match(printReady.nodes["dialog-root"].innerHTML,/verified completion and fresh safety checks/);
  assert.match(printReady.nodes["dialog-root"].innerHTML,/Physical E-stop remains independent/);
  const beforePrint=printReady.requests.length;
  printReady.action("dialog-confirm","dialog-root");
  await new Promise(setImmediate);
  await new Promise(setImmediate);
  assert.equal(printReady.requests.length,beforePrint+1);
  assert.equal(
    printReady.requests.at(-1).url,
    "/api/sender/work-queue/packages/package-head/print"
  );
  assert.equal(printReady.requests.at(-1).method,"POST");
  assert.equal(printReady.requests.at(-1).body,"");
  assert.match(printReady.nodes.view.innerHTML,/Auto-print armed/);
  assert.match(printReady.nodes.view.innerHTML,/Resume package print/);

  printReady.emitSnapshot(senderSnapshot({
    id:"package-head-Y",state:"Running",active:true,sequence:35,
    hasHardwareAuthority:true,canStartMotion:true,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Run",isFresh:true,
      activeOperation:"Running sunset-Y.gcode"
    },
    workQueue:{
      queue:[queuePackageSummary({
        id:"package-head",name:"sunset",state:"InProgress",autoPrintArmed:true
      })],
      pastPrints:[],
      maximumPastPrints:10
    }
  }));
  assert.match(printReady.nodes.view.innerHTML,/data-print-package="package-head"[^>]+disabled/);

  const penChange=boot("","#/run",null,{runtimeControlsEnabled:true});
  await new Promise(setImmediate);
  const combinedPackage=queuePackageSummary({
    id:"package-change",name:"sunset",state:"AwaitingPenChange",
    completedPrograms:1,penChangeMode:"Manual"
  });
  combinedPackage.programs[0].startedAt="2026-12-22T18:00:00Z";
  combinedPackage.programs[0].finishedAt="2026-12-22T18:02:00Z";
  penChange.emitSnapshot(senderSnapshot({
    state:"Completed",active:false,sequence:36,
    hasHardwareAuthority:true,canStartMotion:true,
    controllerProbe:{
      connectionState:"Connected",controllerState:"Idle",isFresh:true,
      activeOperation:null
    },
    workQueue:{
      queue:[combinedPackage],
      pastPrints:[],
      maximumPastPrints:10
    }
  }));
  assert.match(penChange.nodes.view.innerHTML,/Pen change/);
  assert.match(penChange.nodes.view.innerHTML,/install Cyan pen/);
  assert.match(penChange.nodes.view.innerHTML,/Confirm pen change · Start C/);
  assert.match(penChange.nodes.view.innerHTML,/Estimated motion remaining 3m 0s · pen-change waits excluded/);
  assert.doesNotMatch(
    penChange.nodes.view.innerHTML,
    /data-print-package="package-change"[^>]+disabled/
  );
  penChange.printPackage("package-change");
  assert.match(penChange.nodes["dialog-root"].innerHTML,/Confirm Cyan pen and start C\?/);
  assert.match(penChange.nodes["dialog-root"].innerHTML,/Install the Cyan pen/);
  assert.match(penChange.nodes["dialog-root"].innerHTML,/Home & Register does not need to be repeated/);
  assert.match(penChange.nodes["dialog-root"].innerHTML,/Start Cyan pen/);

  console.log("HMI smoke checks passed: phone operator controls with Start/Pause/Resume/Stop, feed override and protected commissioning macros, read-only controller settings, YCMK queue and last-10 past prints, automatic Run navigation, registration modes, offline gates, 16 views, network/address settings, camera states, splash/timeout, Back fallback and demo lifecycle.");
})().catch(function(error){
  console.error(error);
  process.exitCode=1;
});
