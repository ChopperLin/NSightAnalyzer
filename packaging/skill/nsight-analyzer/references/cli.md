# Shell and result contract

Use the adjacent executable's absolute path. Commands have the form
`nsight-analyzer.exe <operation> [arguments] --workspace <absolute-directory>`.
Quote paths and exact names that contain spaces. Prefer an argument array when
calling from another program; do not build a shell command from trace/marker text.

`capabilities` is the short directory. `describe <operation>` describes its
parameters and conditional constraints. `exactlyOneOf` requires one listed
option; `requires` requires the named option; `requiresValue` requires that value
in the named option's comma-separated values, including its declared default.
Single-value options cannot be repeated. Only options marked `repeatable` accept
multiple occurrences. `--pretty` and the legacy `--compact` cannot be combined.

PowerShell example (identities must come from this trace's earlier results):

```powershell
& $nsa compare-ranges $trace --event-ordinal $targetOrdinal `
  --baseline-trace $baselineTrace --baseline-event-ordinal $baselineOrdinal `
  --workspace $workspace
```

For timing only, use `--sections timing` and omit metric/shader options.

For instruction producer/consumer locations, use `trace.shader-source-relations` with the exact
event selector, `--shader-stage`, `--shader-hash`, optional `--shader-occurrence`, and `--source-line`.
The initial supported line selector is DXIL, as returned by `trace.shader-source`. Page the `rows`
collection with cursor/limit. `self`, `inputs`, and `outputs` contain independent totals; do not add
category rows to their location children or interpret dependency-attributed samples as duration.

`trace.metadata <trace>` reads capture-time fields at `scope: wholeTrace`, with paged
`fields`. Each field retains its named section path, duplicate occurrence, source ordinal,
display value and availability. The report's `Product Version` is the capture producer;
decoder version/build remain in provenance. Clock policy is a recorded setting, not an
observed frequency curve. A missing field does not imply a default setting or zero.

Graphics Capture uses a separate exact decoder and accepts `.ngfx-capture`:

| Command | Result |
|---|---|
| `capture.info <capture>` | whitelisted capture/producer identity and exact current replayer provenance |
| `capture.events <capture>` | source-ordered API function identities; optional `--name-contains` |
| `capture.objects <capture>` | complete API/type counts plus a pageable object list; repeat exact `--type` and optionally filter `--name-contains` |
| `capture.event-outline <capture>` | pageable Offline Replay hierarchy with exact ordinal/path/span keys, node kind, children and object availability |
| `capture.event-parameters <capture>` | complete typed Name/Value/Type tree for exactly one outline ordinal or dotted path |
| `capture.event-state <capture>` | paged fixed API state tables for one exact event |
| `capture.event-bindings <capture>` | paged buffer/image/sampler bindings with shader-stage context |
| `capture.event-shaders <capture>` | bound shader object identities and explicit source/bytecode/usage availability |
| `capture.current-targets <capture>` | color/depth target descriptions and target ordinals; decoded content is a separate Live atom |
| `capture.export-current-target <capture>` | exact target ordinal -> retained Viewer built-in PNG with hash/dimensions and stopped replay proof |
| `capture.current-target-pixel <capture>` | exact target ordinal plus X/Y -> labeled raw/post-processed channel values; Pixel History unavailable |
| `capture.event-resources <capture>` | bound/target resource descriptions; placement/aliasing/contents availability explicit |
| `capture.object-details <capture>` | property tree and paged usages for exact `capture.objects` source ordinal |

The first three commands invoke documented metadata modes of exact 2026.2 `ngfx-replay.exe`; use
`--replayer` only for that executable. Viewer-hosted commands use exact
2026.2/Qt 6.8.1/`probe-0.75` and accept `--viewer`, not `--replayer`. They open an isolated copy and
do not create a reusable session. Offline atoms create no rendering device; the two target-content
atoms start bounded Live Replay, wait for exact output, stop it and verify Start is restored. Raw metadata includes the captured process
environment, but `capture.info` does not expose it. Function sequence IDs can be absent. Object UIDs
retain occurrence and source ordinal.

Use `capture.event-outline` before parameters unless an exact key from this same capture is already
available. The parameter call requires exactly one `--event-ordinal` or `--event-path`, reselects it,
waits for a stable complete tree and verifies the final scope. An empty parameter list is meaningful
only for a successfully selected event; unavailable/incomplete trees fail instead of becoming empty.
The five event-fact operations take the same exact event selector and return stable table/context/
source identities. Duplicate column names retain occurrence. `capture.object-details` takes
`--source-ordinal`, not an event key; it resolves the complete official object catalog before
matching the Viewer object. Never reinterpret an availability entry of `unavailable` as an empty
shader source, resource content, placement, alias relation or object relation.

For an RT capture, begin with event substrings such as `TraceRays` and
`AccelerationStructure`, then inspect the returned object type catalog before passing an exact
`--type`. Then use the outline to locate exact build/trace calls and the parameter atom for their
typed inputs. This still does not prove TLAS/BLAS Inspector hierarchy, geometry, resource contents
or BVH export; those require separate real-fixture-backed operations.

The four Timeline atoms have `scope: wholeTrace` and require no pass seed:

| Command | Collection / selector |
|---|---|
| `trace.timeline-metrics` | `metrics`: key, row/series/source ordinals, labels, suffix, unit and availability |
| `trace.timeline-samples --metric-key <key>` | `samples`: original timestamp/value and mapped display time |
| `trace.context-intervals` | `intervals`: label, relative start/end, captured-context flag |
| `trace.queue-sync-events` | `events`: complete decoded Wait/Signal records and object values |

Use a metric key from the same report and decoder. Its discriminator includes the exact UI DLL
and capture clock; the request and result additionally carry the trace identity. Repeated labels
are distinct curves. Timeline atom limits are 1..10,000, still subject to the 1 MiB response bound;
follow `nextCursor`, not the requested limit, to avoid skipping samples.

`clock.unit` is ns. Absolute timestamps are decimal strings to preserve integer precision; do not
assume a Unix/UTC domain. `relativeTimeNs` keeps the original offset. `displayTimeNs` reproduces that
Viewer's mapping: 2026.3.1 clips to the capture end, 2026.2 retains samples past it. `clipped` marks
the difference. Negative/invalid source values stay visible with unavailable state; never convert
them to zero. Percent suffixes have unit `percent`; other units remain `unknown` with their original
display name/suffix. This is not an aggregate-counter equivalence guarantee.

Context labels may identify other processes; they do not establish stable process/context IDs.
`contextIdentityAvailability: unknown` and `collectionOrigin: viewerDecoded` do not certify whether
an interval was recorded by the scheduler or synthesized by the Viewer. A single full-span Context
bar is insufficient evidence of scheduling collection. The older Viewer can include intervals after
capture end; `extendsBeyondCapture` preserves that fact rather than clipping it away.

`match-queue-sync` is a deterministic wrapper (limit 1..500). It scans complete sync pages and joins
equal object/type/value and decoded end timestamps across different queue indices. `matched`,
`ambiguous`, `partiallyMatched`, and `unresolved` remain distinct. It does not choose the nearest
Signal or infer transitive delay/causality. `intervalStartToSignalNs` is exact endpoint subtraction,
not an independently measured hardware stall duration; it is null when either start is unknown.
Decoded Signal/end intervals include the Viewer's 10 ns display padding. Boundary records outside
capture are retained with `intersectsCapture`; missing starts use null and `startAvailability: unknown`.

For several already resolved comparisons, `compare-timings --pairs-file <path>`
accepts a local **UTF-8** JSON object with `pairs`: 1..32 objects containing
`targetEventOrdinal`, `baselineEventOrdinal`, optional `label` and optional
`sampleGroup`, at most 64 KiB in total. Use returned identities from the respective
traces. Both optional strings are caller metadata, limited to 120 characters;
`sampleGroup` must be nonblank when supplied. Neither proves a capture setting.

Write the file with explicit UTF-8 in Windows PowerShell 5.1 and PowerShell 7;
the Windows PowerShell default `>`/`Out-File` encoding is unsuitable:

```powershell
$request = @{ pairs = @(
    @{ targetEventOrdinal = $targetOrdinal; baselineEventOrdinal = $baselineOrdinal }
) }
[IO.File]::WriteAllText($pairsPath, ($request | ConvertTo-Json -Depth 4), [Text.UTF8Encoding]::new($false))
& $nsa compare-timings $trace --baseline-trace $baselineTrace `
  --pairs-file $pairsPath --workspace $workspace
```

Only pairs in the requested `--cursor`/`--limit` page are evaluated; `sourceOrdinal`
retains the original pair-file index, and `statisticsBasis: currentPage` applies
to every returned summary. Default summaries use the exact parent tree paths,
object, thread, description and depth of both endpoints
(`groupingBasis: exactTargetAndBaselineContext`). For explicitly comparable
samples across frames, set the same `sampleGroup` on their pair objects; this is
a caller-declared grouping (`groupingBasis: callerDeclaredSampleGroup`), still
requiring equal event names and depths. Check those grouping fields before
treating a median as repeated measurements of the same work.

If an all-pairs summary is needed, request a single page large enough for the
supplied file (at most 32 pairs). Do not average page medians to obtain a global
median. The CLI never chooses or infers matching scopes.

For a known metric, use `find-metrics ... --name-contains <name>` or
`--source-ordinal <returned-ordinal>`, exactly one. For sampled source rows,
`find-source-hotspots` requires the exact ShaderKey plus one `--view`; it reports
coverage only for that view (and lists available views in `error.detail` if missing).

For multi-step inspection of one `.ngfx-gputrace`, prefer `batch <trace> --commands-file <json|->`
with `{ "commands": [{ "id": "...", "operation": "...", "args": [...] }] }`. It runs all
commands in one warm Viewer session, deduplicates shared provenance/warnings to the top level,
and closes the session automatically on exit unless `--keep-session` is passed.

Concise default output truncates long API descriptions (>200 chars) in multi-row event/range
listings and omits default zero occurrences, redundant `preciseValue`, `"available"` tags, and
empty shader stalls/correlation; pass `--detail` when full untruncated strings or verbose
fields are required. `trace.events` accepts `--within-event-ordinal`, `--name-contains`,
`--action-only`, and `--around-event-ordinal N [--before B] [--after A]`. `trace.range-shaders`
accepts `--sampled-only`, `--sort samples-desc|preorder`, and `--stage-contains`. `inspect-pass`
accepts `--best-effort` to preserve succeeded sections alongside `sectionErrors`. Counter atoms
accept `--scope frame` to read whole-frame `GPUTRACE_FRAME.xls` on markerless captures.

Python caller example:

```python
completed = subprocess.run(
    [nsa, "find-ranges", trace, "--name-contains", marker,
     "--workspace", workspace, "--timeout-ms", "180000"],
    capture_output=True, text=True, encoding="utf-8", timeout=210,
)
envelope = json.loads(completed.stdout)  # Parse failure JSON even when exit != 0.
result = envelope["result"]
if not result["isSuccess"]:
    recovery = result["error"].get("recovery")
```

Imports and variables above belong to the caller. If stdout is empty or invalid,
inspect captured stderr for a host/startup failure; do not manufacture success.
Allow the CLI's declared timeout plus shutdown time before the caller kills it.
In `cmd.exe`, quote the executable as well as each path, for example:

```bat
"C:\tools\nsight analyzer\nsight-analyzer.exe" describe find-metrics --workspace "D:\capture review"
```

Stdout is one JSON envelope: `operation`, `schemaVersion`, `result`. Check the
supported major version and `result.isSuccess` before using `result.value`.
Failure details are under `result.error`, with recovery under
`result.error.recovery`. Exit codes are 0 success, 2 invalid input, 3 not found,
4 unsupported, 5 unavailable, 6 adapter mismatch, 7 trace error, 8 Viewer error,
9 timeout and 10 internal/output-bound error. A successful doctor means its
checks completed, not that all dependencies passed or Viewer/replayer was opened.

Collections carry `totalCount`, `returnedCount`, `truncated` and `nextCursor` at
their own collection node. Reissue the same request with that cursor only when
more items are needed. `compare-ranges` defaults to changed/unmatched metric
rows; its page total differs from the overall matched/comparable counts.
Keep scope, source provenance, availability, numeric state and coverage with
selected evidence. Null/omitted/unavailable values never become zero.

Stdout JSON is capped at 1 MiB. Shader rows vary substantially in serialized
width, especially with `--detail`, so `trace.range-shaders` automatically returns
the largest stable row prefix that fits. When this happens, it emits warning
`runtime.response_page_reduced`, keeps the requested `limit`, and sets
`returnedCount`, `truncated`, and `nextCursor` to the actual page. Continue from
that cursor with the same filters and repeat until `nextCursor` is absent. The byte
bound is a transport constraint, not evidence of a damaged report, and paging never
modifies the input report.

When work ends, close each report with `viewer-session.close <trace>` using the
same `--workspace` and optional `--viewer`. `version` is sufficient for recording
which CLI build/package was used; do not repeat the full capability directory.
