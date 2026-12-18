(function () {
  "use strict";

  const CHANNELS = ["Y", "C", "M", "K"];
  const QUEUE_RETENTION_LIMIT = 10;
  const CHANNEL_META = {
    Y: { label: "Yellow", file: "yellow" },
    C: { label: "Cyan", file: "cyan" },
    M: { label: "Magenta", file: "magenta" },
    K: { label: "Black", file: "black" }
  };
  const VARIANTS = {
    A: "Coverflow Carousel",
    B: "Filmstrip + Command Dock",
    C: "Rolodex Folder Stack"
  };
  const NAV_ITEMS = [
    {
      target: "explorer",
      icon: "▣",
      title: "Packages / Run",
      description: "Newest 10 G-code files and packages, plus active prints",
      primary: true
    },
    {
      target: "jog",
      icon: "✥",
      title: "Jog",
      description: "Pen X/Y and rotary A positioning"
    },
    {
      target: "tools",
      icon: "⚙",
      title: "Tools",
      description: "Registration, camera, pen, homing, macros, and coordinates"
    },
    {
      target: "inspect",
      icon: "◎",
      title: "Inspect",
      description: "Post-print scans, Windows sync, results, and calibration profiles"
    },
    {
      target: "system",
      icon: "☰",
      title: "System",
      description: "Controller health, Pi network/display settings, and diagnostics"
    }
  ];

  const params = new URLSearchParams(window.location.search);
  let variant = String(params.get("variant") || "A").toUpperCase();
  if (!VARIANTS[variant]) variant = "A";
  let scenarioKey = params.get("scenario") || "compare";
  if (!window.HMI_MOCKUP_SCENARIOS[scenarioKey]) scenarioKey = "compare";

  let state;
  let toastTimer;
  let lastRenderedScreen = null;

  function clone(value) {
    return JSON.parse(JSON.stringify(value));
  }

  function initialState() {
    const source = clone(window.HMI_MOCKUP_SCENARIOS[scenarioKey]);
    const fresh = {
      screen: "home",
      stack: [],
      filter: "all",
      itemId: null,
      channel: null,
      loadedItemId: null,
      loadedChannel: null,
      toast: "",
      runtimes: {},
      brightness: 23,
      splashMinutes: 5,
      screenOffMinutes: 30,
      jogSystem: "pen",
      jogStep: 1,
      feedOverride: 100,
      dialog: null,
      queueNotice: "",
      inspectionReady: false,
      controller: {
        state: "Idle",
        homed: true,
        frameReady: true,
        penClear: true,
        linkFresh: true,
        statusAgeSeconds: 0.4,
        firmware: "grblHAL 1.1f.20260908",
        board: "RP23U5XBB V1.01",
        feedRate: 0,
        bufferAvailable: 112,
        rxQueue: 0,
        alarm: null
      },
      cameraMode: "preview",
      regIndex: 2,
      scanProgress: 0,
      positions: { X: 112.4, Y: 88.1, A: 43.2 },
      wifi: {
        connected: true,
        ssid: "rpi4-hmi",
        address: "192.168.7.188/22",
        signalPercent: 82
      },
      ethernet: {
        name: "converter-machine-eth0",
        carrier: false,
        configuredAddress: "10.10.10.10/24",
        activeAddress: ""
      },
      networks: [
        {
          ssid: "rpi4-hmi",
          secured: true,
          saved: true,
          signal: 82,
          address: "192.168.7.188/22",
          outcome: "connected"
        },
        {
          ssid: "PlotterStudio",
          secured: true,
          saved: true,
          signal: 67,
          address: "192.168.7.144/22",
          outcome: "success"
        },
        {
          ssid: "LabFallback",
          secured: true,
          saved: true,
          signal: 54,
          outcome: "failure"
        },
        {
          ssid: "ShopMesh",
          secured: true,
          saved: false,
          signal: 43,
          address: "192.168.7.170/22",
          outcome: "success"
        },
        {
          ssid: "PitStop-Guest",
          secured: false,
          saved: false,
          signal: 35,
          address: "192.168.7.188/22",
          outcome: "success"
        }
      ],
      networkUi: {
        scanning: false,
        selectedSsid: null,
        password: "",
        showPassword: false,
        keyboardLayer: "abc",
        keyboardShift: false,
        keyboardCaps: false,
        phase: "idle",
        message: "",
        previousWifi: null
      },
      packages: (source.packages || []).map(syncPackage),
      singles: source.singles || []
    };
    const removed = pruneQueueItems(fresh);
    fresh.queueNotice = removed.length
      ? "Removed " + removed.length + " older " +
        (removed.length === 1 ? "upload" : "uploads") + ": " +
        removed.map(function (item) { return item.name; }).join(", ") + "."
      : "";
    fresh.inspectionReady = fresh.packages.some(function (pkg) {
      return pkg.state === "Completed";
    }) || fresh.singles.some(function (item) {
      return item.state === "Completed";
    });
    return fresh;
  }

  function esc(value) {
    return String(value == null ? "" : value).replace(/[&<>"']/g, function (char) {
      return {
        "&": "&amp;",
        "<": "&lt;",
        ">": "&gt;",
        '"': "&quot;",
        "'": "&#39;"
      }[char];
    });
  }

  function stateClass(value) {
    return String(value || "").toLowerCase().replace(/[^a-z0-9]+/g, "-");
  }

  function syncPackage(pkg) {
    const states = CHANNELS.map(function (ch) {
      return pkg.channels[ch].state;
    });
    const current = CHANNELS.find(function (ch) {
      return pkg.channels[ch].state !== "Completed";
    }) || null;
    const blocked = states.some(function (value) {
      return value === "Stopped" || value === "Faulted" || value === "Blocked";
    });
    const active = states.some(function (value) {
      return value === "Running" || value === "Held";
    });
    const progressed = states.some(function (value) {
      return value === "Completed" || value === "Running" || value === "Held" ||
        value === "Ready" || value === "Validated";
    });
    pkg.currentChannel = current;
    pkg.state = !current
      ? "Completed"
      : blocked
        ? "Blocked"
        : active || progressed
          ? "InProgress"
          : "Queued";
    return pkg;
  }

  function completedChannels(pkg) {
    return CHANNELS.filter(function (ch) {
      return pkg.channels[ch].state === "Completed";
    }).length;
  }

  function compareNewest(first, second) {
    return String(second.uploadedAt).localeCompare(String(first.uploadedAt));
  }

  function newestFirst(items) {
    return items.slice().sort(compareNewest);
  }

  function pruneQueueItems(targetState) {
    const retained = newestFirst(targetState.packages.concat(targetState.singles));
    const keepIds = new Set(retained.slice(0, QUEUE_RETENTION_LIMIT).map(function (item) {
      return item.id;
    }));
    const removed = retained.slice(QUEUE_RETENTION_LIMIT);
    targetState.packages = targetState.packages.filter(function (item) {
      return keepIds.has(item.id);
    });
    targetState.singles = targetState.singles.filter(function (item) {
      return keepIds.has(item.id);
    });
    if (targetState.runtimes && removed.length) {
      const removedIds = new Set(removed.map(function (item) { return item.id; }));
      Object.keys(targetState.runtimes).forEach(function (key) {
        if (removedIds.has(targetState.runtimes[key].itemId)) {
          delete targetState.runtimes[key];
        }
      });
      if (targetState.loadedItemId && removedIds.has(targetState.loadedItemId)) {
        targetState.loadedItemId = null;
        targetState.loadedChannel = null;
      }
    }
    return removed;
  }

  function allItems() {
    return newestFirst(state.packages.concat(state.singles));
  }

  function findItem(id) {
    return state.packages.find(function (item) { return item.id === id; }) ||
      state.singles.find(function (item) { return item.id === id; }) ||
      null;
  }

  function queueHead() {
    return state.packages
      .filter(function (pkg) { return pkg.state !== "Completed"; })
      .sort(function (first, second) {
        return String(first.uploadedAt).localeCompare(String(second.uploadedAt));
      })[0] || null;
  }

  function activeRuntimes() {
    return Object.values(state.runtimes).filter(function (runtime) {
      return runtime.status === "Running" || runtime.status === "Held";
    });
  }

  function refreshControllerStatus() {
    const runtimes = activeRuntimes();
    const running = runtimes.some(function (runtime) {
      return runtime.status === "Running";
    });
    const held = runtimes.some(function (runtime) {
      return runtime.status === "Held";
    });
    state.controller.linkFresh = true;
    state.controller.statusAgeSeconds = 0.4;
    if (running) {
      state.controller.state = "Run";
      state.controller.feedRate = Math.round(700 * state.feedOverride / 100);
      state.controller.penClear = false;
    } else if (held) {
      state.controller.state = "Hold";
      state.controller.feedRate = 0;
      state.controller.penClear = false;
    } else {
      state.controller.state = "Idle";
      state.controller.feedRate = 0;
      state.controller.penClear = true;
    }
  }

  function jogBlockReason() {
    refreshControllerStatus();
    if (!state.controller.linkFresh) {
      return "Controller status is stale. Reconnect before jogging.";
    }
    if (state.controller.alarm) {
      return "Controller alarm active: " + state.controller.alarm + ".";
    }
    if (state.controller.state !== "Idle") {
      return "Controller is " + state.controller.state + "; jog is available only while Idle.";
    }
    const active = allItems().find(isActivePrint);
    if (active) {
      return "Active print \u201c" + active.name +
        "\u201d is unfinished. Finish or stop it before jogging.";
    }
    if (!state.controller.homed || !state.controller.frameReady) {
      return "X/Y home and G54 registration must be verified before jogging.";
    }
    if (state.scanProgress > 0) {
      return "Inspection is active or queued; finish or reset the scan before jogging.";
    }
    return "";
  }

  function canFinishActiveProgram() {
    return activeRuntimes().some(function (runtime) {
      return runtime.status === "Running";
    });
  }

  function homeHeadItem() {
    const active = allItems().find(isActivePrint);
    if (active) return { item: active, active: true };
    const nextPackage = queueHead();
    if (nextPackage) return { item: nextPackage, active: false };
    const readySingle = allItems().find(function (item) {
      return item.kind === "single" &&
        (item.state === "Ready" || item.state === "Uploaded" || item.state === "Validated");
    });
    return readySingle ? { item: readySingle, active: false } : null;
  }

  function loadedItem() {
    return state.loadedItemId ? findItem(state.loadedItemId) : null;
  }

  function channelForLoadedPackage(item) {
    if (!item || item.kind !== "package") return null;
    if (state.loadedChannel && CHANNELS.includes(state.loadedChannel)) {
      return state.loadedChannel;
    }
    syncPackage(item);
    return item.currentChannel || null;
  }

  function loadedProgramInfo() {
    const item = loadedItem();
    if (!item) {
      return {
        item: null,
        channel: null,
        itemState: null,
        title: "---",
        detail: "No G-code loaded",
        isPackage: false
      };
    }
    if (item.kind === "package") {
      const channel = channelForLoadedPackage(item);
      if (!channel) {
        return {
          item: item,
          channel: null,
          itemState: item.state,
          title: item.name + " · ---",
          detail: "Package complete · no G-code loaded",
          isPackage: true
        };
      }
      const copy = selectedProgramCopy(item, channel);
      return {
        item: item,
        channel: channel,
        itemState: item.channels[channel].state,
        title: item.name,
        detail: CHANNEL_META[channel].label + " G-code · " + copy.filename,
        isPackage: true
      };
    }
    return {
      item: item,
      channel: null,
      itemState: item.state,
      title: item.name,
      detail: "Single G-code · " + (item.motionMode || "Program"),
      isPackage: false
    };
  }

  function loadProgram(item, channel) {
    if (!item) return;
    state.loadedItemId = item.id;
    if (item.kind === "package") {
      syncPackage(item);
      state.loadedChannel = channel || item.currentChannel || "Y";
    } else {
      state.loadedChannel = null;
    }
  }

  function loadedStartReason() {
    const info = loadedProgramInfo();
    if (info.isPackage && !info.channel) {
      return info.itemState === "Completed"
        ? "Package is already complete."
        : "No package G-code is loaded.";
    }
    return info.item ? startBlockReason(info.item, info.channel) : "Load a G-code or package first.";
  }

  function canStartLoaded() {
    const info = loadedProgramInfo();
    return Boolean(info.item && !loadedStartReason() &&
      ["Uploaded", "Validated", "Ready"].includes(info.itemState));
  }

  function timeLabel(iso) {
    return String(iso).slice(11, 16);
  }

  function dateLabel(iso) {
    const months = [
      "Jan", "Feb", "Mar", "Apr", "May", "Jun",
      "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"
    ];
    const month = Number(String(iso).slice(5, 7));
    const day = Number(String(iso).slice(8, 10));
    const year = String(iso).slice(0, 4);
    return months[Math.max(0, month - 1)] + " " + day + ", " + year;
  }

  function uploadDateTimeLabel(iso) {
    return dateLabel(iso) + " · " + timeLabel(iso);
  }

  function itemCountLabel(count) {
    return count + (count === 1 ? " item" : " items");
  }

  function explorerBadgeLabel(count) {
    return state.filter === "all"
      ? count + " of " + QUEUE_RETENTION_LIMIT + " retained"
      : itemCountLabel(count);
  }

  function dateGroupLabel(iso) {
    const value = String(iso).slice(0, 10);
    if (value === "2026-12-17") return "Today · Dec 17";
    if (value === "2026-12-16") return "Yesterday · Dec 16";
    return dateLabel(iso);
  }

  function setUrl() {
    const url = new URL(window.location.href);
    url.searchParams.set("variant", variant);
    url.searchParams.set("scenario", scenarioKey);
    window.history.replaceState(null, "", url);
  }

  function setVariant(next) {
    const keys = Object.keys(VARIANTS);
    let index = keys.indexOf(next);
    if (index < 0) index = 0;
    variant = keys[index];
    setUrl();
    updateSwitcher();
    render();
  }

  function cycleVariant(delta) {
    const keys = Object.keys(VARIANTS);
    const next = (keys.indexOf(variant) + delta + keys.length) % keys.length;
    setVariant(keys[next]);
  }

  function updateSwitcher() {
    document.getElementById("variant-label").textContent =
      variant + " — " + VARIANTS[variant];
    document.getElementById("app").className = "hmi-shell variant-" + variant;
    document.getElementById("scenario-select").value = scenarioKey;
  }

  function toast(message) {
    state.toast = message;
    render();
    window.clearTimeout(toastTimer);
    toastTimer = window.setTimeout(function () {
      state.toast = "";
      render();
    }, 2200);
  }

  function push(screen, options) {
    state.stack.push({
      screen: state.screen,
      itemId: state.itemId,
      channel: state.channel
    });
    state.screen = screen;
    if (options) {
      if (Object.prototype.hasOwnProperty.call(options, "itemId")) {
        state.itemId = options.itemId;
      }
      if (Object.prototype.hasOwnProperty.call(options, "channel")) {
        state.channel = options.channel;
      }
    }
    render();
  }

  function goHome() {
    state.screen = "home";
    state.itemId = null;
    state.channel = null;
    state.stack = [];
    render();
  }

  function back() {
    const previous = state.stack.pop();
    if (!previous) {
      goHome();
      return;
    }
    state.screen = previous.screen;
    state.itemId = previous.itemId;
    state.channel = previous.channel;
    render();
  }

  function openItem(item) {
    if (!item) return;
    if (item.kind === "package") {
      syncPackage(item);
      const channel = item.currentChannel || "Y";
      if (!activeRuntimes().length) loadProgram(item, channel);
      push("package", {
        itemId: item.id,
        channel: channel
      });
    } else {
      if (!activeRuntimes().length) loadProgram(item, null);
      push("single", { itemId: item.id, channel: null });
    }
  }

  function startBlockReason(item, channel) {
    if (!item) return "Nothing selected.";
    if (item.kind === "single") {
      if (item.state === "Completed") return "Program is already complete.";
      if (item.state === "Stopped" || item.state === "Blocked") {
        return "Program is stopped or blocked.";
      }
      const head = queueHead();
      if (head) return head.name + " must finish before this single file can start.";
      return "";
    }
    syncPackage(item);
    if (item.state === "Completed") return "Package is already complete.";
    const channelState = item.channels[channel].state;
    if (channelState === "Completed") return channel + " is already complete.";
    if (item.currentChannel !== channel) {
      return item.currentChannel + " must finish before " + channel + " can start.";
    }
    const head = queueHead();
    if (head && head.id !== item.id) {
      return head.name + " must finish first.";
    }
    if (channelState === "Stopped" || channelState === "Blocked" ||
        channelState === "Faulted") {
      return channel + " is blocked and needs recovery or requeue.";
    }
    return "";
  }

  function runtimeKey(kind, itemId, channel) {
    return kind === "package"
      ? "package:" + itemId + ":" + channel
      : "single:" + itemId;
  }

  function totalBlocksFor(item, channel) {
    if (item.kind === "single") {
      return Math.max(100, Number(item.lines) || 10000);
    }
    const copy = selectedProgramCopy(item, channel);
    return Math.max(100, Number(String(copy.lines).replace(/,/g, "")) || 10000);
  }

  function ensureRuntime(item, channel) {
    const key = runtimeKey(item.kind, item.id, channel);
    if (!state.runtimes[key]) {
      const packageIndex = item.kind === "package"
        ? CHANNELS.indexOf(channel)
        : 0;
      state.runtimes[key] = {
        key: key,
        kind: item.kind,
        itemId: item.id,
        channel: item.kind === "package" ? channel : null,
        status: "Running",
        totalBlocks: totalBlocksFor(item, channel),
        executedBlocks: 0,
        activeMs: 0,
        lastTick: Date.now(),
        nextSampleAt: 0,
        nominalRate: item.kind === "package" ? 142 + (packageIndex * 7) : 155,
        samples: [],
        heldSnapshot: null
      };
    }
    return state.runtimes[key];
  }

  function runtimeForPackage(pkg, channel) {
    return state.runtimes[runtimeKey("package", pkg.id, channel)] || null;
  }

  function runtimeForSingle(item) {
    return state.runtimes[runtimeKey("single", item.id, null)] || null;
  }

  function currentRuntime() {
    if (state.screen === "single" && state.itemId) {
      const item = findItem(state.itemId);
      return item ? runtimeForSingle(item) : null;
    }
    if (state.screen === "package" && state.itemId && state.channel) {
      const pkg = findItem(state.itemId);
      return pkg ? runtimeForPackage(pkg, state.channel) : null;
    }
    return null;
  }

  function clamp(value, minimum, maximum) {
    return Math.max(minimum, Math.min(maximum, value));
  }

  function movingAverage(runtime) {
    const samples = runtime.samples;
    if (samples.length < 3) {
      return {
        ready: false,
        rate: runtime.nominalRate,
        sampleSeconds: 0,
        sampleCount: samples.length
      };
    }
    const newest = samples[samples.length - 1];
    const window = samples.filter(function (sample) {
      return sample.t >= newest.t - 30;
    });
    if (window.length < 2) {
      return {
        ready: false,
        rate: runtime.nominalRate,
        sampleSeconds: 0,
        sampleCount: window.length
      };
    }
    const meanT = window.reduce(function (sum, sample) {
      return sum + sample.t;
    }, 0) / window.length;
    const meanB = window.reduce(function (sum, sample) {
      return sum + sample.blocks;
    }, 0) / window.length;
    let numerator = 0;
    let denominator = 0;
    window.forEach(function (sample) {
      numerator += (sample.t - meanT) * (sample.blocks - meanB);
      denominator += (sample.t - meanT) * (sample.t - meanT);
    });
    const slope = denominator > 1e-9 ? numerator / denominator : 0;
    return {
      ready: true,
      rate: clamp(
        slope > 0 ? slope : runtime.nominalRate,
        runtime.nominalRate * 0.35,
        runtime.nominalRate * 2.4),
      sampleSeconds: newest.t - window[0].t,
      sampleCount: window.length
    };
  }

  function etaSnapshot(runtime, now) {
    if (!runtime) return null;
    if (runtime.status === "Held" && runtime.heldSnapshot) {
      return runtime.heldSnapshot;
    }
    if (runtime.status !== "Running") return null;

    const activeSeconds = runtime.activeMs / 1000;
    const remainingBlocks = Math.max(
      0,
      runtime.totalBlocks - runtime.executedBlocks);
    const progress = clamp(
      runtime.executedBlocks / runtime.totalBlocks,
      0,
      1);
    const nominalDuration = runtime.totalBlocks / runtime.nominalRate;
    const average = movingAverage(runtime);
    const remainingSeconds = average.ready
      ? remainingBlocks / Math.max(average.rate, 0.01)
      : Math.max(0, nominalDuration - activeSeconds);
    const confidence = average.ready
      ? clamp(
        ((average.sampleSeconds / 30) * 0.55) +
        ((Math.min(average.sampleCount, 20) / 20) * 0.45),
        0.1,
        1)
      : clamp(activeSeconds / 1.5, 0, 0.2);
    return {
      remainingSeconds: remainingSeconds,
      finishAt: now + (remainingSeconds * 1000),
      rateBlocksPerSecond: average.rate,
      percentPerMinute: (average.rate / runtime.totalBlocks) * 60 * 100,
      activeSeconds: activeSeconds,
      executedBlocks: runtime.executedBlocks,
      totalBlocks: runtime.totalBlocks,
      progress: progress,
      confidence: confidence,
      smoothing: average.ready
        ? "30s MOVING AVERAGE"
        : "RATE WARM-UP",
      movingWindowSeconds: average.sampleSeconds,
      movingSampleCount: average.sampleCount
    };
  }

  function formatDuration(seconds) {
    const total = Math.max(0, Math.round(seconds));
    const hours = Math.floor(total / 3600);
    const minutes = Math.floor((total % 3600) / 60);
    const remainder = total % 60;
    if (hours > 0) return hours + "h " + String(minutes).padStart(2, "0") + "m";
    if (minutes > 0) return minutes + "m " + String(remainder).padStart(2, "0") + "s";
    return remainder + "s";
  }

  function formatClock(milliseconds) {
    const date = new Date(milliseconds);
    return String(date.getHours()).padStart(2, "0") + ":" +
      String(date.getMinutes()).padStart(2, "0") + ":" +
      String(date.getSeconds()).padStart(2, "0");
  }

  function etaDetailNote(snapshot) {
    const windowDetail = snapshot.smoothing === "30s MOVING AVERAGE"
      ? " (" + snapshot.movingWindowSeconds.toFixed(1) + "s window · " +
        snapshot.movingSampleCount + " samples)"
      : "";
    return "Current G-code only · " + snapshot.smoothing + windowDetail +
      " · confidence " + Math.round(snapshot.confidence * 100) + "%";
  }

  function etaPanelHtml(runtime) {
    const snapshot = etaSnapshot(runtime, Date.now());
    const progress = snapshot ? snapshot.progress * 100 : 0;
    let note = "Starts calculating after Start; resets for each individual G-code.";
    if (runtime && snapshot) {
      note = etaDetailNote(snapshot);
    } else if (runtime && (runtime.status === "Stopped" || runtime.status === "Completed")) {
      note = "ETA is frozen off after " + runtime.status.toLowerCase() +
        "; it restarts with the next individual G-code.";
    }
    return '<section class="eta-panel' + (snapshot ? " active" : " dormant") + '">' +
      '<div class="eta-grid">' +
        '<div class="eta-percent"><small>PERCENT COMPLETE</small>' +
          '<strong data-live="percent">' +
          (snapshot ? (snapshot.progress * 100).toFixed(1) + "%" : "—") +
          "</strong></div>" +
        '<div class="eta-main"><small>TIME REMAINING</small><strong data-live="eta">' +
          (snapshot ? formatDuration(snapshot.remainingSeconds) : "—") + "</strong></div>" +
        '<div><small>PROJECTED FINISH</small><strong data-live="finish">' +
          (snapshot ? formatClock(snapshot.finishAt) : "—") + "</strong></div>" +
        '<div><small>MOVING RATE</small><strong data-live="rate">' +
          (snapshot ? snapshot.percentPerMinute.toFixed(1) + "%/min" : "—") +
          "</strong></div>" +
      "</div>" +
      '<div class="eta-progress"><div><span data-live="blocks">' +
        (snapshot ? Math.floor(snapshot.executedBlocks).toLocaleString() + " / " +
          snapshot.totalBlocks.toLocaleString() + " blocks" : "0 blocks") +
        "</span><span>BLOCKS COMPLETE</span></div>" +
        '<div class="eta-bar"><i data-live="eta-bar" style="width:' + progress + '%"></i></div></div>' +
      '<p data-live="eta-note">' + esc(note) + "</p></section>";
  }

  function updateLiveDisplays() {
    updateExplorerLive();
    const runtime = currentRuntime();
    if (!runtime) return;
    const snapshot = etaSnapshot(runtime, Date.now());
    if (!snapshot) return;
    const values = {
      eta: formatDuration(snapshot.remainingSeconds),
      finish: formatClock(snapshot.finishAt),
      rate: snapshot.percentPerMinute.toFixed(1) + "%/min",
      blocks: Math.floor(snapshot.executedBlocks).toLocaleString() + " / " +
        snapshot.totalBlocks.toLocaleString() + " blocks",
      percent: (snapshot.progress * 100).toFixed(1) + "%",
      "eta-note": etaDetailNote(snapshot)
    };
    Object.keys(values).forEach(function (name) {
      const target = document.querySelector('[data-live="' + name + '"]');
      if (target) target.textContent = values[name];
    });
    const bar = document.querySelector('[data-live="eta-bar"]');
    if (bar) bar.style.width = (snapshot.progress * 100) + "%";
    const panel = document.querySelector(".eta-panel");
    if (panel) panel.classList.add("active");
  }

  function advanceRuntime(runtime, now) {
    if (runtime.status !== "Running") return false;
    const deltaSeconds = clamp((now - runtime.lastTick) / 1000, 0, 1.5);
    runtime.lastTick = now;
    runtime.activeMs += deltaSeconds * 1000;
    const activeSeconds = runtime.activeMs / 1000;
    const modulation =
      1 +
      (0.34 * Math.sin(activeSeconds / 8.5)) +
      (0.11 * Math.sin((activeSeconds / 2.9) + 1.2));
    runtime.executedBlocks = Math.min(
      runtime.totalBlocks,
      runtime.executedBlocks +
        (runtime.nominalRate * modulation * deltaSeconds));
    if (activeSeconds >= runtime.nextSampleAt) {
      runtime.samples.push({
        t: activeSeconds,
        blocks: runtime.executedBlocks
      });
      runtime.nextSampleAt = activeSeconds + 0.5;
      while (runtime.samples.length > 0 &&
             runtime.samples[0].t < activeSeconds - 30) {
        runtime.samples.shift();
      }
    }
    return runtime.executedBlocks >= runtime.totalBlocks;
  }

  function selectChannel(channel) {
    if (!CHANNELS.includes(channel)) return;
    state.channel = channel;
    const pkg = findItem(state.itemId);
    const packageIsRunning = pkg && pkg.kind === "package" &&
      CHANNELS.some(function (entry) {
        const value = pkg.channels[entry].state;
        return value === "Running" || value === "Held";
      });
    if (pkg && pkg.kind === "package" && !packageIsRunning &&
        !activeRuntimes().length) {
      loadProgram(pkg, channel);
    }
    render();
  }

  function startSelected() {
    const info = loadedProgramInfo();
    const item = info.item;
    const channel = info.channel;
    if (!item) return;
    const reason = startBlockReason(item, channel);
    if (reason) {
      toast(reason);
      return;
    }
    state.feedOverride = 100;
    state.dialog = null;
    if (item.kind === "single") {
      const runtime = ensureRuntime(item, null);
      runtime.status = "Running";
      runtime.lastTick = Date.now();
      item.state = "Running";
      toast(item.name + " started.");
    } else {
      const runtime = ensureRuntime(item, channel);
      runtime.status = "Running";
      runtime.lastTick = Date.now();
      item.channels[channel].state = "Running";
      item.printMode = "Started from package screen";
      syncPackage(item);
      toast(channel + " started.");
    }
    refreshControllerStatus();
    render();
  }

  function pauseSelected() {
    const info = loadedProgramInfo();
    const item = info.item;
    const channel = info.channel;
    if (!item) return;
    if (item.kind === "single") {
      if (item.state !== "Running" && item.state !== "Held") return;
      const runtime = ensureRuntime(item, null);
      if (runtime.status === "Running") {
        runtime.heldSnapshot = etaSnapshot(runtime, Date.now());
        runtime.status = "Held";
      } else {
        runtime.status = "Running";
        runtime.heldSnapshot = null;
        runtime.lastTick = Date.now();
      }
      item.state = item.state === "Running" ? "Held" : "Running";
    } else {
      const value = item.channels[channel].state;
      if (value !== "Running" && value !== "Held") return;
      const runtime = ensureRuntime(item, channel);
      if (runtime.status === "Running") {
        runtime.heldSnapshot = etaSnapshot(runtime, Date.now());
        runtime.status = "Held";
      } else {
        runtime.status = "Running";
        runtime.heldSnapshot = null;
        runtime.lastTick = Date.now();
      }
      item.channels[channel].state = value === "Running" ? "Held" : "Running";
      syncPackage(item);
    }
    refreshControllerStatus();
    toast(item.kind === "single"
      ? (item.state === "Held" ? "Feed hold active." : "Print resumed.")
      : (item.channels[channel].state === "Held"
        ? channel + " feed hold active."
        : channel + " resumed."));
    render();
  }

  function stopSelected() {
    const info = loadedProgramInfo();
    const item = info.item;
    const channel = info.channel;
    if (!item) return;
    state.feedOverride = 100;
    state.dialog = null;
    if (item.kind === "single") {
      if (item.state !== "Running" && item.state !== "Held") return;
      const runtime = ensureRuntime(item, null);
      runtime.status = "Stopped";
      runtime.heldSnapshot = null;
      item.state = "Stopped";
    } else {
      const value = item.channels[channel].state;
      if (value !== "Running" && value !== "Held") return;
      const runtime = ensureRuntime(item, channel);
      runtime.status = "Stopped";
      runtime.heldSnapshot = null;
      item.channels[channel].state = "Stopped";
      syncPackage(item);
    }
    refreshControllerStatus();
    toast("Stop & reset complete. Controller Idle.");
    render();
  }

  function completeRuntime(runtime, announce) {
    if (!runtime) return;
    runtime.executedBlocks = runtime.totalBlocks;
    runtime.status = "Completed";
    runtime.heldSnapshot = null;
    if (!activeRuntimes().length) state.feedOverride = 100;
    if (runtime.kind === "single") {
      const item = findItem(runtime.itemId);
      if (item) {
        item.state = "Completed";
        state.inspectionReady = true;
        state.scanProgress = 0;
      }
      refreshControllerStatus();
      if (announce) toast("Single program completed.");
      return;
    }
    const pkg = findItem(runtime.itemId);
    if (!pkg || pkg.kind !== "package") return;
    pkg.channels[runtime.channel].state = "Completed";
    pkg.channels[runtime.channel].progress = 100;
    syncPackage(pkg);
    if (state.loadedItemId === pkg.id &&
        state.loadedChannel === runtime.channel) {
      state.loadedChannel = pkg.currentChannel || null;
    }
    if (pkg.state === "Completed") {
      state.inspectionReady = true;
      state.scanProgress = 0;
    }
    refreshControllerStatus();
    if (announce) {
      if (state.screen === "package" && state.itemId === pkg.id) {
        state.channel = pkg.currentChannel || runtime.channel;
      }
      toast(runtime.channel + " completed" +
        (pkg.currentChannel ? " — " + pkg.currentChannel + " selected." : "."));
    }
  }

  function finishActiveProgram() {
    const runtime = activeRuntimes().find(function (entry) {
      return entry.status === "Running";
    });
    if (!runtime) {
      toast("No running program to finish.");
      return;
    }
    completeRuntime(runtime, true);
    render();
  }

  function badge(value, cls) {
    return '<span class="badge ' + (cls || "") + '">' + esc(value) + "</span>";
  }

  function packageStateClass(value) {
    return value === "Completed"
      ? "good"
      : value === "Blocked"
        ? "danger"
        : value === "InProgress"
          ? "blue"
          : "warn";
  }

  function channelClass(name, channelState, selected) {
    return "channel-tile ch-" + name +
      " state-" + stateClass(channelState) +
      (selected ? " selected" : "");
  }

  function screenTitle() {
    if (state.screen === "home") return "Home";
    if (state.screen === "explorer") return "Packages / Run";
    if (state.screen === "package") {
      const pkg = findItem(state.itemId);
      return pkg && isActivePrint(pkg) ? "Active package" : "Package";
    }
    if (state.screen === "single") return "Single program";
    return {
      jog: "Jog",
      tools: "Tools",
      register: "Optical registration",
      fiducials: "Fiducial diagnostics",
      camera: "Camera",
      pen: "Pen tools",
      frames: "Coordinates",
      inspect: "Inspect",
      scan: "Scan progress",
      sync: "Windows sync",
      results: "Results",
      profiles: "Calibration profiles",
      system: "System",
      diagnostics: "Controller diagnostics",
      network: "Wi-Fi & Networks"
    }[state.screen] || "HMI";
  }

  function topBar() {
    const isHome = state.screen === "home";
    return '<header class="top-bar">' +
      (isHome
        ? '<div class="mark" aria-hidden="true">XYθ</div>'
        : '<button type="button" class="back-button" data-action="back" aria-label="Back">‹</button>') +
      '<div class="heading"><span class="eyebrow">THETA TURNSTONE</span><h1>' +
        esc(screenTitle()) + "</h1></div>" +
      '<span class="mock-badge">MOCK</span>' +
      "</header>";
  }

  function persistentStatusDock() {
    const info = loadedProgramInfo();
    const controller = state.controller;
    const online = controller.linkFresh;
    const stateText = !online ? "Stale" : controller.alarm ? "Alarm" : controller.state;
    const penText = !online ? "Unknown" :
      controller.alarm ? "Fault" :
        controller.penClear ? "Clear" : "Cycling";
    const frameText = controller.homed && controller.frameReady
      ? "Homed · G54"
      : controller.homed ? "Homed · G54 unverified" : "Unverified";
    const canStart = canStartLoaded();
    const reason = loadedStartReason();
    const activeState = info.itemState === "Running" || info.itemState === "Held";
    const held = info.itemState === "Held";
    const channelBadge = info.isPackage && info.channel
      ? '<span class="dock-channel ch-' + info.channel + '">' + info.channel + "</span>"
      : "";
    const stateSuffix = info.item ? " · " + info.itemState : "";
    return '<section class="persistent-status-dock" aria-label="Persistent machine status and controls">' +
      '<div class="dock-top">' +
        '<div class="dock-loaded' + (info.item ? "" : " empty") + '">' +
          '<span class="eyebrow">LOADED G-CODE</span>' +
          '<div class="dock-loaded-title"><strong>' + esc(info.title) + "</strong>" +
            channelBadge + "</div>" +
          '<small>' + esc(info.detail + stateSuffix) + "</small>" +
        "</div>" +
        '<button type="button" class="dock-health state-' + stateClass(stateText) +
          '" data-action="nav" data-target="diagnostics" aria-label="Open controller and sender diagnostics">' +
          '<span class="dock-health-state"><i class="dock-led"></i>Controller ' +
            esc(stateText) + "</span>" +
          "<span>Pen " + esc(penText) + "</span><span>" + esc(frameText) +
          '</span><span class="chevron">›</span></button>' +
      "</div>" +
      '<div class="dock-metrics" aria-label="Machine position and feed">' +
        '<div><small>X</small><strong>' + state.positions.X.toFixed(1) +
          " mm</strong></div>" +
        '<div><small>Y</small><strong>' + state.positions.Y.toFixed(1) +
          " mm</strong></div>" +
        '<div><small>A</small><strong>' + state.positions.A.toFixed(1) +
          "°</strong></div>" +
        '<div><small>REPORTED FEED</small><strong>' +
          Number(controller.feedRate || 0).toLocaleString() + " mm/min</strong></div>" +
        '<div><small>OVERRIDE</small><strong>' + state.feedOverride +
          "%</strong></div>" +
      "</div>" +
      '<div class="dock-controls">' +
        feedOverrideMarkup(activeState) +
        '<div class="dock-transport" role="group" aria-label="Transport controls">' +
          '<button type="button" class="action-button start dock-action" data-action="start"' +
            (canStart ? "" : " disabled") + ' title="' +
            esc(info.item ? reason : "Load a G-code or package first.") + '">Start</button>' +
          '<button type="button" class="action-button hold dock-action" data-action="pause"' +
            (activeState ? "" : " disabled") + ">" + (held ? "Resume" : "Hold") + "</button>" +
          '<button type="button" class="action-button stop dock-action" data-action="request-stop"' +
            (activeState ? "" : " disabled") + ">Stop</button>" +
        "</div>" +
      "</div></section>";
  }

  function homeMarkup() {
    const entry = homeHeadItem();
    const head = entry ? entry.item : null;
    const headLabel = entry
      ? entry.active
        ? "ACTIVE PRINT"
        : ["Blocked", "Stopped", "Faulted"].includes(head.state)
          ? "NEEDS ATTENTION"
          : "NEXT IN QUEUE"
      : "QUEUE";
    const summary = head
      ? '<button type="button" class="current-package" data-action="open" ' +
          'data-id="' + esc(head.id) + '">' +
          '<span><small>' + headLabel +
          '</small><strong>' + esc(head.name) +
          "</strong></span>" +
          '<span class="current-meta"><span>' + (head.kind === "package"
            ? (head.currentChannel || "—") + " · " + completedChannels(head) + "/4"
            : itemPercent(head).toFixed(0) + "% complete") + "</span>" +
          badge(head.state === "InProgress" ? "In progress" : head.state,
            packageStateClass(head.state)) + '<span class="chevron">›</span>' +
          "</span></button>"
      : '<div class="current-package empty"><span><small>QUEUE</small><strong>No queued work</strong></span></div>';

    if (variant === "B") {
      return '<section class="home-screen home-b">' +
        '<div class="hero-strip"><div><span class="hero-kicker">OPERATOR CONSOLE</span>' +
        "<h2>Choose a destination</h2><p>Position, feed, loaded G-code, and transport stay persistent below.</p></div>" +
        '<div class="authority"><small>AUTHORITY</small><strong>READ ONLY</strong></div></div>' +
        summary +
        '<div class="command-list">' + NAV_ITEMS.map(function (item, index) {
          return '<button type="button" class="command-row' +
            (item.primary ? " primary" : "") + '" data-action="nav" data-target="' +
            item.target + '"><span class="command-index">0' + (index + 1) +
            '</span><span class="command-icon">' + item.icon +
            '</span><span class="command-copy"><strong>' + esc(item.title) +
            "</strong><small>" + esc(item.description) +
            '</small></span><span class="chevron">›</span></button>';
        }).join("") + "</div></section>";
    }

    if (variant === "C") {
      return '<section class="home-screen home-c">' +
        '<div class="folder-title"><div><span class="eyebrow">LOCAL HMI</span><h2>Directory</h2></div>' +
        badge("5 destinations", "blue") + "</div>" + summary +
        '<div class="directory-list">' + NAV_ITEMS.map(function (item, index) {
          return '<button type="button" class="directory-row' +
            (item.primary ? " primary" : "") + '" data-action="nav" data-target="' +
            item.target + '"><span class="directory-number">' + String(index + 1).padStart(2, "0") +
            '</span><span class="directory-name"><strong>' + esc(item.title) +
            '</strong><small>' + esc(item.description) + '</small></span><span>›</span></button>';
        }).join("") + "</div></section>";
    }

    const primary = NAV_ITEMS[0];
    return '<section class="home-screen home-a">' +
      '<div class="section-intro"><div><span class="eyebrow">OPERATOR CONSOLE</span>' +
      "<h2>Machine overview</h2><p>Choose a destination. Position, feed, and transport stay in the persistent dock.</p></div>" +
      badge("READ ONLY", "blue") + "</div>" + summary +
      '<button type="button" class="primary-tile" data-action="nav" data-target="' +
      primary.target + '"><span class="tile-icon">' + primary.icon +
      '</span><span><small>PRIMARY WORKFLOW</small><strong>' + esc(primary.title) +
      '</strong><span>' + esc(primary.description) +
      '</span></span><span class="chevron">›</span></button>' +
      '<div class="tile-grid">' + NAV_ITEMS.slice(1).map(function (item) {
        return '<button type="button" class="nav-tile" data-action="nav" data-target="' +
          item.target + '"><span class="tile-icon">' + item.icon +
          '</span><strong>' + esc(item.title) + '</strong><small>' +
          esc(item.description) + '</small><span class="chevron">›</span></button>';
      }).join("") + "</div></section>";
  }

  function isActivePrint(item) {
    if (item.kind === "package") {
      return item.state === "InProgress" && CHANNELS.some(function (channel) {
        return ["Completed", "Running", "Held"].includes(item.channels[channel].state);
      });
    }
    return item.state === "Running" || item.state === "Held";
  }

  function explorerItems() {
    const items = allItems();
    return state.filter === "active"
      ? items.filter(isActivePrint)
      : items;
  }

  function channelDots(pkg) {
    syncPackage(pkg);
    return '<span class="mini-channels">' + CHANNELS.map(function (ch) {
      const value = pkg.channels[ch].state;
      return '<span class="mini-channel ch-' + ch + " state-" + stateClass(value) +
        '" title="' + ch + " " + esc(value) + '">' + ch + "</span>";
    }).join("") + "</span>";
  }

  function itemPercent(item) {
    if (item.kind === "package") {
      let percent = completedChannels(item) * 25;
      if (item.currentChannel) {
        const runtime = runtimeForPackage(item, item.currentChannel);
        const snapshot = etaSnapshot(runtime, Date.now());
        if (snapshot) percent += snapshot.progress * 25;
      }
      return clamp(percent, 0, 100);
    }
    if (item.state === "Completed") return 100;
    const snapshot = etaSnapshot(runtimeForSingle(item), Date.now());
    return snapshot ? snapshot.progress * 100 : 0;
  }

  function itemRuntime(item) {
    if (item.kind === "package") {
      return item.currentChannel
        ? runtimeForPackage(item, item.currentChannel)
        : null;
    }
    return runtimeForSingle(item);
  }

  function itemEtaKey(item) {
    const runtime = itemRuntime(item);
    if (!runtime || !etaSnapshot(runtime, Date.now())) return "";
    return runtime.key;
  }

  function itemEtaText(item) {
    const runtime = itemRuntime(item);
    const snapshot = etaSnapshot(runtime, Date.now());
    if (!runtime || !snapshot) return "";
    return (runtime.channel ? runtime.channel + " only · " : "") +
      formatDuration(snapshot.remainingSeconds) + " left";
  }

  function updateExplorerLive() {
    document.querySelectorAll("[data-item-percent]").forEach(function (target) {
      const item = findItem(target.dataset.itemPercent);
      if (item) target.textContent = itemPercent(item).toFixed(0) + "%";
    });
    document.querySelectorAll("[data-eta-key]").forEach(function (target) {
      const runtime = state.runtimes[target.dataset.etaKey];
      const snapshot = etaSnapshot(runtime, Date.now());
      target.textContent = runtime && snapshot
        ? (runtime.channel ? runtime.channel + " only · " : "") +
          formatDuration(snapshot.remainingSeconds) + " left"
        : "";
    });
  }

  function explorerRowA(item) {
    const isPackage = item.kind === "package";
    const percent = itemPercent(item);
    const etaKey = itemEtaKey(item);
    const etaText = itemEtaText(item);
    const progressDetail = isPackage
      ? completedChannels(item) + "/4"
      : "Single";
    return '<button type="button" class="explorer-row row-a" data-action="open" data-id="' +
      esc(item.id) + '"><span class="type-box ' + (isPackage ? "package" : "single") +
      '">' + (isPackage ? "PKG" : "G") + '</span><span class="explorer-main"><strong>' +
      esc(item.name) + '</strong><span class="row-sub">' +
      (isPackage ? channelDots(item) + "<span>" + esc(item.printMode || "") + "</span>" :
        "<span>" + esc(item.motionMode || "") + " · " + Number(item.lines || 0).toLocaleString() +
        " lines</span>") + '</span><span class="row-upload">Uploaded ' +
      esc(uploadDateTimeLabel(item.uploadedAt)) +
      '</span></span><span class="explorer-side">' +
      badge(item.state === "InProgress" ? "In progress" : item.state,
        packageStateClass(item.state)) +
      '<span class="row-progress"><strong class="row-percent" data-item-percent="' +
      esc(item.id) + '">' +
      percent.toFixed(0) + '%</strong><span>' + progressDetail +
      "</span></span>" +
      (etaKey ? '<span class="row-eta" data-eta-key="' + esc(etaKey) + '">' +
        esc(etaText) + "</span>" : "") +
      '</span><span class="chevron">›</span></button>';
  }

  function explorerRowB(item) {
    const isPackage = item.kind === "package";
    const percent = itemPercent(item);
    const etaKey = itemEtaKey(item);
    const etaText = itemEtaText(item);
    return '<button type="button" class="explorer-row row-b" data-action="open" data-id="' +
      esc(item.id) + '"><span class="ledger-time">' + timeLabel(item.uploadedAt) +
      '<small>' + dateLabel(item.uploadedAt) + '</small></span><span class="ledger-kind ' +
      (isPackage ? "package" : "single") + '">' + (isPackage ? "PACKAGE" : "G-CODE") +
      '</span><span class="ledger-main"><strong>' + esc(item.name) + '</strong><small>' +
      (isPackage ? channelDots(item) : esc(item.motionMode || "") + " · profile " +
        esc(item.profileId || "")) + '</small></span><span class="ledger-state">' +
      badge(item.state === "InProgress" ? "In progress" : item.state,
        packageStateClass(item.state)) +
      '<small><span data-item-percent="' + esc(item.id) + '">' +
      percent.toFixed(0) + "%</span> complete" +
      (isPackage ? " · " + completedChannels(item) + "/4" : "") +
      (etaKey ? ' · <span data-eta-key="' + esc(etaKey) + '">' +
        esc(etaText) + "</span>" : "") +
      '</small></span></button>';
  }

  function explorerRowC(item) {
    const isPackage = item.kind === "package";
    const percent = itemPercent(item);
    const etaKey = itemEtaKey(item);
    const etaText = itemEtaText(item);
    return '<button type="button" class="tree-row ' + (isPackage ? "folder" : "file") +
      '" data-action="open" data-id="' + esc(item.id) + '"><span class="tree-glyph">' +
      (isPackage ? "▾" : "├─") + '</span><span class="tree-icon">' +
      (isPackage ? "▣" : "▤") + '</span><span class="tree-main"><strong>' +
      esc(item.name) + '</strong><small>' +
      (isPackage ? channelDots(item) + ' · <span data-item-percent="' +
        esc(item.id) + '">' + percent.toFixed(0) + "%</span> · " +
        completedChannels(item) + "/4" :
        esc(item.motionMode || "") + ' · <span data-item-percent="' +
        esc(item.id) + '">' + percent.toFixed(0) + "%</span> · " +
        Number(item.lines || 0).toLocaleString() + " lines") +
      (etaKey ? ' · <span data-eta-key="' + esc(etaKey) + '">' +
        esc(etaText) + "</span>" : "") +
      '</small></span><span class="tree-side"><strong class="tree-time">' +
      timeLabel(item.uploadedAt) + "</strong><small>" + dateLabel(item.uploadedAt) +
      "</small>" +
      badge(item.state === "InProgress" ? "In progress" : item.state,
        packageStateClass(item.state)) + "</span></button>";
  }

  function explorerMarkup() {
    const items = explorerItems();
    const filters = [
      ["all", "All", allItems().length],
      ["active", "Active print", allItems().filter(isActivePrint).length]
    ];
    const filterBar = '<div class="filter-bar" role="tablist">' + filters.map(function (filter) {
      return '<button type="button" role="tab" aria-selected="' +
        (state.filter === filter[0]) + '" class="filter-chip' +
        (state.filter === filter[0] ? " active" : "") +
        '" data-action="filter" data-filter="' + filter[0] + '"' +
        (filter[0] === "all"
          ? ' title="Keeps the newest 10 uploads; older files are deleted automatically."'
          : ' title="Packages already in progress and running or held single G-codes."') + ">" +
        esc(filter[1]) + '<span>' + filter[2] + "</span></button>";
    }).join("") + "</div>";
    const queueNotice = state.queueNotice
      ? '<div class="feature-strip warn queue-notice"><b>Rolling retention:</b> ' +
        esc(state.queueNotice) + "</div>"
      : "";

    if (!items.length) {
      const isActiveFilter = state.filter === "active";
      return '<section class="explorer-screen"><div class="explorer-head"><div>' +
        '<span class="eyebrow">RUN QUEUE · NEWEST 10 RETAINED</span><h2>Single files and CMYK packages</h2></div>' +
        badge("EMPTY", "warn") + "</div>" + filterBar + queueNotice +
        '<div class="empty-state"><strong>' +
        (isActiveFilter ? "No active prints" : "No uploaded work") +
        "</strong><p>" + (isActiveFilter
          ? "Started packages and running or held single G-codes appear here. Uploaded-only items remain under All."
          : "Upload a single G-code file or CMYK package from Converter V2 to see it here.") +
        "</p></div></section>";
    }

    if (variant === "B") {
      return '<section class="explorer-screen explorer-b"><div class="explorer-head"><div>' +
        '<span class="eyebrow">RUN QUEUE · NEWEST 10 RETAINED</span><h2>Single files and CMYK packages</h2></div>' +
        badge(explorerBadgeLabel(items.length), "blue") + "</div>" + filterBar + queueNotice +
        '<div class="ledger-head"><span>UPLOADED</span><span>TYPE</span><span>ITEM / DETAIL</span><span>STATE</span></div>' +
        '<div class="explorer-list">' + items.map(explorerRowB).join("") + "</div></section>";
    }

    if (variant === "C") {
      const groups = [];
      items.forEach(function (item) {
        const label = dateGroupLabel(item.uploadedAt);
        let group = groups.find(function (entry) { return entry.label === label; });
        if (!group) {
          group = { label: label, items: [] };
          groups.push(group);
        }
        group.items.push(item);
      });
      return '<section class="explorer-screen explorer-c"><div class="explorer-head"><div>' +
        '<span class="eyebrow">RUN QUEUE · NEWEST 10 RETAINED</span><h2>Single files and CMYK packages</h2></div>' +
        badge(explorerBadgeLabel(items.length), "blue") + "</div>" + filterBar + queueNotice +
        '<div class="tree-groups">' + groups.map(function (group) {
          return '<div class="tree-group"><div class="tree-group-title"><span>▾</span>' +
            '<strong>' + esc(group.label) + '</strong><small>' +
            itemCountLabel(group.items.length) + "</small></div>" +
            group.items.map(explorerRowC).join("") + "</div>";
        }).join("") + "</div></section>";
    }

    return '<section class="explorer-screen explorer-a"><div class="explorer-head"><div>' +
      '<span class="eyebrow">RUN QUEUE · NEWEST 10 RETAINED</span><h2>Single files and CMYK packages</h2></div>' +
      badge(explorerBadgeLabel(items.length), "blue") + "</div>" + filterBar + queueNotice +
      '<div class="explorer-list">' + items.map(explorerRowA).join("") + "</div></section>";
  }

  function previewMarkup(channel) {
    return '<div class="preview-surface ch-' + channel + '" aria-label="Mock path preview">' +
      '<svg viewBox="0 0 360 170" role="img" aria-hidden="true">' +
      '<path class="grid-line" d="M18 32H342M18 64H342M18 96H342M18 128H342"/>' +
      '<path class="travel-line" d="M20 139 L88 66 L164 118 L236 48 L342 86"/>' +
      '<path class="wave-line" d="M20 86 C52 42 78 132 110 85 S166 40 198 87 S252 130 284 82 S325 55 342 85"/>' +
      '<circle class="center-mark" cx="180" cy="85" r="5"/>' +
      '</svg><span class="preview-title">' + CHANNEL_META[channel].label +
      " G-code preview</span>" +
      '<div class="preview-legend" aria-hidden="true">' +
      '<span class="legend-draw">Pen down</span>' +
      '<span class="legend-travel">Pen up</span>' +
      '<span class="legend-center">Bed center</span></div></div>';
  }

  function feedOverrideMarkup(enabled) {
    return '<div class="dock-feed-actions" role="group" aria-label="Feed override">' +
      '<span class="dock-control-label">FEED OVERRIDE</span>' +
      '<button type="button" class="feed-step" data-action="feed-step" data-value="-10"' +
      (enabled ? "" : " disabled") + ' aria-label="Decrease feed override by 10 percent">−10</button>' +
      '<button type="button" class="feed-step" data-action="feed-step" data-value="10"' +
      (enabled ? "" : " disabled") + ' aria-label="Increase feed override by 10 percent">+10</button>' +
      '<button type="button" class="feed-reset" data-action="feed-reset"' +
      (enabled && state.feedOverride !== 100 ? "" : " disabled") +
      ' aria-label="Reset feed override to 100 percent">100%</button></div>';
  }

  function preflightMarkup(item, channel) {
    const itemState = item.kind === "package"
      ? item.channels[channel].state
      : item.state;
    if (itemState === "Running" || itemState === "Held") {
      return "";
    }
    const reason = startBlockReason(item, channel);
    const controllerOk = state.controller.linkFresh && state.controller.state === "Idle";
    const queue = queueHead();
    const queueOk = item.kind === "package"
      ? !queue || queue.id === item.id
      : !queue;
    const inkOk = item.kind === "single" || item.currentChannel === channel;
    const startableState = item.kind === "package"
      ? ["Uploaded", "Validated", "Ready"].includes(item.channels[channel].state)
      : ["Uploaded", "Validated", "Ready"].includes(item.state);
    const checks = [
      ["Controller", controllerOk ? "Idle · link fresh" : esc(state.controller.state) + " · blocked", controllerOk],
      ["Control lease", "HMI · mock lease", true],
      ["Work frame", state.controller.frameReady ? "G54 registered" : "Unverified", state.controller.frameReady],
      ["Pen clearance", state.controller.penClear ? "Verified" : "Not clear", state.controller.penClear],
      ["Profile", "Matches job", true],
      ["Plan integrity", "Hash verified", true],
      ["Queue order", queueOk ? "Next to run" : "Another job is ahead", queueOk],
      [item.kind === "package" ? "Channel state" : "Job state",
        esc(itemState), startableState]
    ];
    if (item.kind === "package") {
      checks.push([
        "Ink order",
        inkOk ? channel + " is next" : (item.currentChannel || "Previous ink") + " must finish first",
        inkOk
      ]);
    }
    const passed = checks.filter(function (check) { return check[2]; }).length;
    return '<div class="preflight ' + (reason ? "blocked" : "ready") +
      '"><div class="preflight-head"><strong>' + (reason ? "Start blocked" : "Ready to start") +
      '</strong><span>' + passed + " / " + checks.length + " checks</span></div>" +
      '<div class="preflight-grid">' + checks.map(function (check) {
        return '<div class="' + (check[2] ? "pass" : "fail") + '"><span>' +
          (check[2] ? "✓" : "!") + "</span><small>" + esc(check[0]) +
          "</small><strong>" + esc(check[1]) + "</strong></div>";
      }).join("") + "</div>" +
      (reason ? '<p class="preflight-reason"><b>Why Start is disabled:</b> ' +
        esc(reason) + "</p>" : "") + "</div>";
  }

  function packageNextStep(pkg) {
    const complete = completedChannels(pkg);
    if (!pkg.currentChannel) return "4 of 4 inks complete · Package finished";
    return complete + " of 4 inks complete · Next: " +
      CHANNEL_META[pkg.currentChannel].label + " (" + pkg.currentChannel + ")";
  }

  function packageControls(pkg, channel) {
    const runtime = runtimeForPackage(pkg, channel);
    return '<div class="control-deck status-info-deck">' +
      preflightMarkup(pkg, channel) + etaPanelHtml(runtime) + "</div>";
  }

  function packageHeader(pkg) {
    return '<div class="package-heading"><div><span class="eyebrow">' +
      esc(pkg.printMode || "Package") + " · " + esc(pkg.profileId || "") +
      "</span><h2>" + esc(pkg.name) + "</h2></div>" +
      '<div class="package-progress"><strong>' + completedChannels(pkg) +
      '<span>/4</span></strong>' + badge(pkg.state === "InProgress" ? "In progress" : pkg.state,
        packageStateClass(pkg.state)) + "</div></div>" +
      '<div class="package-next-step">' + esc(packageNextStep(pkg)) + "</div>";
  }

  function selectedProgramCopy(pkg, channel) {
    const meta = CHANNEL_META[channel];
    return {
      filename: pkg.id.replace(/^pkg-/, "poster-") + "-" + meta.file + ".gcode",
      profile: pkg.profileId,
      lines: channel === "Y" ? "12,480" : channel === "C" ? "11,920" : channel === "M" ? "12,104" : "9,760",
      size: channel === "Y" ? "438 KB" : channel === "C" ? "421 KB" : channel === "M" ? "433 KB" : "351 KB"
    };
  }

  function selectedDetails(pkg, channel) {
    const copy = selectedProgramCopy(pkg, channel);
    const value = pkg.channels[channel].state;
    return '<div class="selected-heading"><div><span class="eyebrow">SELECTED INK</span>' +
      "<h3>" + channel + " · " + CHANNEL_META[channel].label + "</h3></div>" +
      badge(value, packageStateClass(value)) + "</div>" +
      previewMarkup(channel) +
      '<dl class="program-meta"><div><dt>Program</dt><dd>' + esc(copy.filename) + "</dd></div>" +
      "<div><dt>Profile</dt><dd>" + esc(copy.profile) + "</dd></div>" +
      "<div><dt>Lines</dt><dd>" + copy.lines + "</dd></div>" +
      "<div><dt>Size</dt><dd>" + copy.size + "</dd></div></dl>";
  }

  function tileMarkup(pkg, channel, selected, compact) {
    const value = pkg.channels[channel].state;
    const displayValue = value === "Completed"
      ? "Complete"
      : pkg.currentChannel === channel ? value : "Waiting";
    return '<button type="button" class="' + channelClass(channel, value, selected) +
      (compact ? " compact-tile" : "") + '" data-action="select-channel" data-channel="' +
      channel + '" aria-pressed="' + selected + '"><span class="tile-channel">' + channel +
      '</span><span class="tile-label">' + CHANNEL_META[channel].label +
      '</span><small>' + esc(displayValue) + "</small>" +
      (value === "Completed" ? '<span class="tile-check">✓</span>' : "") + "</button>";
  }

  function packageMarkupA(pkg) {
    const selected = state.channel || pkg.currentChannel || "Y";
    return '<section class="package-screen package-a">' + packageHeader(pkg) +
      '<div class="coverflow-stage">' + CHANNELS.map(function (ch) {
        return tileMarkup(pkg, ch, ch === selected, false);
      }).join("") + "</div>" +
      '<article class="selected-program card">' + selectedDetails(pkg, selected) +
      packageControls(pkg, selected) + "</article></section>";
  }

  function packageMarkupB(pkg) {
    const selected = state.channel || pkg.currentChannel || "Y";
    return '<section class="package-screen package-b">' + packageHeader(pkg) +
      '<div class="filmstrip-b" role="tablist">' + CHANNELS.map(function (ch) {
        return tileMarkup(pkg, ch, ch === selected, true);
      }).join("") + "</div>" +
      '<article class="stage-b"><div class="stage-preview">' + selectedDetails(pkg, selected) +
      '</div><aside class="stage-command"><div class="command-title"><small>COMMAND DOCK</small>' +
      '<strong>' + selected + " · " + CHANNEL_META[selected].label + '</strong></div>' +
      packageControls(pkg, selected) + "</aside></article></section>";
  }

  function packageMarkupC(pkg) {
    const selected = state.channel || pkg.currentChannel || "Y";
    return '<section class="package-screen package-c">' + packageHeader(pkg) +
      '<div class="rolodex-c">' + CHANNELS.map(function (ch) {
        if (ch === selected) {
          return '<article class="rolodex-card expanded ch-' + ch + '">' +
            '<div class="rolodex-tab"><span>' + ch + '</span><div><small>SELECTED</small><strong>' +
            CHANNEL_META[ch].label + '</strong></div>' +
            badge(pkg.channels[ch].state, packageStateClass(pkg.channels[ch].state)) + "</div>" +
            selectedDetails(pkg, ch) + packageControls(pkg, ch) + "</article>";
        }
        return '<button type="button" class="rolodex-card blade ch-' + ch +
          ' state-' + stateClass(pkg.channels[ch].state) + '" data-action="select-channel" data-channel="' +
          ch + '"><span class="blade-letter">' + ch + '</span><span><strong>' +
          CHANNEL_META[ch].label + '</strong><small>' + esc(pkg.channels[ch].state) +
          '</small></span><span>›</span></button>';
      }).join("") + "</div></section>";
  }

  function packageMarkup() {
    const pkg = findItem(state.itemId);
    if (!pkg || pkg.kind !== "package") return explorerMarkup();
    syncPackage(pkg);
    if (!state.channel) state.channel = pkg.currentChannel || "Y";
    if (variant === "B") return packageMarkupB(pkg);
    if (variant === "C") return packageMarkupC(pkg);
    return packageMarkupA(pkg);
  }

  function singleControls(item) {
    const runtime = runtimeForSingle(item);
    return '<div class="control-deck status-info-deck">' +
      preflightMarkup(item, null) + etaPanelHtml(runtime) + "</div>";
  }

  function singleMarkup() {
    const item = findItem(state.itemId);
    if (!item || item.kind !== "single") return explorerMarkup();
    return '<section class="single-screen">' +
      '<div class="package-heading"><div><span class="eyebrow">SINGLE G-CODE · ' +
      esc(item.motionMode || "") + "</span><h2>" + esc(item.name) + "</h2></div>" +
      badge(item.state, packageStateClass(item.state)) + "</div>" +
      previewMarkup("K") +
      '<dl class="program-meta"><div><dt>Profile</dt><dd>' + esc(item.profileId) +
      "</dd></div><div><dt>Lines</dt><dd>" + Number(item.lines || 0).toLocaleString() +
      "</dd></div><div><dt>Size</dt><dd>" + Math.round(Number(item.bytes || 0) / 1024) +
      " KB</dd></div><div><dt>Uploaded</dt><dd>" + dateLabel(item.uploadedAt) + " · " +
      timeLabel(item.uploadedAt) + "</dd></div></dl>" +
      singleControls(item) + "</section>";
  }

  function pageIntro(kicker, title, copy, right) {
    return '<div class="section-intro"><div><span class="eyebrow">' +
      esc(kicker) + "</span><h2>" + esc(title) + "</h2><p>" +
      esc(copy) + "</p></div>" + (right || "") + "</div>";
  }

  function panelHtml(kicker, title, body, className) {
    return '<section class="feature-panel ' + (className || "") + '">' +
      '<div class="panel-heading"><div><span class="eyebrow">' + esc(kicker) +
      "</span><h3>" + esc(title) + "</h3></div></div>" + body + "</section>";
  }

  function stripHtml(text, kind) {
    return '<div class="feature-strip ' + (kind || "") + '">' + esc(text) + "</div>";
  }

  function choiceButton(label, action, value, selected, disabled) {
    return '<button type="button" class="choice-button' +
      (selected ? " active" : "") + '" data-action="' + action +
      '" data-value="' + esc(value) + '"' +
      (disabled ? " disabled" : "") + ">" + esc(label) + "</button>";
  }

  function navCard(target, icon, title, description) {
    return '<button type="button" class="feature-nav-row" data-action="nav" data-target="' +
      target + '"><span class="feature-nav-icon">' + icon +
      '</span><span class="feature-nav-copy"><strong>' + esc(title) +
      "</strong><small>" + esc(description) + "</small></span>" +
      '<span class="chevron">›</span></button>';
  }

  function metricCards(items) {
    return '<div class="metric-card-grid">' + items.map(function (item) {
      return '<div class="metric-card"><small>' + esc(item[0]) +
        "</small><strong>" + esc(item[1]) + "</strong></div>";
    }).join("") + "</div>";
  }

  function jogMarkup() {
    const system = state.jogSystem;
    const blocked = jogBlockReason();
    const steps = system === "pen" ? [0.01, 0.1, 1, 10] : [0.1, 1, 10];
    const hint = system === "pen"
      ? "Pen X/Y axes"
      : "Controller A axis — motor-shaft degrees";
    const unit = system === "rotary" ? "°" : " mm";
    const jogButton = function (label, direction, enabled) {
      return '<button type="button" class="jog-button" data-action="jog" data-dir="' +
        direction + '"' + (enabled ? "" : " disabled") + ">" + label + "</button>";
    };
    return '<section class="feature-page">' +
      pageIntro("MANUAL POSITIONING", "Jog",
        "Move Pen X/Y or rotary A only when the machine is safely Idle.",
        badge("SIMULATION", "warn")) +
      (blocked
        ? '<div class="feature-strip warn"><b>Jog locked.</b> ' + esc(blocked) + "</div>"
        : '<div class="feature-strip safe"><b>Ready to jog.</b> Controller Idle, G54 registered, pen clearance verified.</div>') +
      panelHtml("MOTION SYSTEM", "Choose axes",
        '<div class="choice-row two">' +
          choiceButton("Pen XY", "set-jog-system", "pen", system === "pen") +
          choiceButton("Rotary A", "set-jog-system", "rotary", system === "rotary") +
        "</div>" +
        '<p class="panel-note">' + esc(hint) + '</p>' +
        '<div class="setting-line"><span>Jog increment</span>' +
          badge(state.jogStep + unit, "blue") + "</div>" +
        '<div class="choice-row ' + (steps.length === 4 ? "four" : "three") + '">' +
          steps.map(function (step) {
            return choiceButton(String(step), "set-jog-step", String(step), state.jogStep === step);
          }).join("") +
        "</div>") +
      panelHtml("MANUAL POSITIONING", "Direction pad",
        '<div class="jog-pad">' +
          "<span></span>" + jogButton("↑", "up", !blocked && system !== "rotary") + "<span></span>" +
          jogButton("←", "left", !blocked) +
          '<span class="jog-center">' + (system === "rotary" ? "A" : "X / Y") + "</span>" +
          jogButton("→", "right", !blocked) +
          "<span></span>" + jogButton("↓", "down", !blocked && system !== "rotary") + "<span></span>" +
        "</div>" +
        '<p class="panel-note">Jog locks during an active print, inspection, alarm, or stale controller status. ' +
        "Only Pen X/Y and Rotary A are supported.</p>") +
      navCard("pen", "✎", "Homing and protected macros", "Home & Register, Pen Lift & Park") +
      "</section>";
  }

  function toolsMarkup() {
    function group(title, caption, cards) {
      return '<section class="tool-group"><div class="group-heading"><h3>' +
        esc(title) + "</h3><small>" + esc(caption) + "</small></div>" +
        '<div class="nav-list">' + cards.join("") + "</div></section>";
    }
    return '<section class="feature-page">' +
      pageIntro("MACHINE SETUP", "Tools",
        "Registration, camera, protected pen operations, and coordinate references.",
        badge("5 TOOLS", "blue")) +
      group("Inspection & alignment", "Optical reference and camera", [
        navCard("register", "◎", "Optical registration", "Bed center first, then B00 Theta zero"),
        navCard("fiducials", "▦", "Fiducial diagnostics", "20 permanent outer-ring AprilTags"),
        navCard("camera", "▣", "Camera inspection station", "Preview, last image, and overlays")
      ]) +
      group("Machine setup", "Motion, macros, and coordinates", [
        navCard("pen", "✎", "Pen, homing & macros", "Protected operations and controller-owned sequences"),
        navCard("frames", "⌖", "Coordinates & work zero", "X/Y/A coordinates and reference frames")
      ]) +
      stripHtml("Connection, controller diagnostics, and Pi settings are available under Home → System.", "") +
      "</section>";
  }

  function registerMarkup() {
    const labels = [
      "Home X/Y/A and verify geometry",
      "Fit bed center from rotating fiducials",
      "Align B00 to calibrated east-side θ=0°",
      "Check outer fiducial ring",
      "Save registration evidence"
    ];
    const steps = labels.map(function (label, index) {
      const done = state.regIndex > index;
      const active = state.regIndex === index;
      return '<div class="step-row' + (done ? " done" : active ? " active" : "") +
        '"><span class="step-badge">' + (done ? "✓" : index + 1) +
        "</span><span>" + esc(label) + "</span></div>";
    }).join("");
    const complete = state.regIndex >= labels.length;
    return '<section class="feature-page">' +
      pageIntro("OPTICAL ALIGNMENT", "Optical registration",
        "Simulated registration sequence. No measurements or motion affect hardware.",
        badge(complete ? "COMPLETE" : state.regIndex + " / 5", complete ? "good" : "blue")) +
      stripHtml("Leave the completed artwork taped in place. Keep the permanent outer-ring AprilTags unobstructed.", "") +
      panelHtml("SEQUENCE", "Registration steps",
        '<div class="step-list">' + steps + "</div>" +
        '<button type="button" class="mock-action primary" data-action="advance-registration">' +
        (complete ? "Reset registration mock" : "Advance registration mock") + "</button>") +
      panelHtml("MEASURED REFERENCES", "Simulated evidence",
        metricCards([
          ["Rotation center X", state.regIndex >= 2 ? "0.00 mm" : "— mm"],
          ["Rotation center Y", state.regIndex >= 2 ? "0.00 mm" : "— mm"],
          ["Optical θ zero", state.regIndex >= 3 ? "B00" : "Unverified"],
          ["Fiducials", state.regIndex >= 4 ? "20 / 20" : "— / 20"]
        ]) +
        '<p class="panel-note">Values are mock evidence for layout review; a real screen must not display measurements until calibrated camera and motion evidence exists.</p>') +
      "</section>";
  }

  function fiducialsMarkup() {
    const count = state.regIndex >= 5 ? 20 : Math.min(20, state.regIndex * 4);
    const tags = Array.from({ length: 20 }, function (_, index) {
      const id = "B" + String(index).padStart(2, "0");
      return '<span class="fiducial-tag' + (index < count ? " found" : "") +
        '">' + id + "</span>";
    }).join("");
    return '<section class="feature-page">' +
      pageIntro("CAMERA DIAGNOSTICS", "Fiducial diagnostics",
        "Inspect the permanent outer-ring tag layout and simulated detection state.",
        badge(count + "/20 DETECTED", count ? "good" : "warn")) +
      panelHtml("PERMANENT RING", "AprilTag array",
        '<div class="fiducial-grid">' + tags + "</div>" +
        '<div class="button-row"><button type="button" class="mock-action primary" data-action="scan-fiducials">Simulate full ring scan</button></div>' +
        '<p class="panel-note">Tag IDs are nominal layout references; detected positions, orientations, and residuals require real calibrated captures.</p>') +
      navCard("register", "◎", "Open optical registration", "Use the detected ring to align bed center and B00") +
      navCard("camera", "▣", "Inspect camera image", "Verify field of view and fiducial visibility") +
      "</section>";
  }

  function cameraMock() {
    const mode = state.cameraMode;
    const modeLabel = mode === "still" ? "LAST STILL" : mode === "overlay" ? "OVERLAY" : "LIVE PREVIEW";
    return '<div class="camera-mock ' + mode + '">' +
      '<div class="camera-grid"></div>' +
      '<div class="camera-ring"></div>' +
      '<div class="camera-cross"></div>' +
      '<div class="camera-copy"><span>SIMULATED CAMERA · ' + modeLabel +
      "</span><strong>West-side inspection station</strong><small>No real frames are captured by this mockup</small></div>" +
      (mode === "overlay" ? '<span class="camera-tag tag-a">B00</span><span class="camera-tag tag-b">B01</span>' : "") +
      "</div>";
  }

  function cameraMarkup() {
    const mode = state.cameraMode;
    return '<section class="feature-page">' +
      pageIntro("CAMERA INSPECTION", "Camera",
        "Preview, last-still, and overlay modes retain the existing inspection workflow.",
        badge("SIMULATION", "blue")) +
      panelHtml("IMAGE SOURCE", "View mode",
        '<div class="choice-row three">' +
          choiceButton("Preview", "set-camera-mode", "preview", mode === "preview") +
          choiceButton("Last still", "set-camera-mode", "still", mode === "still") +
          choiceButton("Overlay", "set-camera-mode", "overlay", mode === "overlay") +
        "</div>" + cameraMock() +
        '<p class="panel-note">Real frames must be stamped with the X/Y/A pose at exposure. Overlays remain unavailable until calibrated capture geometry exists.</p>') +
      navCard("fiducials", "▦", "Fiducial visibility", "Review expected outer-ring tag IDs and detection state") +
      "</section>";
  }

  function penMarkup() {
    const active = allItems().find(isActivePrint);
    const blocked = active
      ? "Active print \u201c" + active.name + "\u201d must finish or stop first."
      : state.scanProgress > 0
        ? "Finish or reset the inspection scan before running a motion macro."
        : state.controller.state !== "Idle"
          ? "Controller must be Idle before a protected macro can run."
          : "";
    return '<section class="feature-page">' +
      pageIntro("PROTECTED OPERATIONS", "Pen, homing & macros",
        "Run verified grblHAL macros for physical reference setup and safe parking.",
        badge("SIMULATION", "warn")) +
      (blocked
        ? '<div class="feature-strip warn"><b>Protected operations locked.</b> ' + esc(blocked) + "</div>"
        : '<div class="feature-strip safe"><b>Ready for protected operations.</b> Controller Idle and no print or inspection is active.</div>') +
      panelHtml("CONTROLLER-OWNED SEQUENCES", "Homing and parking",
        '<div class="key-value-list">' +
          '<div><span>HOME + REGISTER</span><strong>G65 P113</strong></div>' +
          '<div><span>PEN UP + PARK</span><strong>G65 P116</strong></div>' +
          '<div><span>P116 validation</span><strong>Supervised clean run pending</strong></div>' +
          '<div><span>Motion owner</span><strong>RP23CNC macro engine</strong></div>' +
          '<div><span>Confirmation</span><strong>Required before start</strong></div>' +
        "</div>" +
        '<div class="button-row two"><button type="button" class="mock-action primary" data-action="request-pen-home"' +
        (blocked ? " disabled" : "") + '>Home &amp; Register</button>' +
        '<button type="button" class="mock-action" data-action="request-pen-park"' +
        (blocked ? " disabled" : "") + '>Pen Up &amp; Park</button></div>') +
      stripHtml("Home & Register performs physical X/Y homing, magnetic G54 registration, and A reference setup. Pen Up & Park clears the pen, homes X/Y, and parks off the bed. Generic homing G-code is never substituted.", "warn") +
      '</section>';
  }

  function framesMarkup() {
    const rows = [
      ["Work offset", "G54 (when supplied)"],
      ["Pen", "X / Y"],
      ["Bed controller axis", "A — motor-shaft degrees"],
      ["Optical rotary center", state.regIndex >= 2 ? "0.00 / 0.00 mm (mock)" : "Unverified"],
      ["Optical zero", state.regIndex >= 3 ? "B00 aligned (mock)" : "Unverified"]
    ];
    return '<section class="feature-page">' +
      pageIntro("COORDINATES", "Coordinate references",
        "X/Y/A coordinate ownership and reference-frame boundaries.", badge("READ ONLY", "blue")) +
      panelHtml("REFERENCE FRAMES", "Current ownership",
        '<div class="key-value-list">' + rows.map(function (row) {
          return '<div><span>' + esc(row[0]) + "</span><strong>" + esc(row[1]) + "</strong></div>";
        }).join("") + "</div>" +
        '<p class="panel-note">Optical θ=0° and the controller A-axis coordinate must be explicitly reconciled. A commanded angle is not an optical measurement.</p>') +
      "</section>";
  }

  function inspectMarkup() {
    if (!state.inspectionReady) {
      return '<section class="feature-page">' +
        pageIntro("POST-PRINT WORKFLOW", "Inspect",
          "Inspection unlocks after normal program end, controller Idle, full pen clearance, and park.",
          badge("WAITING FOR PRINT", "warn")) +
        panelHtml("INSPECTION STATUS", "No print awaiting inspection",
          '<div class="empty-state compact"><strong>No completed print yet</strong>' +
          "<p>Finish a print normally and confirm the pen is parked. The inspection scan then becomes available here.</p></div>") +
        '<div class="nav-list">' +
          navCard("scan", "▤", "Inspection workflow preview", "Review the capture sequence before it unlocks") +
          navCard("profiles", "◴", "Approved calibration", "Current generation and two previous") +
        "</div></section>";
    }
    const scanStarted = state.scanProgress > 0;
    return '<section class="feature-page">' +
      pageIntro("POST-PRINT WORKFLOW", "Inspect",
        "Inspection starts only after a confirmed normal program end, Idle, full pen retract, and park.",
        badge(scanStarted ? state.scanProgress + "% SCANNED" : "READY TO INSPECT",
          scanStarted ? "blue" : "good")) +
      panelHtml("INSPECTION STATUS", "Post-print summary",
        metricCards([
          ["Inspection", scanStarted ? "Scanning" : "Available"],
          ["Submission gate", state.scanProgress >= 100 ? "Review required" : "Locked"],
          ["Completed job", "Verified"],
          ["Capture queue", state.scanProgress >= 100 ? "Ready for Windows" : "—"]
        ]) +
        '<div class="inline-progress"><span>Scan coverage</span><strong>' +
        state.scanProgress + '%</strong></div>' +
        '<div class="mock-progress"><i style="width:' + state.scanProgress + '%"></i></div>') +
      '<div class="nav-list">' +
        navCard("scan", "▤", scanStarted ? "Scan progress" : "Start inspection scan",
          "Center → Theta zero → ring → artwork") +
        navCard("sync", "⇄", "Windows synchronization", "Pending packages and safe recovery") +
        navCard("results", "◎", "Inspection results", "Executed strokes versus observed ink") +
        navCard("profiles", "◴", "Approved calibration", "Current generation and two previous") +
      "</div></section>";
  }

  function scanMarkup() {
    if (!state.inspectionReady) {
      return '<section class="feature-page">' +
        pageIntro("CAPTURE WORKFLOW", "Scan progress",
          "The post-print scan unlocks only after a verified normal job end and safe park.",
          badge("LOCKED", "warn")) +
        panelHtml("PREREQUISITES", "Verification required",
          '<div class="feature-strip warn"><b>No completed print is ready to inspect.</b> Finish an active print normally; the scan unlocks after verified completion and safe park.</div>' +
          '<div class="key-value-list">' +
            '<div><span>Program end</span><strong>Verified completion required</strong></div>' +
            '<div><span>Controller</span><strong>Idle required</strong></div>' +
            '<div><span>Pen</span><strong>Full clearance required</strong></div>' +
            '<div><span>Frame</span><strong>Safe park required</strong></div>' +
          "</div>") +
        "</section>";
    }
    const labels = [
      "Verify normal job end and pen park",
      "Register bed center optically",
      "Establish B00 optical Theta zero",
      "Inspect bed fiducials",
      "Capture artwork tiles",
      "Queue images for Windows"
    ];
    const completedSteps = Math.round((state.scanProgress / 100) * labels.length);
    const steps = labels.map(function (label, index) {
      return '<div class="step-row' + (index < completedSteps ? " done" : "") +
        '"><span class="step-badge">' + (index < completedSteps ? "✓" : index + 1) +
        "</span><span>" + esc(label) + "</span></div>";
    }).join("");
    return '<section class="feature-page">' +
      pageIntro("CAPTURE WORKFLOW", "Scan progress",
        "Still images are acquired one at a time and queued for Windows analysis.",
        badge(state.scanProgress + "%", "blue")) +
      panelHtml("CAPTURE WORKFLOW", "Inspection sequence",
        '<div class="step-list">' + steps + "</div>" +
        '<div class="mock-progress"><i style="width:' + state.scanProgress + '%"></i></div>' +
        '<div class="button-row two"><button type="button" class="mock-action primary" data-action="advance-scan">Advance scan mock</button>' +
        '<button type="button" class="mock-action" data-action="reset-scan">Reset scan</button></div>' +
        '<p class="panel-note">The scan does not move the pen to correct this drawing.</p>') +
      "</section>";
  }

  function syncMarkup() {
    const pending = state.scanProgress >= 100;
    return '<section class="feature-page">' +
      pageIntro("WINDOWS ANALYSIS", "Windows synchronization",
        "Inspection packages retain tiles until a committed result or acknowledged cancellation.",
        badge(pending ? "1 PENDING" : "NONE QUEUED", pending ? "warn" : "blue")) +
      panelHtml("INSPECTION PACKAGE", "Transfer state",
        '<div class="key-value-list">' +
          '<div><span>Windows</span><strong>Offline (mock)</strong></div>' +
          '<div><span>Queued jobs</span><strong>' + (pending ? "1 (mock)" : "None") + "</strong></div>" +
          '<div><span>Transfer</span><strong>' + (pending ? "Pending" : "Not started") + "</strong></div>" +
          '<div><span>Approved profile</span><strong>CAL-003 (mock)</strong></div>' +
        "</div>" +
        '<div class="button-row three"><button type="button" class="mock-action primary" data-action="sync-retry"' +
        (pending ? "" : " disabled") + '>Retry Sync</button>' +
        '<button type="button" class="mock-action danger" data-action="sync-cancel"' +
        (pending ? "" : " disabled") + '>Cancel & Revert</button>' +
        '<button type="button" class="mock-action" data-action="sync-finalize"' +
        (pending ? "" : " disabled") + '>Finalize (mock)</button></div>') +
      stripHtml("Cancellation requires confirmation and preserves the last approved profile.", "warn") +
      "</section>";
  }

  function resultsMarkup() {
    return '<section class="feature-page">' +
      pageIntro("INSPECTION RESULTS", "Results",
        "Windows matches captured ink against the executed G-code stroke manifest.",
        badge("NO VERIFIED RESULT", "warn")) +
      panelHtml("ARTWORK COMPARISON", "Missing evidence",
        metricCards([
          ["Missing strokes", "—"],
          ["Extra marks", "—"],
          ["Path deviation", "—"],
          ["Validation", "Not available"]
        ]) +
        '<p class="panel-note">A free best-fit alignment must not erase global placement errors. Some paper slips remain ambiguous without optional paper markers.</p>') +
      navCard("profiles", "◴", "Calibration history", "View approved rolling generations") +
      "</section>";
  }

  function profilesMarkup() {
    const rows = [
      ["CAL-003", "Approved", "ACTIVE", "good"],
      ["CAL-002", "Previous", "ARCHIVED", ""],
      ["CAL-001", "Oldest retained", "ARCHIVED", ""]
    ];
    return '<section class="feature-page">' +
      pageIntro("CALIBRATION STORE", "Approved profiles",
        "Exactly three approved generations are retained: current, N−1, and N−2.",
        badge("3 GENERATIONS", "blue")) +
      panelHtml("ROLLING HISTORY", "Committed profiles",
        '<div class="profile-list">' + rows.map(function (row) {
          return '<div class="profile-row"><span class="profile-id">' + row[0] +
            "</span><span>" + row[1] + "</span>" + badge(row[2], row[3]) + "</div>";
        }).join("") + "</div>" +
        '<p class="panel-note">Windows fits and validates candidates. The Pi stores only committed approvals and enforces profile/hash checks before accepting new G-code.</p>') +
      "</section>";
  }

  function allowedSplash(value, screenOff) {
    return value === 0 || screenOff === 0 || value <= screenOff;
  }

  function allowedScreenOff(value, splash) {
    return value === 0 || splash === 0 || value >= splash;
  }

  function signalBars(percent) {
    return '<span class="signal-bars" aria-label="Signal ' + percent + '%">' +
      [20, 40, 60, 80].map(function (threshold) {
        return '<i class="' + (percent >= threshold ? "on" : "") + '"></i>';
      }).join("") + "</span>";
  }

  function wifiKeyboardMarkup() {
    const ui = state.networkUi;
    const layer = ui.keyboardLayer || "abc";
    const rows = layer === "abc"
      ? [
        "1234567890".split(""),
        "qwertyuiop".split(""),
        "asdfghjkl".split(""),
        "zxcvbnm._-".split("")
      ]
      : [
        "1234567890".split(""),
        "!@#$%^&*()".split(""),
        "-_=+[]{}\\|".split(""),
        ";:'\",.<>?/".split("")
      ];
    const uppercase = layer === "abc" && (ui.keyboardShift || ui.keyboardCaps);
    return '<div class="onscreen-keyboard" aria-label="Mock on-screen Wi-Fi keyboard">' +
      '<div class="keyboard-toolbar">' +
        '<button type="button" class="keyboard-mode' + (layer === "abc" ? " active" : "") +
        '" data-action="wifi-layer" data-layer="abc" aria-pressed="' + (layer === "abc") + '">ABC</button>' +
        '<button type="button" class="keyboard-mode' + (layer === "123" ? " active" : "") +
        '" data-action="wifi-layer" data-layer="123" aria-pressed="' + (layer === "123") + '">?123</button>' +
        '<button type="button" class="keyboard-mode' + (ui.keyboardShift ? " active" : "") +
        '" data-action="wifi-shift" aria-pressed="' + ui.keyboardShift + '">⇧ Shift</button>' +
        '<button type="button" class="keyboard-mode' + (ui.keyboardCaps ? " active" : "") +
        '" data-action="wifi-caps" aria-pressed="' + ui.keyboardCaps + '">Caps</button>' +
      "</div>" +
      rows.map(function (row) {
        return '<div class="keyboard-row">' + row.map(function (key) {
          const value = uppercase ? key.toUpperCase() : key;
          return '<button type="button" class="keyboard-key" data-action="wifi-key" data-key="' +
            esc(value) + '">' + esc(value) + "</button>";
        }).join("") + "</div>";
      }).join("") +
      '<div class="keyboard-actions">' +
        '<button type="button" class="mock-action keyboard-wide" data-action="wifi-key" data-key=" ">Space</button>' +
        '<button type="button" class="mock-action" data-action="wifi-backspace">⌫</button>' +
        '<button type="button" class="mock-action" data-action="wifi-clear">Clear</button>' +
      "</div></div>";
  }

  function networkMarkup() {
    const ui = state.networkUi;
    const selected = ui.selectedSsid
      ? state.networks.find(function (network) { return network.ssid === ui.selectedSsid; })
      : null;
    const wifiConnected = state.wifi.connected;
    let currentBody = "";
    if (ui.phase === "connecting") {
      currentBody =
        '<div class="network-current connecting"><span class="network-spinner"></span>' +
        "<div><strong>Connecting to " + esc(ui.selectedSsid || "network") + "</strong>" +
        "<small>Retaining previous profile until association, IPv4, and route verify…</small></div></div>";
    } else {
      currentBody =
        '<div class="network-current' + (wifiConnected ? " connected" : "") + '">' +
          '<span class="network-current-icon">⌁</span>' +
          "<div><strong>" + (wifiConnected ? esc(state.wifi.ssid) : "Wi-Fi disconnected") + "</strong>" +
          "<small>" + (wifiConnected
            ? "Connected · " + esc(state.wifi.address)
            : "No active address") + "</small></div>" +
          (wifiConnected
            ? signalBars(state.wifi.signalPercent) + badge("UP", "good")
            : badge("DOWN", "warn")) +
        "</div>";
    }
    const currentActions = ui.phase === "connecting"
      ? ""
      : '<div class="button-row two">' +
          (wifiConnected
            ? '<button type="button" class="mock-action danger" data-action="wifi-disconnect">Disconnect current Wi-Fi</button>'
            : '<button type="button" class="mock-action primary" data-action="wifi-reconnect">Reconnect last saved network</button>') +
          '<button type="button" class="mock-action" data-action="wifi-scan"' +
          (ui.scanning ? " disabled" : "") + ">" + (ui.scanning ? "Scanning…" : "Scan / Refresh") + "</button>" +
        "</div>";

    let content;
    if (ui.phase === "failed") {
      content =
        '<div class="feature-strip danger"><b>Connection failed.</b> ' +
        esc(ui.message) + "</div>" +
        panelHtml("AVAILABLE NETWORKS", "Choose another network",
          '<div class="network-list">' + state.networks.map(function (network) {
            return networkRowMarkup(network);
          }).join("") + "</div>" +
          '<button type="button" class="mock-action" data-action="wifi-choose-another">Return to scan results</button>');
    } else if (ui.phase === "password" && selected) {
      const masked = ui.showPassword
        ? esc(ui.password)
        : "•".repeat(ui.password.length);
      content = panelHtml("SECURED NETWORK", selected.ssid,
        '<div class="password-label">Wi-Fi password</div>' +
        '<div class="password-display' + (ui.password ? " has-value" : "") + '">' +
          '<span>' + (ui.password ? masked : "Enter at least 8 characters") + "</span>" +
          '<button type="button" class="password-toggle" data-action="wifi-toggle-password">' +
          (ui.showPassword ? "Hide" : "Show") + "</button></div>" +
        wifiKeyboardMarkup() +
        '<div class="button-row two password-actions">' +
          '<button type="button" class="mock-action primary" data-action="wifi-connect-selected"' +
          (ui.password.length >= 8 ? "" : " disabled") + ">Connect</button>" +
          '<button type="button" class="mock-action" data-action="wifi-cancel-password">Cancel</button>' +
        "</div>" +
        '<p class="panel-note">Simulation: any password of 8+ characters succeeds. Passwords are case-sensitive and never logged or returned.</p>');
    } else {
      content = panelHtml("AVAILABLE NETWORKS", "Scan results",
        (ui.scanning
          ? '<div class="network-scanning"><span class="network-spinner"></span>Scanning for Wi-Fi networks…</div>'
          : '<div class="network-list">' + state.networks.map(function (network) {
              return networkRowMarkup(network);
            }).join("") + "</div>") +
        '<p class="panel-note">Saved networks connect directly. New secured networks open the on-screen keyboard. <b>LabFallback</b> simulates a failed connection and rollback for the demo.</p>');
    }

    return '<section class="feature-page">' +
      pageIntro("SYSTEM / NETWORK", "Wi-Fi & Networks",
        "Current connectivity, saved networks, and safe network switching.",
        badge(ui.phase === "connecting"
          ? "CONNECTING"
          : wifiConnected ? state.wifi.ssid : "DISCONNECTED",
          ui.phase === "connecting" ? "warn" : wifiConnected ? "good" : "warn")) +
      panelHtml("CURRENT WI-FI", "Active connection", currentBody + currentActions) +
      content +
      panelHtml("ETHERNET", "Wired profile",
        '<div class="network-current' + (state.ethernet.carrier ? " connected" : "") + '">' +
          '<span class="network-current-icon">⌘</span><div><strong>' +
          esc(state.ethernet.name) + "</strong><small>No carrier · configured " +
          esc(state.ethernet.configuredAddress) + "</small></div>" +
          badge("DOWN", "warn") + "</div>") +
      stripHtml("A failed Wi-Fi change restores the previous connection. Passwords stay out of logs, support bundles, and HMI snapshots.", "warn") +
      "</section>";
  }

  function networkRowMarkup(network) {
    const connected = state.wifi.connected && state.wifi.ssid === network.ssid;
    return '<button type="button" class="network-row' + (connected ? " connected" : "") +
      '" data-action="wifi-select" data-ssid="' + esc(network.ssid) + '">' +
      '<span class="network-row-icon">' + (network.secured ? "▣" : "▢") + "</span>" +
      '<span class="network-row-copy"><strong>' + esc(network.ssid) + "</strong><small>" +
      (connected ? "Connected · " + esc(state.wifi.address) :
        network.saved ? "Saved network" : network.secured ? "Secured · password required" : "Open network") +
      "</small></span>" +
      '<span class="network-row-side">' + (network.saved ? badge("SAVED", "blue") : "") +
      signalBars(network.signal) + '<span class="chevron">›</span></span></button>';
  }

  function systemMarkup() {
    const brightnessPercent = Math.round((state.brightness / 31) * 100);
    const active = allItems().find(isActivePrint);
    const powerBlocked = active
      ? "Finish or stop \u201c" + active.name + "\u201d before restarting or powering off the Pi."
      : state.controller.state !== "Idle"
        ? "Controller must be Idle before restarting or powering off the Pi."
        : "";
    const splashChoices = [0, 1, 5, 10, 30];
    const offChoices = [0, 1, 5, 15, 30, 60];
    const wifiTitle = state.wifi.connected
      ? state.wifi.ssid + " · Connected"
      : "Disconnected";
    const wifiAddress = state.wifi.connected
      ? state.wifi.address
      : "No active address";
    const ethernetTitle = state.ethernet.carrier
      ? state.ethernet.name + " · Link up"
      : state.ethernet.name + " · No carrier";
    const ethernetAddress = state.ethernet.carrier
      ? state.ethernet.activeAddress
      : "Configured " + state.ethernet.configuredAddress;
    return '<section class="feature-page">' +
      pageIntro("PI AND CONNECTION HEALTH", "System",
        "Connectivity, controller diagnostics, display behavior, and safe Pi power actions.",
        badge("SIMULATION", "warn")) +
      panelHtml("CONNECTION HEALTH", "Controller and services",
        '<button type="button" class="health-network-row" data-action="nav" data-target="network">' +
          '<span class="health-network-icon">⌁</span><span class="health-network-copy">' +
          "<small>WI-FI</small><strong>" + esc(wifiTitle) + "</strong><span>" +
          esc(wifiAddress) + '</span></span><span class="health-network-side">' +
          badge(state.wifi.connected ? "UP" : "DOWN", state.wifi.connected ? "good" : "warn") +
          '<span class="chevron">›</span></span></button>' +
        '<button type="button" class="health-network-row" data-action="nav" data-target="network">' +
          '<span class="health-network-icon">⌘</span><span class="health-network-copy">' +
          "<small>ETHERNET</small><strong>" + esc(ethernetTitle) + "</strong><span>" +
          esc(ethernetAddress) + '</span></span><span class="health-network-side">' +
          badge(state.ethernet.carrier ? "UP" : "DOWN", state.ethernet.carrier ? "good" : "warn") +
          '<span class="chevron">›</span></span></button>' +
        '<div class="key-value-list connection-services">' +
          '<div><span>RP23CNC</span><strong>' + esc(state.controller.state) +
          ' · status fresh</strong></div>' +
          '<div><span>ESP32-P4 camera</span><strong>Disabled</strong></div>' +
          '<div><span>Windows analysis</span><strong>Offline</strong></div>' +
          '<div><span>Controller ownership</span><strong>Read-only simulation</strong></div>' +
          '<div><span>Emergency stop</span><strong>External physical circuit</strong></div>' +
        "</div>" +
        navCard("diagnostics", "⌁", "Controller & sender diagnostics",
          "grblHAL state, positions, overrides, inputs, and sender health")) +
      panelHtml("DISPLAY", "Brightness",
        '<div class="setting-line"><span>Panel brightness</span><strong>' +
        brightnessPercent + "%</strong></div>" +
        '<div class="mock-progress gold"><i style="width:' + brightnessPercent + '%"></i></div>' +
        '<div class="choice-row four">' +
          [8, 16, 23, 31].map(function (value) {
            return choiceButton(
              Math.round((value / 31) * 100) + "%",
              "set-brightness",
              String(value),
              state.brightness === value);
          }).join("") +
        "</div>") +
      panelHtml("TOUCH-RESUME SPLASH", "Inactivity stage 1",
        '<p class="panel-note">After this idle period, the branded splash covers the current page; touch returns to that page.</p>' +
        '<div class="choice-row five">' +
          splashChoices.map(function (value) {
            return choiceButton(
              value === 0 ? "Off" : value + "m",
              "set-splash",
              String(value),
              state.splashMinutes === value,
              !allowedSplash(value, state.screenOffMinutes));
          }).join("") +
        "</div>") +
      panelHtml("SCREEN POWER OFF", "Inactivity stage 2",
        '<p class="panel-note">After this idle period, the panel and backlight turn off. Touch wakes directly to the current page.</p>' +
        '<div class="choice-row six">' +
          offChoices.map(function (value) {
            return choiceButton(
              value === 0 ? "Off" : value + "m",
              "set-screen-off",
              String(value),
              state.screenOffMinutes === value,
              !allowedScreenOff(value, state.splashMinutes));
          }).join("") +
        "</div>") +
      '<div class="inactivity-summary"><b>Inactivity:</b> Splash ' +
        (state.splashMinutes ? state.splashMinutes + " min" : "Off") +
        " → Screen " + (state.screenOffMinutes ? state.screenOffMinutes + " min" : "Off") +
        " → Touch resumes the current page</div>" +
      panelHtml("SYSTEM POWER", "Raspberry Pi only",
        (powerBlocked
          ? '<div class="feature-strip warn"><b>Host power locked.</b> ' + esc(powerBlocked) + "</div>"
          : '<p class="panel-note">Restart and power off require confirmation. The controller is Idle and no print is active.</p>') +
        '<div class="button-row two"><button type="button" class="mock-action primary" data-action="mock-restart"' +
        (powerBlocked ? " disabled" : "") + '>Restart Pi</button>' +
        '<button type="button" class="mock-action danger" data-action="mock-poweroff"' +
        (powerBlocked ? " disabled" : "") + '>Power off Pi</button></div>') +
      "</section>";
  }

  function diagnosticsMarkup() {
    refreshControllerStatus();
    const controller = state.controller;
    const active = allItems().find(isActivePrint);
    const machineX = (state.positions.X - 232.1).toFixed(1);
    const machineY = (state.positions.Y - 270.0).toFixed(1);
    const machineA = (state.positions.A + 5606.0).toFixed(1);
    return '<section class="feature-page diagnostics-page">' +
      pageIntro("SENDER / GRBLHAL", "Controller & sender",
        "Read-only status the HMI can use without creating a second motion authority.",
        badge(controller.linkFresh ? "LIVE · FRESH" : "STALE", controller.linkFresh ? "good" : "warn")) +
      panelHtml("LINK & OWNERSHIP", "Single-authority supervisor",
        '<div class="key-value-list">' +
          '<div><span>Sender service</span><strong>Converter V2 sender · loopback</strong></div>' +
          '<div><span>Mutation owner</span><strong>' +
          (active ? "HMI · active print lease" : "No job lease held") + "</strong></div>" +
          '<div><span>Controller probe</span><strong>10.10.10.2:23 · fresh ' +
          Number(controller.statusAgeSeconds).toFixed(1) + " s ago</strong></div>" +
          '<div><span>Event stream</span><strong>Mock SSE · sequence 42 · healthy</strong></div>' +
          '<div><span>Safety authority</span><strong>Simulation only</strong></div>' +
        "</div>") +
      panelHtml("RP23CNC / GRBLHAL", "Reported controller state",
        '<div class="key-value-list">' +
          '<div><span>Controller</span><strong>' + esc(controller.state) + "</strong></div>" +
          '<div><span>Firmware / board</span><strong>' + esc(controller.firmware) +
          " · " + esc(controller.board) + "</strong></div>" +
          '<div><span>Work frame</span><strong>' +
          (controller.frameReady ? "G54 registered" : "Unverified") + "</strong></div>" +
          '<div><span>Work position (WPos)</span><strong>X ' +
          state.positions.X.toFixed(1) + " · Y " + state.positions.Y.toFixed(1) +
          " · A " + state.positions.A.toFixed(1) + "°</strong></div>" +
          '<div><span>Machine position (MPos)</span><strong>X ' + machineX +
          " · Y " + machineY + " · A " + machineA + "°</strong></div>" +
          '<div><span>Feed override</span><strong>Requested ' + state.feedOverride +
          "% · controller " + state.feedOverride + "%</strong></div>" +
          '<div><span>Reported feed</span><strong>' + controller.feedRate +
          " mm/min</strong></div>" +
          '<div><span>Planner / RX buffers</span><strong>' + controller.bufferAvailable +
          " free · " + controller.rxQueue + " queued</strong></div>" +
          '<div><span>Alarm</span><strong>' + (controller.alarm
            ? esc(controller.alarm) : "None") + "</strong></div>" +
        "</div>") +
      panelHtml("INPUTS & SAFETY EVIDENCE", "Observed and supervisor-confirmed state",
        '<div class="diagnostic-chip-grid">' +
          '<span class="diag-chip good"><b>X limit</b>Released</span>' +
          '<span class="diag-chip good"><b>Y limit</b>Released</span>' +
          '<span class="diag-chip good"><b>Probe</b>Inactive</span>' +
          '<span class="diag-chip good"><b>E-stop circuit</b>Armed</span>' +
          '<span class="diag-chip ' + (controller.homed ? "good" : "warn") +
          '"><b>X/Y homed</b>' + (controller.homed ? "H:1,3" : "Not homed") + "</span>" +
          '<span class="diag-chip good"><b>Soft limits</b>Enabled</span>' +
          '<span class="diag-chip ' + (controller.penClear ? "good" : "warn") +
          '"><b>Pen clearance</b>' + (controller.penClear ? "Verified" : "Cycling") + "</span>" +
          '<span class="diag-chip good"><b>Control lease</b>' +
          (active ? "HMI" : "None") + "</span>" +
        "</div>" +
        '<p class="panel-note">Pn inputs are raw RP23CNC observations. Pen clearance requires the verified ' +
        "supervisor/toolhead handshake, not a guess from M5 or controller Idle.</p>") +
      panelHtml("RECOVERY & DIAGNOSTICS", "Guarded recovery",
        (controller.alarm
          ? '<div class="feature-strip danger"><b>Alarm active.</b> ' +
            esc(controller.alarm) + " Clear the condition, inspect the machine, then use reviewed recovery.</div>"
          : '<div class="feature-strip safe"><b>No active alarm.</b> Generic Reset, Unlock, raw console, and arbitrary G-code are intentionally not exposed.</div>') +
        '<p class="panel-note">Stop is terminal for the current job. Recovery never auto-resumes: review the machine, mark safe, then validate and preflight again.</p>' +
        '<div class="button-row two"><button type="button" class="mock-action primary" data-action="diagnostics-refresh">Refresh status</button>' +
        '<button type="button" class="mock-action" data-action="diagnostics-export">Export support bundle</button></div>') +
      panelHtml("STORAGE & INTEGRITY", "Sender supervisor",
        '<div class="metric-card-grid">' +
          '<div class="metric-card"><small>Rolling queue</small><strong>' +
          allItems().length + " / " + QUEUE_RETENTION_LIMIT + "</strong></div>" +
          '<div class="metric-card"><small>Integrity</small><strong>Verified</strong></div>' +
          '<div class="metric-card"><small>Quarantined</small><strong>0</strong></div>' +
          '<div class="metric-card"><small>Last check</small><strong>Just now</strong></div>' +
        "</div>") +
      "</section>";
  }

  function dialogMarkup() {
    const dialog = state.dialog;
    if (!dialog) return "";
    let title = "";
    let copy = "";
    let warning = "";
    let confirmLabel = "Confirm";
    let confirmClass = "mock-action danger";
    if (dialog.kind === "stop") {
      const item = findItem(dialog.itemId);
      title = "Stop and reset this print?";
      copy = "This ends \u201c" + (item ? item.name : "the active print") +
        "\u201d and returns the controller to Idle. The job cannot resume; recovery requires review, validation, and preflight again.";
      warning = "Physical emergency stop is a separate hardware circuit and must always remain accessible.";
      confirmLabel = "Stop & reset";
    } else if (dialog.kind === "pen-home") {
      title = "Run Home + Register?";
      copy = "Controller macro G65 P113 clears the pen, homes X/Y, performs magnetic G54 registration, and establishes the A reference.";
      warning = "Requires Idle and no active print. Motion starts only after confirmation.";
      confirmLabel = "Run Home + Register";
      confirmClass = "mock-action primary";
    } else if (dialog.kind === "pen-park") {
      title = "Run Pen Up + Park?";
      copy = "Controller macro G65 P116 clears the pen, requests full retract, homes X/Y, and parks off the bed.";
      warning = "Requires Idle and no active print. Motion starts only after confirmation.";
      confirmLabel = "Run Pen Up + Park";
      confirmClass = "mock-action primary";
    }
    return '<div class="dialog-backdrop">' +
      '<section class="confirm-dialog" role="dialog" aria-modal="true" aria-labelledby="confirm-title">' +
      '<span class="dialog-kicker">CONFIRM PROTECTED ACTION · SIMULATION</span>' +
      '<h2 id="confirm-title">' + esc(title) + "</h2>" +
      "<p>" + esc(copy) + "</p>" +
      '<div class="dialog-warning">' + esc(warning) + "</div>" +
      '<div class="button-row two"><button type="button" class="mock-action" data-action="close-dialog">Cancel</button>' +
      '<button type="button" class="' + confirmClass + '" data-action="confirm-dialog">' +
      esc(confirmLabel) + "</button></div></section></div>";
  }

  function render() {
    const app = document.getElementById("app");
    pruneQueueItems(state);
    refreshControllerStatus();
    const previousView = app.querySelector(".view");
    const previousScroll = previousView ? previousView.scrollTop : 0;
    const sameScreen = lastRenderedScreen === state.screen;
    app.className = "hmi-shell variant-" + variant;
    let content;
    if (state.screen === "home") content = homeMarkup();
    else if (state.screen === "explorer") content = explorerMarkup();
    else if (state.screen === "package") content = packageMarkup();
    else if (state.screen === "single") content = singleMarkup();
    else content = ({
      jog: jogMarkup,
      tools: toolsMarkup,
      register: registerMarkup,
      fiducials: fiducialsMarkup,
      camera: cameraMarkup,
      pen: penMarkup,
      frames: framesMarkup,
      inspect: inspectMarkup,
      scan: scanMarkup,
      sync: syncMarkup,
      results: resultsMarkup,
      profiles: profilesMarkup,
      system: systemMarkup,
      diagnostics: diagnosticsMarkup,
      network: networkMarkup
    }[state.screen] || homeMarkup)();
    app.innerHTML = topBar() +
      '<main class="view">' + content + "</main>" +
      persistentStatusDock() +
      (state.toast ? '<div class="mock-toast" role="status">' + esc(state.toast) + "</div>" : "") +
      dialogMarkup();
    const nextView = app.querySelector(".view");
    if (nextView) nextView.scrollTop = sameScreen ? previousScroll : 0;
    lastRenderedScreen = state.screen;
    const completeButton = document.getElementById("mock-complete");
    if (completeButton) {
      const activeRuntime = activeRuntimes().find(function (runtime) {
        return runtime.status === "Running";
      });
      const canFinish = canFinishActiveProgram();
      completeButton.disabled = !canFinish;
      completeButton.textContent = activeRuntime && activeRuntime.kind === "package"
        ? "Finish channel"
        : activeRuntime ? "Finish program" : "Finish active";
    }
  }

  function handleClick(event) {
    const trigger = event.target.closest("[data-action]");
    if (!trigger) return;
    const action = trigger.dataset.action;
    if (action === "back") back();
    else if (action === "home") goHome();
    else if (action === "nav") {
      const target = trigger.dataset.target || "explorer";
      if (target !== state.screen) push(target);
    }
    else if (action === "open") openItem(findItem(trigger.dataset.id));
    else if (action === "filter") {
      state.filter = trigger.dataset.filter || "all";
      render();
    } else if (action === "select-channel") selectChannel(trigger.dataset.channel);
    else if (action === "start") startSelected();
    else if (action === "pause") pauseSelected();
    else if (action === "request-stop") {
      const info = loadedProgramInfo();
      if (info.itemState !== "Running" && info.itemState !== "Held") return;
      state.dialog = { kind: "stop", itemId: state.loadedItemId };
      render();
    } else if (action === "close-dialog") {
      state.dialog = null;
      render();
    } else if (action === "confirm-dialog") {
      const dialog = state.dialog;
      state.dialog = null;
      if (!dialog) return;
      if (dialog.kind === "stop") {
        stopSelected();
      } else if (dialog.kind === "pen-home") {
        state.positions = { X: 0, Y: 0, A: 0 };
        state.regIndex = 5;
        state.controller.frameReady = true;
        state.controller.homed = true;
        state.controller.penClear = true;
        toast("Home + Register simulation complete: G54 X0 Y0 A0.");
      } else if (dialog.kind === "pen-park") {
        state.positions = { X: 180, Y: 180, A: 0 };
        state.controller.homed = true;
        state.controller.penClear = true;
        toast("Pen Up + Park simulation complete.");
      }
    } else if (action === "feed-step") {
      const info = loadedProgramInfo();
      if (info.itemState !== "Running" && info.itemState !== "Held") return;
      const delta = Number(trigger.dataset.value || 0);
      state.feedOverride = clamp(state.feedOverride + delta, 10, 200);
      toast("Feed override " + state.feedOverride + "% (controller-compatible step).");
    } else if (action === "feed-reset") {
      const info = loadedProgramInfo();
      if (info.itemState !== "Running" && info.itemState !== "Held") return;
      state.feedOverride = 100;
      toast("Feed override reset to 100%.");
    } else if (action === "set-jog-system") {
      state.jogSystem = trigger.dataset.value;
      if (state.jogSystem === "rotary" && state.jogStep < 0.1) state.jogStep = 0.1;
      render();
    } else if (action === "set-jog-step") {
      state.jogStep = Number(trigger.dataset.value);
      render();
    } else if (action === "jog") {
      applyJog(trigger.dataset.dir);
    } else if (action === "advance-registration") {
      state.regIndex = state.regIndex >= 5 ? 0 : state.regIndex + 1;
      toast(state.regIndex === 0
        ? "Registration mock reset."
        : "Registration mock step " + state.regIndex + " of 5.");
    } else if (action === "scan-fiducials") {
      state.regIndex = 5;
      toast("Fiducial ring mock scan complete: 20 / 20.");
    } else if (action === "set-camera-mode") {
      state.cameraMode = trigger.dataset.value;
      render();
    } else if (action === "request-pen-home") {
      state.dialog = { kind: "pen-home" };
      render();
    } else if (action === "request-pen-park") {
      state.dialog = { kind: "pen-park" };
      render();
    } else if (action === "advance-scan") {
      state.scanProgress = Math.min(100, state.scanProgress + 17);
      toast("Inspection scan mock: " + state.scanProgress + "%.");
    } else if (action === "reset-scan") {
      state.scanProgress = 0;
      render();
    } else if (action === "sync-retry") {
      toast("Windows sync retry requested.");
    } else if (action === "sync-cancel") {
      toast("Cancellation requires an explicit revert confirmation.");
    } else if (action === "sync-finalize") {
      toast("Inspection package finalized.");
    } else if (action === "set-brightness") {
      state.brightness = Number(trigger.dataset.value);
      toast("Mock brightness set to " + Math.round((state.brightness / 31) * 100) + "%.");
    } else if (action === "set-splash") {
      const value = Number(trigger.dataset.value);
      if (!allowedSplash(value, state.screenOffMinutes)) {
        toast("Splash timeout cannot exceed screen power off.");
        return;
      }
      state.splashMinutes = value;
      toast(value === 0 ? "Mock splash timeout disabled." : "Mock splash timeout: " + value + " min.");
    } else if (action === "set-screen-off") {
      const value = Number(trigger.dataset.value);
      if (!allowedScreenOff(value, state.splashMinutes)) {
        toast("Screen power off cannot be shorter than splash timeout.");
        return;
      }
      state.screenOffMinutes = value;
      toast(value === 0 ? "Mock screen power off disabled." : "Mock screen power off: " + value + " min.");
    } else if (action === "mock-restart") {
      toast("Restarting the Pi requires confirmation.");
    } else if (action === "mock-poweroff") {
      toast("Powering off the Pi requires confirmation.");
    } else if (action === "diagnostics-refresh") {
      state.controller.statusAgeSeconds = 0.2;
      toast("Controller status refreshed from the mock supervisor.");
    } else if (action === "diagnostics-export") {
      toast("Support bundle ready: diagnostics, status, and redacted logs only.");
    } else if (action === "wifi-scan") {
      if (state.networkUi.scanning) return;
      state.networkUi.scanning = true;
      render();
      window.setTimeout(function () {
        state.networkUi.scanning = false;
        if (state.screen === "network") render();
        toast("Mock scan complete: " + state.networks.length + " networks found.");
      }, 700);
    } else if (action === "wifi-select") {
      selectWifiNetwork(trigger.dataset.ssid);
    } else if (action === "wifi-disconnect") {
      if (!state.wifi.connected) return;
      state.networkUi.previousWifi = clone(state.wifi);
      state.wifi.connected = false;
      state.wifi.address = "";
      state.networks.forEach(function (network) { network.connected = false; });
      state.networkUi.phase = "idle";
      state.networkUi.selectedSsid = null;
      state.networkUi.password = "";
      state.networkUi.showPassword = false;
      state.networkUi.keyboardLayer = "abc";
      state.networkUi.keyboardShift = false;
      state.networkUi.keyboardCaps = false;
      render();
      toast("Mock Wi-Fi disconnected. Ethernet status is unchanged.");
    } else if (action === "wifi-reconnect") {
      const previous = state.networkUi.previousWifi;
      const network = previous
        ? state.networks.find(function (entry) { return entry.ssid === previous.ssid; })
        : null;
      if (!network) {
        toast("Choose a saved or available network.");
        return;
      }
      beginWifiConnect(network);
    } else if (action === "wifi-layer") {
      state.networkUi.keyboardLayer = trigger.dataset.layer || "abc";
      state.networkUi.keyboardShift = false;
      render();
    } else if (action === "wifi-shift") {
      if (state.networkUi.keyboardCaps) state.networkUi.keyboardCaps = false;
      state.networkUi.keyboardShift = !state.networkUi.keyboardShift;
      render();
    } else if (action === "wifi-caps") {
      state.networkUi.keyboardCaps = !state.networkUi.keyboardCaps;
      state.networkUi.keyboardShift = false;
      render();
    } else if (action === "wifi-key") {
      if (state.networkUi.phase !== "password") return;
      if (state.networkUi.password.length < 63) {
        state.networkUi.password += trigger.dataset.key || "";
      }
      if (state.networkUi.keyboardShift && !state.networkUi.keyboardCaps) {
        state.networkUi.keyboardShift = false;
      }
      render();
    } else if (action === "wifi-backspace") {
      state.networkUi.password = state.networkUi.password.slice(0, -1);
      render();
    } else if (action === "wifi-clear") {
      state.networkUi.password = "";
      render();
    } else if (action === "wifi-toggle-password") {
      state.networkUi.showPassword = !state.networkUi.showPassword;
      render();
    } else if (action === "wifi-cancel-password") {
      state.networkUi.phase = "idle";
      state.networkUi.selectedSsid = null;
      state.networkUi.password = "";
      state.networkUi.showPassword = false;
      state.networkUi.keyboardLayer = "abc";
      state.networkUi.keyboardShift = false;
      state.networkUi.keyboardCaps = false;
      render();
    } else if (action === "wifi-connect-selected") {
      const network = state.networks.find(function (entry) {
        return entry.ssid === state.networkUi.selectedSsid;
      });
      if (!network || state.networkUi.password.length < 8) {
        toast("Enter at least 8 characters for the mock password.");
        return;
      }
      beginWifiConnect(network);
    } else if (action === "wifi-choose-another") {
      state.networkUi.phase = "idle";
      state.networkUi.selectedSsid = null;
      state.networkUi.message = "";
      state.networkUi.keyboardLayer = "abc";
      state.networkUi.keyboardShift = false;
      state.networkUi.keyboardCaps = false;
      render();
    }
  }

  function applyJog(direction) {
    const blocked = jogBlockReason();
    if (blocked) {
      toast(blocked);
      return;
    }
    const step = state.jogStep;
    if (state.jogSystem === "pen") {
      if (direction === "up") state.positions.Y += step;
      if (direction === "down") state.positions.Y -= step;
      if (direction === "left") state.positions.X -= step;
      if (direction === "right") state.positions.X += step;
    } else {
      if (direction === "left") state.positions.A -= step;
      if (direction === "right") state.positions.A += step;
    }
    toast("Jog: " + direction + " " + step +
      (state.jogSystem === "rotary" ? "°" : " mm") + ".");
  }

  function beginWifiConnect(network) {
    const ui = state.networkUi;
    ui.previousWifi = clone(state.wifi);
    ui.selectedSsid = network.ssid;
    ui.phase = "connecting";
    ui.message = "";
    render();
    window.setTimeout(function () {
      const currentUi = state.networkUi;
      if (currentUi.phase !== "connecting" ||
          currentUi.selectedSsid !== network.ssid) {
        return;
      }
      const current = state.networks.find(function (entry) {
        return entry.ssid === network.ssid;
      });
      if (!current) return;
      if (current.outcome === "failure") {
        const previous = currentUi.previousWifi;
        state.wifi = previous && previous.connected
          ? clone(previous)
          : { connected: false, ssid: "", address: "", signalPercent: 0 };
        state.networks.forEach(function (entry) {
          entry.connected = state.wifi.connected &&
            entry.ssid === state.wifi.ssid;
        });
        currentUi.phase = "failed";
        currentUi.message = "Could not connect to " + current.ssid + ". " +
          (state.wifi.connected
            ? "Restored " + state.wifi.ssid + " · " + state.wifi.address + "."
            : "No previous connection was active.");
        render();
        return;
      }
      const address = current.address || "192.168.7.142/22";
      state.wifi = {
        connected: true,
        ssid: current.ssid,
        address: address,
        signalPercent: current.signal
      };
      current.saved = true;
      state.networks.forEach(function (entry) {
        entry.connected = entry.ssid === current.ssid;
      });
      currentUi.phase = "idle";
      currentUi.selectedSsid = null;
      currentUi.password = "";
      currentUi.showPassword = false;
      currentUi.keyboardLayer = "abc";
      currentUi.keyboardShift = false;
      currentUi.keyboardCaps = false;
      currentUi.message = "";
      render();
      toast("Connected to " + current.ssid + " · " + address + ".");
    }, 850);
  }

  function selectWifiNetwork(ssid) {
    if (state.networkUi.phase === "connecting") return;
    const network = state.networks.find(function (entry) {
      return entry.ssid === ssid;
    });
    if (!network) return;
    if (state.wifi.connected && state.wifi.ssid === ssid) {
      toast("Already connected to " + ssid + ".");
      return;
    }
    if (network.saved) {
      beginWifiConnect(network);
      return;
    }
    state.networkUi.selectedSsid = ssid;
    state.networkUi.password = "";
    state.networkUi.showPassword = false;
    state.networkUi.keyboardLayer = "abc";
    state.networkUi.keyboardShift = false;
    state.networkUi.keyboardCaps = false;
    state.networkUi.phase = "password";
    render();
  }

  function initSwitcher() {
    const scenarioSelect = document.getElementById("scenario-select");
    Object.keys(window.HMI_MOCKUP_SCENARIOS).forEach(function (key) {
      const option = document.createElement("option");
      option.value = key;
      option.textContent = window.HMI_MOCKUP_SCENARIOS[key].label;
      scenarioSelect.appendChild(option);
    });
    scenarioSelect.value = scenarioKey;
    scenarioSelect.addEventListener("change", function () {
      scenarioKey = scenarioSelect.value;
      state = initialState();
      setUrl();
      updateSwitcher();
      render();
    });
    document.getElementById("variant-prev").addEventListener("click", function () {
      cycleVariant(-1);
    });
    document.getElementById("variant-next").addEventListener("click", function () {
      cycleVariant(1);
    });
    document.getElementById("mock-complete").addEventListener("click", finishActiveProgram);
    document.getElementById("mock-reset").addEventListener("click", function () {
      state = initialState();
      render();
      toast("Mock state reset.");
    });
    document.addEventListener("keydown", function (event) {
      if (event.key === "Escape" && state.dialog) {
        state.dialog = null;
        render();
        return;
      }
      const tag = (event.target && event.target.tagName || "").toLowerCase();
      if (tag === "button" && event.target.classList.contains("filter-chip") &&
          (event.key === "ArrowLeft" || event.key === "ArrowRight")) {
        const chips = Array.from(document.querySelectorAll(".filter-chip"));
        const index = chips.indexOf(event.target);
        const next = event.key === "ArrowRight"
          ? chips[(index + 1) % chips.length]
          : chips[(index + chips.length - 1) % chips.length];
        if (next) {
          next.click();
          document.querySelector('.filter-chip[aria-selected="true"]').focus();
        }
        return;
      }
      if (tag === "input" || tag === "select" || tag === "textarea" ||
          tag === "button" || tag === "a") return;
      if (event.key === "ArrowLeft") cycleVariant(-1);
      if (event.key === "ArrowRight") cycleVariant(1);
    });
  }

  state = initialState();
  initSwitcher();
  updateSwitcher();
  document.getElementById("app").addEventListener("click", handleClick);
  render();
  window.setInterval(function () {
    const running = Object.values(state.runtimes).filter(function (runtime) {
      return runtime.status === "Running";
    });
    if (!running.length) return;
    const now = Date.now();
    let redraw = false;
    running.forEach(function (runtime) {
      if (advanceRuntime(runtime, now)) {
        completeRuntime(runtime, true);
        redraw = true;
      }
    });
    if (redraw) render();
    else updateLiveDisplays();
  }, 250);
})();
