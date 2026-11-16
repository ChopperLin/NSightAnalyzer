# Local GPU Trace corpus

Raw reports are ignored and never committed. Sanitized bridge JSON and expected semantic projections
may be committed only after proprietary names, paths, command lines, shader source, and machine data
are removed.

## Current corpus

| Role | Local artifact | Proven use |
|---|---|---|
| generated validation | local generated .ngfx-gputrace plus official counter export | exact 18-value metric closure |
| real single frame | Ananta_2026_08_11_11_33_36.ngfx-gputrace | pass metrics, event parameters, shader/source oracle |
| real 30 frame | pkg20260819_Nvidia-RTX-5070ti_...ngfx-gputrace | large paging, repeated frame markers, shader scale |
| real DXR, no Warp Metrics | PBZ_2026_11_03_14_10_41.ngfx-gputrace | independent Shader/event readiness, unnamed pipelines, multi-function RT source |
| Vulkan descriptor heap | vk_descriptor_heap_2026_08_24_01_54_26.ngfx-gputrace | bind/barrier input variant and binding/resource-model absence |
| Vulkan Graphics Capture | vk_descriptor_heap_probe.ngfx-capture | official metadata: identity, 137 functions, 1,361 objects / 22 types; Offline Replay: 140 hierarchy nodes, typed parameters, state/bindings/shaders/targets/resources/object details; Live Replay: exact target PNG and pixel channels |

The reports remain at user/local paths; tests receive them explicitly. Product defaults never scan
Downloads or other broad directories.

## Fixed facts

- Viewer 2026.2 build 37991608 / Qt 6.8.1 and Viewer 2026.3.1 build 38722833 / Qt 6.10.2.
- Probe 0.44 remains the frozen 2026.2 GPU Trace semantic oracle; the product bridge is `probe-0.75`.
- Graphics Capture metadata is independently pinned to `ngfx-replay` 2026.2.0.0 build 37991608;
  the current fixture is Vulkan, 1,485,192 bytes, and has no ray tracing.
- Graphics Capture Offline/Live Replay is independently pinned to Viewer 2026.2.0.0 build 37991608,
  Qt 6.8.1 and compatibility profile `NsightGraphicsCaptureReplayV1`.
- On draw preorder 106, target ordinal 0 `Color 0` exports a 12,340-byte 1637×1131 PNG with
  SHA-256 `9690A157...A70D40`; ordinal 1 `Depth` exports 12,864 bytes at the same dimensions with
  SHA-256 `9D829D93...C68AD49`. Pixel (0,0) on each returns six labeled channel rows.
- 30-frame event count 306,576.
- tested pass surface: 2026.2 exposes 88 metric tables, 409 rows and 801 values; 2026.3.1
  preserves those tables and adds two warp-occupancy tables for 90 tables, 1,627 rows and 3,237 values.
- frame comparison 258 changed out of 376 logical metrics.
- frame-0 GBuffer shader inventory 1,020 hashes, 133 sampled, 27,432 samples.
- focused c709 shader and source values listed in testing.md.
- counter export: 226 ranges on both hosts; 2026.2 exposes 646 counter columns and 2026.3.1 exposes
  1,864, plus the range-name column. GBuffer pixel-register allocation is 62.7392% on both, closing
  to the Warp Metrics precise value 62.739219%.

These are fixture facts, not constants for every trace.

## Future corpus expansion

Additional artifacts are added only when real dogfood requires a missing variant: async compute,
ray tracing, multiple queues, Pro Viewer SASS, a trace with matching shader PDBs, or a Graphics
Capture with real acceleration structures. A hypothetical variant does not justify a new atom or
abstraction.
