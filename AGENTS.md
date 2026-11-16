# NSightAnalyzer engineering rules

NSightAnalyzer retrieves facts from existing `.ngfx-gputrace` reports and `.ngfx-capture` files
for Agents. GPU Trace uses the matching Nsight Graphics Viewer. Graphics Capture uses exact,
version-pinned offline metadata, device-free Offline Replay, and narrowly admitted Live Replay
paths proven by real fixtures.

1. Product scope has two explicit paths. GPU Trace reads existing `.ngfx-gputrace` reports.
   Graphics Capture reads existing `.ngfx-capture` files through offline metadata and the Graphics
   Debugger's device-free Offline Replay. Its admitted Live Replay atoms are exact current-target
   PNG export and current-target pixel values. Admitted facts are capture identity/producer metadata,
   flat API/object identities, semantic hierarchy/parameters, event-scoped API state, bindings,
   bound shader identities, resource/current-target descriptions, and object properties/usages.
   This includes ray-tracing API names/parameters and acceleration-structure object identities when
   present. Do not add capture acquisition, arbitrary Live Replay, arbitrary resource contents, Ray Tracing
   Inspector hierarchy, BVH export, Nsight Perf SDK, Aftermath, Nsight Systems, or Nsight Compute
   without a real fixture and a separately closed atom.
2. GPU Trace's proven source is the version-pinned Viewer-hosted adapter. It may load the committed
   QGenericPlugin into the matching Viewer and read decoded Qt item-model surfaces; identify it as
   unsupported/version-pinned and record exact Viewer product version, build, SKU, Qt version, and
   bridge schema. Graphics Capture's admitted source is the documented `ngfx-replay --metadata`,
   `--metadata-functions`, and `--metadata-objects` CLI from exactly 2026.2.0.0 build 37991608;
   identify it as official/version-pinned and record its exact version, build, SKU, source schema,
   and compatibility profile. Capture Offline Replay may use the same committed bridge only in
   exactly Viewer 2026.2.0.0 build 37991608, Qt 6.8.1, bridge probe-0.75; identify it as
   unsupported/version-pinned and keep its compatibility profile distinct from GPU Trace.
   Capture Live Replay uses that same exact entry only for independently closed semantic atoms;
   identify decoded pixel models separately from Viewer built-in export artifacts.
3. Do not parse proprietary `.ngfx-gputrace` or `.ngfx-capture` containers, call or inspect ngfx-rpc, bypass a
   product/license boundary, scrape screenshots, or expose mouse coordinates, widget names,
   QModelIndex, Qt model classes, internal pointers, or generic model-dump controls as product
   operations. Version-specific activation and selection stay inside the adapter.
4. Facts flow downward:

       Agent Skill -> deterministic wrapper -> atomic operation
                   +-> exact Viewer compatibility entry -> Viewer bridge -> decoded trace models
                   +-> exact replayer compatibility entry -> documented capture metadata CLI
                   +-> exact Capture Viewer entry -> Viewer bridge -> decoded Offline/Live Replay models or built-in export

   Diagnosis, causality, optimization priority, confidence, and recommendations stay in the Skill.
   Wrappers only resolve identities, page, scan, filter, order, join, compare, and summarize exact
   facts.
5. Build atoms before product wrappers. A product atom is admitted only for a task-independent fact
   already proven by the frozen probe oracle and a real or sanitized fixture. Temporary verification
   scripts may compose atoms but are not wrappers.
6. Atom requests are semantic and self-contained. Expose range.metrics(eventKey), not
   select-event or click-panel. The adapter must establish the requested scope, wait for the
   required model to stabilize, and verify that the final selection still matches the exact key.
   A call must not depend on a previous call's GUI selection.
7. tools/probes/qt-model-bridge is the probing/legacy oracle. Generic model catalog/export,
   arbitrary role enumeration, all-column overrides, unsafe pointer calls, and experimental UI
   actions remain there. Product code extracts only the smallest proven semantic path and closes
   its output against this oracle.
8. No provider interface, generic query engine, wildcard version match, or abstraction for
   hypothetical Viewer/replayer versions. The GPU Trace adapter has only two admitted host entries:
   2026.2.0.0 build 37991608 and 2026.3.1.0 build 38722833. Add another exact entry only after
   real-fixture closure. Compatible entries may share the existing semantic profile; add version-specific
   code or an interface only when a distinct implementation actually exists. Graphics Capture has
   only the exact 2026.2.0.0 build 37991608 replayer and Offline/Live Replay Viewer entry until another
   capture fixture closes.
