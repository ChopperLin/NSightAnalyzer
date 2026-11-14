"""Close retained Timeline research evidence; optionally freeze a sanitized oracle.

This is a fixture verification script, not an analyzer/product wrapper. It must
not infer queue dependency edges from matching fence/value text.
"""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re


def read(path):
    value = json.loads(path.read_text(encoding="utf-8-sig"))
    assert value["status"] == "complete"
    assert value["applicationVersion"] == "2026.3.1.0 (build 38722833) (public-release)"
    assert value["qtRuntimeVersion"] == "6.10.2"
    assert value["selectionMatchesTarget"] is True
    assert value["nativeTimelineEvents"]["status"] == "complete"
    assert value["objectRegistry"]["overflow"] == 0
    return value


def curves(value):
    result = []
    for row in value["nativeTimelineEvents"]["metricDelegates"]:
        for ordinal, metric in enumerate(row["metrics"]):
            assert metric["status"] == "complete" and not metric["truncated"]
            assert metric["total"] == metric["returned"] == len(metric["points"])
            points = [{k: point[k] for k in ["sourceOrdinal", "timestampRaw", "relativeTimeRaw", "value"]}
                      for point in metric["points"]]
            timestamps = [int(point["timestampRaw"]) for point in points]
            assert all(a < b for a, b in zip(timestamps, timestamps[1:]))
            result.append({"row": row["rowName"], "seriesOrdinal": ordinal,
                           "displayName": metric["metricNameCandidate"], "points": points})
    return result


def verify(first, second, contexts, synchronization):
    a, b = curves(first), curves(second)
    assert a == b, "Whole-trace series changed with the loading seed"
    proof = [metric["graphBufferProof"]
             for row in first["nativeTimelineEvents"]["metricDelegates"] for metric in row["metrics"]]
    assert all(p["state"] == "available" and p["checked"] > 0 and p["mismatches"] == 0 for p in proof)
    context_rows = [row for row in contexts["nativeTimelineEvents"]["rows"]
                    if any(e["tooltip"].startswith("D3D12 Context") for e in row["events"])]
    assert len(context_rows) == 1 and not context_rows[0]["truncated"]
    context_events = context_rows[0]["events"]
    sync_events = [dict(e, sourceRowOrdinal=row_index)
                   for row_index, row in enumerate(synchronization["nativeTimelineEvents"]["rows"]) for e in row["events"]
                   if e["tooltip"].startswith(("Wait:", "Signal:"))]
    counts = Counter(e["tooltip"].split(":")[0] for e in sync_events)
    signals = {}
    for event in sync_events:
        match = re.match(r"Signal: ID3D12Fence=(\d+) Value=(\d+)", event["tooltip"])
        if match:
            signals.setdefault(match.groups(), []).append(event)
    deltas = []
    for event in sync_events:
        match = re.match(r"Wait: ID3D12Fence=(\d+) Value=(\d+)", event["tooltip"])
        if match:
            deltas.extend(int(event["endRaw"]) - int(signal["startRaw"])
                          for signal in signals.get(match.groups(), []))
    normalized = json.dumps(a, sort_keys=True, separators=(",", ":")).encode()
    summary = {"schema": "NsightTimelineEvidenceClosureV1", "series": len(a),
               "points": sum(len(series["points"]) for series in a),
               "curveSha256": hashlib.sha256(normalized).hexdigest(),
               "graphValuesChecked": sum(p["checked"] for p in proof),
               "contextIntervals": len(context_events),
               "otherProcessIntervals": sum(not e["tooltip"].startswith("D3D12 Context") for e in context_events),
               "waitCandidates": counts["Wait"], "signalCandidates": counts["Signal"],
               "candidateEndMinusSignalStart": dict(Counter(deltas)),
               "pairingEstablished": False}
    aliases = {}
    sanitized_contexts = []
    for event in context_events:
        label = event["tooltip"].split(" (")[0]
        if label == "D3D12 Context":
            alias = "Captured Context"
        else:
            alias = aliases.setdefault(label, f"OtherProcess{len(aliases) + 1}.exe")
        sanitized_contexts.append({"sourceOrdinal": event["sourceOrdinal"], "label": alias,
                                   "startRaw": event["startRaw"], "endRaw": event["endRaw"]})
    excerpts = []
    for series in a:
        points = series["points"]
        excerpts.append({"row": series["row"], "seriesOrdinal": series["seriesOrdinal"],
                         "displayName": series["displayName"], "total": len(points),
                         "points": [{k: p[k] for k in ["sourceOrdinal", "relativeTimeRaw", "value"]}
                                    for p in points[:4] + points[-4:]]})
    fixture = {"schema": "NsightTimelineResearchFixtureV1", "admittedProductAtom": False,
               "decoder": first["applicationVersion"], "qt": first["qtRuntimeVersion"],
               "uiModuleSha256": first["nativeTimelineEvents"]["uiModuleSha256"],
               "closure": summary, "curveExcerpts": excerpts, "contexts": sanitized_contexts,
               "synchronizationCandidates": [{k: e[k] for k in ["sourceRowOrdinal", "sourceOrdinal", "startRaw", "endRaw", "tooltip"]}
                                              for e in sync_events]}
    return summary, fixture


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ["first", "second", "contexts", "synchronization"]:
        parser.add_argument(name, type=Path)
    parser.add_argument("--freeze", type=Path)
    args = parser.parse_args()
    summary, fixture = verify(*(read(getattr(args, name))
                                for name in ["first", "second", "contexts", "synchronization"]))
    if args.freeze:
        args.freeze.parent.mkdir(parents=True, exist_ok=True)
        args.freeze.write_bytes((json.dumps(fixture, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
    print(json.dumps(summary))
