# Verification strategy

## Graphics Capture offline metadata closure (2026-11-15)

The exact 2026.2.0.0 build 37991608 `ngfx-replay` closes three read-only atoms against
`vk_descriptor_heap_probe.ngfx-capture`: `capture.info`, `capture.events`, and `capture.objects`.
The 1,485,192-byte Vulkan fixture returns 137 source-ordered function records and 1,361 object
records across 22 API/type pairs. Live CLI checks close exact runtime `--version`, whitelisted
producer metadata, six filtered `vkCmdDrawIndexed` events, and two named descriptor-heap buffers.

Contract tests reject duplicate event identities and malformed types, preserve absent sequence IDs
and duplicate object UIDs through occurrence, exercise paging/filtering, and prove that raw
`process_environment` input cannot enter the public value. Synthetic RT-shaped rows prove only that
generic function/type names are lossless; a real RT capture is still required for product RT and
Inspector claims.

## Graphics Capture Offline Replay closure (2026-11-16)

Exact Viewer 2026.2.0.0 build 37991608 / Qt 6.8.1 / `probe-0.75` closes the initial M1
device-free atom set on the same real fixture. `capture.event-outline --limit 500` returns all 140
preorder nodes twice with the same identity hash: Frame 1 through `vkQueuePresentKHR`, two markers
and six `vkCmdDrawIndexed` calls. Paging retains exact ordinal, tree path, inclusive event span,
kind, child count and object availability.

`capture.event-parameters` closes both ordinal and path selection. Draw ordinal 106 returns six
typed roots (`indexCount=36`, `instanceCount=216`); Present ordinal 139 returns 11 nodes (three roots,
eight nested fields) including `pPresentInfo.waitSemaphoreCount=1`. Each call re-establishes the
selection, requires a stable complete tree and proves the final selection still matches. Three
consecutive draw calls and the repeated outline calls completed without recovery.

The product opens a run-local copy and removes only that exact copy after byte-length/path
validation. The caller fixture remains 1,485,192 bytes at the same UTC write ticks; no run input
copies, Viewer helpers or CrashReporters remain. A 100 ms request exits 9 as timeout and also leaves
no process. During closure, a 200 ms polling override activated Offline Replay before the helper was
reliably ready and produced CrashReporter; retaining the oracle's 500 ms poll floor eliminated the
failure in repeated runs. One isolated retry remains as bounded transport recovery and is surfaced
with `capture.viewer_recovered` if used. Crash injection/reproduction also proved that an immediate
retry repeats the failure after all processes disappear; recovery therefore cleans descendants,
waits a 10-second helper quiet period, then makes its single retry.

The draw-106 fixed model profiles additionally close:

- `capture.event-state`: 13 tables / 36 rows;
- `capture.event-bindings`: 13 models per binding kind, 1,296 images plus one sampler;
- `capture.event-shaders`: Vertex/Fragment ShaderEXT identities across 13 stage models;
- `capture.current-targets`: two attachment rows;
- `capture.event-resources`: 1,298 bound/target description rows;
- `capture.object-details --source-ordinal 17`: Buffer_175's 21 property nodes and event 104 READ usage.

Each fact profile stabilizes twice, retains exact event/object scope and refuses changed model counts.
Duplicate binding headers retain column occurrence. Unclosed shader/resource/target/object subfacts
are explicit unavailable states rather than successful empty collections.

## Graphics Capture Live Replay closure (2026-11-16)

The same fixture closes two bounded M3 atoms at draw 106 for both current targets: ordinal 0
(`Color 0`) and ordinal 1 (`Depth`). `capture.export-current-target` invokes Resource Viewer's
unique built-in PNG action, retaining 12,340-byte and 12,864-byte 1637×1131 files with SHA-256 while
validating scope, freshness, signature and dimensions. `capture.current-target-pixel --x 0 --y 0`
returns stable Red/Green/Blue/Alpha/Depth/Stencil raw and post-processed rows for each target. All
four isolated calls prove final event selection, click no screen coordinates, explicitly stop Live
Replay, observe Start restored and leave zero Viewer/CrashReporter processes. The caller fixture
remains 1,485,192 bytes at UTC write ticks 639231043832999966. Pixel History is reported unavailable
rather than inferred from the value model.

The self-contained package closes both Live atoms with `probe-0.75` and zero lingering processes.
Final local artifact: `nsight-analyzer-aa4c35f9ff92-dirty-windows-x64.zip`, SHA-256
`5d127ca857a3535c445ba4d953f03f4e6077ab57e2c106feb816c2647a73bf9d`, content fingerprint
`a9c83cfefdbc7ceac08120b1f7916cbbb9baae6148f6ebd1ec0958ddba65f6af`; all seven packaged-bridge
install/repair/rejection cases pass. This local `-SkipHubPublish` build was not externally published.

