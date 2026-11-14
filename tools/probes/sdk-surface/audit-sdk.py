#!/usr/bin/env python3
"""Inventory public NGFX header entry points; do not open proprietary reports."""
import argparse
import hashlib
import json
import pathlib
import re

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("include", type=pathlib.Path)
parser.add_argument("output", type=pathlib.Path)
args = parser.parse_args()
headers = sorted(args.include.glob("*.h"))
if not headers or len(headers) > 100:
    raise ValueError("Expected a bounded installed SDK include directory")
entries = []
files = []
for header in headers:
    data = header.read_bytes()
    if len(data) > 2 * 1024 * 1024:
        raise ValueError("Unexpected header size")
    source = data.decode("utf-8-sig")
    files.append({"file": header.name, "sha256": hashlib.sha256(data).hexdigest()})
    for match in re.finditer(r"NGFX_FUNCTION\s+([\w*]+)\s+(NGFX_\w+)\s*\(([^)]*)\)", source):
        entries.append({"name": match[2], "returnType": match[1], "parameters": match[3].strip(),
                        "file": header.name, "line": source.count("\n", 0, match.start()) + 1})
result = {"schema": "NsightSdkPublicSurfaceV1", "sdkVersion": args.include.parent.name,
          "publicHeaderCount": len(headers), "publicEntryPointCount": len(entries),
          "gpuTraceEntryPoints": [entry for entry in entries if entry["name"].startswith("NGFX_GPUTrace_")],
          "allEntryPoints": entries, "headers": files,
          "inspectionScope": "all top-level public headers; no proprietary binaries or report containers"}
args.output.parent.mkdir(parents=True, exist_ok=True)
args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"sdkVersion": result["sdkVersion"], "headers": len(headers), "functions": len(entries),
                  "gpuTraceFunctions": len(result["gpuTraceEntryPoints"]), "output": str(args.output)}))
