# Graphics Capture support

See the [Graphics Capture capability matrix](graphics-capture-matrix.md) for the complete Offline
Metadata / Offline Replay / Ray Tracing / Live Replay denominator and current completion.

## Admitted paths

Graphics Capture is a separate fact source from GPU Trace. The metadata path accepts an existing
`.ngfx-capture` and invokes the documented metadata modes of the exact NVIDIA
`ngfx-replay.exe` shipped with Nsight Graphics 2026.2.0.0 build 37991608, public-release:

- `--metadata` for capture/producer identity;
- `--metadata-functions` for the captured API function stream;
- `--metadata-objects` for captured API object identities.

The CLI validates the replayer's exact `--version` output on every request. This is an official
NVIDIA CLI surface, but it remains version-pinned because its JSON schemas and fields can change.
No `2026.x` wildcard or inferred 2026.3 compatibility exists.

The Viewer-hosted atoms use exactly Viewer 2026.2.0.0 build 37991608, Qt 6.8.1 and bridge
`probe-0.75`. Device-free Offline Replay provides semantic hierarchy/parameters, event state/
bindings/shaders/resources/targets, and object properties/usages. Two narrowly admitted Live Replay
atoms provide current-target PNG export and exact pixel values. These Viewer-hosted paths are
unsupported/version-pinned, unlike the official
metadata CLI. Offline Replay creates no rendering device; Live Replay does. Each call opens an isolated run-local
capture copy, validates request/artifact/runtime/schema/scope/completeness, deletes that exact copy,
and leaves no Viewer helper or CrashReporter. One isolated transport crash may be retried once and
is reported as a warning if recovery succeeds.

The adapter does not parse the proprietary capture container, call or inspect `ngfx-rpc`, or scrape
screenshots. Live atoms establish an exact event/target scope, start replay, wait for their semantic
model or built-in export, explicitly stop replay, and verify that Start is restored before exit.
Process handling only enforces cleanup of exact analyzer-owned
Viewer descendants. Child stdout/stderr, runtime and input snapshots are bounded. Raw metadata
contains the captured process environment; `capture.info` exposes only a fixed whitelist and never
returns that environment or the captured command line.

## Operations

```powershell
nsight-analyzer capture.info frame.ngfx-capture
nsight-analyzer capture.events frame.ngfx-capture --name-contains Draw
nsight-analyzer capture.objects frame.ngfx-capture --type Buffer --name-contains upload
nsight-analyzer capture.event-outline frame.ngfx-capture --limit 100
nsight-analyzer capture.event-parameters frame.ngfx-capture --event-ordinal 106
nsight-analyzer capture.event-state frame.ngfx-capture --event-ordinal 106
nsight-analyzer capture.event-bindings frame.ngfx-capture --event-ordinal 106
nsight-analyzer capture.event-shaders frame.ngfx-capture --event-ordinal 106
nsight-analyzer capture.current-targets frame.ngfx-capture --event-ordinal 106
nsight-analyzer capture.export-current-target frame.ngfx-capture --event-ordinal 106 --target-ordinal 0
nsight-analyzer capture.current-target-pixel frame.ngfx-capture --event-ordinal 106 --target-ordinal 0 --x 0 --y 0
nsight-analyzer capture.event-resources frame.ngfx-capture --event-ordinal 106
nsight-analyzer capture.object-details frame.ngfx-capture --source-ordinal 17
```

`capture.events` retains source ordinal, event index, thread index and explicit sequence-ID
availability. `capture.objects` retains source ordinal, UID occurrence, API, exact type/name and
access flags; it also returns the complete API/type count catalog. Both collections have stable
cursor/limit paging. Exact type matching is case-sensitive; name substring matching is
case-insensitive. Both collection atoms first require `has_unsupported_operation: false`; otherwise
they return unavailable instead of presenting a potentially incomplete catalog as success.

`capture.event-outline` returns stable preorder keys, hierarchy paths, inclusive captured-event
spans, Frame/annotation/marker/API-call kind, child count and object availability. It deliberately
omits the Viewer's full expanded call strings; use `capture.event-parameters` with exactly one
returned ordinal or path. The parameter atom re-establishes that event selection, waits for the
complete typed tree to stabilize, and verifies the final selection before returning semantic name
paths, values, value kinds and API-declared types.

