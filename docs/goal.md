# NSight fact-platform goal

## Objective

Given an existing `.ngfx-gputrace` or `.ngfx-capture`, let an Agent retrieve admitted objective
facts without screenshots, manual GUI traversal, or proprietary-container parsing. GPU Trace serves
performance analysis; Graphics Capture serves offline identity, API/object discovery, semantic event
state plus narrowly admitted current-target image/pixel facts.

The supported decoder entries are exactly:

| Viewer | Build/SKU | Qt runtime |
|---|---|---|
| 2026.2.0.0 | 37991608, public-release | 6.8.1 |
| 2026.3.1.0 | 38722833, public-release | 6.10.2 |

Both use the MSVC 2022 x64 `probe-0.75` bridge compiled against Qt 6.8.1; Qt's older-minor plugin
loading contract and real-viewer tests close the 6.10.2 pairing. Probe 0.44 remains the frozen
semantic oracle. Other Viewer builds are unavailable until separately re-probed and accepted; there
is no family or wildcard match.

Graphics Capture has three independently identified sources at exact 2026.2.0.0 build 37991608: the
official `ngfx-replay` metadata CLI, unsupported/version-pinned Offline Replay decoded models, and
bounded Live Replay decoded pixel models/built-in PNG export on Qt 6.8.1 / `probe-0.75`.

## P0 atom outcome

The atom layer is complete when callers can retrieve:

1. trace/decoder identity and capability availability;
2. the complete event hierarchy in bounded pages;
3. structured parameters for one exact event;
4. all or selected long-form Warp Metrics for one exact pass/marker range;
5. the shader inventory and static/dynamic facts for one exact range;
6. one shader's profile, instruction mix, source/DXIL rows, and SASS address correlation where
   available;
7. dynamic range-level instruction categories with samples and stall attribution;
8. range/frame Trace Analysis facts and raw counter rows where the Viewer exposes them;
9. whole-trace original metric samples, Context intervals and complete synchronization records,
   with exact time mapping, availability, paging and decoder provenance.
10. capture/producer identity plus complete, pageable API function and API object metadata from an
    existing `.ngfx-capture`.
11. a pageable capture event hierarchy with exact keys and a complete typed parameter tree for one
    exact selected capture event.
12. fixed event-scoped state/binding/shader/resource/target tables plus one exact capture object's
    bounded property tree and paged usages, with unavailable subfacts explicit.
13. one exact current target's Viewer-built-in PNG and one exact pixel's labeled raw/displayed
    channel values through a bounded start/read-or-export/stop Live Replay lifecycle.

No atom exposes GUI actions. Each scoped atom re-establishes and verifies its exact EventKey.
Trace Analysis and counter export take an explicit real pass/marker EventKey as their seed scope;
they never guess a hidden initialization row.

## Acceptance

- stdout is one schema-versioned JSON result for success and failure;
- every success records trace identity, exact Viewer version/build/SKU, Qt/bridge version, operation
  projection, and selected scope;
- collections have deterministic ordering and exact paging closure;
- duplicate marker/metric names remain distinct through stable key, occurrence, and source ordinal;
- unknown, unavailable, missing PDB, Pro-only SASS, and unsupported draw PC scope are explicit;
- event and metric atoms close against both real reports and the committed probe oracle;
- the generated metric fixture closes 18 values against the official Viewer counter export;
- the 30-frame fixture closes 306,576 events and its final six-node page;
- frame 0 and frame 29 GBuffer selections retain different EventKeys and the known 258/376 changed
  logical metrics;
- repeated calls retain only the session's startup-recorded CrashReporter guardian; no atom may
  create an additional/replacement guardian, and an asynchronous target model is required before
  graceful Viewer shutdown;
- no product JSON contains Qt class names, object names, pointers, widget coordinates, or generic
  probing settings.
- capture metadata records the exact replayer build/source schema, never forwards the captured
  process environment, and closes function/object pages against the real Vulkan fixture.
- capture Offline Replay records its distinct exact Viewer profile, closes all 140 hierarchy nodes,
  and verifies ordinal/path selection plus typed draw/Present parameter trees without a surviving
  helper or CrashReporter.
- fixed Offline Replay fact profiles close state, descriptor bindings, shader/target/resource
  descriptions and Object Browser properties/usages without exposing generic model controls.
- Live target atoms require explicit event/target keys, validate artifact/model completeness, and
  observe replay stopped plus Start restored before the Viewer exits.

## Information budget

For the first comparative workflow, a normal pass investigation should reuse Viewer sessions and
require:

- explicit resolution of target and baseline EventKeys;
- one `inspect-pass` fact package per side;
- one bounded `compare-ranges` result, with metric pages or exact table filters as needed;
- a focused shader/source call only after comparison identifies a ShaderKey worth drilling into.

Call count and elapsed time are measured during dogfood rather than hidden by the wrapper contract.

## Out of scope

- Graphics Capture acquisition, arbitrary Live Replay/resource contents and shader mutation;
- Ray Tracing Inspector hierarchy or BVH export until a real RT capture closes them;
- Pixel History or proof of visual correctness;
- live capture/trace collection;
- Nsight Perf SDK;
- proprietary report parsing and private RPC;
- license bypass or reconstruction of missing PDB/source data;
- black-box bottleneck or root-cause operations.
