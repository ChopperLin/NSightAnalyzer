# Capability matrix

## Status

- verified: product atom exists and closes against an offline fixture and/or the named real trace.
- implemented: product atom exists but its full acceptance variants have not closed.
- probed: probe 0.44 recovered and validated the fact; product atom is not complete.
- awaiting fixture: the scope is approved, but no matching real capture closes the fact family.
- unavailable: the selected report/build/input cannot provide the fact.
- out of scope: not a fact of an existing GPU Trace report.

The public catalog additionally labels ten deterministic wrapper operations: `find-events`,
`find-ranges`, `resolve-event`, `inspect-pass`, `compare-ranges`, `compare-frame-timing`,
`find-metrics`, `find-source-hotspots`, `compare-timings`, and `match-queue-sync`. They
compose the verified fact families below and do not add new facts or bottleneck judgments.
`describe`, `doctor`, and `version` provide operation contracts and local environment/package identity.

| ID | Semantic fact family | Probe evidence | Product status | Acceptance |
|---|---|---|---|---|
| ENV-001 | capabilities/decoder preflight | exact 2026.2/2026.3.1 host table and plugin checks | verified | refuse mismatched Viewer/build/Qt/bridge; no wildcard |
| TRC-001 | trace identity | local snapshots for both real reports | verified | non-empty extension, stable identity, optional SHA-256 |
| TRC-002 | capture metadata | frozen generic Trace Info oracle: 47 nodes / 42 fields; identical decoded values on both admitted hosts | verified on both admitted hosts | whole-trace scope, producer separate from decoder, named section paths, duplicate occurrences, exact paging and null/empty distinction |
| NAV-000 | range-grain outline | 493 of 4,951 single-frame events are ranges | verified | bridge-filtered skeleton, true preorder ordinals, grain label |
| NAV-001 | event page | 306,576-node report and final six-node page | verified | exact page closure, stable EventKey |
| NAV-002 | event parameters | DrawIndexedInstanced typed values; out-of-domain Dispatch fixture | verified | exact scope and typed leaf projection; invalid Viewer-decoded D3D12 values return unavailable |
| NAV-003 | bounded event candidate search | 52 single-frame ClearRenderTargetView matches; seven under exact scope 1680 | verified | one traversal, true EventKeys, preorder paging, exact optional ancestor |
| MET-001 | range metric catalog | 2026.2: 88 tables/409 rows; 2026.3.1: 90/1,627 | verified | exact tables/headers/descriptions/occurrences |
| MET-002 | range metric values | generated export equality and two real reports | verified | long-form values, precise Tooltip, paging |
| MET-003 | cross-frame refresh | frame 0/29 GBuffer values differ | verified | distinct EventKeys, no stale selection |
| SHD-001 | range shader inventory | 1,020 hashes, 133 sampled | verified | paged rows and stable ShaderKey |
| SHD-002 | shader profile | c709 fixed oracle values | verified | static/dynamic/stall/instruction projection |
| SHD-003 | shader instruction mix | row-specific vector verified | verified | distinguish shader mix from range mix |
| SHD-004 | complete Shader sample/stall distribution | 1,181 real model rows: 17-element vector equals 17 separately named columns; c709 closes on both exact hosts | verified | source-ordered buckets including zeros; empty/unavailable/unknown stay distinct; counts close to Shader samples |
| SRC-001 | DXIL/source rows | 480 c709 rows, 3,592 samples | verified | per-line samples/stalls/live registers |
| SRC-002 | SASS address correlation | 485 rows/242 addresses | verified | address-to-DXIL only in Standard |
| SRC-003 | HLSL/function rows | empty with exact missing PDB diagnostic; street traces with `--shader-pdb-path`: 29-file HLSL view, self samples close to the shader total | verified (2026.3.1) when the PDB is found; otherwise unavailable | rows keep their PDB file; self vs inclusive samples separate; DXIL interleaved HLSL lines never double count |
| SRC-004 | full SASS opcodes | Standard product declares Pro requirement | unavailable | no license bypass |
| SRC-005 | DXR source rows for one library export | street traces: RayGen/AnyHit/ClosestHit/Miss of a shared-hash state object, a second state object reusing export names | verified (2026.3.1) | row selected by hash plus exact stage/name/pipeline; repeated Source-panel label resolved by verified list order; on-screen provider only |
| SRC-006 | source instruction producer/consumer relations | exact DXIL lines 252/239; input and output location rows; line A/B/A oracle | verified on both exact hosts and packaged CLI | explicit pass, ShaderKey and line; self/inputs/outputs remain separate; whole request restores scope; all-location mode, stable paging and independent summary closure |
| RTL-001 | RT Live State per TraceRay call site | street traces: 2 call sites per range, 3-level call site/calling context/live value tree | verified (2026.3.1) | exact range + RT ShaderKey; function name plus DXIL library hash attribution; default columns only; empty vs unattributable explicit |
| ANA-001 | range instruction mix | frozen oracle has 56-category GBuffer and 52-category Deferred; whole-range context is restored after Shader Source | verified on the single-frame fixture | cold/source/B/A vectors; exact EventKey plus Timeline/summary context proof; unloaded inputs remain explicit `trace.range_instruction_mix_not_loaded` |
| ANA-002 | Trace Analysis | 30 per-frame models with top issues | verified | explicit pass seed, target-model barrier, paging |
| CNT-001 | counter catalog/values | 226 ranges by 646 counters | verified | duplicate occurrences and safe trace-copy cleanup |
| TML-001 | Timeline metric catalog and original samples | 117,072 values/timestamps close against the independent native graph oracle; public single/multi-frame paging | verified on both exact hosts | exact UI DLL hash/layout; no native function calls in product; ns originals and mapped display times separate |
| TML-002 | Context intervals and process labels | single-frame and multi-frame decoded Context rows | verified on both exact hosts | other-process rows retained; old-host out-of-capture rows flagged; native IDs and recording classification not invented |
| TML-003 | complete Wait/Signal records | backend collection: 340 entries versus 324 visible candidates | verified on both exact hosts | object occurrence keys, queue indices, values, unknown starts and padded ends preserved |
| SCP-001 | pass/marker PC sampling | stable on tested ranges | verified | only proven range grains |
| SCP-002 | single-draw PC sampling | sample denominator expanded unexpectedly | unavailable | range/shader/instruction atoms refuse a single-command scope with `trace.unsupported_draw_scope` |
| EXE-001 | full event execution state | 380-model selection audit; draw and range expose the same 506 pipeline roots | unavailable | no exact topology, viewport, target, binding or resource-state model in this report/build |
| EXE-002 | binding/resource metadata and usage | Vulkan descriptor fixture has bind/barrier commands but no decoded model; related actions disabled | unavailable | pointer-like command handles are not stable resource identities |
| RES-001 | resource contents/pixel history | absent from GPU Trace domain | out of scope for GPU Trace | separate Graphics Capture Live Replay family; see CAP-RES-001 |
| PRF-001 | Nsight Perf SDK live metrics | different producer and workflow | out of scope | user-approved future scope only |

