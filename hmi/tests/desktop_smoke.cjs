const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(
  path.join(__dirname, "..", "desktop", "desktop.js"),
  "utf8"
);
new vm.Script(source, {filename:"desktop.js"});

const nodes = {};
const events = {};
let monitorCallbacks = null;

function makeNode(id) {
  return {
    id,
    innerHTML:"",
    textContent:"",
    className:"",
    classList:{add(){},remove(){}},
    addEventListener(name, callback){events[id+":"+name]=callback;}
  };
}

for (const id of [
  "content", "desktop-nav", "page-title", "connection-pill",
  "last-updated", "refresh-button", "toast"
]) {
  nodes[id] = makeNode(id);
}

const window = {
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
  fetch(){
    return Promise.resolve({
      ok:true,
      json(){return Promise.resolve({wifi:{ipv4:[]},ethernet:{ipv4:[]},minutes:5});}
    });
  },
  Promise,
  Date,
  Number,
  String,
  setTimeout(){return 1;},
  clearTimeout(){}
});

vm.runInContext(source, context, {filename:"desktop.js"});

assert.match(nodes.content.innerHTML, /Connection health/);
assert.match(nodes.content.innerHTML, /No job loaded/);
assert.match(nodes.content.innerHTML, /Safety boundary/);
assert.doesNotMatch(nodes.content.innerHTML, /data-action="start"/);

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
  }
});

assert.match(nodes.content.innerHTML, /browser-test\.gcode/);
assert.match(nodes.content.innerHTML, /Xθ \/ Yθ/);
assert.equal(nodes["connection-pill"].textContent, "Live");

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

console.log("Desktop browser smoke checks passed: wide console, sender monitor, job identity, network view, and read-only boundary.");
