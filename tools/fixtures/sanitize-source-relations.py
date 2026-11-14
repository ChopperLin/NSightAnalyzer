#!/usr/bin/env python3
"""Freeze six decoded source-instruction tables without shader code or local IDs.

All counts, category names, locations, row shapes, selection proof and availability
remain unchanged. Shader hashes use the repository's deterministic fixture mapping.
This reads bridge JSON only, never a GPU Trace container.
"""
import argparse
import hashlib
import json
import pathlib
import re

VIEWS = {
    "SelfInstructionMixTable", "InputDependenciesTable", "OutputStallLocationsTable",
    "SelfInstructionMixSummary", "InputDependenciesSummary", "OutputStallLocationsSummary",
}
FIELDS = {
    "schema", "status", "stage", "applicationVersion", "qtCompileVersion", "qtRuntimeVersion", "pluginVersion",
    "selectionMatchesTarget", "metricsStable", "settleTimedOut", "eventSelector", "targetSelection", "currentSelection",
    "modelSelectionMatchesTarget", "comboSelectionMatchesTarget", "modelSelectionTargetProviderReady",
    "modelSelector", "targetModelSelection", "targetModelSelectionParent", "currentModelSelection",
    "currentComboSelection", "comboSelectionDerivedShaderName", "comboSelectionDerivedPipelineName",
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=pathlib.Path)
    parser.add_argument("output", type=pathlib.Path)
    args = parser.parse_args()
    if args.input.suffix.lower() != ".json" or args.input.stat().st_size > 32 * 1024 * 1024:
        raise ValueError("Input must be a bounded bridge JSON export")
    original = json.loads(args.input.read_text(encoding="utf-8-sig"))
    if original.get("schema") != "NsightSolidProbeSelectionMetricsV1" or original.get("status") != "complete":
        raise ValueError("Only completed source-line evidence can become a fixture")
    if not original.get("sourceLineSelectionMatches") or not original.get("sourceLineProviderMatches"):
        raise ValueError("Missing exact source-line/provider proof")
    shader = original["targetModelSelection"]["cells"]
    pipeline = original["targetModelSelectionParent"]["cells"][2]
    substitutions = [(shader[2], "Shader Fixture"), (pipeline, "Pipeline Fixture"),
                     (original["targetSelection"]["cells"][0], "Pass Fixture")]

    def scrub(value):
        if isinstance(value, dict):
            return {key: scrub(item) for key, item in value.items()}
        if isinstance(value, list):
            return [scrub(item) for item in value]
        if not isinstance(value, str):
            return value
        for before, after in substitutions:
            if before:
                value = value.replace(before, after)
        def replace_hash(match):
            prefix, raw_hash = match.groups()
            mapped = hashlib.sha256(("nsa-fixture-shader-v1:" + raw_hash.lower()).encode("ascii")).hexdigest()[:16]
            return (prefix or "") + mapped
        return re.sub(r"(0x)?([0-9a-fA-F]{16})(?![0-9a-fA-F])", replace_hash, value)

    result = {key: scrub(value) for key, value in original.items()
              if key in FIELDS or key.startswith("sourceLine")}
    models = []
    seen = set()
    for model in original["models"]:
        names = {view["viewObjectName"] for view in model.get("attachedViews", [])} & VIEWS
        if not names:
            continue
        if len(names) != 1 or seen & names:
            raise ValueError("Expected one decoded proxy per semantic table")
        if model["class"] not in ("QSortFilterProxyModel", "QIdentityProxyModel"):
            raise ValueError("Only the safe five-column view proxies may enter this fixture")
        seen |= names
        models.append(scrub({"class": model["class"], "objectName": model["objectName"],
                             "attachedViews": [{"viewObjectName": name} for name in sorted(names)],
                             "export": model["export"]}))
    if seen != VIEWS:
        raise ValueError("Incomplete instruction-relation view set")
    result["models"] = models
    encoded = (json.dumps(result, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    if len(encoded) > 1024 * 1024:
        raise ValueError("Sanitized fixture exceeds its byte bound")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_bytes(encoded)
    print(json.dumps({"output": str(args.output), "bytes": len(encoded), "tables": len(models),
                      "line": result["sourceLineRequested"]}))


if __name__ == "__main__":
    main()
