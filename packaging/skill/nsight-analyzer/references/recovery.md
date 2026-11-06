# Recover without repeating expensive work

Inspect `result.isSuccess`, then the stable error code and structured `recovery`.
Exit zero and a JSON file alone do not establish complete evidence. Preserve section
selection, page totals, truncation, source provenance and exact scope when resuming.

| Failure | Next action |
|---|---|
| Invalid arguments | `describe <operation>`; correct the stated parameter |
| Ambiguous name / wrong occurrence | `find-events` or `find-ranges` within the known ancestor; resolve exact context |
| Unsupported draw sampling | Select its real enclosing pass/marker; retain the draw for event parameters |
| Response too large | Reduce the requested page or shader Top-N; use an exact table filter, preserving coverage |
| Timeout | Narrow scope/tables/sections first. Increase the overall budget only for a known necessary request |
| Viewer transient error with `retryable: true` | Retry once; the transport rebuilds a lost session |
| `trace.range_metrics_unavailable` | Warp Metrics did not load in the bounded wait. Read event parameters or shaders independently; no repeated timeout/reinstall is needed |
| Instruction Mix not loaded | Report that family unavailable; use metrics/shaders independently when they answer the question |
| Missing PDB or unavailable SASS | If the inventory names a `missingPdb` you can locate, retry once with `--shader-pdb-path <dir>`; otherwise use available correlation evidence and state the limitation; do not retry unchanged |
| `viewer.blocking_dialog` | A Viewer dialog needs the user (first-run consent, an error box). Ask them to answer it in the visible window, then retry; the session is kept |
| `viewer.search_paths_unrecognized` | The Search Paths ini value is not in the Viewer's format (often a hand-edited plain path). Clear it or set it once in the GUI; never edit it by hand |
| Missing/mismatched bridge | Close owned sessions, run `scripts/ensure-viewer-bridge.ps1` with the same workspace/Viewer, and retry the report once only if the helper installed a changed DLL. If bytes are already current, report the runtime mismatch; do not repeatedly reinstall |
| Unsupported Viewer/Qt/build | Run `doctor` with the same `--viewer` and `--workspace`; read setup.md. Do not replace NVIDIA binaries or bypass compatibility checks |
| Different working directory / missing session | Repeat with the original absolute `--workspace` and `--viewer`; check doctor for resolved run/session roots |
| Dependency host failure with no JSON | Read native stderr and setup.md; the CLI cannot produce JSON before the .NET host starts |

Do not claim a completed comparison if a requested family failed. A narrower
request can succeed for its explicitly selected families, but cannot retroactively
make the unavailable family complete. If the report changed, rediscover its keys.
Use `version` or `--version` when reproducing a failure: schema 2.x and the same
Viewer do not establish that two clients have identical package contents.

`viewer.session_poisoned` means a failed or unfinished Viewer request invalidated the
transport session. It does not identify report encryption or prove missing shader data.
A metric-only readiness failure before any action leaves the owned session reusable;
actual pending actions/timeouts still invalidate it.
