# Atom-first roadmap

This is the implementation order. Probe 0.44 is the current legacy oracle.

## Graphics Capture support plan (active, 2026-11-16)

The user approved `.ngfx-capture` as a second product path and supplied the real
`vk_descriptor_heap_probe.ngfx-capture` fixture. The first slice uses the documented, exact 2026.2
`ngfx-replay` offline metadata CLI plus exact 2026.2 Graphics Debugger Offline and bounded Live
Replay paths. The [24-family completion matrix](graphics-capture-matrix.md) is 14/24 verified
(58.3% unweighted breadth): M0/M1 and two current-target Live families are closed; M2 and the
remaining M3 families stay fixture-driven.

| Phase | Work | Completion gate | Status |
|---|---|---|---|
| C0 | Exact capture/replayer identity and bounded metadata runner | exact `--version`, stable artifact identity, bounded child output/runtime, no environment leak or CrashReporter | Complete |
| C1 | Function and object atoms | source identity, filters, paging, type counts and real-fixture closure | Complete: 137 functions, 1,361 objects / 22 types |
| C2 | Offline hierarchy and exact event parameters | exact semantic keys, stable hierarchy paging, typed parameter tree, final-selection proof and one-shot cleanup | Complete: 140 hierarchy nodes; draw/Present typed trees close by ordinal and path |
| C3 | Object details, descriptors/bindings, shaders, resources, state and targets | row-specific complete semantic models seeded by C2 keys | Complete: five event-fact atoms plus exact Object Browser properties/usages |
| C4 | Real ray-tracing discovery | game fixture with Build/TraceRays calls and acceleration-structure objects | Waiting for user RT capture; generic discovery and parameter contracts are ready but no product RT claim is made |
| C5 | Ray Tracing Inspector hierarchy/export | TLAS/BLAS/instance/geometry completeness plus validated built-in artifact | Requires C4 fixture; driver-internal BVH remains a separate availability question |
| C6 | Live Replay current-target export/pixel | exact event/target scope, decoded artifact/model and explicit stop | Complete for Color 0 and Depth PNG/pixel values; game variants remain |
| C7 | Arbitrary resources, geometry, Pixel History and profiling | independent semantic model/export and completeness barrier | Pending; do not infer from C6 |

## Viewer coverage completion plan (active, 2026-11-13)

### Current priority: usable capability families

User steering: align the major capabilities first; postpone further field-by-field polish. The
ten major capability families now have usable public paths on the admitted fixtures. This closes
the major-family goal, not every Viewer field or unrecorded/licensed capability.

| Major family | Current state |
|---|---|
| Report identity and capture environment | Usable |
| Events, pass/frame hierarchy and timing | Usable |
| Range metric catalog and values | Usable |
| Built-in counter export | Usable |
| Shader inventory, registers and stalls | Usable |
| DXIL/HLSL/source hotspot correlation | Usable within recorded input/license limits |
| Trace Analysis | Usable |
| Deterministic search and comparison | Usable |
| Source instruction producer/consumer relations | Usable for exact DXIL lines; dual-host and packaged CLI gates pass |
| Raw timeline curves and complete queue/context relationships | Four semantic atoms and an exact synchronization join; dual-host fixture coverage |

The Timeline deliverable uses schema 2.4 / bridge .60. The [decoded Timeline path](timeline-probing.md)
is now admitted as four atoms plus `match-queue-sync`. Exact UI module hashes select the two real
layouts; the product reads bounded decoded structures without private function calls or QObject hooks.
Unknown Context IDs, recording classification, and non-percent metric units remain explicit limits.