## Timeline product closure (schema 2.4, probe-0.60)

The major Timeline families are now admitted as four atoms and one exact-join wrapper. The current
catalog is 48 entries: 34 atoms, 10 wrappers, 3 discovery commands and 1 transport entry. The final
offline suite passes 269 tests; CLI baseline verification, all 7 package installer/repair/rejection
cases, source/header/bridge hash checks and `git diff --check` pass.

`verify-timeline.ps1` passes these real-report variants:

| Decoder / report | Catalog series | Samples per selected curve | Context intervals | Sync records / Waits | Additional closure |
|---|---:|---:|---:|---:|---|
| 2026.2 / single-frame | 844 | 2,408 | 1 | 26 / 13 | Source and packaged CLI: Timeline -> Shader Source -> identical Timeline samples |
| 2026.3.1 / single-frame | 2,062 | 2,408 | 1 | 26 / 13 | Source CLI: full sample collection and Shader Source roundtrip |
| 2026.2 / multi-frame | 844 | 69,349 | 93 | 340 / 95 | Entire sample curve closes; all 95 Waits match uniquely |
| 2026.3.1 / multi-frame | 2,672 | 69,349 | 87 | 340 / 95 | Packaged CLI: entire curve closes; all 95 Waits match uniquely |

The older Viewer's full-curve run first stopped at the Context assertion because it expected the
new host's 87 rows. Inspection proved 93 real rows, with seven extending beyond capture end;
the corrected 93-row gate passes. Its completed sample pages and the packaged new-host pages agree
on all 69,349 original timestamps, relative offsets and values. The fixture preserves this host
difference instead of deleting or clipping the older Viewer's data.

The independent native oracle had already closed 117,072 values/timestamps against full-resolution
graph buffers. `verify-timeline-product.py` now independently closes product single-frame samples
(2,408), the available multi-frame oracle prefix (4,096), the first 18 catalog identities and all
26/340 decoded synchronization records, including object identities reconstructed from retained
decoded-record evidence. No public claim treats the 4,096-point oracle as a full 69,349-point oracle.

Sanitized fixtures `timeline-{single,multiframe}-2026.{2,3}.json` retain numbers, ordering, boundary
records and availability. Tests additionally reject decoder/key/scope mismatches, dropped/reordered
pages, invalid clipping, guessed Signal matches and silently overwritten duplicate labels. Large
sample pages exercise the actual 1 MiB envelope limit and retain the first omitted cursor.

Packaged new-host verification recorded 4,097 native window observations: zero perceivable windows
and zero foreground ownership. This is sampled observation, not a guarantee against arbitrarily
short transients. Both caller SHA-256 values are unchanged; all owned Viewers and CrashReporters exit.
The package bridge has research mode OFF, no QObject lifecycle-hook import, and no native-probe
schema. Both development Viewers have the same normal bridge binary installed.

Retained local evidence:

- Source single-frame old/new: `timeline-7ade15b718634102ba067dc2f0db8f6c`, `timeline-194116a3ee324157920e740d9f7ef817`.
- Source multi-frame old: full samples `timeline-3a34ecec349f4768ba1983beae1ff88f`; corrected full gate `timeline-5eea2357fb574d6dbc0c5176ffda5216`.
- Packaged old single/new multi: `timeline-0e8d4cbed8fc4559bd1edfc2fbcdfd37`, `timeline-544932aab6ec4017b0a2a31095685bb9`.
- Installer cases: `bridge-767a249de7254caea9c318de66767b56`; window observations: `timeline-package-window-observations.json`.

All evidence paths above are under `.local/verification`. The local archive is
`dist/nsight-analyzer-9dec6527af95-dirty-windows-x64.zip`, SHA-256
`d364d6b67cacdbac3fdc3d92cf6a8bf95f92b2c71db751fcd00d9c53593b2117`;
package content fingerprint `b824b038b33ea95f5db11cff58535ed5f8eeac6f31b6e282eae7a2ee074e8758`.
It contains normal bridge SHA-256 `7dfccb5a65d0584abb8cd3a72a7427c9172e3f1c5ccc50ed69c4ebe30e2ab5b6`.
This was a local `-SkipHubPublish` build; no external publication is implied.

## Source instruction relations (schema 2.3, probe-0.59)

The new `trace.shader-source-relations` atom closes one exact DXIL line against the three Viewer
tables: self instructions, input dependencies and output stall locations. The adapter restores the
Shader/provider and line within one request, requests all source locations, and waits until the
selected source row and independent self summary agree on samples/instruction count. It reads only
the safe five-column table proxies; the underlying model's internal columns 5-14 remain excluded.