The five event-fact atoms use fixed semantic model profiles, not caller-supplied model filters.
They preserve table/context/source identity and duplicate headers by occurrence. `capture.object-details`
first resolves a source ordinal through the complete official object catalog, then independently
matches name/type/UID occurrence in Object Browser before returning its bounded property tree and
paged usages. Availability is explicit: the current slice has bound shader inventory and resource/
target descriptions, while shader source/bytecode/usage, arbitrary resource contents, placement/
aliasing and Object Browser relations remain unavailable. `capture.export-current-target` is a
Viewer built-in decoded PNG export (not a screenshot) retained under the isolated run directory;
`capture.current-target-pixel` returns raw and post-processed labeled channel values and keeps Pixel
History explicitly unavailable.

The current real fixture is `vk_descriptor_heap_probe.ngfx-capture` (1,485,192 bytes), captured by
Nsight 2026.2 build 37991608. It closes as Vulkan with 137 function records and 1,361 object records
across 22 exact object types. The fixture includes six `vkCmdDrawIndexed` events and exercises
descriptor-heap buffers and duplicate resource names.
Offline Replay closes 140/140 hierarchy nodes with stable repeated identity: Frame 1 through
`vkQueuePresentKHR`, two debug-label markers and six `vkCmdDrawIndexed` calls. Event 106 returns six
draw parameters (`indexCount=36`, `instanceCount=216`); event 139 returns a nested Present tree with
three roots and eight children.
Draw 106 additionally closes 13 state tables / 36 rows, 1,297 binding rows, two bound shader stages,
two current targets and 1,298 resource-description rows. Buffer_175 closes 21 property nodes and one
exact READ usage at draw event 104.
Live Replay on that same draw closes both current targets. `Color 0` ordinal 0 is a 12,340-byte
1637×1131 PNG with SHA-256 `9690A157...A70D40`; `Depth` ordinal 1 is a 12,864-byte 1637×1131 PNG
with SHA-256 `9D829D93...C68AD49`. Pixel (0,0) on each target returns six stable
Red/Green/Blue/Alpha/Depth/Stencil rows.

## Ray tracing boundary

The generic collections, hierarchy and parameter tree preserve ray-tracing names, identities and
typed build/trace parameters without RT-specific special cases. On a ray-tracing capture, the first
discovery calls will be:

```powershell
nsight-analyzer capture.events frame.ngfx-capture --name-contains Ray
nsight-analyzer capture.events frame.ngfx-capture --name-contains AccelerationStructure
nsight-analyzer capture.objects frame.ngfx-capture --type AccelerationStructureKHR
nsight-analyzer capture.event-outline frame.ngfx-capture --limit 500
```

The current fixture has no ray tracing, so no product claim yet covers real acceleration-structure
rows. Synthetic contract tests only prove that names such as `vkCmdTraceRaysKHR`,
`vkCmdBuildAccelerationStructuresKHR`, and `AccelerationStructureKHR` pass through without loss.

Ray Tracing Inspector hierarchy, TLAS/BLAS instances and geometries, the Inspector's built-in save
artifact, resource contents, and any BVH export require a real RT fixture and a separate completeness
oracle. Driver-internal hardware BVH nodes are a distinct, potentially unavailable fact family and
must never be inferred from the application-level acceleration-structure hierarchy.

## Next fixture closure

For each game capture, close the smallest new objective fact in this order:

1. capture identity plus complete function/object pages;
2. real DXR/Vulkan-RT function and acceleration-structure object identities;
3. use the already verified exact event selection and decoded API parameters;
4. event-scoped descriptors/bindings, object details, shaders, resources and API state;
5. Ray Tracing Inspector TLAS/BLAS/instance/geometry hierarchy;
6. built-in Inspector export, only after its artifact identity and completeness are validated;
7. use the verified target PNG/pixel atoms only when offline facts cannot answer the task;
8. admit arbitrary resource contents, geometry, Pixel History or profiling independently.

`.ngfx-cap`, `.ngfx-bincap`, another replayer build, and additional Live Replay families are not
admitted merely because NVIDIA documents related workflows; each needs a matching real fixture in
this repository's closure process.
