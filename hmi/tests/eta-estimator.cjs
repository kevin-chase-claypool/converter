const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const vm = require("node:vm");

const source = fs.readFileSync(
  path.join(__dirname, "..", "eta-estimator.js"),
  "utf8"
);
const window = {};
const context = vm.createContext({window});
vm.runInContext(source, context, {filename:"eta-estimator.js"});
const estimator = window.XYThetaEtaEstimator;
const now = Date.UTC(2026, 11, 22, 14, 0, 0);
const startedAt = new Date(now - (1000 * 1000)).toISOString();

const plannedOnly = estimator.estimate({
  state:"Running",
  startedAt,
  estimatedDurationSeconds:3600
}, {}, now);
assert.equal(plannedOnly.remainingSeconds, 2600);
assert.equal(plannedOnly.source, "Calibrated plan minus elapsed");

const engaged = estimator.estimate({
  state:"Running",
  startedAt,
  estimatedDurationSeconds:3600
}, {
  activeJobCompletedCommands:10000,
  activeJobTotalCommands:100000,
  activeJobToolState:"Engaged"
}, now);
assert.equal(engaged.measuredRemainingSeconds, 9000);
assert.ok(Math.abs(engaged.remainingSeconds - 7208) < 0.001);
assert.ok(engaged.confidence > 0.7);
assert.match(engaged.source, /Measured acknowledgements blended/);

const phaseAware = estimator.estimate({
  state:"Running",
  startedAt,
  estimatedDurationSeconds:3600
}, {
  activeJobCompletedCommands:1255,
  activeJobTotalCommands:2510,
  activeJobToolState:"Engaged",
  activeJobCommandPhases:[
    {kind:"Tool",totalCommands:10,completedCommands:5,sampleCount:5,averageAcknowledgementMs:1000},
    {kind:"Draw",totalCommands:1000,completedCommands:500,sampleCount:500,averageAcknowledgementMs:100},
    {kind:"Travel",totalCommands:1000,completedCommands:500,sampleCount:500,averageAcknowledgementMs:50},
    {kind:"Other",totalCommands:500,completedCommands:250,sampleCount:250,averageAcknowledgementMs:10}
  ]
}, now);
assert.equal(phaseAware.phaseRemainingSeconds, 82.5);
assert.equal(phaseAware.phaseBreakdown.draw, 50);
assert.equal(phaseAware.phaseBreakdown.travel, 25);
assert.equal(phaseAware.phaseBreakdown.tool, 5);
assert.equal(phaseAware.phaseBreakdown.other, 2.5);
assert.match(phaseAware.source, /Phase-aware acknowledgements/);
assert.ok(phaseAware.remainingSeconds < plannedOnly.remainingSeconds);

const clear = estimator.estimate({
  state:"Running",
  startedAt,
  estimatedDurationSeconds:3600
}, {
  activeJobCompletedCommands:10000,
  activeJobTotalCommands:100000,
  activeJobToolState:"Clear"
}, now);
assert.ok(clear.remainingSeconds < engaged.remainingSeconds);
assert.ok(clear.confidence < engaged.confidence);

const held = estimator.estimate({
  state:"Held",
  startedAt,
  estimatedDurationSeconds:3600
}, {
  activeJobCompletedCommands:10000,
  activeJobTotalCommands:100000,
  activeJobToolState:"Engaged"
}, now);
assert.equal(held.remainingSeconds, 2600);
assert.equal(held.confidence, 0.2);

const completed = estimator.estimate({
  state:"Completed",
  startedAt,
  finishedAt:new Date(now).toISOString(),
  estimatedDurationSeconds:3600
}, {}, now);
assert.equal(completed.remainingSeconds, 0);
assert.equal(completed.source, "Complete");

console.log("ETA estimator checks passed.");