The frozen line-252 fixture has 969 self samples and two Texture Fetch producers at lines 239/244,
with 961 dependency-attributed samples each. Line 239 has 15 self samples and output locations at
244/252/271, totaling 965 dependency-attributed samples. `verify-source-relations.ps1` runs 252/239/252,
checks exact scope and these independent oracles, compares the restored rows, closes the session,
and verifies the caller report hash. Unit tests cover paging, stale scope, missing tables/children,
summary mismatch and CLI selector validation. The current offline suite passes 222 tests.

The permanent gate passes on 2026.2 (48.54 / 36.77 / 36.75 s for the three fact calls) and on
2026.3.1 through the packaged CLI (62.74 / 35.85 / 36.05 s). The package also passes all seven
installer cases. Caller report hashes remain unchanged and both runs close their owned processes.

An initial warm call exposed an inappropriate generic readiness condition: changing the line within
the same Shader need not change the source provider. Only this atom replaces that condition with
the stronger exact line/provider/self-summary check. Other source reads keep their existing barrier.

## One-shot window concealment regression (2026-11-13, probe-0.56)

The product session created `WindowConcealer`, but the one-shot factory previously returned a bare
probe agent. Its `WINDOW_MODE=hidden` setting had no effect. Both entry points now install the same
early concealment filter and default to hidden; an explicit visible debugging mode remains available.

The harness validates a build manifest (source/version/installed DLL hashes) before starting Viewer,
and validates report identity, requested mode, observed window mode and bridge version in the result.
This prevents a stale bridge from ignoring concealment before the mismatch is discovered.
`-VerifyWindowState` performs read-only native window/foreground observations at a 25 ms cadence.

Real single-frame metadata probe, 47 decoded rows:

| Exact Viewer | Observations | Maximum perceivable owned windows | Foreground observations | Orphan CrashReporters | Elapsed |
|---|---|---|---|---|---|
| 2026.2.0.0 build 37991608 | 350 | 0 | 0 | 0 | 12.24 s |
| 2026.3.1.0 build 38722833 | 720 | 0 | 0 | 0 | 23.71 s |

The hidden results match every cell of the earlier 2026.2 visible probe and match across both hosts.
Raw evidence is under `.local/viewer-coverage/trace-metadata-*-hidden-v056*.json`. Sampling establishes
these observed runs, not proof against an arbitrarily short transient. A stale installed `probe-0.55`
was rejected before process start (`viewerExitCode: null`, 63 ms). Offline tests pass 157/157.

## Test layers

The Viewer coverage slice adds `CaptureMetadataTests` against a frozen, sanitized generic-probe
Trace Info export. The dedicated `trace-metadata` bridge mode closes all 47 original nodes; the
public field projection closes 42 leaf/value fields across 20/20/2 pages. Tests cover repeated
section/field names, source order, absent/empty/zero, malformed/interleaved hierarchy and whole-trace
parameter isolation. Capture producer 2026.1 remains distinct from the decoding 2026.2/2026.3.1 host.

`probe-0.57` passed the single-frame CLI verification on both admitted hosts. The self-contained
package additionally passed three-page closure, a changed GUI event selection followed by identical
whole-trace metadata, explicit session close, and unchanged caller-report SHA-256. Seven packaged
bridge installation/repair/rejection cases passed. That slice passed 173 offline tests,
including source-layer dependency guards for Core, Contracts, Wrappers and Adapters.

## Range Instruction Mix context regression (2026-11-13, probe-0.58)

Refreshing the summary alone populated the cold model, but was insufficient after a source request.
The exact Deferred EventKey could then carry a source-context mix: 39 categories, 384 instructions,
zero samples. Clearing the summary selection alone did not repair it. The adapter now explicitly
restores Timeline context, clears the unique summary selection/current index, refreshes the summary,
and checks the context and exact EventKey again with the stable result. No shader is guessed as a seed.

`verify-instruction-context.ps1` runs cold GBuffer -> c709 source -> Deferred -> GBuffer in one session.
It compares every category and all 17 stall-vector entries with the retained historical oracle,
checks identical cold/restored public rows, closes the session and verifies the caller report hash.
The sanitized `range-instruction-vectors.json` keeps the earlier `.45` GBuffer and `.5` Deferred
values; `range-instruction-initialization.json` records only the new real context proof.

| Range | Categories | Instructions | Samples |
|---|---|---|---|
| GBuffer, ordinal 1773 | 56 | 130,656 | 39,508 |
| Deferred, ordinal 3901 | 52 | 93,400 | 42,801 |