## Graphics Capture facts

The detailed 24-family denominator, including Offline Replay, Ray Tracing Inspector and Live Replay,
is maintained in the [Graphics Capture capability matrix](graphics-capture-matrix.md).

The first four rows use documented metadata modes of the exact 2026.2 `ngfx-replay.exe`. Event/state
rows use device-free Offline Replay in the exact 2026.2 Viewer, Qt 6.8.1, bridge `probe-0.75`, under
a distinct unsupported/version-pinned compatibility profile. CAP-012/013 are bounded Live Replay
atoms and verify an explicit start/sample-or-export/stop lifecycle.

| ID | Semantic fact family | Fixture evidence | Product status | Acceptance |
|---|---|---|---|---|
| CAP-ENV-001 | exact capture decoder preflight | 2026.2.0.0 build 37991608 `--version` and file metadata | verified | exact runtime version/build/SKU on every request; no wildcard or inferred 2026.3 support |
| CAP-001 | capture identity and whitelisted producer metadata | `vk_descriptor_heap_probe.ngfx-capture`, 1,485,192 bytes, Vulkan, producer/build/GPU/driver/frame/UUID | verified | stable snapshot/optional SHA-256; producer separate from current decoder; captured environment and command line never emitted |
| CAP-002 | captured API function stream | 137 source-ordered records; six `vkCmdDrawIndexed` | verified | event index/thread/optional sequence ID, substring filter, stable paging and explicit absence |
| CAP-003 | captured API object catalog | 1,361 records across 22 API/type pairs; descriptor heap buffers and duplicate resource names | verified | source ordinal, UID occurrence, API/type/name/access flags, exact type/name filtering, full type counts and stable paging |
| CAP-004 | Offline Replay event hierarchy | 140/140 stable preorder nodes, two markers, six indexed draws; repeated identity hash closes | verified | exact ordinal/path/inclusive event span, kind, child count, object availability, paging and isolated one-shot lifecycle |
| CAP-005 | exact event parameter tree | draw event 106: six typed roots; Present event 139: three roots/eight children; ordinal and path selection close | verified | exact selection re-established and verified after stable complete tree; value kind/API type/path preserved; 1,000-node fail-closed bound |
| CAP-006 | event-scoped API state | draw 106: 13 fixed tables / 36 rows | verified | vertex/index input, raster/depth/stencil/multisample/blend tables retain exact context/headers/values |
| CAP-007 | object properties and usages | Buffer_175: 21 property nodes; event 104 READ usage | verified | metadata source ordinal resolves exact name/type/UID occurrence before Object Browser selection; relations unavailable |
| CAP-008 | event bindings | 13 stage models per buffer/image/sampler kind; 1,296 images + one sampler | verified | stage/table/source order, duplicate header occurrence and stable paging retained |
| CAP-009 | bound shaders | Vertex/Fragment ShaderEXT object identities from 13 stage models | verified | inventory available; source/bytecode/usage explicitly unavailable in this first projection |
| CAP-010 | resource descriptions | 1,296 bound images plus two targets | verified | binding/target context, format/type/subresource metadata; placement/aliasing/contents unavailable |
| CAP-011 | current target metadata | G-Color0 and G-Depth | verified | exact event scope and name/UID/aspect/format/type/mip/layer/components; no image contents |
| CAP-012 | current target decoded PNG | draw 106 / Color 0 and Depth built-in Resource Viewer exports | verified | explicit event/target scope, 12,340/12,864 bytes, 1637×1131, SHA-256, retained paths and replay stopped |
| CAP-013 | current target pixel values | draw 106 / Color 0 and Depth / (0,0), six labeled raw/post-processed rows each | verified | exact coordinate/dimensions/model stability; Pixel History explicitly unavailable |
| CAP-RT-001 | ray-tracing calls and acceleration-structure object identities | generic schema contract only; current capture has no RT | awaiting fixture | close real DXR or Vulkan-RT Build/Trace calls and AS object type/name/UID without special-case guessing |
| CAP-RT-002 | Ray Tracing Inspector TLAS/BLAS/instance/geometry hierarchy and built-in export | official Viewer surface, no local RT capture oracle yet | awaiting fixture | exact event/AS scope, complete stable hierarchy, export artifact validation; distinguish application AS from driver-internal BVH nodes |
| CAP-RES-001 | arbitrary replay-dependent resource/buffer contents | current target only; arbitrary object revisions are unclosed | awaiting fixture | exact object/revision/subresource/format, bounded export and content completeness proof |

