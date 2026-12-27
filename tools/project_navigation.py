"""Build the reader indexes from tracked documents, without changing source records."""
from collections import defaultdict
from pathlib import Path
import re
import subprocess

REPO = "https://github.com/kevin-chase-claypool/converter"
HOME = f"[Project index]({REPO}#project-index)"
FORMATS = {".md", ".pdf", ".html", ".htm", ".txt", ".xlsx", ".docx", ".pptx"}
INTERNAL = {"AGENTS.md", "CLAUDE.md", "ONTOLY_PROMPT.md", "docs/codex-documentation-flow.html"}
GENERATED = {"docs/GUIDE.md", "docs/BENCH.md", "docs/DECISIONS.md"}
SECTIONS = {
    "project": "Project and schedule",
    "software": "Converter and artwork",
    "desktop": "Converter V2",
    "hardware": "Mechanics and electronics",
    "wiring": "Wiring and diagrams",
    "control": "Motion and pen pressure",
    "network": "Touchscreen and networking",
    "camera": "Camera and registration",
    "testing": "Testing and calibration",
    "reports": "Papers and presentations",
    "research": "Research and proposals",
    "history": "Change history",
    "credits": "Credits and bundled references",
}


LABELS = {
    "CONTEXT.md": "Project terminology",
    "docs/changes/_templates/CHANGE_NOTE.md": "Change note template",
    "hmi/index.html": "Touchscreen interface",
    "hmi/desktop/index.html": "Desktop console",
    "software/plotting_maps/index.html": "Plotting Maps application",
    "motifs/nature/CREDITS.md": "Nature motif credits",
    "motifs/nature-engravings/CREDITS.md": "Engraving credits",
    "v2/README.md": "Converter V2 setup, build and preview",
    "v2/forks/ioSender/readme.md": "ioSender documentation",
    "v2/forks/ioSender/changelog.md": "ioSender changelog",
    "v2/forks/ioSender/Locale/ReadMe.md": "ioSender translations",
    "v2/forks/ioSender/Locale/en-US/ReadMe.md": "ioSender English translation",
    "firmware/esp32p4_eth/version.txt": "ESP32-P4 firmware version",
    "camera-inspection/IMPLEMENTATION_PLAN.md": "Historical camera implementation plan",
    "camera-inspection/README.md": "Historical CoreZB camera design",
    "camera-inspection/hardware-inventory.md": "Camera inventory including retired hardware",
}


def section(path):
    s = path.lower()
    if any(word in s for word in ("license", "notice", "credits", "/vendor", "_vendor", "ofl-", "/locale/")):
        return "credits"
    if s.startswith("docs/changes/"):
        return "history"
    if s.startswith(("docs/research/", "docs/proposals/")):
        return "research"
    if s.startswith(("docs/report/", "independent_study")):
        return "reports"
    if s.startswith("docs/testing/"):
        return "testing"
    if s.startswith(("camera", "firmware/esp32")) or "camera_device" in s:
        return "camera"
    if s.startswith(("v2/", "docs/architecture/converter_v2")):
        return "desktop"
    if s.startswith(("hmi/", "docs/integration/sender", "docs/integration/machine_network", "docs/integration/tailscale")):
        return "network"
    if s.startswith(("software/", "samples/", "motifs/", "docs/handoff", "config/")):
        return "software"
    if any(word in s for word in ("wiring", "schematic", "pinout", "power_distribution", "estop")):
        return "wiring"
    if s.startswith(("hardware/", "docs/hardware/")):
        return "hardware"
    if s.startswith(("firmware/", "docs/integration/", "docs/homing", "docs/p100")):
        return "control"
    return "project"


def label(path):
    stem = path.stem.replace("_", " ").replace("-", " ")
    if path.suffix.lower() == ".md":
        text = path.read_text(encoding="utf-8-sig")
        heading = re.search(r"^# (.+)$", text, re.M)
        if heading:
            stem = heading[1]
    if path.name == "translation.txt":
        stem = f"ioSender translation · {path.parent.name}"
    if path.name == "license.txt":
        stem = f"{path.parent.name} license"
    stem = re.sub(r"^Lab Note:?\s*(?:\d{4}-\d\d-\d\d\s*[-:–—]?\s*)?", "", stem, flags=re.I)
    return re.sub(r"[\[\]<>*`]", "", stem).strip()


def link(path, name):
    target = path[5:] if path.startswith("docs/") else "../" + path
    return f"[{name}](<{target}>)" if " " in target or "(" in target else f"[{name}]({target})"


