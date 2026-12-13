(function () {
  "use strict";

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
    timeoutMinutes: null,
    settingsError: ""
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
  var connectionPill = document.getElementById("connection-pill");
  var lastUpdated = document.getElementById("last-updated");
  var toastTimer;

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

  function readySnapshot() {
    return app.snapshot || {status:null, activeJob:null, latestJob:null, sequence:0, timestamp:""};
  }

  function currentJob() {
    var snapshot = readySnapshot();
    return snapshot.activeJob || snapshot.latestJob;
  }

  function jobList() {
    if (app.diagnostics && Array.isArray(app.diagnostics.jobs)) return app.diagnostics.jobs;
    return [];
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

  function jobPreview(job) {
    if (!job || !job.id) return "";
    return '<img class="job-preview" alt="Toolpath preview for ' + escapeHtml(job.name) +
      '" src="/api/sender/jobs/' + encodeURIComponent(job.id) +
      '/preview.svg?revision=' + encodeURIComponent(job.revision || 0) + '">';
  }

  function jobCard(job) {
    if (!job) {
      return '<div class="empty-state"><div><b>No job loaded</b><br><span>The Pi sender has not published a job.</span></div></div>' +
        lockedActions();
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
      jobPreview(job) +
      lockedActions();
  }

  function lockedActions() {
    return '<div class="locked-actions" aria-label="Locked job controls">' +
      '<button type="button" disabled>Start</button>' +
      '<button type="button" disabled>Pause</button>' +
      '<button type="button" disabled>Stop</button>' +
      '<span>Locked: sender hardware authority is false.</span>' +
    '</div>';
  }

  function metric(label, value) {
    return '<div class="live-metric"><small>' + escapeHtml(label) + '</small><b>' + escapeHtml(value) + '</b></div>';
  }

  function liveMetrics() {
    var snapshot = readySnapshot();
    var diagnostics = app.diagnostics || {};
    var status = snapshot.status || {};
    var job = currentJob();
    return '<div class="metric-strip">' +
      metric("Connection", statusLabel()) +
      metric("Controller", status.controllerState || diagnostics.controllerState || "Unknown") +
      metric("Current job", job ? stateLabel(job.state) : "None") +
      metric("Hardware authority", status.hasHardwareAuthority || diagnostics.hasHardwareAuthority ? "Enabled" : "Locked") +
      metric("Sender build", diagnostics.runtime && diagnostics.runtime.buildId || "Unknown") +
    '</div>';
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
      return '<div class="empty-state"><div><b>No persisted job history</b><br><span>Uploads from Converter V2 will appear here.</span></div></div>';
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
    return liveMetrics() + '<div class="dashboard-grid">' +
      card("Current job", jobCard(job), "wide") +
      card("Controller and probe", controllerCard(), "third") +
      card("Sender runtime", runtimeCard(), "third") +
      card("Storage", storageCard(), "third") +
      card("Network", networkState(app.network), "wide") +
      card("Monitoring boundary",
        '<div class="notice">This browser is a live read-only monitor. Upload happens in Converter V2. Start, jog, registration, and macro execution remain locked until the Pi sender owns verified controller safety authority.</div>',
        "wide") +
    '</div>';
  }

  function renderJobs() {
    var job = currentJob();
    return '<div class="dashboard-grid">' +
      card("Current sender job", jobCard(job), "wide") +
      card("Persisted job history", jobsTable(), "wide") +
      card("Browser policy",
        '<div class="notice">Live state and X/Y path previews come from the immutable sender job record. Raw G-code and lease credentials never enter browser JavaScript.</div>',
        "wide") +
    '</div>';
  }

  function renderNetwork() {
    return '<div class="dashboard-grid">' +
      card("Pi network interfaces", networkState(app.network), "wide") +
      card("Pi display settings", meta([
        ["Display brightness", app.brightness === null ? "Unavailable" : String(app.brightness) + " / 31"],
        ["Display timeout", app.timeoutMinutes === null ? "Unavailable" : String(app.timeoutMinutes) + " minutes"],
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
      card("Read-only integrity inspection", integrityTable(), "wide") +
      card("Support workflow",
        '<div class="notice">Converter V2 remains the only support-bundle and job-store repair surface. This browser can display integrity status but cannot quarantine, delete, or alter a job.</div>',
        "wide") +
    '</div>';
  }

  function renderCamera() {
    return '<div class="dashboard-grid">' +
      card("Stationary west-side camera",
        '<div class="placeholder"><div><b>Camera integration pending</b><br><span>The ESP32-P4 proxy will appear here after camera hardware bring-up.</span></div></div>',
        "wide") +
      card("Planned live-view path",
        '<div class="notice">ESP32-P4 MJPEG → Pi loopback camera proxy → this browser console through Tailscale Serve. Camera failure cannot affect the sender or motion services.</div>',
        "wide") +
    '</div>';
  }

  function renderNav() {
    nav.innerHTML = Object.keys(sections).map(function (key) {
      var section = sections[key];
      return '<button type="button" class="nav-button' + (app.section === key ? ' active' : '') +
        '" data-section="' + key + '"><span aria-hidden="true">' + section.icon +
        '</span><span>' + section.label + '</span></button>';
    }).join("");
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
    connectionPill.textContent = statusLabel();
    connectionPill.className = "status-pill " + statusClass();
    content.innerHTML = renderers[app.section]();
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
  });

  document.getElementById("refresh-button").addEventListener("click", function () {
    loadSettings();
    loadSenderDiagnostics();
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
        app.snapshot = snapshot;
        app.connection = "connected";
        app.connectionError = "";
        render();
        loadSenderDiagnostics();
      }
    });
  }

  render();
  loadSettings();
  loadSenderDiagnostics();
})();
