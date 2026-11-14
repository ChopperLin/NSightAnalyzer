#!/usr/bin/env python3
"""Freeze a real Trace Info probe as a fixture without capture host/command identifiers."""
import argparse
import json
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("source", type=Path)
parser.add_argument("destination", type=Path)
args = parser.parse_args()
if args.source.stat().st_size > 4 * 1024 * 1024:
    raise ValueError("metadata probe exceeds the 4 MiB input bound")
source = json.loads(args.source.read_text(encoding="utf-8-sig"))
assert source["status"] == "complete"
assert source["schema"] == "NsightSolidProbeModelExportV1"
assert len(source["models"]) == 1
model = source["models"][0]
assert model["class"] == "QTreeModel"
assert any(a["class"] == "NV::WarpViz::WarpVizTraceInfoView" for a in model["ancestry"])
export = model["export"]
assert export["totalCountExact"] and not export["truncated"] and not export["hasMore"]
replacements = {
    "Computer Name": "fixture-host",
    "Process File Name": "C:\\fixture\\sample.exe",
    "Command Line": '"C:\\fixture\\sample.exe" --fixture',
}
sanitized = []
for node in export["nodes"]:
    cells = {cell["column"]: cell for cell in node["cells"]}
    name = cells[0]["display"]
    if name in replacements:
        cells[1]["display"] = replacements[name]
        sanitized.append(name)
fixture = {
    "oracle": {
        "bridgeVersion": source["pluginVersion"],
        "decoderVersion": source["applicationVersion"],
        "schema": source["schema"],
        "sanitizedFields": sanitized,
    },
    "export": export,
}
args.destination.parent.mkdir(parents=True, exist_ok=True)
args.destination.write_text(json.dumps(fixture, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"rows": len(export["nodes"]), "sanitizedFields": sanitized}))
