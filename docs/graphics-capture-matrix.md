# Graphics Capture capability matrix

## Purpose

This matrix is the completion ledger for the `.ngfx-capture` product path. It separates four
materially different sources/lifecycles:

1. bounded offline metadata from `ngfx-replay --metadata*`;
2. Graphics Debugger Offline Replay decoded state;
3. the Ray Tracing Inspector;
4. GPU-dependent Live Replay.

Viewer visibility or NVIDIA documentation is a discovery lead, not product completion. A row is
verified only when a semantic operation closes against a real fixture, exact decoder provenance,
stable identity/order, completeness, bounded runtime/output and clean process shutdown.

Official discovery references:

- [Graphics Capture overview and Offline/Live availability](https://docs.nvidia.com/nsight-graphics/UserGuide/graphics-capture-overview.html)
- [Graphics Capture UI and Ray Tracing Inspector](https://docs.nvidia.com/nsight-graphics/UserGuide/graphics-capture-ui.html)
- [Capture/replayer CLI](https://docs.nvidia.com/nsight-graphics/UserGuide/graphics-capture-cli.html)
- [Graphics Capture Automation preview](https://docs.nvidia.com/nsight-graphics/UserGuide/automation.html)

The Automation MCP is documented for packages that ship `ngfx-mcp.exe`; it is absent from the
currently admitted 2026.2 installation. No current atom depends on a hypothetical newer package.

## Status vocabulary

Each row has exactly one status. Apply this decision order; if versions/fixtures differ, split the
row rather than assigning two statuses:

1. **not a target**: deliberately excluded from the denominator or product path.
2. **unavailable**: an exact matching fixture/decoder audit proved the fact cannot be obtained.
3. **verified**: public atom plus real-fixture closure on an exact admitted decoder.
4. **fixture-ready**: a product contract already preserves the variant, but no matching real fixture
   has closed it. This wins over `documented-only`.
5. **documented-only**: NVIDIA documents a concrete UI/export surface for this exact fact family,
   but this repository has neither a product contract nor a retained probe oracle.
6. **pending**: no product contract, no retained fixture evidence and no exact official surface has
   been selected; a broad workflow mention alone is not enough.

## Completion summary

The denominator contains 24 useful fact families. It deliberately excludes capture acquisition,
screenshot scraping and driver-internal hardware BVH nodes.

The initial matrix pass is complete as a ledger: all 24 rows now have a concrete evidence status
and next gate. That is not a claim that all 24 are implemented—14 are verified, two are
fixture-ready, and eight remain documented-only pending the matching RT/game or independent
Live semantic oracle.

| Layer | Planned families | Verified | Fixture-ready | Unweighted breadth |
|---|---:|---:|---:|---:|
| M0 — offline metadata foundation | 4 | 4 | 0 | 100% |
| M1 — Offline Replay state | 8 | 8 | 0 | 100% |
| M2 — ray tracing and AS inspection | 6 | 0 | 2 | 0% verified |
| M3 — Live Replay data | 6 | 2 | 0 | 33.3% |
| **Total** | **24** | **14** | **2** | **58.3% verified** |

This does not mean the project is only 58.3% usable. M0 and the complete Offline Replay slice
are usable today: identity, API/object catalogs, hierarchy/parameters, state, bindings, bound
shaders, resource/target descriptions and object properties/usages. The earlier 16.7% foundation
has now grown to 58.3%. This
number measures unweighted breadth against the larger debugging/RT/replay target. It is not an
estimate of engineering effort, user value or release readiness: the infrastructure preflight row
and a large Live Replay family each count as one. The matrix's 24-family denominator is also
separate from the current CLI catalog's 34 atom entries.

## M0 — offline metadata foundation

Exact source: documented `ngfx-replay` metadata CLI from 2026.2.0.0 build 37991608. These operations
do not start Offline or Live Replay.

| ID | Fact family | Current operation/evidence | Status | Remaining gate |
|---|---|---|---|---|
| GC-ENV-001 | exact decoder preflight and provenance | runtime `--version`, file metadata, `doctor`; exact build/SKU/source schema | verified | add another exact row only with a matching real fixture |
| GC-ID-001 | capture identity and producer metadata | `capture.info`; Vulkan fixture, optional SHA-256, fixed whitelist | verified | add D3D12 and older-producer fixtures; never expose captured environment/command line |
| GC-EVT-001 | complete flat API function stream | `capture.events`; 137/137 records, source/event/thread/sequence identity, paging/filtering | verified | close multi-frame/multi-thread scale when supplied |
| GC-OBJ-001 | API object identity/type catalog | `capture.objects`; 1,361/1,361 objects, 22 types, UID occurrence, paging/filtering | verified | close D3D12 and large-game scale when supplied |

Both collection atoms require `has_unsupported_operation: false`; otherwise they return unavailable
instead of presenting an incomplete catalog as success.

## M1 — Graphics Debugger Offline Replay

NVIDIA documents Offline Replay as providing event hierarchy/API parameters, captured API state,
object/resource metadata, descriptors, shader bindings, shader metadata/source/bytecode/usage,
resource descriptions and current-target bindings without creating a rendering device. All eight
initial semantic families now close on the real Vulkan fixture through exact Viewer 2026.2,
Qt 6.8.1 and bridge `probe-0.75`. Subfacts not exposed by the admitted fixed tables remain explicit
unavailable rather than being inferred.

| ID | Fact family | Current evidence | Status | Smallest next atom / acceptance |
|---|---|---|---|---|
| GC-NAV-001 | event hierarchy, actions and marker nesting | `capture.event-outline`; 140/140 stable preorder nodes, Frame/annotation/marker/API-call kinds, two markers, six indexed draws, exact inclusive event spans and paging | verified | close multi-frame/D3D12/large-game variants when supplied; no seed EventKey required |
| GC-EVT-002 | structured parameters for one event | `capture.event-parameters`; exact ordinal/path selection, final-selection verification, typed nested tree; draw has 6 parameters and Present has 3 roots + 8 children | verified | close RT build/trace parameter variants on the first RT fixture |
| GC-STA-001 | event-scoped API state and API Inspector JSON | `capture.event-state`; 13 fixed semantic tables / 36 rows for draw 106, including vertex/index input, rasterizer, viewport/scissor, depth/stencil, multisample and blend | verified | close D3D12 and indirect/compute/RT state variants when supplied; no generic state dump product operation |
| GC-OBJ-002 | object properties, usages and related objects | `capture.object-details --source-ordinal 17`; Buffer_175 has 21 property nodes and exact event 104 READ usage | verified | relations are explicitly unavailable in the admitted model; close a relation surface independently if found |
| GC-BND-001 | descriptors, shader/resource bindings and root parameters | `capture.event-bindings`; 13 stage models per binding kind, 1,296 Fragment image descriptors plus one sampler, exact duplicate `Type` header occurrences | verified | close buffer/root-parameter and D3D12 variants on matching fixtures |
| GC-SHD-001 | shader inventory, metadata, source, bytecode and usage | `capture.event-shaders`; exact Vertex/Fragment ShaderEXT identities from 13 stage models | verified | inventory available; source/bytecode/usage explicitly unavailable in this initial projection and require separate closure |
| GC-RES-001 | resource descriptions and memory placement/aliasing | `capture.event-resources`; 1,296 bound image descriptions plus two current targets with format/type/subresource metadata | verified | placement, aliasing and contents explicitly unavailable; close each independently rather than infer from descriptions |
| GC-TGT-001 | current render/depth targets and binding metadata | `capture.current-targets`; G-Color0 and G-Depth exact name/UID, aspect, format, type, mip/layer and components | verified | decoded target image/pixel facts are separate M3 atoms; metadata never comes from screenshots |

The existing descriptor-heap fixture has meaningful evidence for all eight M1 rows: debug-label
markers, indexed draws, rendering regions, descriptor/shader/pipeline binds, ShaderModule/ShaderEXT/
Pipeline objects, named G-Color/G-Depth targets, buffers, images and views. M1 therefore does not
need to wait for a game or RT capture. The initial M1 denominator is now complete. New game captures
should extend API and scale variants rather than reopen these atoms unless their exact model profile
changes.

## M2 — ray tracing and acceleration structures

| ID | Fact family | Current evidence | Status | Smallest next atom / acceptance |
|---|---|---|---|---|
| GC-RT-001 | RT calls and AS object identities | generic contracts preserve `TraceRays`, AS-build names and `AccelerationStructure*` types; synthetic tests only | fixture-ready | close exact real calls/types/UIDs on the first game RT capture; likely no new product code |
| GC-RT-002 | AS build/update/refit parameters and referenced inputs | the verified typed `capture.event-parameters` contract already preserves nested API inputs; no matching RT row exists in the current fixture | fixture-ready | close exact build event seed, operation kind, flags, geometry/instance inputs and explicit unavailable fields on the first RT fixture |
| GC-RT-003 | TLAS/BLAS/instance/geometry hierarchy | NVIDIA documents the Inspector tree and memory hierarchy | documented-only | `capture.rt-acceleration-structures(eventKey)`: complete stable hierarchy with occurrence keys |
| GC-RT-004 | AS quantitative facts and flags | documented columns include primitive count, AABB surface area and memory size | documented-only | preserve level-local vs rolled-up values, units, flags and source order |
| GC-RT-005 | Inspector analyses | instance AABB overlap and heatmap are documented | documented-only | promote each objective table separately; do not turn Viewer findings into causal diagnosis |
| GC-RT-006 | Inspector built-in export | Save/export is documented; format and completeness unproven locally | documented-only | retain exact Viewer artifact, validate schema/identity/completeness and isolate writes under `.local/` |

The first RT fixture should contain a visible Build/Update/Trace sequence, named TLAS/BLAS objects,
more than one instance/geometry and enough variation to disambiguate repeated names. A natural game
frame is useful first; a small controlled RT fixture can later close update/refit, procedural AABB
and compaction variants independently.

## M3 — Live Replay

Live Replay creates a rendering device and is environment-dependent. NVIDIA documents it as adding
resource contents, target images, decoded geometry, shader editing and GPU profiling. Session
recovery does not prove semantic completeness, so each family needs its own fixture oracle.

| ID | Fact family | Current evidence | Status | Smallest next atom / acceptance |
|---|---|---|---|---|
| GC-LIVE-001 | image/buffer contents and revisions | Resource Viewer is the documented concrete surface; no live fixture closure | documented-only | exact object/revision/subresource/format, bounded byte export and content hash |
| GC-LIVE-002 | current-target images and resource export | `capture.export-current-target`; draw 106 closes both ordinal 0 `Color 0` (12,340 bytes) and ordinal 1 `Depth` (12,864 bytes) through exact Resource Viewer built-in 1637×1131 PNG exports with SHA-256 and start/sample/stop proof | verified | close game-fixture variants; arbitrary resources remain GC-LIVE-001 |
| GC-LIVE-003 | decoded vertex/index and post-shader geometry | Geometry view is documented with replay limitations | documented-only | exact draw/source stage, layout, counts, truncation and unavailable reason |
| GC-LIVE-004 | pixel values/history | `capture.current-target-pixel`; draw 106 / (0,0) closes both `Color 0` and `Depth` as six labeled raw/post-processed channel rows within exact 1637×1131 targets and verifies replay stop | verified | Pixel History is explicitly unavailable and needs its own asynchronous result-model closure |
| GC-LIVE-005 | shader editing and replay output | shader editing is a documented Live capability | documented-only | mutation/effect semantics require a separate user-approved operation; not a read-only atom |
| GC-LIVE-006 | GPU event timing, shader profiling and dynamic access collection | Graphics Debugger Live profiling is documented | documented-only | keep replay timing separate from original application timing; exact hardware/driver provenance |

Both admitted M3 atoms require an explicit CaptureEventKey and target ordinal, run on an isolated
capture copy, and do not complete until `Stop Live Replay` disappears and the exact `Start Live
Replay` state is restored. The PNG is Viewer built-in decoded export, not screenshot scraping. Start
Live Replay only when a concrete question cannot be answered from offline capture state.

## Explicitly outside the completion percentage

| ID | Surface | Status | Reason |
|---|---|---|---|
| GC-RAW-001 | driver-internal hardware BVH node layout | not a target | Ray Tracing Inspector documents application-level AS hierarchy/geometry, not NVIDIA's internal node array; reopen only if an exact supported surface later proves it |
| GC-CAP-001 | launching applications and acquiring new captures | not a target | current product reads caller-provided artifacts; capture production is a separate workflow |
| GC-SCR-001 | screenshot scraping or coordinate-driven UI automation | not a target | prohibited: product facts must come from decoded semantic models/exports |

## Fill order

1. On the first game RT capture, close GC-RT-001 before adding any Inspector atom.
2. Use exact RT build/trace EventKeys to close GC-RT-002 through GC-RT-004.
3. Add Inspector analyses/export only after GC-RT-003 hierarchy is verified.
4. Extend the verified Live target export/pixel atoms to game fixtures before admitting
   arbitrary resources, decoded geometry, Pixel History, mutation, or profiling.

Every promotion follows: real fixture -> retained probe/export oracle -> semantic contract -> atom ->
paging/completeness/lifecycle tests -> packaged CLI dogfood. Documentation-only visibility never
skips that sequence.