Complete the GPU Trace fact families in the export/Viewer comparison, using the two admitted
Viewer builds. Viewer visibility is a discovery lead, not evidence that an existing public atom
exposes the fact. The coverage ledger in [capability-matrix.md](capability-matrix.md#viewer-coverage-ledger)
tracks these separately. Existing verified operations remain the baseline rather than being rebuilt.

| Phase | Work | Completion gate | Status |
|---|---|---|---|
| V0 | Map every comparison row to current operations, evidence and remaining gaps; restore current verification gates | Offline tests and local CLI verification pass; capture metadata is distinguished from decoder metadata | Complete; current suite passes 251 offline tests |
| V1 | Probe missing capture metadata, timestamped metric samples, context intervals and queue synchronization relationships | Bounded decoded-model evidence on real reports; exact time units, identities and availability established; no container/RPC access; native ABI exploration remains opt-in probe-only under AGENTS.md rule 7 | Complete for the three Timeline families; see the frozen semantic fixtures and time/identity limits |
| V2 | Promote each proven missing fact into its smallest semantic atom | Frozen probe closure, sanitized fixture, exact scope, deterministic paging, provenance, bounded output and lifecycle tests | Complete: four Timeline atoms and capture metadata |
| V3 | Close conditional Shader/source and Instruction Mix paths; audit source dependencies and per-Shader fields against the Viewer | Cold/warm and A/B/A selection closure; missing PDB, license limits and not-loaded remain explicit; no sampled counts presented as time | Major supported paths complete: full Shader stall vectors, exact DXIL relations, restored range context and source roundtrips. Further field-level polish is deferred per user priority |
| V4 | Compose precise temporal and normal/spike comparisons in wrappers and Skill | Real multi-frame dogfood preserves individual occurrences and overlapping queues; diagnosis remains in Skill | Exact queue join and Timeline Skill workflow complete; causal diagnosis remains in the Skill |
| V5 | Verify both exact hosts and ship a coherent local package | Contract tests, real-fixture closure, installed-package reader, bridge/schema/hash consistency and zero orphan CrashReporters | Complete: schema 2.4 / bridge .60; 251 tests, dual-host fixture gates, package full-curve/source gates, 7 installer cases and no orphan processes |

Each slice follows: retained probe evidence -> bounded live probe -> fixture -> atom -> wrapper/Skill
if needed -> targeted tests -> real-host verification -> package. Run baseline tests once and repeat
only affected checks after changes. Store raw report-derived evidence under `.local/` and commit only
sanitized fixtures. Record per-slice calls, output bytes and elapsed time.

For metric curves, prove the sample interval/timestamp and value unit; do not reconstruct a curve from
marker averages or invent samples by interpolation. For synchronization, preserve decoded object/value/queue/end identities and require an exact
join; event order, pointer-like handles and overlapping bars do not establish a dependency. Unknown
Context IDs and recorded-versus-synthesized interval classification must remain unknown. Product names and request parameters are finalized only after this proof.

Capture device/driver/settings metadata must come from the decoded report; `trace.info` currently
identifies the file and decoder, which does not prove the capture environment. Likewise, the Viewer
timeline contains more information than `trace.events` and `compare-frame-timing` currently expose.

A gap is complete only when callers can retrieve the proven fact, or when a fixture-backed capability
assessment establishes a specific unavailable/unsupported boundary. An unproven surface stays open;
adding an unavailable stub does not implement it. If one surface lacks an admissible read path,
record the evidence and continue independent gaps. Graphics Capture acquisition and arbitrary Live
resource contents remain outside the current admitted slice; capture work is tracked in C0-C7
above. Other Nsight products, full SASS without the required license and untested Viewer
versions remain outside this plan. The current corpus does not establish RTX 2060-specific metric coverage.

### Progress log

- 2026-11-16: extended the two admitted Live atoms to the existing `Depth` target (ordinal 1).
  Built-in export retained a validated 12,864-byte 1637×1131 PNG with SHA-256; pixel (0,0) returned
  six labeled raw/post-processed rows. Both isolated runs stopped replay, restored Start, preserved
  the caller fixture's size/mtime and left zero Viewer/CrashReporter processes.

- 2026-11-16: admitted bounded Live Replay through `probe-0.75`. Exact draw 106 / Color 0 starts
  Live Replay, opens Resource Viewer semantically, exports a validated 12,340-byte 1637×1131 PNG or
  reads six labeled pixel rows at (0,0), then explicitly stops and verifies Start is restored. The
  full matrix is now 14/24 verified; arbitrary resources/geometry/history/profiling remain separate.

- 2026-11-16: completed the initial M1 Offline Replay denominator through `probe-0.64`. Draw 106
  closes 13 state tables / 36 rows, 1,297 binding rows, two bound shaders, two current targets and
  1,298 resource-description rows. Buffer_175 closes 21 property nodes and exact event 104 READ
  usage. Unavailable shader source/bytecode/usage, resource placement/aliasing/contents, target
  contents and object relations remain explicit. M1 is 8/8; the full matrix is 12/24 verified.

- 2026-11-16: admitted exact 2026.2 device-free Offline Replay through `probe-0.63` as a distinct
  Capture Viewer profile. `capture.event-outline` closes 140/140 stable hierarchy nodes (two markers,
  six indexed draws); `capture.event-parameters` closes exact ordinal/path selection, six typed draw
  parameters and the nested Present tree. The adapter opens/deletes an isolated copy, keeps the
  caller fixture unchanged and leaves no Viewer helper/CrashReporter. M1 is 2/8 and the full matrix
  was 6/24 verified; descriptors/object details were next, independent of RT.

- 2026-11-15: admitted Graphics Capture as a user-approved second product path. The exact 2026.2
  `ngfx-replay` metadata CLI closes `capture.info`, `capture.events`, and `capture.objects` on the
  Vulkan descriptor-heap fixture: 137 functions and 1,361 objects across 22 types. Raw captured
  environment data is whitelist-excluded. Real RT/Inspector/BVH facts await a game capture.

- 2026-11-13: continued Viewer Timeline probing found parentless Qt row objects missed by the
  original object-tree scan. Exact-binary native research recovered 18 timestamped metric series
  (2,408 points each), 87 Context intervals including other processes, and 91 Wait / 233 Signal
  candidates. Native calls are compiled only with `-TimelineResearch`, excluded from default
  product builds. See [evidence and remaining contracts](timeline-probing.md); no atom was admitted.

- 2026-11-13: user requested direct SDK probing for raw curves, queue synchronization and context
  intervals. Audited all 35 public headers in Graphics SDK 0.9.0 and 0.9.2 (57/63 entry points) and
  compiled/ran non-injected probes. Both are capture-control surfaces; no existing-report timeline
  reader was found. The 0.9.2 additions retrieve generated artifact paths. Recorded separate fresh
  sampling / ETW routes and their unverified boundaries in [the SDK assessment](sdk-timeline-assessment.md).

- 2026-11-13: per user steering, major-family parity takes priority over further field polish.
  Added `trace.shader-source-relations` for exact DXIL instruction lines. The 252/239/252 sequence
  passes on both exact hosts, including the self-contained package on 2026.3.1; producer/consumer
  locations and their distinct count denominators match frozen oracles. Schema 2.3 / bridge .59
  passes 222 offline tests, CLI catalog checks and seven package installer cases. Caller hashes
  remain unchanged and sessions/CrashReporters exit. Major-family estimate: nine of ten usable;
  raw curve/complete queue-context extraction remains an explicit read-path limitation.

- 2026-11-13: `dotnet test NSightAnalyzer.slnx -c Release --no-restore` passes 157/157 tests.
  The live catalog declares 15 atoms, nine wrappers, three discovery entries and one transport entry.
  `doctor` finds the local pinned Viewer/bridge prerequisites; this is not runtime validation.
- 2026-11-13: found an obsolete `probe-0.52` assertion in `verify-cli.ps1` while the current bridge is
  `probe-0.55`; repair the gate before using it to accept any new coverage.
- 2026-11-13: repaired the CLI gate to compare the compiled catalog with both committed bridge
  versions; the local CLI verification passes. Fixed a user-observed one-shot Viewer window leak:
  `probe-0.56` applies concealment outside sessions and rejects stale installed bytes before launch.
  Native 25 ms monitoring on both hosts observed zero perceivable/foreground Viewer windows and zero
  orphan CrashReporters. See [window verification](testing.md#one-shot-window-concealment-regression-2026-11-13-probe-056).
- 2026-11-13: V1 capture metadata probe recovered 47 identical decoded rows on both admitted hosts,
  including capture producer, GPU/driver/API, collection settings and memory state. This is probe
  evidence, not yet a public operation. Next: semantic contract and sanitized fixture admission.
- 2026-11-13: moved six existing model-driven readers and Viewer failure/provenance warnings into
  the adapter. Operations no longer contain model/panel/Qt identifiers, and adapters no longer
  depend on Operations. Public atom contracts and selectors are unchanged; 157/157 tests pass.
- 2026-11-13: added `trace.metadata` with a fixed whole-trace bridge mode and a sanitized oracle
  fixture. All 47 oracle nodes match the dedicated bridge output; public paging closes 42 fields.
  Both exact hosts pass `verify-cli.ps1 -SingleFrameTrace`; 169 offline tests pass, including repeated
  labels, producer/decoder separation, absent/empty/zero, paging and malformed hierarchy refusal.
- 2026-11-13: moved event navigation/search, decoder info, metric catalog, Shader profile and bundle
  decoder requests into concrete adapter readers as well. Shared `RangeBundle` facts live in Contracts;
  wrapper matching/ordering policy remains above the atoms. No speculative version/provider interface
  was added. Timestamped curves and context/synchronization relationships remain probing work.
- 2026-11-13: moved report identity/snapshot handling into Core; Wrappers no longer import the adapter,
  and source-layer dependency checks prevent upward dependencies. The `.57` local package passes
  metadata paging/selection invariance/input preservation and all seven installer checks.
- 2026-11-13: timeline probing on the single-frame fixture and 2026.3.1 cataloged 388 Qt item models;
  no raw curve/context source was identified in that catalog. The timeline's separate scrubber object exposes no
  readable data property or data-returning Qt method; its callbacks require internal grid arguments.
  This rules out that inspected path, not every possible report/surface. No pointer invocation or
  screenshot path was attempted. Next: other real timeline/queue fixtures and narrowly scoped decoded
  surfaces; the curve and synchronization ledger rows remain open.

- 2026-11-13: V3 found a contextual scope bug: after Shader Source, a refreshed Instruction Mix could
  expose 39 source categories under the correct Deferred EventKey. Clearing summary selection alone
  was insufficient. The `.58` adapter also restores Timeline context and validates the final state;
  cold/source/B/A closure matches all historical category and stall vectors. The suite passes 196
  tests and a permanent real-fixture regression gate now covers this sequence.
- 2026-11-13: `.58` passes the full context regression on both exact hosts, including the packaged CLI
  on 2026.3.1; caller-report hashes are unchanged and all sessions close. The package passes seven
  bridge installer checks. During warm source/range transitions, 1,087 native observations found no
  perceivable or foreground Viewer window. No Viewer/CrashReporter remains after the runs.
- 2026-11-13: the 654 MB / 30-frame report closes an exact frame-0 GBuffer scope and the same 388
  item-model inventory. Generic models were checked by parent/view: configuration combos, filter
  completions, metric proxies, instruction summaries and Trace Info. The scrubber still exposes no
  readable data property/getter. This strengthens the inspected-path limitation; it is not proof
  that no other decoded surface could exist. Raw output: 3,836,446 bytes, 72.85 s; zero visible/focus
  observations and no CrashReporter remains. No curve or synchronization atom is admitted.
- 2026-11-13: the Shader field audit found that complete 17-state sample vectors were reduced to
  Top 3 in public Shader facts. Schema 2.2 now exposes `stallBreakdown` in focused profiles/detailed
  inventory, retaining zeroes, source order and explicit empty/unavailable/unknown states. 1,181
  real model rows close vector-to-independent-column equality; 208 offline tests pass. Remaining
  field audit includes theoretical-warp ranges/limiter facts, source latency and producer/consumer links.
- 2026-11-13: source dependency probes identify the three summary views and their shared instruction
  model. Selecting the exact Shader/provider without an exact source-line selection yields an empty
  instruction model, while a premature read can retain a different shader's 384-instruction summary.
  Neither is accepted as dependency evidence. Next: establish the source-line scope and validate the
  attached source provider with the final dependency rows before any atom admission.
- 2026-11-13: schema 2.2 Shader distributions pass `verify-shader-stalls.ps1` on both exact hosts
  and through the packaged CLI. Each development run uses two fact calls plus close and returns
  about 11.2 KB; the package passes seven installer cases. Input hashes are unchanged and no Viewer
  or CrashReporter remains. The curve, synchronization and remaining Shader/source ledger gaps
  stay open; this slice does not claim full Viewer coverage.

## R0 — Correct the baseline (complete)

- replace public-only/capture/Perf SDK assumptions with the real Viewer-hosted source;
- limit product scope to existing .ngfx-gputrace;
- define exact version, provenance, availability, identity, paging, and failure rules;
- keep generic probing controls out of product contracts.

## R1 — Viewer adapter and first atom spine (complete)

- direct NsightViewer2026_2 build 37991608 adapter, with no generic provider interface;
- bounded one-shot Viewer lifecycle using request/trace identity, schema validation, timeout,
  CrashReporter detection, and local artifacts;
- trace identity/capability atom;
- event page atom and stable EventKey;
- event-parameters atom;
- range-metrics atom with long-form projection.

R1 closes against the generated trace, the real single-frame trace, and frame 0/frame 29 of the
30-frame trace.

## R2 — Shader and instruction atoms (complete)

- range shader inventory;
- focused shader profile;
- shader-specific instruction mix;
- range-level instruction mix;
- DXIL/HLSL/SASS-address source correlation;
- explicit missing-PDB, Pro-only SASS, and unsupported draw-scope states.

The c709 shader values are the fixed real-trace oracle.

## R3 — Analysis and counter atoms (complete)

- per-frame/range Trace Analysis projection;
- raw counter catalog/rows with duplicate occurrence identity;
- bounded artifact lifecycle for the built-in export.

The counter catalog/value path is closed on the single-frame report. Trace Analysis is closed by
the product CLI on the 30-frame report with an explicit GBuffer seed and all 30 frame rows.
The P0 denominator is now frozen; wrapper work may begin only after the verification/commit gate.

## R4 — Session transport (complete)

Replace repeated one-shot report loading with one serialized Viewer session per trace. Session reuse
must not change atom contracts, output ordering, availability, or provenance. A fresh-session replay
of the same atom must return the same semantic result.

The product now launches one concealed, non-activating Viewer per exact trace snapshot, serializes requests,
and closes it on idle timeout or `viewer-session.close`. The Viewer-owned CrashReporter pipe guardian
is recorded as the session baseline; only Viewer loss or an additional/replacement guardian
invalidates the session. Real-trace dogfood verified PID reuse, explicit close, and rebuild after a
forced Viewer exit.

The first bounded semantic-response cache is also closed. Stable, complete range-shader snapshots
are retained only inside that exact Viewer process. Cache hits still re-resolve, establish, and
verify the requested EventKey; GBuffer and DeferredLighting use distinct keys. On the single-frame
fixture, repeated range-shader retrieval fell from 9.18-10.17 s (9.44 s average) to 1.21-1.34 s,
while alternating GBuffer/Deferred/GBuffer preserved each page's result hash. Instruction Mix and
all error, timeout, truncated, action, and artifact-writing paths remain uncached.

## R5 — Deterministic wrappers (in progress)

The first comparative-hotspot slice is implemented:

1. `resolve-event`: exact name + explicit occurrence, optionally bounded by an exact ancestor;
2. `inspect-pass`: complete metric closure plus coverage-labelled shader Top-N; v1 leaves range
   Instruction Mix to its explicit atom and reports that family as not requested;
3. `compare-ranges`: same-trace or cross-trace target-minus-baseline deltas with paged metrics.
4. `compare-frame-timing`: same-trace alignment of two explicit same-grain events, an explicit
   Trace Analysis seed, and an explicit Present queue; it returns only display-based interval
   decomposition, validation, and target-minus-baseline deltas.

Still deferred until real dogfood proves their shape:

5. general `compare-frames` pass-matching policy;
6. `inspect-shader` wrapper (the source atom remains callable directly);
7. `export-agent-dataset`.

Wrappers resolve, page, join, filter, and compare. They do not diagnose.

## R5.5 — Agent-facing surface and cost (complete)

Dogfood of the CLI as an agent tool exposed four blockers, all now closed:

- range PC-sampling atoms accepted a single-command scope and returned a plausible result;
  they now refuse it (SCP-002);
- discovery required knowing the word `capabilities`, and the catalog carried only prose;
  `--help` and a bare invocation now return it with machine-readable parameters;
- `resolve-event` matched exactly, so the natural first query missed; `--event-name-mode contains`
  matches substrings and refuses an ambiguous query with the candidates' ordinals;
- orientation meant paging the whole event tree; `trace.outline` returns the range skeleton
  in one call.

Cost on the single-frame report: event page 3.5 s -> 2.15 s, `trace.outline` 2 s for the whole
skeleton, `inspect-pass` 6 calls / 77 s -> two atom calls / 16.91 s including a fresh Viewer and
first snapshot, then 3.02 s when repeated, `compare-ranges` 12 calls -> two strict bundle calls plus
its exact-event reads, and repeated range-shader calls -> about 1.3 s after the first stable snapshot.
Two pre-existing ordering instabilities were found and fixed while diffing before against after.

## R5.6 — Compact Agent interface gaps (complete)

The [Agent interface comparison](agent-interface-matrix.md) separates useful GPU Trace interaction
patterns from RenderDoc operations that require Graphics Capture replay. Probe 0.51 closed the three
gaps backed by already-proven facts:

1. `find-ranges` wrapper: bounded candidate search and Viewer-duration ordering over exact outline
   facts; return candidates instead of requiring a known occurrence;
2. `trace.range-metric-catalog/v1` atom: compact table/column/unit discovery for one exact range,
   with no metric value payload;
3. `trace.shader-profile/v1` atom: one exact stage/hash/occurrence shader fact, reusing the verified
   shader snapshot and cache;
4. `find-events` wrapper: bounded substring search across ordinary API events and ranges, with
   optional exact-ancestor scoping and no ambiguity failure.

The execution-context candidate was audited and rejected for this report/build: selecting an exact
event changed no state model among 380 decoded models, and draw/range selection exposed the same 506
Shader Pipelines roots. A Vulkan descriptor-heap trace with explicit bind and barrier commands also
created no binding/resource model among 381 models; marker and draw selection exposed the same four
pipeline roots. Binding and resource metadata are unavailable for the tested build/reports and may
be reopened only by a future real fixture that actually materializes those facts.

Real single-frame dogfood returned warm `find-ranges` in 2.10 s (one 4,951-event traversal), the
88-table header-only metric catalog in 1.88 s, and a cached singular shader profile in 1.25 s. Their
compact JSON results were 3.6-22.4 KB. The first shader snapshot remained the expensive operation at
9.23 s in an already-open Viewer; the profile projection adds no second model read.
The first `find-events ClearRenderTargetView` request took 8.60 s and returned 20 of 52 matches in
10.7 KB; the next exact-scope request took 2.08 s and returned all seven matches in 3.7 KB.

Resource contents, pixel history/debugging, post-VS mesh data and render-target export remain
outside GPU Trace and are not roadmap candidates. New operations must report dogfood call count,
bytes and elapsed time as well as semantic closure.

## R6 — Skill and dogfood (ongoing)

The packaged Agent Skill routes investigations through the verified atom/wrapper surface without
requiring product source reads or one-off analysis scripts. Dogfood records missing facts, call count, bytes, elapsed time,
stale-selection failures, and unsupported claims.

When dogfood exposes a gap, promote only the smallest repeatable objective fact into an atom. Search
policy and bottleneck judgment remain above the atom layer.

## R5.7 — Concise defaults and focused evidence (CLI v2)

- Default concise JSON, 20-item pages and Top 5 shaders; detailed fields opt in with `--detail`.
- Short `capabilities` plus `describe <operation>` / operation-level help and structured recovery.
- Paged `inspect-pass`; section-driven range reads; metric-only comparisons avoid shader and Instruction Mix activation.
- Shader source resolves stage/hash/occurrence against the verified inventory and checks final semantic identity.
- Packaged Skill routes by intent and includes evidence and recovery references; no causal judgment enters wrappers.

## R5.8 — Accurate focused retrieval and portable clients (CLI v2.1)

- Missing samples, absent tables, ambiguous shader joins, and numeric source/resolution changes remain explicit.
- `find-metrics` locates exact metric cells; `find-source-hotspots` ranks a complete explicit source view with coverage.
- `--sections timing` and `compare-timings` avoid metric/shader work for timing questions. Batch statistics use the
  current page and exact context, with explicit caller sample groups for repeated measurements.
- Bounded metric snapshots reuse values only after fresh catalog/scope validation in the exact live session.
- `doctor`, `version`, machine-readable option constraints, and absolute `--workspace` support shell clients
  independently of their working directory or Agent brand.
- The Skill requires configuration/control-variable evidence for causal claims, including SER combined with
  thread-reordering changes. Timing/counter differences alone cannot identify which configuration changed.

## R5.9 — Exact Viewer host compatibility (complete)

- One embedded immutable host table admits only 2026.2 build 37991608 and 2026.3.1 build 38722833.
- Each entry pins application version, build, SKU, Qt runtime, bridge compile Qt, and default executable path.
- 2026.3.1 closes the full single-frame slow workflow and agent cache/session workflow against the real fixture.
- Future compatible builds add one real-fixture-backed JSON entry; changed semantic paths get version-specific code.
- No major/minor-family wildcard or hypothetical provider abstraction is introduced.

Further product atoms still require a missing objective fact and a real fixture. Automatic matching across
unrelated traces, causal scoring, and statistical significance are not inferred from these summaries.

Earlier sections record v1 behavior and measurements; current behavior is documented in README and architecture.