def page(title, branch, intro, groups):
    lines = [f"# {title}", "", f"{HOME} · [Directory](GUIDE.md) · [Lab notes](BENCH.md) · "
             f"[Design decisions](DECISIONS.md) · [Changes](changes/INDEX.md)", "",
             f"**{branch}** · {intro}", ""]
    lines += [" · ".join(f"[{name}](#{slug})" for slug, name, _ in groups), ""]
    for slug, name, entries in groups:
        lines.extend([f'<a id="{slug}"></a>', f"## {name}", "", *entries, "",
                      f"[Back to top](#top-of-page) · {HOME}", ""])
    return '<a id="top-of-page"></a>\n\n' + "\n".join(lines)


def navigation(root):
    # Limit discovery to versioned files so local exports never enter a public index.
    if (root / ".git").exists():
        result = subprocess.run(["git", "ls-files", "-z"], cwd=root, check=True, capture_output=True)
        files = sorted(filter(None, result.stdout.decode().split("\0")))
    else:
        # A source archive has no Git metadata. Keep its shipped navigation intact.
        return {}
    v2 = "v2/README.md" in files
    branch = "Converter V2 · v2/csharp-desktop" if v2 else "Original Converter · main"
    other = f"{REPO}/blob/" + ("main" if v2 else "v2/csharp-desktop") + "/docs/GUIDE.md"
    other_name = "Original Converter and camera firmware" if v2 else "Converter V2 and Pi sender"
    catalog, tests, decisions = defaultdict(list), defaultdict(list), defaultdict(list)
    for path in files:
        p = root / path
        if p.suffix.lower() not in FORMATS or path in GENERATED | INTERNAL or p.name == "CMakeLists.txt":
            continue
        if not p.is_file():
            raise ValueError(f"Missing tracked document: {path}")
        if path.startswith("docs/changes/") and p.name not in ("INDEX.md", "README.md", "CHANGE_NOTE.md"):
            continue  # The generated change index already lists each individual note.
        name = LABELS.get(path) or label(p)
        if path.startswith("docs/report/lab-notes/") and re.match(r"\d{4}-\d\d-\d\d", p.name):
            tests[p.name[:7]].append(f"- {p.name[:10]} · {link(path, name)}")
        elif re.match(r"docs/decisions/ADR-[0-9]+-", path):
            number = int(p.name.split("-")[1])
            start = 1 + (number - 1) // 20 * 20
            decisions[start].append((number, f"- {link(path, name)}"))
        else:
            category = section(path)
            if category == "credits" and "NOTICE" in p.name:
                name = p.stem.replace("_NOTICE", "").replace("_", " ") + " · " + name
            suffix = "" if p.suffix.lower() == ".md" else f" · {p.suffix[1:].upper()}"
            catalog[category].append(f"- {link(path, name)}{suffix}")

    catalog["camera"].insert(0, (
        f"Start with the [fixed camera and bed calibration]({REPO}/blob/main/CAMERA_CALIBRATION_HANDOFF.md). "
        "The overhead CoreZB gantry was retired.\n"))
    catalog["wiring"].insert(0, (
        "Quick views · [Top view](../plotter-top-down-wiring-schematic.png) · "
        "[Power](../power-distribution-schematic.png) · [Toolhead](../toolhead-wiring-diagram.png) · "
        "[Controller interface](../rp23cnc-pro-micro-interface-schematic.png) · "
        "[Emergency stop](hardware/estop-topology.png)\n"))
    groups = [(key, title, catalog[key]) for key, title in SECTIONS.items() if catalog[key]]
    months = [(f"month-{m}", m, sorted(tests[m], reverse=True)) for m in sorted(tests, reverse=True)]
    ranges = [(f"group-{k}", f"ADR {k:03}–{max(decisions[k])[0]:03}",
               [row for _, row in sorted(decisions[k])]) for k in sorted(decisions, reverse=True)]
    docs = root / "docs"
    return {
        docs / "GUIDE.md": page("Documentation directory", branch,
            f"Switch to [{other_name}]({other}).\n\n"
            "Use **Find** to search this page by board, feature or file title. "
            "For HTML diagrams, open the downloaded file with its supporting assets. "
            "Use the [wiring table](hardware/WIRING_TABLE.md) for current pin assignments.", groups),
        docs / "BENCH.md": page("Lab notes by date", branch,
            "Find a test ID or component on this page. These are dated observations. "
            "Check the [test plan](testing/TEST_PLAN.md) for verification criteria.", months),
        docs / "DECISIONS.md": page("Design decisions", branch,
            "Find a topic or decision number. Check the status in each record before using it. "
            "Numbers belong to this branch.", ranges),
    }