Both exact hosts pass this sequence: 2026.2 / Qt 6.8.1 and 2026.3.1 / Qt 6.10.2.
The latter also uses the self-contained package in the permanent verification gate.
Each run makes four fact calls plus session close (about 108 s on 2026.2, 123 s on 2026.3.1).
Evidence is retained under `.local/verification/instruction-context-*`. All processes exit; 1,087
native observations during the packaged warm source/range transitions recorded zero perceivable
windows and zero foreground ownership. This observation excludes the earlier cold startup interval.
Seven installer/repair/rejection cases also pass for the `.58` package.

The offline suite passes 196 tests, including rejection of absent/false context proof and leakage of
Viewer model/activation details into semantic Operations. An empty model on another input still
returns `trace.range_instruction_mix_not_loaded`; this fix does not promise sampling data in every report.

1. Contract tests run without Nsight or a GPU against sanitized bridge JSON.
2. Projection tests close semantic pages against fixed raw probe output.
3. Optional Viewer integration opens a caller-supplied real trace and validates exact build,
   selection, model stability, output freshness, and CrashReporter lifecycle.
4. Oracle closure compares product atom output to probe 0.44 on the same trace and selector.
5. Host compatibility runs the same real fixture through every admitted Viewer entry and closes
   shared semantic facts plus explicitly version-specific additions.

Generic model discovery is never part of product verification.

## Contract test project

### Shader sample-distribution closure (schema 2.2)

The raw `Samples` vector in 1,181 Shader/pipeline model rows equals the 17 separately named columns
`SELECT` through `MISC` on Viewer 2026.3.1. This is the probe oracle for `stallBreakdown`, not a
distribution reconstructed from the Top 3. The sanitized layout/vector evidence is
`shader-stall-layout.json`; existing frozen Shader rows drive projection tests.

`ShaderStallBreakdownTests` covers complete vectors, observed zeroes, empty vectors, scalar totals,
unknown layouts, missing/negative values, detailed inventory and focused profiles. A comparison
regression moves samples outside the Top 3 while preserving the total and verifies that the change
is retained. The suite passes 208 tests.

`verify-shader-stalls.ps1` compares all 17 c709 values in the profile and detailed inventory to the
independent-column oracle and checks their sum is 3,592. It also closes the session and verifies
the caller report hash. The `.58` bridge is unchanged: the new schema projects already decoded facts.
Both exact hosts pass: the profile/detail/close sequence took 16.54 s on 2026.2 and 28.23 s on 2026.3.1.
The public outputs total 11,180 / 11,182 bytes respectively. The self-contained schema 2.2 package
also passes on 2026.3.1 (30.57 s), plus all seven bridge installer checks. No Viewer/CrashReporter
remains and all caller report hashes are unchanged.

`tests/NsightAnalyzer.Tests` runs layers 1 and 2 with `dotnet test`. It needs no GPU, no Nsight
installation, and no real report.

Fixtures under `tests/NsightAnalyzer.Tests/Fixtures` are real bridge output passed through
`tools/fixtures/sanitize-bridge-output.py`. That script renames only caller-authored
instrumentation names (dotted, underscored, or interior-CamelCase tokens such as
`GBufferPass` or `MeshSkinning.SkinOnGPU`), pointers, and machine paths. Viewer vocabulary is
preserved exactly, because the projection asserts on it: column headers, role names, metric
table/row names, units, and D3D12 call text. Every number, row/column position, occurrence,
source ordinal, and availability state is preserved verbatim, so a fixture still closes the
same structural oracles as the report it came from — 88 tables, 409 rows, 801 metric values,
56 instruction categories, and a 100-of-4,951 event page.

Shader hashes are semantic identities: the sanitizer preserves their equality/inequality relations
and never replaces every hexadecimal hash with a generic pointer. The source-hotspot fixture uses
`sanitize-source-hotspots.py` to remove source text while preserving row/sample/view identity.

Regenerating a fixture is deliberate: run the script against a run directory under `.local/runs`
and confirm the oracle counts above still hold.

## Fixed real-trace oracles

### Generated validation trace

- 18 register, SysL2, and VRAM values across two markers exactly equal the official
  GPUTRACE_REGIMES.xls export.

### Real single-frame trace

- `trace.outline` visits 4,951 events and returns 493 range-grain rows in one call, keeping true
  preorder ordinals (`GBufferPass` stays 1773) and labelling each row container or marker;
- GBuffer and Deferred ranges return different register/L2/VRAM values;
- draw event 1661 returns InstanceCount 94206 and StartInstanceLocation 262176;
- shader c709 returns 3,592 samples, 24 warps, 30 registers, 14 live registers, 544 static
  instructions, and 1,501 Long Scoreboard samples;
