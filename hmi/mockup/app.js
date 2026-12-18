(function () {
  "use strict";

  const CHANNELS = ["Y", "C", "M", "K"];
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
      description: "Newest-first G-code files, packages, and past prints",
      primary: true
    },
    {
      target: "jog",
      icon: "✥",
      title: "Jog",
      description: "Pen X/Y, camera Z/B, and rotary A positioning"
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
  let scenarioKey = params.get("scenario") || "mixed";
  if (!window.HMI_MOCKUP_SCENARIOS[scenarioKey]) scenarioKey = "mixed";

  let state;
  let toastTimer;

  function clone(value) {
    return JSON.parse(JSON.stringify(value));
  }

  function initialState() {
    const source = clone(window.HMI_MOCKUP_SCENARIOS[scenarioKey]);
    return {
      screen: "home",
      stack: [],
      filter: "all",
      itemId: null,
      channel: null,
      toast: "",
      packages: (source.packages || []).map(syncPackage),
      singles: source.singles || []
    };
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

  function allItems() {
    return state.packages.concat(state.singles).sort(compareNewest);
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
    return months[Math.max(0, month - 1)] + " " + day;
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
      push("package", {
        itemId: item.id,
        channel: item.currentChannel || "Y"
      });
    } else {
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

  function selectChannel(channel) {
    if (!CHANNELS.includes(channel)) return;
    state.channel = channel;
    render();
  }

  function startSelected() {
    const item = findItem(state.itemId);
    if (!item) return;
    const reason = startBlockReason(item, state.channel);
    if (reason) {
      toast(reason);
      return;
    }
    if (item.kind === "single") {
      item.state = "Running";
      toast("Mock state: " + item.name + " started.");
    } else {
      item.channels[state.channel].state = "Running";
      item.printMode = "Started from package screen";
      syncPackage(item);
      toast("Mock state: " + state.channel + " started.");
    }
    render();
  }

  function pauseSelected() {
    const item = findItem(state.itemId);
    if (!item) return;
    if (item.kind === "single") {
      if (item.state !== "Running" && item.state !== "Held") return;
      item.state = item.state === "Running" ? "Held" : "Running";
    } else {
      const value = item.channels[state.channel].state;
      if (value !== "Running" && value !== "Held") return;
      item.channels[state.channel].state = value === "Running" ? "Held" : "Running";
      syncPackage(item);
    }
    toast(item.kind === "single"
      ? "Mock state: " + item.state.toLowerCase() + "."
      : "Mock state: " + state.channel + " " +
        item.channels[state.channel].state.toLowerCase() + ".");
    render();
  }

  function stopSelected() {
    const item = findItem(state.itemId);
    if (!item) return;
    if (item.kind === "single") {
      if (item.state !== "Running" && item.state !== "Held") return;
      item.state = "Stopped";
    } else {
      const value = item.channels[state.channel].state;
      if (value !== "Running" && value !== "Held") return;
      item.channels[state.channel].state = "Stopped";
      syncPackage(item);
    }
    toast("Mock state: stopped.");
    render();
  }

  function finishActiveProgram() {
    if (state.screen === "package") {
      const pkg = findItem(state.itemId);
      if (!pkg || pkg.kind !== "package") return;
      const activeChannel = CHANNELS.find(function (ch) {
        return pkg.channels[ch].state === "Running";
      });
      if (!activeChannel) {
        toast("Start the selected channel before finishing it.");
        return;
      }
      pkg.channels[activeChannel].state = "Completed";
      pkg.channels[activeChannel].progress = 100;
      syncPackage(pkg);
      state.channel = pkg.currentChannel || activeChannel;
      toast(activeChannel + " completed" +
        (pkg.currentChannel ? " — " + pkg.currentChannel + " selected." : "."));
    } else if (state.screen === "single") {
      const item = findItem(state.itemId);
      if (!item || item.state !== "Running") {
        toast("Start the single program before finishing it.");
        return;
      }
      item.state = "Completed";
      toast("Single program completed.");
    } else {
      toast("Open a running program to use the mock completion control.");
      return;
    }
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
    if (state.screen === "package") return "Active package";
    if (state.screen === "single") return "Single program";
    return {
      jog: "Jog",
      tools: "Tools",
      inspect: "Inspect",
      system: "System"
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

  function axes() {
    const active = state.screen === "package" || state.screen === "single";
    return '<div class="axes" aria-label="Machine coordinates">' +
      [["X", active ? "112.4" : "—"], ["Y", active ? "88.1" : "—"],
       ["A", active ? "43.2°" : "—"], ["Z", "—"], ["B", "—"]].map(function (axis) {
        return '<div class="axis"><small>' + axis[0] + '</small><strong>' +
          axis[1] + "</strong></div>";
      }).join("") +
      "</div>";
  }

  function homeMarkup() {
    const head = queueHead();
    const summary = head
      ? '<button type="button" class="current-package" data-action="open" ' +
          'data-id="' + esc(head.id) + '">' +
          '<span><small>CURRENT QUEUE HEAD</small><strong>' + esc(head.name) +
          "</strong></span>" +
          '<span class="current-meta">' + (head.currentChannel || "—") +
          " · " + completedChannels(head) + "/4 " +
          badge(head.state === "InProgress" ? "In progress" : head.state,
            packageStateClass(head.state)) + "</span></button>"
      : '<div class="current-package empty"><span><small>QUEUE</small><strong>No packages waiting</strong></span></div>';

    if (variant === "B") {
      return '<section class="home-screen home-b">' +
        '<div class="hero-strip"><div><span class="hero-kicker">OPERATOR CONSOLE</span>' +
        "<h2>Choose a surface</h2><p>Machine health stays in the shell; job controls live inside Packages / Run.</p></div>" +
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
      "<h2>Machine overview</h2><p>Select a work surface. No global job controls clutter other pages.</p></div>" +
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

  function explorerItems() {
    const items = allItems();
    if (state.filter === "past") {
      return items.filter(function (item) { return item.state === "Completed"; });
    }
    if (state.filter === "active") {
      return items.filter(function (item) { return item.state !== "Completed"; });
    }
    return items;
  }

  function channelDots(pkg) {
    syncPackage(pkg);
    return '<span class="mini-channels">' + CHANNELS.map(function (ch) {
      const value = pkg.channels[ch].state;
      return '<span class="mini-channel ch-' + ch + " state-" + stateClass(value) +
        '" title="' + ch + " " + esc(value) + '">' + ch + "</span>";
    }).join("") + "</span>";
  }

  function explorerRowA(item) {
    const isPackage = item.kind === "package";
    const progress = isPackage ? completedChannels(item) + "/4" : "Single";
    return '<button type="button" class="explorer-row row-a" data-action="open" data-id="' +
      esc(item.id) + '"><span class="type-box ' + (isPackage ? "package" : "single") +
      '">' + (isPackage ? "PKG" : "G") + '</span><span class="explorer-main"><strong>' +
      esc(item.name) + '</strong><span class="row-sub">' +
      (isPackage ? channelDots(item) + "<span>" + esc(item.printMode || "") + "</span>" :
        "<span>" + esc(item.motionMode || "") + " · " + Number(item.lines || 0).toLocaleString() +
        " lines</span>") + '</span></span><span class="explorer-side">' +
      badge(item.state === "InProgress" ? "In progress" : item.state,
        packageStateClass(item.state)) +
      '<span class="row-progress">' + progress + " · " + timeLabel(item.uploadedAt) +
      '</span></span><span class="chevron">›</span></button>';
  }

  function explorerRowB(item) {
    const isPackage = item.kind === "package";
    return '<button type="button" class="explorer-row row-b" data-action="open" data-id="' +
      esc(item.id) + '"><span class="ledger-time">' + timeLabel(item.uploadedAt) +
      '<small>' + dateLabel(item.uploadedAt) + '</small></span><span class="ledger-kind ' +
      (isPackage ? "package" : "single") + '">' + (isPackage ? "PACKAGE" : "G-CODE") +
      '</span><span class="ledger-main"><strong>' + esc(item.name) + '</strong><small>' +
      (isPackage ? channelDots(item) : esc(item.motionMode || "") + " · profile " +
        esc(item.profileId || "")) + '</small></span><span class="ledger-state">' +
      badge(item.state === "InProgress" ? "In progress" : item.state,
        packageStateClass(item.state)) +
      '<small>' + (isPackage ? completedChannels(item) + "/4" : "single") +
      '</small></span></button>';
  }

  function explorerRowC(item) {
    const isPackage = item.kind === "package";
    return '<button type="button" class="tree-row ' + (isPackage ? "folder" : "file") +
      '" data-action="open" data-id="' + esc(item.id) + '"><span class="tree-glyph">' +
      (isPackage ? "▾" : "├─") + '</span><span class="tree-icon">' +
      (isPackage ? "▣" : "▤") + '</span><span class="tree-main"><strong>' +
      esc(item.name) + '</strong><small>' +
      (isPackage ? channelDots(item) + " · " + completedChannels(item) + "/4" :
        esc(item.motionMode || "") + " · " + Number(item.lines || 0).toLocaleString() + " lines") +
      '</small></span><span class="tree-side">' + timeLabel(item.uploadedAt) + "<br>" +
      badge(item.state === "InProgress" ? "In progress" : item.state,
        packageStateClass(item.state)) + "</span></button>";
  }

  function explorerMarkup() {
    const items = explorerItems();
    const filters = [
      ["all", "All", allItems().length],
      ["active", "Active / queued", allItems().filter(function (item) {
        return item.state !== "Completed";
      }).length],
      ["past", "Past prints · last 10", allItems().filter(function (item) {
        return item.state === "Completed";
      }).length]
    ];
    const filterBar = '<div class="filter-bar" role="tablist">' + filters.map(function (filter) {
      return '<button type="button" role="tab" aria-selected="' +
        (state.filter === filter[0]) + '" class="filter-chip' +
        (state.filter === filter[0] ? " active" : "") +
        '" data-action="filter" data-filter="' + filter[0] + '">' +
        esc(filter[1]) + '<span>' + filter[2] + "</span></button>";
    }).join("") + "</div>";

    if (!items.length) {
      return '<section class="explorer-screen"><div class="explorer-head"><div>' +
        '<span class="eyebrow">NEWEST FIRST</span><h2>Files and packages</h2></div>' +
        badge("EMPTY", "warn") + "</div>" + filterBar +
        '<div class="empty-state"><strong>No uploaded work</strong>' +
        "<p>Upload a single G-code file or CMYK package from Converter V2 to see it here.</p></div></section>";
    }

    if (variant === "B") {
      return '<section class="explorer-screen explorer-b"><div class="explorer-head"><div>' +
        '<span class="eyebrow">DESCENDING UPLOAD TIME</span><h2>Files and packages</h2></div>' +
        badge(items.length + " items", "blue") + "</div>" + filterBar +
        '<div class="ledger-head"><span>TIME</span><span>TYPE</span><span>ITEM / DETAIL</span><span>STATE</span></div>' +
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
        '<span class="eyebrow">FILE EXPLORER</span><h2>Uploaded work</h2></div>' +
        badge(items.length + " items", "blue") + "</div>" + filterBar +
        '<div class="tree-groups">' + groups.map(function (group) {
          return '<div class="tree-group"><div class="tree-group-title"><span>▾</span>' +
            '<strong>' + esc(group.label) + '</strong><small>' + group.items.length +
            " items</small></div>" + group.items.map(explorerRowC).join("") + "</div>";
        }).join("") + "</div></section>";
    }

    return '<section class="explorer-screen explorer-a"><div class="explorer-head"><div>' +
      '<span class="eyebrow">NEWEST FIRST · DESCENDING</span><h2>Files and packages</h2></div>' +
      badge(items.length + " items", "blue") + "</div>" + filterBar +
      '<div class="explorer-list">' + items.map(explorerRowA).join("") + "</div></section>";
  }

  function previewMarkup(channel) {
    return '<div class="preview-surface ch-' + channel + '" aria-label="Mock path preview">' +
      '<svg viewBox="0 0 360 170" role="img" aria-hidden="true">' +
      '<path class="grid-line" d="M18 32H342M18 64H342M18 96H342M18 128H342"/>' +
      '<path class="wave-line" d="M20 86 C52 42 78 132 110 85 S166 40 198 87 S252 130 284 82 S325 55 342 85"/>' +
      '</svg><span>' + CHANNEL_META[channel].label + " program preview</span></div>";
  }

  function packageControls(pkg, channel) {
    const value = pkg.channels[channel].state;
    const reason = startBlockReason(pkg, channel);
    const canStart = !reason && (value === "Uploaded" || value === "Validated" || value === "Ready");
    const canToggle = value === "Running" || value === "Held";
    const canStop = value === "Running" || value === "Held";
    let note = reason;
    if (!note && value === "Running") note = channel + " is running in the mock state.";
    if (!note && value === "Held") note = channel + " is held. Resume when ready.";
    if (!note && value === "Completed") note = channel + " is already complete.";
    if (!note) note = "Eligible for a mock start request.";
    return '<div class="control-deck">' +
      '<div class="control-row">' +
        '<button type="button" class="action-button start" data-action="start"' +
          (canStart ? "" : " disabled") + ">Start " + channel + "</button>" +
        '<button type="button" class="action-button pause" data-action="pause"' +
          (canToggle ? "" : " disabled") + ">" +
          (value === "Held" ? "Resume" : "Pause") + "</button>" +
        '<button type="button" class="action-button stop" data-action="stop"' +
          (canStop ? "" : " disabled") + ">Stop</button>" +
      "</div>" +
      '<label class="feed-control"><span>FEED</span><input type="range" min="10" max="200" value="100"' +
        (canToggle ? "" : " disabled") + '><output>100%</output></label>' +
      '<p class="control-note">' + esc(note) + "</p></div>";
  }

  function packageHeader(pkg) {
    return '<div class="package-heading"><div><span class="eyebrow">' +
      esc(pkg.printMode || "Package") + " · " + esc(pkg.profileId || "") +
      "</span><h2>" + esc(pkg.name) + "</h2></div>" +
      '<div class="package-progress"><strong>' + completedChannels(pkg) +
      '<span>/4</span></strong>' + badge(pkg.state === "InProgress" ? "In progress" : pkg.state,
        packageStateClass(pkg.state)) + "</div></div>";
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
    return '<button type="button" class="' + channelClass(channel, value, selected) +
      (compact ? " compact-tile" : "") + '" data-action="select-channel" data-channel="' +
      channel + '" aria-pressed="' + selected + '"><span class="tile-channel">' + channel +
      '</span><span class="tile-label">' + CHANNEL_META[channel].label +
      '</span><small>' + esc(value) + "</small>" +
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
    const reason = startBlockReason(item, null);
    const canStart = !reason && (item.state === "Uploaded" || item.state === "Ready");
    const canToggle = item.state === "Running" || item.state === "Held";
    const canStop = canToggle;
    let note = reason;
    if (!note && item.state === "Running") note = "Program is running in the mock state.";
    if (!note && item.state === "Held") note = "Program is held. Resume when ready.";
    if (!note && item.state === "Completed") note = "Program is complete.";
    if (!note) note = "Eligible for a mock start request.";
    return '<div class="control-deck"><div class="control-row">' +
      '<button type="button" class="action-button start" data-action="start"' +
      (canStart ? "" : " disabled") + ">Start</button>" +
      '<button type="button" class="action-button pause" data-action="pause"' +
      (canToggle ? "" : " disabled") + ">" + (item.state === "Held" ? "Resume" : "Pause") + "</button>" +
      '<button type="button" class="action-button stop" data-action="stop"' +
      (canStop ? "" : " disabled") + ">Stop</button></div>" +
      '<label class="feed-control"><span>FEED</span><input type="range" min="10" max="200" value="100"' +
      (canToggle ? "" : " disabled") + '><output>100%</output></label>' +
      '<p class="control-note">' + esc(note) + "</p></div>";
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

  function placeholderMarkup(screen) {
    const content = {
      jog: {
        heading: "Manual positioning",
        copy: "The mockup keeps Jog as a separate work surface. It has no global print controls.",
        rows: ["Pen X / Y", "Camera Z / B", "Rotary A"]
      },
      tools: {
        heading: "Machine preparation",
        copy: "Setup workflows stay grouped together instead of repeating job controls.",
        rows: ["Optical registration", "Fiducial diagnostics", "Camera", "Pen, homing, and macros", "Coordinates"]
      },
      inspect: {
        heading: "Post-print workflow",
        copy: "Inspection consumes completed package output and keeps calibration separate.",
        rows: ["Scan progress", "Windows sync", "Results", "Calibration profiles"]
      },
      system: {
        heading: "System and Pi",
        copy: "Machine health lives in the persistent shell; this screen owns configuration and safe system actions.",
        rows: ["Display and Pi settings", "Network information", "Controller diagnostics", "Restart / power off"]
      }
    }[screen];
    return '<section class="placeholder-screen"><div class="section-intro"><div>' +
      '<span class="eyebrow">MOCK DESTINATION</span><h2>' + esc(content.heading) +
      "</h2><p>" + esc(content.copy) + "</p></div>" +
      badge("MOCK", "warn") + "</div>" +
      '<div class="placeholder-list">' + content.rows.map(function (row, index) {
        return '<div class="placeholder-row"><span>0' + (index + 1) + "</span><strong>" +
          esc(row) + "</strong><small>Ready for future mockup detail</small></div>";
      }).join("") + "</div></section>";
  }

  function render() {
    const app = document.getElementById("app");
    app.className = "hmi-shell variant-" + variant;
    let content;
    if (state.screen === "home") content = homeMarkup();
    else if (state.screen === "explorer") content = explorerMarkup();
    else if (state.screen === "package") content = packageMarkup();
    else if (state.screen === "single") content = singleMarkup();
    else content = placeholderMarkup(state.screen);
    app.innerHTML = topBar() + axes() + '<main class="view">' + content + "</main>" +
      (state.toast ? '<div class="mock-toast" role="status">' + esc(state.toast) + "</div>" : "");
    app.scrollTop = 0;
  }

  function handleClick(event) {
    const trigger = event.target.closest("[data-action]");
    if (!trigger) return;
    const action = trigger.dataset.action;
    if (action === "back") back();
    else if (action === "home") goHome();
    else if (action === "nav") push(trigger.dataset.target || "explorer");
    else if (action === "open") openItem(findItem(trigger.dataset.id));
    else if (action === "filter") {
      state.filter = trigger.dataset.filter || "all";
      render();
    } else if (action === "select-channel") selectChannel(trigger.dataset.channel);
    else if (action === "start") startSelected();
    else if (action === "pause") pauseSelected();
    else if (action === "stop") stopSelected();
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
      const tag = (event.target && event.target.tagName || "").toLowerCase();
      if (tag === "input" || tag === "select" || tag === "textarea") return;
      if (event.key === "ArrowLeft") cycleVariant(-1);
      if (event.key === "ArrowRight") cycleVariant(1);
    });
  }

  state = initialState();
  initSwitcher();
  updateSwitcher();
  document.getElementById("app").addEventListener("click", handleClick);
  render();
})();