## Viewer coverage ledger

This ledger implements the [Viewer completion plan](roadmap.md#viewer-coverage-completion-plan-active-2026-11-13).
It compares the standard `BASE`/`BASE_UNLOCKED` TSV bundle with GPU Trace Viewer surfaces and the
current public CLI. It does not equate Viewer visibility with an implemented atom. Separate per-panel
CSV/bytecode exports are not the standard bundle. Exported metric sets depend on the report and GPU;
range register allocation and range stall counters already overlap with the Viewer.

| Fact family from the comparison | Standard bundle | Current CLI coverage | Remaining work |
|---|---|---|---|
| Capture GPU, driver, API and producer/settings metadata | REPRO_INFO | `trace.metadata` returns capture-time fields; `trace.info` retains decoder identity | Both hosts and the installed-package reader pass closure |
| Per-frame duration and event/marker hierarchy | FRAME / D3DPERF_EVENTS | `trace.events`, `trace.outline`, `trace.analysis`, timing wrappers | Existing facts; verify frame/queue/occurrence scope in temporal dogfood |
| Full API event list and precise event parameters | Not the full event list | `trace.events`, `trace.event-parameters` | Keep invalid decoded parameters unavailable; do not infer indirect buffer contents |
| Range throughput, bandwidth, cache and traffic | Frame/range counters | Metric catalog/values, raw counter catalog/values | Existing facts; no claim that Viewer tables and export columns match one-to-one |
| Range warp occupancy and register allocation | Can be present | `trace.range-metrics` | Existing facts; preserve distinction from per-thread Shader registers |
| Range stall reasons | Can be present | `trace.range-metrics`, `trace.range-counters` | Existing facts; preserve counter units/denominators |
| Timestamped metric samples | Not the complete time series | `trace.timeline-metrics`, `trace.timeline-samples` | Whole-trace source arrays, stable keys/pages, raw and displayed ns, unknown units explicit; both hosts ([evidence](timeline-probing.md)) |
| Queue execution and overlap | Aggregates do not establish intervals | Event queue context and timings only | V1: establish complete interval coverage and stable queue identity |
| Wait/Signal records and Context intervals | Not the full relationships | `trace.queue-sync-events`, `match-queue-sync`, `trace.context-intervals` | All 340 sync records / 95 exact cross-queue matches on the multi-frame fixture; 87 new-host / 93 old-host Context intervals. Native context IDs and recorded-versus-synthesized origin remain unknown; no causal diagnosis ([evidence](timeline-probing.md)) |
| Shader inventory and pipeline/entry identity | No per-Shader inventory | `trace.range-shaders`, `trace.shader-profile` | Existing facts; retain duplicate entry/pipeline identities |
| Per-Shader registers, shared memory, CTA and theoretical warps | No per-Shader attribution | `trace.shader-profile` | V3: field-level completeness audit on current fixtures |
| Per-Shader samples, live registers and static instructions | No per-Shader attribution | `trace.shader-profile` | V3: field-level completeness audit; samples are not duration |
| Per-Shader stall distribution | Range aggregates only | Shader `stallBreakdown` in focused profiles/detailed inventory; source facts | 17-bucket projection and live CLI closure pass on both exact hosts |
| Instruction categories, samples and dependencies | Some pipeline/instruction counters | Shader/range vectors and `trace.shader-source-relations` for exact DXIL lines | Producer/consumer path passes both hosts and packaged CLI. HLSL/SASS line selectors are not admitted yet |
| DXIL/HLSL line hotspots | Not included | `trace.shader-source`, `find-source-hotspots` | Existing facts; require matching PDB for HLSL and preserve correlated-view accounting |
| SASS address/source correlation and opcode text | Not included | Address correlation; full opcode text unavailable in Standard | Retain license boundary; opcode closure requires a licensed real fixture |
| RT Live State call sites, contexts and values | Not included | `trace.rt-live-state` | Existing 2026.3.1 evidence; audit availability on the other admitted host |
| Trace Analysis issue rows and projected gains | Counters are inputs, not the analysis model | `trace.analysis` | Existing facts; keep Viewer findings separate from agent causal diagnosis |
| Metric names, units, descriptions and precise values | Raw counter names and values | Metric catalog/values and raw counter provenance | Existing facts; retain display precision and source differences |

Source evidence: [local corpus](probe-corpus.md), [verification oracles](testing.md), and the
[data semantics](performance-metrics.md). NVIDIA's
[GPU Trace UI](https://docs.nvidia.com/nsight-graphics/UserGuide/gpu-trace-ui.html) and
[Shader Profiler](https://docs.nvidia.com/nsight-graphics/UserGuide/shader-profiler.html) describe
discovery targets; they do not certify a particular report or an untested host for this adapter.

## Atom admission

A probed row becomes a verified atom only after:

1. semantic request/result contracts exist;
2. exact trace/scope identity and decoder provenance are returned;
3. selection and stability are validated internally;
4. paging closes against the raw oracle;
5. unavailable states are classified;
6. product JSON contains no Qt implementation identifiers;
7. real Viewer integration creates no CrashReporter beyond the session's startup-recorded guardian.