- its source projection contains 480 DXIL rows and 242 SASS address rows.
- the frozen range Instruction Mix oracle contains 56 categories; pipe `FMA`, family `FP32 Math`
  has 61,179 instructions and 10,343 samples for the tested GBuffer range. The `.58` adapter restores
  whole-range context even after a source request; genuinely unloaded input remains an explicit failure;
- built-in export contains 226 ranges and 646 counters, removes its generated trace copy, and
  reports GBuffer PS register allocation 62.7392% versus Warp Metrics 62.739219%.
- `find-events ClearRenderTargetView` finds 52 exact-key candidates; scope ordinal 1680 contains
  seven strict descendants at ordinals 1772 and 1774-1779.
- the Vulkan descriptor fixture contains bind, descriptor-set and barrier commands, but exact draw
  selection creates no binding/resource model; marker 9 and draw 13 retain the same four Shader
  Pipelines roots.

### Real 30-frame trace

- event total 306,576;
- offset 306570, limit 10 returns six nodes, hasMore false, ending in Present event 276761;
- frame 0 and frame 29 GBuffer each return 88 tables and 409 rows;
- 258 of 376 unique logical metrics change;
- frame-0 GBuffer returns 1,020 shader hashes, 133 sampled, and 27,432 shader samples.
- Trace Analysis returns 30 frames; frame 0 is 25.49 ms with top issues GPU Engine Activity 70.1%,
  VRAM Limited 10.1%, and L1TEX Long Scoreboard 9.2%.
- frame 13 and frame 29 align one-to-one with direct Present occurrences. Their Trace Analysis and
  consecutive-Present deltas are both 5.43 ms at Viewer display precision; the disjoint selected
  event decomposition is +5.19 ms before, +0.26 ms inside, and -0.02 ms after.

## Atom gates

Every collection test verifies total, returned, cursor, next cursor, truncation, and concatenated-page
closure. Duplicate names remain distinct. Unknown properties and invalid bounds fail.

Every scoped atom verifies the final observed EventKey equals the requested key. A stable metric
snapshot under the wrong selection is a failure.

The Viewer-process shader cache is tested as a semantic optimization, not call-order state. The
first exact request must produce a complete/stable/non-truncated model before admission. Repeating
that request must return the same projected value hash; alternating GBuffer (1773),
DeferredLighting (3901), then GBuffer again must use distinct keys and restore the original GBuffer
hash. Every hit also records equal target/current event paths. Instruction Mix, action,
timeout, error, and artifact-writing requests remain misses.

Probe 0.50 real timings on the single-frame fixture: a fresh-session GBuffer shader request took
16.07 s, including report open; already-open uncached GBuffer/Deferred requests were 9.18-10.17 s;
cache hits were 1.21-1.34 s. `inspect-pass` took 16.91 s from a fresh Viewer and 3.02 s on repeat.
The GBuffer and Deferred projected page hashes remained stable across G/D/G switching.

Probe 0.51 adds compact Agent entry points. Warm `find-ranges --grain marker --limit 20` took
2.10 s, visited all 4,951 events once, and returned 10.4 KB including shared ancestor context. A
name-filtered three-candidate result was 3.6 KB. `trace.range-metric-catalog` returned all 88 tables
in 1.88 s and 22.4 KB; every raw metric export was header-only and carried no `nodes`. The first
singular shader profile took 9.23 s to establish the shader snapshot in an already-open Viewer, then
1.25 s / 3.9 KB from cache while re-verifying the exact EventKey.

The first `find-events ClearRenderTargetView --limit 20` request took 8.60 s, traversed 4,951 events
once, and returned 10.7 KB. The next scoped request took 2.08 s and returned all seven matches in
3.7 KB. Both used one atom call; the second request paid no report-open warmup.

Range metrics, range shaders, and range instruction mix additionally verify scope grain. The Viewer
reports an event range as a single command index or an inclusive span; only a span is a pass/marker
range. A single-command scope returns `unsupported` / `trace.unsupported_draw_scope` (SCP-002)
rather than a plausible value, because its PC-sampling denominator expands beyond the selected
command. Real-trace closure: single-frame ordinal 1774 (`ClearRenderTargetView`) is refused by all
three atoms with exit code 4, while ordinal 1773 (`GBufferPass`) still returns 88 tables, 409 rows,
801 metric values, 56 instruction categories, and 676 shader identities.

Every real run verifies:

- exact Viewer product version/build and bridge presence;
- fresh artifact with matching requestId and trace reportId;
- expected schema and complete status;
- bounded elapsed time and output;
- Viewer exit or controlled session state;
- no additional/replacement CrashReporter beyond the live session's startup-recorded child, and no
  surviving child after session close.

