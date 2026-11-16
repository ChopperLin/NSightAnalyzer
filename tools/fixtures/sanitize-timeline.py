"""Freeze semantic Timeline bridge evidence, omitting paths and process names.

Usage: python tools/fixtures/sanitize-timeline.py WORKSPACE OUTPUT
Only complete semantic replies are accepted. Catalog/head samples retain a
bounded prefix with truthful continuation; full Context/synchronization rows
and sample-tail boundaries are preserved. No report container is read.
"""
import argparse
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("workspace", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
queries = {}
sources = {}
decoder = None
aliases = {}
for path in sorted(args.workspace.rglob("bridge-output.json")):
    root = json.loads(path.read_text(encoding="utf-8-sig"))
    body = root.get("timeline")
    if not body or body.get("status") != "complete":
        continue
    assert root["timelineStable"] and root["stableTimelineSamples"] >= 3
    assert decoder in (None, root["applicationVersion"])
    decoder = root["applicationVersion"]
    query = body["query"]
    page = body["page"]
    name = query
    if query == "samples":
        name = "samplesHead" if page["offset"] == 0 else "samplesTail"
        if page["offset"] != 0 and page["truncated"]:
            continue
    if name in queries:
        continue
    if query in ("metrics", "samples") and page["offset"] == 0:
        bound = 64 if query == "metrics" else 32
        page["items"] = page["items"][:bound]
        page["limit"] = bound
        page["returned"] = len(page["items"])
        page["truncated"] = page["returned"] < page["total"]
        page["nextCursor"] = page["returned"] if page["truncated"] else None
    if query == "contexts":
        for item in page["items"]:
            if not item["isCapturedContext"]:
                label = item["label"]
                aliases.setdefault(label, f"OtherProcess{len(aliases) + 1:02d}.exe")
                item["label"] = aliases[label]
    # These first catalog rows contain only built-in GPU metric names.
    assert not any("\\" in item.get("rowLabel", "") or ".exe" in item.get("rowLabel", "")
                   for item in page["items"])
    queries[name] = body
    sources[name] = hashlib.sha256(path.read_bytes()).hexdigest()
assert set(queries) == {"metrics", "samplesHead", "samplesTail", "contexts", "sync"}
fixture = {"oracle": {"decoderVersion": decoder, "bridgeVersion": "probe-0.75",
                      "sourceSha256": sources, "sanitization": "paths omitted; other-process labels aliased"},
           "queries": queries}
args.output.write_text(json.dumps(fixture, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")
print(json.dumps({"output": str(args.output), "bytes": args.output.stat().st_size,
                  "counts": {name: body["page"]["total"] for name, body in queries.items()}}))
