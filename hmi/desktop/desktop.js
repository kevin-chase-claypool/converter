(function () {
  "use strict";

  var app = {
    section: "overview",
    connection: "connecting",
    connectionError: "",
    snapshot: null,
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

  function readySnapshot() {
    return app.snapshot || {status:null, activeJob:null, latestJob:null, sequence:0, timestamp:""};
  }

  function currentJob() {
    var snapshot = readySnapshot();
    return snapshot.activeJob || snapshot.latestJob;
  }

  function modeLabel(mode) {
    if (mode === "XYOnly") return "XY only";
    if (mode === "XThetaYTheta") return "Xθ / Yθ";
    return "Unavailable";
  }

  function dateLabel(value) {
    if (!value) return "Not reported";
    var date = new Date(value);
    return isFinite(date.getTime()) ? date.toLocaleString() : String(value);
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

  function jobState(job) {
    return job && job.state ? escapeHtml(job.state) : "No job loaded";
  }

  function jobSummary() {
    var job = currentJob();
    if (!job) {
      return '<div class="empty-state"><div><b>No job loaded</b><br><span>The Pi sender has not published a job.</span></div></div>';
    }
    return meta([
      ["File", escapeHtml(job.name)],
      ["State", jobState(job)],
      ["Bed motion", modeLabel(job.motionMode)],
      ["Profile", escapeHtml(job.profileId)],
      ["Lines", String(job.lineCount || 0)],
      ["Revision", String(job.revision || 0)]
    ]);
  }

  function jobPreview(job) {
    if (!job || !job.id) return "";
    return '<img class="job-preview" alt="Toolpath preview for ' + escapeHtml(job.name) +
      '" src="/api/sender/jobs/' + encodeURIComponent(job.id) +
      '/preview.svg?revision=' + encodeURIComponent(job.revision || 0) + '">';
  }

  function networkState(network) {
    if (!network) return '<div class="empty-state">Network information is loading.</div>';
    var rows = [
      ["Wi-Fi interface", escapeHtml(network.wifi && network.wifi.interface || "Unavailable")],
      ["Wi-Fi state", escapeHtml(network.wifi && network.wifi.state || "Unknown")],
      ["Wi-Fi IPv4", escapeHtml((network.wifi && network.wifi.ipv4 || []).join(", ") || "No address")],
      ["Ethernet interface", escapeHtml(network.ethernet && network.ethernet.interface || "Unavailable")],
      ["Ethernet state", escapeHtml(network.ethernet && network.ethernet.state || "Unknown")],
      ["Ethernet IPv4", escapeHtml((network.ethernet && network.ethernet.ipv4 || []).join(", ") || "No address")]
    ];
    return meta(rows);
  }

  function renderOverview() {
    var snapshot = readySnapshot();
    var status = snapshot.status || {};
    var job = currentJob();
    return '<div class="dashboard-grid">' +
      card("Connection health",
        meta([
          ["Sender monitor", statusLabel()],
          ["Service mode", escapeHtml(status.serviceMode || "Unknown")],
          ["Controller", escapeHtml(status.controllerState || "Unknown")],
          ["Hardware authority", status.hasHardwareAuthority ? "Enabled" : "Locked"],
          ["Event sequence", String(snapshot.sequence || 0)],
          ["Last update", escapeHtml(dateLabel(snapshot.timestamp))]
        ]), "third") +
      card("Current job",
        jobSummary() + jobPreview(job), "wide") +
      card("Network", networkState(app.network), "wide") +
      card("Safety boundary",
        '<div class="notice">This browser is a read-only monitor. Upload happens in Converter V2. Start, jog, registration, and macro execution remain unavailable until the Pi sender owns verified controller safety authority.</div>',
        "wide") +
    '</div>';
  }

  function renderJobs() {
    var job = currentJob();
    return '<div class="dashboard-grid">' +
      card("Latest sender job", jobSummary() + jobPreview(job), "wide") +
      card("Browser policy",
        '<div class="notice">Job files are shown by identity and toolpath preview only. Raw G-code is not exposed to the browser.</div>',
        "wide") +
    '</div>';
  }

  function renderNetwork() {
    return '<div class="dashboard-grid">' +
      card("Pi network interfaces", networkState(app.network), "wide") +
      card("Connection details",
        meta([
          ["Display brightness", app.brightness === null ? "Unavailable" : String(app.brightness) + " / 31"],
          ["Display timeout", app.timeoutMinutes === null ? "Unavailable" : String(app.timeoutMinutes) + " minutes"],
          ["Settings path", app.settingsError ? escapeHtml(app.settingsError) : "Same-origin via HMI proxy"]
        ]), "wide") +
    '</div>';
  }

  function renderDiagnostics() {
    var snapshot = readySnapshot();
    var status = snapshot.status || {};
    return '<div class="dashboard-grid">' +
      card("Monitor diagnostics",
        meta([
          ["Event stream", escapeHtml(snapshot.streamId || "Not connected")],
          ["Sequence", String(snapshot.sequence || 0)],
          ["Event kind", escapeHtml(snapshot.eventKind || "Unavailable")],
          ["Service mode", escapeHtml(status.serviceMode || "Unknown")],
          ["Hardware authority", status.hasHardwareAuthority ? "true" : "false"],
          ["Connection error", escapeHtml(app.connectionError || "None")]
        ]), "wide") +
      card("Support",
        '<div class="notice">Use Converter V2 Device diagnostics for redacted support bundles and job-store integrity inspection.</div>',
        "wide") +
    '</div>';
  }

  function renderCamera() {
    return '<div class="dashboard-grid">' +
      card("Stationary west-side camera",
        '<div class="placeholder"><div><b>Camera integration pending</b><br><span>The ESP32-P4 proxy will appear here after camera hardware bring-up.</span></div></div>',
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
      fetch("/api/settings/status", {cache:"no-store"}).then(function (response) {
        if (!response.ok) throw new Error("Network information request failed");
        return response.json();
      }),
      fetch("/api/settings/timeout", {cache:"no-store"}).then(function (response) {
        if (!response.ok) throw new Error("Display settings request failed");
        return response.json();
      })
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

  nav.addEventListener("click", function (event) {
    var button = event.target.closest("[data-section]");
    if (!button) return;
    app.section = button.dataset.section;
    render();
  });

  document.getElementById("refresh-button").addEventListener("click", function () {
    loadSettings();
    toast("Refreshing browser console data.");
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
      }
    });
  }

  render();
  loadSettings();
})();