## Wrapper gates

- `find-events` traverses the Event List once, pages the matching subsequence in strict preorder,
  preserves true EventKeys, and verifies an optional exact ancestor before applying scope;
- `find-ranges` traverses the Event List once, returns a bounded duration-ordered page, preserves
  true EventKeys, and verifies an optional exact ancestor before applying strict-descendant scope;
- `resolve-event` scans stable preorder pages, requires an explicit occurrence, and never chooses
  an ambiguous same-name range implicitly;
- `inspect-pass` closes every available source page, verifies every returned scope against the
  exact event, reports shader truncation plus sample coverage, and marks range Instruction Mix as
  explicitly not requested; the independent atom owns that stateful fact family;
- `compare-ranges` joins metrics by table/row/column name plus occurrence, retains source ordinals
  on both sides, preserves target-only/baseline-only, and computes deltas only for comparable values;
- `compare-frame-timing` requires explicit target/baseline frame EventKeys, frame indexes, Trace
  Analysis seed, and Present queue; it verifies a contiguous one-to-one frame/Present sequence and
  rejects unaligned timing rather than guessing context;
- frame timing exposes the preceding-Present-to-event-start, selected-event, event-end-to-Present,
  and consecutive-Present intervals as Viewer-display arithmetic. Bottleneck labels remain absent;
- metric deltas have stable cursor/limit paging and per-table completeness summaries;
- the real single-frame Dispatch fixture whose Viewer model reports a dimension above the D3D12
  semantic maximum returns unavailable instead of a successful workload fact;
- duration deltas identify Viewer display precision as their basis;
- different event names or depths produce objective warnings, not a diagnosis.

The single-frame wrapper closure resolves GBuffer to preorder ordinal 1773 and DeferredLighting to
3901. Their mechanical comparison closes 801 matched metrics and a
56-versus-52 instruction surface (57 joined identities). The real 676-row shader inventory contains
repeated stage/hash/name/pipeline tuples: cross-range shader comparison now explicitly returns
`wrapper.shader_comparison_ambiguous`, because row occurrence alone cannot prove correspondence.
This sibling comparison validates the
wrapper contract only; it is not accepted as causal evidence.

## Safety

Real traces, shader source, raw model output, Viewer logs, and generated counter exports remain in
.local/. Verification only removes run directories it created and resolved under that root. It never
deletes or overwrites the caller's report.

## CLI v2 efficiency and identity checks

`AgentEfficiencyTests` closes brief output against detailed fixture facts, verifies complete metric
pagination and shader coverage, bounds the short catalog and default inspection response, checks
section-independent comparisons and actionable overflow errors, byte-fits variable-width shader
pages in both compact and pretty JSON while retaining a stable continuation cursor, and round-trips
stage/hash/occurrence into shader-source selection. A sorted proxy may have a different row path;
semantic identity must still match. Duplicate source identities that the pinned bridge cannot
distinguish are unavailable.

The published skill includes `references/analysis.md` and `references/recovery.md`. Package smoke
checks use schema 2 and default concise output. Interactive dogfood records default (no formatting
flags) discovery, pass inspection, metric-only comparison, shader profile/source round-trip and session
close: elapsed time, response bytes, selected identities, counts and no retained CrashReporter.

## CLI v2.1 accuracy and efficiency

`AccuracyRegressionTests` checks missing versus empty versus zero samples, explicit table coverage,
shader join ambiguity and row reordering, and numeric source/resolution changes without a value delta.
`MetricSnapshotTests` covers trace path/snapshot, session/PID/process instance, adapter identity,
content integrity, and header-catalog closure. `BatchTimingTests` checks explicit pair validation,
current-page execution, exact context separation, caller sample groups, and unavailable timing exclusion.
`FindMetricsTests` and `SourceHotspotsTests` close metric search and source hotspot ordering/coverage to fixtures.
`CliUsabilityTests` checks machine-readable option constraints, duplicate arguments, read-only doctor,
version identity and absolute workspace routing.

On 2026-10-04, a single-frame real Viewer run under an isolated workspace verified:

- timing-only comparison: two event calls, no metrics/shaders, 2,573 stdout bytes;
- first and subsequent metric pages: 801 total, 20 returned, 6.7–6.9 KB stdout; warm calls took
  1.79–2.02 s, including fresh header-catalog scope validation; the raw bridge export fell from
  1,902,604 bytes to 511,917 bytes (73% less) on a snapshot hit;
