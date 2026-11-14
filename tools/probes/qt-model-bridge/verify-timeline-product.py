"""Close semantic product output against retained independent native-call evidence.

Inputs are local JSON evidence only, never a proprietary report container.
Sample coverage is bounded by the supplied oracle. Synchronization object
identity is independently reconstructed from the oracle's decoded record bytes.
"""
import argparse
import hashlib
import json
from pathlib import Path

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("workspace", type=Path)
parser.add_argument("samples_oracle", type=Path)
parser.add_argument("sync_oracle", type=Path)
args = parser.parse_args()

def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

oracle = read(args.samples_oracle)["nativeTimelineEvents"]
sync_oracle = read(args.sync_oracle)["nativeTimelineEvents"]["decodedSyncEvents"]
sample_checks = set()
sync_checks = 0
catalog_checks = 0
for path in args.workspace.rglob("bridge-output.json"):
    body = read(path).get("timeline", {})
    if body.get("status") != "complete":
        continue
    page = body["page"]
    if body["query"] == "metrics":
        index = {(row["rowOrdinal"], row["seriesOrdinal"]): row for row in page["items"]}
        for i, delegate in enumerate(oracle["metricDelegates"]):
            for j, metric in enumerate(delegate["metrics"]):
                actual = index[(i, j)]
                assert actual["rowLabel"] == delegate["rowName"]
                assert actual["displayName"] == metric["metricNameCandidate"]
                assert actual["sampleCount"] == metric["total"]
                catalog_checks += 1
    if body["query"] == "samples":
        metric = body["metric"]
        row, series = metric["rowOrdinal"], metric["seriesOrdinal"]
        reference = oracle["metricDelegates"][row]["metrics"][series]
        assert page["total"] == reference["total"]
        points = {p["sourceOrdinal"]: p for p in reference["points"]}
        for sample in page["items"]:
            ordinal = sample["sourceOrdinal"]
            if ordinal not in points:
                continue
            expected = points[ordinal]
            assert sample["timestampNs"] == expected["timestampRaw"]
            assert sample["value"] == expected["value"]
            sample_checks.add((row, series, ordinal))
    if body["query"] == "sync":
        assert page["total"] == len(sync_oracle) == len(page["items"])
        identities = {}
        for actual, expected in zip(page["items"], sync_oracle):
            assert actual["sourceOrdinal"] == expected["ordinal"]
            assert actual["kind"] == ("signal" if expected["kind"] else "wait")
            assert actual["queueIndex"] == expected["queue"]
            assert actual["startTimestampNs"] == (None if expected["start"] == "0" else expected["start"])
            assert actual["endTimestampNs"] == expected["end"]
            assert len(actual["objects"]) == len(expected["objects"])
            for obj, record in zip(actual["objects"], expected["objects"]):
                data = bytes.fromhex(record)
                kind = int.from_bytes(data[:4], "little")
                identity = (kind, int.from_bytes(data[8:16], "little"))
                identities.setdefault(identity, f"sync-object/{len(identities)}")
                assert obj["key"] == identities[identity]
                assert obj["typeCode"] == kind
                assert obj["value"] == str(int.from_bytes(data[16:24], "little"))
        sync_checks = len(sync_oracle)
assert sample_checks and catalog_checks and sync_checks
result = {"status": "passed", "sampleValuesAndTimestamps": len(sample_checks),
          "catalogEntries": catalog_checks, "synchronizationEvents": sync_checks,
          "oracleSha256": [hashlib.sha256(p.read_bytes()).hexdigest() for p in [args.samples_oracle, args.sync_oracle]]}
(args.workspace / "independent-oracle-summary.json").write_text(json.dumps(result), encoding="utf-8")
print(json.dumps(result))
