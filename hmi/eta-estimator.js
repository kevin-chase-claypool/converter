/* Display-only ETA from acknowledged command throughput and calibrated plan. */
(function (global) {
  "use strict";

  function finite(value) {
    var number = Number(value);
    return value !== null && value !== undefined && isFinite(number)
      ? number
      : null;
  }

  function clamp(value, minimum, maximum) {
    return Math.max(minimum, Math.min(maximum, value));
  }

  function elapsedSeconds(job, nowMs) {
    if (!job || !job.startedAt) return null;
    var start = new Date(job.startedAt).getTime();
    var end = job && job.finishedAt ?
      new Date(job.finishedAt).getTime() : nowMs;
    if (!isFinite(start) || !isFinite(end)) return null;
    return Math.max(0, (end - start) / 1000);
  }

  function phaseEstimate(probe) {
    var phases = probe && (probe.activeJobCommandPhases !== undefined ?
      probe.activeJobCommandPhases : probe.ActiveJobCommandPhases);
    if (!Array.isArray(phases) || phases.length === 0) return null;
    var remainingSeconds = 0;
    var confidence = 1;
    var breakdown = {};
    var usable = false;
    for (var index = 0; index < phases.length; index++) {
      var phase = phases[index] || {};
      var total = finite(phase.totalCommands !== undefined ?
        phase.totalCommands : phase.TotalCommands);
      var completed = finite(phase.completedCommands !== undefined ?
        phase.completedCommands : phase.CompletedCommands);
      var samples = finite(phase.sampleCount !== undefined ?
        phase.sampleCount : phase.SampleCount);
      var averageMs = finite(
        phase.averageAcknowledgementMs !== undefined ?
          phase.averageAcknowledgementMs :
          phase.AverageAcknowledgementMs
      );
      if (total === null || completed === null || total <= completed) continue;
      if (averageMs === null || averageMs <= 0 ||
          samples === null || samples <= 0) {
        return null;
      }
      var remaining = (total - completed) * averageMs / 1000;
      if (!isFinite(remaining) || remaining < 0) return null;
      var kind = String(phase.kind !== undefined ?
        phase.kind : phase.Kind || "other").toLowerCase();
      breakdown[kind] = remaining;
      remainingSeconds += remaining;
      confidence = Math.min(confidence, clamp(samples / 10, 0, 1));
      usable = true;
    }
    if (!usable) return null;
    return {
      remainingSeconds: remainingSeconds,
      confidence: confidence,
      breakdown: breakdown
    };
  }

  function estimate(job, probe, nowMs) {
    var now = finite(nowMs);
    if (now === null) now = Date.now();
    if (!job) {
      return {
        remainingSeconds: null,
        elapsedSeconds: null,
        confidence: 0,
        source: "No job",
        phase: null
      };
    }
    if (job.state === "Completed") {
      return {
        remainingSeconds: 0,
        elapsedSeconds: elapsedSeconds(job, now),
        confidence: 1,
        source: "Complete",
        phase: null
      };
    }
    if (job.state !== "Starting" && job.state !== "Running" &&
        job.state !== "Held") {
      return {
        remainingSeconds: null,
        elapsedSeconds: elapsedSeconds(job, now),
        confidence: 0,
        source: "Inactive",
        phase: null
      };
    }

    var elapsed = elapsedSeconds(job, now);
    var planned = finite(job.estimatedDurationSeconds);
    var plannedRemaining = planned !== null && planned > 0 && elapsed !== null ?
      Math.max(0, planned - elapsed) : null;
    var completed = finite(
      probe && (probe.activeJobCompletedCommands !== undefined ?
        probe.activeJobCompletedCommands : probe.ActiveJobCompletedCommands)
    );
    var total = finite(
      probe && (probe.activeJobTotalCommands !== undefined ?
        probe.activeJobTotalCommands : probe.ActiveJobTotalCommands)
    );
    var phase = probe && (probe.activeJobToolState !== undefined ?
      probe.activeJobToolState : probe.ActiveJobToolState);
    phase = phase === null || phase === undefined ?
      null : String(phase).toLowerCase();

    var measuredRemaining = null;
    var confidence = 0;
    var phaseMetrics = phaseEstimate(
      job.state === "Held" ? null : probe
    );
    var phaseBreakdown = phaseMetrics ? phaseMetrics.breakdown : {};
    if (phaseMetrics && phaseMetrics.remainingSeconds >= 0) {
      measuredRemaining = phaseMetrics.remainingSeconds;
      var progressFactor = completed !== null && total !== null &&
          total > 0
        ? clamp(completed / total / 0.05, 0, 1)
        : 0.2;
      confidence = clamp(phaseMetrics.confidence, 0, 1) *
        progressFactor * 0.78;
    } else if (job.state !== "Held" &&
        completed !== null && total !== null &&
        completed >= 100 && completed < total &&
        elapsed !== null && elapsed >= 60) {
      var commandsPerSecond = completed / elapsed;
      if (isFinite(commandsPerSecond) && commandsPerSecond > 0) {
        measuredRemaining =
          (total - completed) / commandsPerSecond;
        var progress = completed / total;
        confidence = clamp(progress / 0.10, 0, 1) *
          clamp((completed - 100) / 900, 0, 1) * 0.68;
        if (phase === "engaged" || phase === "clearing") {
          confidence = Math.min(0.72, confidence + 0.04);
        } else if (phase === "clear" || phase === "engaging") {
          confidence = Math.max(0, confidence - 0.04);
        }
      }
    }

    var remaining = null;
    var source = "Unavailable";
    if (plannedRemaining !== null &&
        measuredRemaining !== null) {
      remaining =
        (plannedRemaining * (1 - confidence)) +
        (measuredRemaining * confidence);
      source = phaseMetrics ?
        "Phase-aware acknowledgements blended with planned estimate" :
        confidence >= 0.25 ?
          "Measured acknowledgements blended with planned estimate" :
          "Calibrated plan with early command-rate check";
    } else if (measuredRemaining !== null) {
      remaining = measuredRemaining;
      confidence = Math.max(confidence, 0.2);
      source = phaseMetrics ?
        "Phase-aware acknowledgement timing" :
        "Measured acknowledgement throughput";
    } else if (plannedRemaining !== null) {
      remaining = plannedRemaining;
      confidence = job.state === "Held" ? 0.2 : 0.45;
      source = "Calibrated plan minus elapsed";
    }

    return {
      remainingSeconds: remaining,
      elapsedSeconds: elapsed,
      confidence: confidence,
      source: source,
      phase: phase,
      plannedRemainingSeconds: plannedRemaining,
      measuredRemainingSeconds: measuredRemaining,
      phaseRemainingSeconds: phaseMetrics ?
        phaseMetrics.remainingSeconds : null,
      phaseConfidence: phaseMetrics ? phaseMetrics.confidence : 0,
      phaseBreakdown: phaseBreakdown,
      completedCommands: completed,
      totalCommands: total
    };
  }

  global.XYThetaEtaEstimator = {
    estimate: estimate,
    elapsedSeconds: elapsedSeconds,
    _test: {clamp: clamp, finite: finite}
  };
})(window);