- GBuffer/Deferred/GBuffer switching retained exact keys, and mixed existing/missing table requests failed;
- named metric search followed by source-ordinal retrieval returned the same exact cell (1,550 bytes);
- c709 source hotspots: Top 20 captured 2,416 of 3,592 DXIL samples (67.260579%), 12,217 stdout bytes,
  in 24.86 s including source readiness; the full underlying view has 480 rows;
- different client working directories with the same workspace reused the same Viewer PID;
- session close removed the owned Viewer and CrashReporter; original report SHA-256 was unchanged.

Raw evidence is local at `.local/verification/agent-v21-20261004-073808/`. These are observed costs
on one report, not general latency guarantees. Metric snapshots primarily reduce repeated body export;
scope validation still costs a Viewer request. Source actions are not cached.
Shell smoke checks cover PowerShell, cmd and Python subprocess with Unicode/spaced paths and one JSON
result. They do not constitute end-to-end evaluations of external Agent models.

After building Release, repeat this workflow against the frozen single-frame report with:

```powershell
pwsh -NoProfile -File tools/verification/verify-agent-workflow.ps1 -SingleFrameTrace <report.ngfx-gputrace>
```

The script writes evidence under an isolated `.local/verification/agent-v21-*` workspace, checks both
batch pages, and closes/reopens Viewer to prove a new session cannot reuse a previous instance's metric
snapshot. It verifies the caller's original SHA-256 and cleans up the owned Viewer/CrashReporter in `finally`.
Use `-CacheOnly` for focused cache/session checks, and `-CliPath <exe>` to test a packaged executable.
Each cache receipt must be newly created by that invocation and close against its adjacent bridge output,
selected scope, and completed session request. Cleanup checks include additional/replacement CrashReporter
children using exact parent/process identity.

Pass `-ViewerPath <ngfx-ui.exe>` to either verification script to test one exact compatibility
entry. The 2026.3.1 acceptance run closes build 38722833, Qt runtime 6.10.2, bridge compile Qt 6.8.1,
90 metric tables/3,237 values, 675 shader identities/39,508 samples, 1,864 counter columns, shader
source, Instruction Mix, counter artifact cleanup, session reuse, restart, and graceful shutdown.

The 2026.3.1 agent regression at `.local/verification/agent-v21-20261006-102117-a2a08301/` confirmed
two timing pages each perform exactly two event calls, ambiguous shader joins fail explicitly, and
Viewer reopen invalidates old metric snapshots. Package verification records its current content
fingerprint in `dist/nsight-analyzer/PACKAGE.json` rather than treating a documentation-time hash as
permanent.

## Metric-independent DXR source closure (2026-11-03, probe-0.53)

The PBZ real trace exposed no Warp Metrics, while shader/source/event models were present.
The former universal 80-table prerequisite timed out before selecting the target, incorrectly
blocking independent facts. Readiness is now specific to the requested family; metrics still
require a populated, stable catalog. A bounded no-metrics result before UI mutation returns
`trace.range_metrics_unavailable` without poisoning the transport. Real pending actions still fail closed.

On Viewer 2026.2 build 37991608 / Qt 6.8.1, the new bridge and projection recovered:

- all 646 shader identities; unnamed pipeline labels resolve by the exact shader name,
  while stage/hash/occurrence and the final source-provider hash remain mandatory;
- the sampled RayGen's complete 11,131-row DXIL and 18,366-row SASS correlation models;
  all six continuation-function headers are structural, not missing sample vectors;
- source statistics by header identity, across normal compute/raster and optional RT columns;
- event 827 DispatchRays parameters after an explicit metric-unavailable result in the same session.

PBZ sample attribution did not change between command-list selections 823 and 855. Its counts
are not established as pass-local. Shader atoms and compositions now carry an explicit scope
warning. SASS opcode text remains unavailable in this Viewer SKU; no license boundary is bypassed.

Regression against the existing single-frame Ananta corpus retained GBuffer pixel register
occupancy 62.739219%, c709 source 480 DXIL / 485 SASS rows and 3,592 attributed samples.
The 144 automated tests include metric-independent readiness, wrong-scope/stability rejection,
empty pipeline identity, wrong provider hash, continuation headers versus missing instruction
samples, and all three observed source column layouts. Local raw evidence is in
`.local/pbz-fix/`; no commercial shader source is committed. This change was live-tested on
2026.2 only; the previously admitted 2026.3.1 host was not rerun for this increment.

## DXR library exports, RT Live State and request deadlines (2026-11-06, probe-0.55)

