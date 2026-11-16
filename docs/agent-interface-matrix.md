# Agent interface comparison with RenderDoc MCP

## Purpose

This matrix compares Agent-callable semantic operations, not internal API or tool counts. Its job is
to identify which useful RenderDoc MCP interaction patterns belong in the existing GPU Trace or
Graphics Capture product paths and which still require replay/fixture closure.

The RenderDoc reference surface was reviewed on 2026-08-27 from:

- [Linkingooo/renderdoc-mcp](https://github.com/Linkingooo/renderdoc-mcp), including its
  [tool-design notes](https://github.com/Linkingooo/renderdoc-mcp/blob/master/renderdoc-mcp-tool-design.md);
- [halby24/RenderDocMCP](https://github.com/halby24/RenderDocMCP).

The NSightAnalyzer source of truth remains the machine-readable `capabilities` result. This document
groups operations by user intent and does not create a second operation registry.

## Status

- **current**: a public operation already serves the intent with verified objective facts;
- **partial**: the facts exist, but the public request or result shape makes the Agent fetch too much,
  guess an identity, or compose avoidable calls;
- **build**: the missing shape can be implemented from facts already proven by the oracle;
- **probe**: useful for GPU Trace only if a real decoded Viewer model proves the fact first;
- **unavailable**: a real report/build audit proved that the decoded semantic surface is absent;
- **awaiting fixture**: the Graphics Capture scope is approved, but the required offline/live
  surface has not closed on a matching real capture.
- **excluded**: outside the approved GPU Trace and Graphics Capture paths.

## Matrix

| Agent intent | RenderDoc MCP examples | NSightAnalyzer today | Status | Decision |
|---|---|---|---|---|
| Open/close and report status | `open_capture`, `close_capture`, `get_capture_status` | automatic trace open, `trace.info`, `viewer-session.close` | current | Keep automatic open; session reuse remains transport only. |
| Decoder and trace identity | `get_capture_info` | `trace.info`, `capabilities` | current | Keep the stronger version/build/bridge provenance. |
| Capture producer and decoder identity | `get_capture_info` | `capture.info`, `capabilities` | current | Whitelist metadata; never expose the captured process environment. |
| Flat captured API function stream | `list_actions`, `get_draw_calls` | `capture.events` | current | Preserve replayer event/thread/sequence identities and paging; use the separate hierarchy atom when nesting matters. |
| Captured API object identities | `list_resources` | `capture.objects` | current | Preserve UID occurrence, API/type/name/access flags and complete type counts; no contents are implied. |
| Browse the Capture action/marker tree | `list_actions`, `get_draw_calls` | `capture.event-outline` | current | Exact preorder/path/span keys, marker nesting, kinds and stable paging from device-free Offline Replay. |
| Inspect one captured API command | `get_action`, `get_draw_call_details` | `capture.event-parameters` | current | Re-establish an exact CaptureEventKey and return the complete typed tree; this is not full API/pipeline state. |
| Compact frame overview | `get_frame_overview`, `get_frame_summary` | `find-ranges` plus `trace.info` | current | Use bounded ordered candidates instead of a second large overview payload. |
| Browse the GPU Trace action/range tree | `list_actions`, `get_draw_calls` | `trace.events`, `trace.outline` | current | Keep exact EventKey identity, hierarchy and paging. |
| Search actions by name | `search_actions` | `find-events` | current | Return bounded exact EventKeys for any API event/range substring, optionally under one exact ancestor. |
| Find interesting draws/ranges | `find_draws` | `find-ranges` | current | Bounded name/grain/scope filtering and Viewer-duration ordering over objective outline facts. |
| Inspect one GPU Trace API command | `get_action`, `get_draw_call_details` | `trace.event-parameters` | current | Keep structured command parameters; do not pretend they are full pipeline state. |
| Rank expensive passes/actions | `get_pass_timing`, `get_action_timings` | `find-ranges`, `trace.outline`, `trace.analysis` | current | `find-ranges` returns bounded Viewer-duration-ranked candidates. |
| Discover available metrics | no consistent dedicated operation | `trace.range-metric-catalog` | current | Returns table/column identity and units without metric values. |
| Read pass metrics | timing/performance helpers | `trace.range-metrics`, `find-metrics` | current | Exact table/name/source-ordinal filters retain occurrences and precise tooltips; subsequent pages reuse verified snapshots. |
| List range shaders | shaders embedded in draw/pipeline results | `trace.range-shaders` | current | Keep the complete paged inventory. |
| Inspect one exact shader | `get_shader_info` | `trace.shader-profile` | current | Singular result keyed by range EventKey plus exact stage/hash/occurrence. |
| Read shader source/disassembly | `disassemble_shader`, `get_shader_source` | `trace.shader-source` | current | Keep explicit PDB, SASS-debug and SKU availability states. |
| Read per-line PC hotspots | no direct equivalent | `find-source-hotspots`, `trace.shader-source` | current | Rank one complete explicit source view and retain sample coverage, stalls, dependency samples and live registers. |
| Read TraceRay live state | no direct equivalent | `trace.rt-live-state` | current | One exact range plus ray-tracing ShaderKey; call sites paged, calling contexts and live values nested; byte/value counts are the Viewer's columns, not registers. |
| Read shader/range instruction mix | no direct PC-sampling equivalent | `trace.range-shaders`, `trace.range-instruction-mix` | current | Keep shader and range attribution as distinct fact families. |
| Read Viewer analysis findings | performance-analysis helpers | `trace.analysis` | current | Return Viewer facts only; diagnosis remains in the Skill. |
| Read raw GPU counters | timing/counter helpers | `trace.counter-catalog`, `trace.range-counters` | current | Keep exact seed scope and validated local export evidence. |
| Inspect full event execution state | `get_pipeline_state`, `get_draw_call_state` | command parameters and range-level shader inventory only | unavailable | The tested report/build exposes no exact state model; do not reconstruct one from command history or profiler grouping. |
| Inspect shader/resource bindings | `get_shader_bindings`, shader reflection | no decoded binding model | unavailable | D3D12 and Vulkan descriptor fixtures expose command handles only; do not reconstruct bindings from pointer-like text. |
| Browse resource metadata | `list_textures`, `list_buffers`, `list_resources`, `get_texture_info` | no decoded resource model | unavailable | Resource/descriptor/current-target actions are disabled in both tested GPU Trace documents. |
| Trace resource read/write usage | `get_resource_usage` | barriers without stable resource identity | unavailable | Barrier parameters alone cannot establish report-wide resource identity or usage. |
| Compare two performance scopes | timing/performance parts of `diff_draw_calls` | `compare-ranges`, `compare-frame-timing`, `compare-timings` | current | Timing-only and explicit pair batches avoid unrelated models; caller grouping is metadata, not causal proof. |
| Retrieve texture/buffer contents | `get_texture_data`, `get_buffer_data`, texture export | none | awaiting fixture | Requires Graphics Capture Live Replay and content completeness closure. |
| Pixel inspection/history/debug | `pick_pixel`, `pixel_history`, `debug_shader_at_pixel` | `capture.current-target-pixel` | partial current | Exact target pixel values are verified; Pixel History and shader debug remain unavailable/pending independently. |
| Mesh and post-VS data | `get_post_vs_data`, `export_mesh` | none | awaiting fixture | Requires Graphics Capture Live Replay. |
| Render-target exports and pixel diagnostics | `save_render_target`, region sampling, NaN scans | `capture.export-current-target`, `capture.current-target-pixel` | partial current | Built-in PNG export and one exact pixel are verified; scans/regions remain pending. |
| Automatic bottleneck diagnosis | `analyze_overdraw`, `analyze_bandwidth`, diagnostic tools | objective facts plus packaged Agent Skill | intentionally separate | Causality, priority, confidence and recommendations stay in the Skill. |

## Closed in `probe-0.51`

### `find-ranges` wrapper

Uses the already verified `trace.outline` fact family. The request is bounded and self-contained:
optional exact ancestor EventKey, grain, name substring, ordering, cursor and limit. The compact result
contains EventKey, name, grain, Viewer duration and ancestor context. It returns candidates rather than
requiring the caller to know an occurrence in advance. It does not label a candidate as a bottleneck.

### `trace.range-metric-catalog/v1` atom

For one exact pass/marker EventKey, returns stable table occurrence, row count, column occurrence,
column unit and availability. Do not include metric values. The 88-table real fixture and existing
metric oracle are the acceptance source. The bridge emits header-only exports with no metric cell
payload.

### `trace.shader-profile/v1` atom

For one exact range EventKey and ShaderKey, returns one shader fact rather than a one-item page. The
request includes stage, normalized hash and hash occurrence so a duplicate hash cannot match two
stages. It reuses the verified range-shader model and its Viewer-process cache; source rows stay in the
separate `trace.shader-source` atom.

## Event execution-context audit

### Event execution context

On the real single-frame report, selecting exact `ClearRenderTargetView` event 1774 changed only the
Instruction Mix pair among 380 decoded models. Resource, descriptor and current-target actions were
disabled. Selecting draw 1661 and its enclosing GBufferPass produced the same set of 506 Shader
Pipelines roots; only attribution values and asynchronous order differed. Therefore this build has
no proven exact PSO, topology, viewport, render/depth-target or binding state fact. A future report
captured with additional metadata may reopen the binding/resource rows independently, but the
current product does not publish a synthetic execution-state operation.

The Vulkan descriptor-heap fixture closes the input variant rather than changing that result. It
contains `vkCmdBindShadersEXT`, `vkCmdBindDescriptorSets`, image barriers and indexed draws. Selecting
draw 13 changed Event Parameters and Instruction Mix but created no binding/resource model among 381
models; all resource/descriptor/current-target actions remained disabled. Marker 9 and draw 13 had
the same four Shader Pipelines roots: two `VkShaderEXT` groups, one `VkPipeline`, and Unattributed.

## Closed after the `probe-0.51` bridge

### `find-events` wrapper

Reuses the verified bridge-side name and exact-ancestor predicates. It searches any Event List row,
not only ranges, and returns one bounded preorder page plus exact EventKeys and shared ancestor
context. The single-frame report has 52 `ClearRenderTargetView` matches; a warm scoped query returned
the seven strict descendants of ordinal 1680 in 2.08 s, one atom call and 3.7 KB.

## Acceptance for new public operations

- Preserve exact trace, EventKey/ShaderKey, decoder and bridge provenance.
- Return compact bounded collections with stable ordering and explicit truncation.
- Never depend on a previous GUI selection; re-establish and verify the requested scope.
- Close every field against the frozen probe and a real or sanitized fixture.
- Record elapsed time, returned byte size and call count in interactive dogfood.
- Expose no Qt names, widget state, generic model access or diagnostic judgment.
