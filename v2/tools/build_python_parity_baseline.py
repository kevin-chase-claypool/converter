#!/usr/bin/env python3
"""Build or verify the Converter V2 Python parity baseline."""

from __future__ import annotations

import argparse
import ast
from collections import Counter
import dataclasses
import difflib
import hashlib
import json
import re
import struct
import sys
import tempfile
from pathlib import Path
from typing import Any


REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
V2_ROOT = REPOSITORY_ROOT / "v2"
SOFTWARE_ROOT = REPOSITORY_ROOT / "software"
TOOLS_ROOT = V2_ROOT / "tools"
FIXTURE_ROOT = V2_ROOT / "tests" / "ConverterV2.Tests" / "Fixtures"
SCOPE_PATH = V2_ROOT / "migration" / "scope.json"
SCENARIO_PATH = V2_ROOT / "migration" / "parity-scenarios.json"
BASELINE_PATH = FIXTURE_ROOT / "python-parity-baseline.json"

for path in (SOFTWARE_ROOT, TOOLS_ROOT):
    if str(path) not in sys.path:
        sys.path.insert(0, str(path))

from converter_core import (  # noqa: E402
    analyse_gcode,
    contour_bounds,
    convert_file,
    default_settings,
    plan_layer_set,
    read_svg,
    settings_to_profile_mapping,
    validate_settings,
)
from export_python_svg_baseline import build_baseline as build_svg_baseline  # noqa: E402


COMMAND_PATTERN = re.compile(r"^(G\d+(?:\.\d+)?|M\d+)\b", re.MULTILINE)
MOTION_LABEL_PATTERN = re.compile(
    r"\((x_theta|y_theta|hold|travel|shared_a:[^)]+)\)"
)
TEXT_FILE_SUFFIXES = {
    ".css",
    ".csv",
    ".htm",
    ".html",
    ".js",
    ".json",
    ".md",
    ".py",
    ".pyw",
    ".svg",
    ".txt",
}


def sha256_bytes(content: bytes) -> str:
    return hashlib.sha256(content).hexdigest()


def canonical_file_bytes(path: Path) -> bytes:
    content = path.read_bytes()
    if path.suffix.casefold() in TEXT_FILE_SUFFIXES:
        content = content.replace(b"\r\n", b"\n").replace(b"\r", b"\n")
    return content


def sha256_file(path: Path) -> str:
    return sha256_bytes(canonical_file_bytes(path))


def canonical_json_bytes(value: Any) -> bytes:
    return (
        json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=False)
        + "\n"
    ).encode("utf-8")


def repository_relative(path: Path) -> str:
    return path.resolve().relative_to(REPOSITORY_ROOT.resolve()).as_posix()


def normalize_string(value: str) -> str:
    candidate = Path(value)
    if candidate.is_absolute():
        try:
            return repository_relative(candidate)
        except ValueError:
            return value
    return value


def json_ready(value: Any) -> Any:
    if dataclasses.is_dataclass(value):
        return {
            field.name: json_ready(getattr(value, field.name))
            for field in dataclasses.fields(value)
        }
    if isinstance(value, Path):
        return normalize_string(str(value))
    if isinstance(value, str):
        return normalize_string(value)
    if isinstance(value, (tuple, list)):
        return [json_ready(item) for item in value]
    if isinstance(value, dict):
        return {
            str(key): json_ready(item)
            for key, item in sorted(value.items(), key=lambda pair: str(pair[0]))
        }
    if value is None or isinstance(value, (bool, int, float)):
        return value
    return {"type": type(value).__name__}


def tree_fingerprint(root: Path) -> dict[str, Any]:
    files = sorted(path for path in root.rglob("*") if path.is_file())
    digest = hashlib.sha256()
    total_bytes = 0
    for path in files:
        relative = path.relative_to(root).as_posix().encode("utf-8")
        content = canonical_file_bytes(path)
        total_bytes += len(content)
        digest.update(relative)
        digest.update(b"\0")
        digest.update(content)
        digest.update(b"\0")
    return {
        "path": repository_relative(root),
        "fileCount": len(files),
        "bytes": total_bytes,
        "sha256": digest.hexdigest(),
    }


def source_tree_fingerprint(paths: list[Path]) -> dict[str, Any]:
    digest = hashlib.sha256()
    total_bytes = 0
    files = sorted({path.resolve() for path in paths if path.is_file()})
    for path in files:
        relative = repository_relative(path).encode("utf-8")
        content = canonical_file_bytes(path)
        total_bytes += len(content)
        digest.update(relative)
        digest.update(b"\0")
        digest.update(content)
        digest.update(b"\0")
    return {
        "fileCount": len(files),
        "bytes": total_bytes,
        "sha256": digest.hexdigest(),
    }