Fixtures: two real Blackwell GB20x D3D12 street traces captured with the real-time shader
profiler (default and no-feed variants), range `SharcQuery` (preorder 42). Each range holds two
DXR state objects; every export of one state object reports the same DXIL library hash, its
pipeline label is empty, and both state objects export `Miss`, `ShadowMiss`, `ClosestHit`,
`AnyHit`, `ClosestHitShadow`, `AnyHitShadow` and `RayGen`.

Root causes of `viewer.projection_mismatch` for `find-source-hotspots` on `Ray Generation`:

- the Shader Pipelines row was chosen by hash plus the inventory index of the shader among
  same-hash rows, but the Viewer's proxy sorts rows by samples, so occurrence 6 selected
  `ShadowMiss`, not `RayGen`;
- the Source-panel shader list (29 entries, one per correlated shader in inventory order) holds
  `RayGen` twice; the fixed occurrence 0 picked the other state object's export;
- the panel retains providers of earlier selections; with a shared library hash several providers
  contained the hash, and their accumulated models exceeded the 128 MiB output bound.

The bridge now matches rows on hash plus exact stage/name/parent-pipeline cells; the adapter
computes the label occurrence among correlated shaders and, for a later occurrence, verifies the
complete Viewer list and the final index; only the on-screen provider is exported and eligible.
On Viewer 2026.3.1 build 38722833 (development bridge loaded from a local Viewer copy, because
`QT_PLUGIN_PATH` is reset by the Viewer) all four DXR stages closed: RayGen, AnyHit, ClosestHit and
Miss source views attribute exactly their inventory sample counts (51,122 / 20,894 / 1,269 / 102 on
the default trace; RayGen 44,364 on the no-feed trace), in one session that had opened the other
exports first.

`trace.rt-live-state` reads `TraceRayLiveStateItemTreeModel`, which the probe oracle showed to be a
range-level list of every TraceRay call site (unchanged by the Shader Pipelines selection; only its
sample columns change with the range). Default-visible columns 0-4 and 6 are projected; the hidden
Samples/IL/execution columns were readable on 2026.3.1 but are not part of the product projection.
The product output for both traces closed against the oracle export (call site
`dxil (3811f63474ecb26d):3506`, 5 bytes / 2 values, live values at lines 1416 and 3260).
This atom has not been run on Viewer 2026.2, which is not installed on the test machine.

The event-export deadline change was exercised through the session protocol (`requestTimeoutMs`
reported, `requestPollPolicy: requestDeadline`); no available report needs more than 60 s to load,
so the long-load path itself was not reproduced.

The 151 automated tests add shared-hash export selection, repeated-label list closure and wrong
index rejection, selector-echo identity, stale-provider exclusion, RT Live State attribution
(other library, empty shader, non-RT stage, non-DXIL location, unclosed tree) and the new CLI atom.

## HLSL source, concealed Viewer, session lifetime (2026-11-06, probe-0.55)

Same street traces and Viewer 2026.3.1 build 38722833, development bridge loaded from a local Viewer
copy (the installed bridge cannot be replaced without elevation).

- Shader PDBs: the Viewer resolves them only through Tools > Options > Search Paths, a checkable
  path list stored as two QStringList variants. A plain path in the ini is ignored. After the
  Viewer wrote the PDB directory itself, both traces' RayGen (`8c9723a7e969b01fda2c4780ce96bf1a.pdb`,
  29 embedded source files) loaded HLSL. The adapter's encoder reproduces that Viewer-written value
  byte for byte (fixture `viewer-search-path-variant.txt`).
- With a PDB the HLSL view's self Samples sum to the shader total (A 51,122; B 44,364), the DXIL
  view's interleaved HLSL lines no longer double count (51,122), the Source-panel list closes as
  29 shaders followed by 35 source files, and RT Live State returns HLSL locations, inline frames
  and the DXIL IL Location used for identity. A SASS view that repeats samples on both HLSL and
  DXIL correlated lines is marked `duplicatedAcrossCorrelatedSources`.
- Matrix on traces A and B, hidden (default) and visible window: viewer-session.open (cold and
  reused), events, range metrics, Trace Analysis, range shaders, shader profile, DXIL and HLSL
  hotspots, RT Live State, Any Hit HLSL after RT Live State. Every operation succeeded in both
  modes and every value was identical between modes except elapsed time. A 250 ms foreground and
  window monitor saw no perceivable Viewer window in hidden mode and no Viewer foreground window in
  either mode.
- Session timing (A/B): `viewer-session.open` cold 9.4 / 7.0 s; reused 2.0 s; a reused
  `trace.events` 2 s (CLI process start included).
- The Viewer writes resolved debug info into the report it opened when it quits, and a `.layout`
  file beside it; trace B was rewritten that way during development. Sessions now open a
  session-local copy; the original report and its directory were unchanged after a full session.