9. Preserve unknown, absent, empty, not-loaded, unavailable, unsupported-scope, and
   license/input-limited as distinct states. Missing PDB HLSL, Standard-edition SASS text, and
   unreliable single-draw PC-sampling scope must never become successful empty data.
10. Every fact carries trace/capture identity, exact selected scope, source provenance,
    decoder version/build, and the applicable bridge or source schema. Repeated marker names and
    duplicate metric headers retain occurrence and source ordinal; no value is silently overwritten.
11. Collections have stable ordering, cursor/limit paging, total/returned counts, and explicit
    truncation. Inputs, output, Viewer runtime, model traversal, artifact writes, and shutdown are
    bounded.
12. Stdout is exactly one versioned JSON result. Viewer/replayer diagnostics and run artifacts stay under
    .local/ or a caller-provided local directory. Exit code zero, an output file, or a stable model
    alone is not proof of success; validate request identity, artifact identity, decoder build, schema,
    scope, completeness, freshness, and CrashReporter lifecycle. A one-shot run must leave no
    CrashReporter. A persistent session may retain only the exact CrashReporter child recorded at
    Viewer startup; an additional or replacement child is a failure, and the recorded child must
    exit with the session.
13. Viewer session reuse is GPU Trace transport only. Capture Offline and Live Replay are bounded
    one-shot Viewer runs and may retry one isolated transport crash once. Live atoms must start,
    sample/export, explicitly stop, and verify that the Start state is restored before exit. Session reuse may amortize report
    loading, serialize GUI-thread requests, recover from crashes, and clean up processes, but it
    creates no semantic facts and cannot change an atom contract.
14. Keep changes small and fixture-driven. Promote the smallest missing objective fact into an atom
   only when dogfood proves it is missing. Move search policy or diagnostic judgment upward.
15. Trace Analysis and built-in counter export require a real pass/marker EventKey as an explicit
    seed scope. Do not hide a guessed event selector inside the adapter. Asynchronous actions must
    require their target model before completion and must not gracefully shut down the Viewer while
    background analysis is still active.
16. Counter export and `capture.export-current-target` are the only current public atom families
    with `writesLocalArtifacts` effect. Other Graphics Capture operations are read-only; Offline
    Replay creates no rendering device. Capture opens only an isolated run-local copy, then deletes
    that exact copy after validating its resolved path and byte length. Retain validated `.xls`/TSV
    counter evidence and Viewer-created current-target PNGs under the isolated run directory.
    Delete only an exact run-local trace/capture copy; never touch the caller's artifact.
17. Raw capture `--metadata` includes the captured process environment and command line. Product
   output must use an explicit field whitelist and must never forward the environment. Child stdout
   and stderr are bounded and captured; only the versioned NSightAnalyzer envelope reaches stdout.
18. Capture collections preserve source order. Function facts retain source ordinal, `event_index`,
   thread index, and the distinction between absent and available `sequence_id`. Object facts retain
   source ordinal, UID plus occurrence, API, exact type/name, access flags, duplicate names, paging,
   and type counts. Function/object success requires the same capture's
   `has_unsupported_operation` completeness flag to be false.
19. A generic capture event or object result may report ray-tracing calls and acceleration-structure
   objects exactly as the replayer names them. It must not claim an Inspector hierarchy, geometry
   contents, application-level BVH export, or driver-internal hardware BVH nodes until a real RT
   fixture and an independent completeness oracle close that specific fact family.
20. Capture event keys are semantic preorder ordinal plus hierarchy path and inclusive captured
    event span. `capture.event-parameters` must re-establish that exact selection, wait for a stable
    typed parameter tree, and verify the final selection still matches. Do not expose Qt paths,
    model classes, widget names, full expanded call strings, or caller-controlled model settings.
21. Capture Offline Replay state families use fixed semantic table profiles, never caller-supplied
    model filters. Preserve duplicate headers by occurrence and every row's table/context/source
    identity. Bound shader source/bytecode/usage, resource placement/aliasing/contents, target
    contents, and Object Browser relations remain explicit unavailable states until independently
    closed; their absence must not erase the verified inventory/description facts.
22. Capture Live atoms require an explicit CaptureEventKey and current-target ordinal. Never infer
    either from prior GUI state. `capture.export-current-target` may invoke only Resource Viewer's
    exact built-in Save-as-PNG action, must validate freshness/signature/dimensions/hash, and must
    retain the artifact. `capture.current-target-pixel` reads only the exact pixel-coordinate model;
    Pixel History stays unavailable until its asynchronous result model closes independently. No
    Live atom may return while replay, export, or another background action is still active.