def normalized_gcode(text: str) -> str:
    lines = text.replace("\r\n", "\n").replace("\r", "\n").splitlines()
    return "\n".join(lines) + ("\n" if lines else "")


def gcode_summary(gcode: str, settings) -> dict[str, Any]:
    canonical = normalized_gcode(gcode)
    lines = canonical.splitlines()
    commands = Counter(match.group(1) for match in COMMAND_PATTERN.finditer(canonical))
    motion_labels = Counter(MOTION_LABEL_PATTERN.findall(canonical))
    preamble: list[str] = []
    for line in lines:
        if "(contour " in line:
            break
        preamble.append(line)
    metrics = analyse_gcode(canonical, settings)
    return {
        "sha256": sha256_bytes(canonical.encode("utf-8")),
        "lineCount": len(lines),
        "bytes": len(canonical.encode("utf-8")),
        "commands": dict(sorted(commands.items())),
        "motionLabels": dict(sorted(motion_labels.items())),
        "preamble": preamble,
        "metrics": json_ready(metrics),
    }


def settings_for_profile(profiles: dict[str, Any], profile_name: str):
    if profile_name not in profiles:
        raise ValueError(f"Unknown parity profile: {profile_name}")
    overrides = profiles[profile_name]
    if not isinstance(overrides, dict):
        raise ValueError(f"Parity profile {profile_name} must be an object.")
    return validate_settings(dataclasses.replace(default_settings(), **overrides))


def scenario_result(
    scenario: dict[str, Any],
    profiles: dict[str, Any],
) -> dict[str, Any]:
    fixture = FIXTURE_ROOT / str(scenario["fixture"])
    if not fixture.is_file():
        raise FileNotFoundError(f"Parity fixture is missing: {fixture}")
    settings = settings_for_profile(profiles, str(scenario["profile"]))
    settings_payload = json_ready(settings)
    with tempfile.TemporaryDirectory(prefix="converter-v2-parity-") as directory:
        output = Path(directory) / "program.gcode"
        contour_count, _declared_lines = convert_file(fixture, output, settings)
        gcode = output.read_text(encoding="utf-8")
    return {
        "id": str(scenario["id"]),
        "fixture": repository_relative(fixture),
        "fixtureSha256": sha256_file(fixture),
        "profile": str(scenario["profile"]),
        "settingsFingerprint": sha256_bytes(canonical_json_bytes(settings_payload)),
        "settings": settings_payload,
        "contourCount": int(contour_count),
        "gcode": gcode_summary(gcode, settings),
    }


def layer_set_result(
    scenario: dict[str, Any],
    profiles: dict[str, Any],
) -> dict[str, Any]:
    fixture = FIXTURE_ROOT / str(scenario["fixture"])
    settings = settings_for_profile(profiles, str(scenario["profile"]))
    first_contours = read_svg(fixture, settings)
    if not first_contours:
        raise ValueError(f"Layer-set fixture produced no contours: {fixture}")
    bounds = contour_bounds(first_contours)
    frame_center = ((bounds[0] + bounds[2]) / 2.0, (bounds[1] + bounds[3]) / 2.0)
    settings = validate_settings(
        dataclasses.replace(settings, frame_center_mm=frame_center)
    )
    channels = [str(channel) for channel in scenario["channels"]]
    layers = {channel: read_svg(fixture, settings) for channel in channels}
    result = plan_layer_set(layers, settings)

    channel_summary: dict[str, Any] = {}
    for channel, program in result["programs"].items():
        channel_summary[channel] = gcode_summary(program["gcode"], settings)

    settings_payload = json_ready(settings)
    return {
        "id": str(scenario["id"]),
        "fixture": repository_relative(fixture),
        "fixtureSha256": sha256_file(fixture),
        "profile": str(scenario["profile"]),
        "settingsFingerprint": sha256_bytes(canonical_json_bytes(settings_payload)),
        "settings": settings_payload,
        "frameCenterMm": list(frame_center),
        "aScheduleIdentity": str(result["a_schedule_identity"]),
        "sharedSchedule": json_ready(result["schedule"]),
        "setIdentity": json_ready(result["set_identity"]),
        "channels": channel_summary,
    }


def png_dimensions(path: Path) -> tuple[int, int]:
    content = path.read_bytes()
    if not content.startswith(b"\x89PNG\r\n\x1a\n") or len(content) < 24:
        raise ValueError(f"Not a PNG file: {path}")
    return struct.unpack(">II", content[16:24])


def image_fixture(scenario: dict[str, Any]) -> dict[str, Any]:
    path = REPOSITORY_ROOT / str(scenario["path"])
    if not path.is_file():
        raise FileNotFoundError(f"Parity image fixture is missing: {path}")
    width, height = png_dimensions(path)
    return {
        "id": str(scenario["id"]),
        "path": repository_relative(path),
        "bytes": path.stat().st_size,
        "sha256": sha256_file(path),
        "width": width,
        "height": height,
    }


def literal_assignments(node: ast.AST) -> dict[str, Any]:
    values: dict[str, Any] = {}
    if not isinstance(node, (ast.Assign, ast.AnnAssign)):
        return values
    targets = node.targets if isinstance(node, ast.Assign) else [node.target]
    for target in targets:
        if isinstance(target, ast.Name):
            try:
                values[target.id] = ast.literal_eval(node.value)
            except (TypeError, ValueError):
                continue
    return values


def generator_metadata(path: Path) -> dict[str, Any]:
    tree = ast.parse(path.read_text(encoding="utf-8"), filename=str(path))
    values: dict[str, Any] = {}
    for node in tree.body:
        values.update(literal_assignments(node))
        if isinstance(node, ast.ClassDef):
            class_values = {}
            for item in node.body:
                class_values.update(literal_assignments(item))
            if (
                {"NAME", "GROUP", "DESCRIPTION"}.intersection(class_values)
                and "NAME" not in values
            ):
                values.update(
                    {
                        key: class_values[key]
                        for key in ("NAME", "GROUP", "DESCRIPTION")
                        if key in class_values
                    }
                )
    values.setdefault("NAME", path.stem.removesuffix("_tab").replace("_", "-"))
    required = {"TITLE", "ORDER", "NAME", "GROUP", "DESCRIPTION"}
    missing = sorted(required - values.keys())
    if missing:
        raise ValueError(f"{path}: missing generator metadata {', '.join(missing)}")
    return values


def generator_catalog(scope: dict[str, Any]) -> tuple[list[dict[str, Any]], dict[str, Any]]:
    scope_by_module = {
        str(surface["module"]): surface
        for surface in scope["surfaces"]
        if surface.get("kind") == "generator"
    }
    module_paths = sorted((SOFTWARE_ROOT / "generator_tabs").glob("*_tab.py"))
    module_names = {path.name for path in module_paths}
    if module_names != set(scope_by_module):
        missing_scope = sorted(module_names - set(scope_by_module))
        missing_module = sorted(set(scope_by_module) - module_names)
        raise ValueError(
            "Generator scope mismatch. "
            f"Unscoped modules: {missing_scope}; missing modules: {missing_module}"
        )
    if len(module_paths) != 20:
        raise ValueError(f"Expected 20 generator tabs, found {len(module_paths)}.")

    catalog = []
    for path in module_paths:
        metadata = generator_metadata(path)
        scope_entry = scope_by_module[path.name]
        if str(metadata["TITLE"]) != str(scope_entry["title"]):
            raise ValueError(
                f"{path.name}: scope title {scope_entry['title']} does not match "
                f"{metadata['TITLE']}."
            )
        catalog.append(
            {
                "surfaceId": str(scope_entry["id"]),
                "module": path.name,
                "sourceSha256": sha256_file(path),
                "title": str(metadata["TITLE"]),
                "name": str(metadata["NAME"]),
                "group": str(metadata["GROUP"]),
                "description": str(metadata["DESCRIPTION"]),
                "order": int(metadata["ORDER"]),
                "strategy": str(scope_entry["strategy"]),
                "wave": int(scope_entry["wave"]),
                "parityStatus": "inventory-only",
            }
        )
    catalog.sort(key=lambda item: (item["order"], item["surfaceId"]))
    generator_sources = [
        path
        for path in (SOFTWARE_ROOT / "generator_tabs").rglob("*")
        if path.is_file() and "__pycache__" not in path.parts
    ]
    return catalog, source_tree_fingerprint(generator_sources)


def embedded_web_fingerprints(scope: dict[str, Any]) -> list[dict[str, Any]]:
    fingerprints = []
    for surface in scope["surfaces"]:
        if surface.get("strategy") != "embedded-web":
            continue
        asset_root = REPOSITORY_ROOT / str(surface["assetRoot"])
        if not asset_root.is_dir():
            raise FileNotFoundError(
                f"Embedded web asset root is missing for {surface['id']}: {asset_root}"
            )
        fingerprint = tree_fingerprint(asset_root)
        fingerprint["surfaceId"] = str(surface["id"])
        fingerprints.append(fingerprint)
    return fingerprints


def workspace_sources(scope: dict[str, Any]) -> list[dict[str, Any]]:
    sources = []
    for surface in scope["surfaces"]:
        if surface.get("kind") != "workspace":
            continue
        path = REPOSITORY_ROOT / str(surface["source"])
        sources.append(
            {
                "surfaceId": str(surface["id"]),
                "path": repository_relative(path),
                "sha256": sha256_file(path),
            }
        )
    return sources


def build_baseline() -> dict[str, Any]:
    scope = json.loads(SCOPE_PATH.read_text(encoding="utf-8"))
    scenarios = json.loads(SCENARIO_PATH.read_text(encoding="utf-8"))
    profiles = scenarios["profiles"]
    generator_rows, generator_fingerprint = generator_catalog(scope)
    core_source_paths = [
        SOFTWARE_ROOT / "svg_to_gcode.pyw",
        *sorted((SOFTWARE_ROOT / "converter_core").glob("*.py")),
    ]
    scenario_rows = [
        scenario_result(scenario, profiles) for scenario in scenarios["scenarios"]
    ]
    layer_set_rows = [
        layer_set_result(scenario, profiles) for scenario in scenarios["layerSets"]
    ]
    image_rows = [
        image_fixture(scenario) for scenario in scenarios["imageFixtures"]
    ]

    return {
        "schemaVersion": 1,
        "recordedDate": "2026-12-13",
        "scopeSha256": sha256_file(SCOPE_PATH),
        "scenarioSha256": sha256_file(SCENARIO_PATH),
        "scopeSurfaces": json_ready(scope["surfaces"]),
        "sourceFingerprints": {
            "core": source_tree_fingerprint(core_source_paths),
            "generators": generator_fingerprint,
            "embeddedWebAssets": embedded_web_fingerprints(scope),
            "workspaceSources": workspace_sources(scope),
        },
        "defaultSettingsProfile": json_ready(
            settings_to_profile_mapping(default_settings())
        ),
        "svgGeometry": build_svg_baseline(),
        "plannerScenarios": scenario_rows,
        "layerSets": layer_set_rows,
        "generatorCatalog": generator_rows,
        "imageFixtures": image_rows,
        "requiredGate": (
            "The Python source fingerprint, every scenario digest, the shared-A "
            "layer-set identity, all 20 generator modules, embedded web assets, "
            "and image fixture identities must match before a native port changes "
            "default behavior."
        ),
    }


def output_json(payload: dict[str, Any]) -> str:
    return json.dumps(payload, indent=2, sort_keys=True) + "\n"


def check_baseline(actual: dict[str, Any]) -> int:
    if not BASELINE_PATH.is_file():
        print(f"Parity baseline is missing: {BASELINE_PATH}", file=sys.stderr)
        return 2
    expected_text = BASELINE_PATH.read_text(encoding="utf-8")
    actual_text = output_json(actual)
    if expected_text == actual_text:
        print(
            "Python parity baseline is current: "
            f"{len(actual['plannerScenarios'])} planner scenarios, "
            f"{len(actual['layerSets'])} layer set, "
            f"{len(actual['generatorCatalog'])} generators."
        )
        return 0
    diff = difflib.unified_diff(
        expected_text.splitlines(),
        actual_text.splitlines(),
        fromfile=str(BASELINE_PATH),
        tofile="regenerated baseline",
        lineterm="",
    )
    print("\n".join(diff), file=sys.stderr)
    print(
        "Python parity baseline is stale. Review the output change, then run "
        "this command with --write.",
        file=sys.stderr,
    )
    return 1


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group()
    action.add_argument(
        "--write",
        action="store_true",
        help=f"Write the generated baseline to {BASELINE_PATH}.",
    )
    action.add_argument(
        "--check",
        action="store_true",
        help="Regenerate and fail if the checked-in baseline is stale.",
    )
    args = parser.parse_args()

    baseline = build_baseline()
    if args.check:
        return check_baseline(baseline)
    payload = output_json(baseline)
    if args.write:
        BASELINE_PATH.parent.mkdir(parents=True, exist_ok=True)
        BASELINE_PATH.write_text(payload, encoding="utf-8", newline="\n")
        print(f"Wrote {BASELINE_PATH}")
        return 0
    sys.stdout.write(payload)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
