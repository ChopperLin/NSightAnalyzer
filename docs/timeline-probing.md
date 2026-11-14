# Decoded Timeline: research and product closure, 2026-11-13

The three Timeline families now have public semantic paths: four atoms and one deterministic
wrapper, schema 2.4 / `probe-0.60`. No additional SDK, live recording, report-container parser,
private RPC, screenshot reconstruction or global input was used.

| Family | Public path | Fixture evidence |
|---|---|---|
| Original metric curves | `trace.timeline-metrics`, `trace.timeline-samples --metric-key …` | 2,408 samples per single-frame curve; 69,349 per multi-frame curve, with exact continuation |
| Context execution intervals | `trace.context-intervals` | Multi-frame: 87 intervals on 2026.3.1; 93 on 2026.2, which retains out-of-capture records |
| Complete queue synchronization | `trace.queue-sync-events` | 340 decoded records: 95 Waits and 245 Signals, including capture-boundary records omitted by the visible candidate scan |
| Exact Wait/Signal join | `match-queue-sync` | All 95 multi-frame Waits uniquely match a Signal by object/type/value/end across distinct queues |

All atoms are read-only, whole-trace requests. They establish a stabilized decoded Timeline snapshot
without a guessed pass selector or dependence on a previous GUI selection. Results retain trace
identity, exact decoder/build/SKU/Qt/bridge provenance, source ordinals and explicit page closure.

## From probing to the admitted reader

The original Qt child-tree scan missed parentless objects owned by Timeline C++ containers.
A probe-only Qt lifecycle hook and native getter calls located those objects and the source arrays.
The retained [research fixture](../tools/probes/qt-model-bridge/fixtures/timeline-research.json)
closes 18 series against the independently constructed full-resolution graph-buffer prefix:
43,344 single-frame values/timestamps plus 73,728 bounded multi-frame values/timestamps,
117,072 total with zero mismatches. Lower-resolution graph levels are excluded.

The product extracts a smaller path in
[`DecodedTimelineReader.h`](../src/NsightAnalyzer/Adapters/NsightViewer2026_2/Bridge/DecodedTimelineReader.h).
It starts at one verified Timeline widget and its child model, checks the exact UI DLL SHA-256
and expected vtables, and uses bounded `ReadProcessMemory` on the current Viewer process to read
already-decoded arrays. It makes no private function calls, installs no QObject lifecycle hook,
accepts no caller addresses or generic query controls, and emits no Qt/model/pointer identities.

| Viewer | Qt runtime | Exact WarpVizPlugin.dll SHA-256 | Display behavior |
|---|---|---|---|
| 2026.2.0.0 build 37991608 | 6.8.1 | `b4440c29315e92f4a0afa13ceb3505d4d7009e70b3fc9703b7e6b10396d1c422` | Clips sample start, retains values/Context records beyond capture end |
| 2026.3.1.0 build 38722833 | 6.10.2 | `79c8abbefc3c98026d5d49b2f0348adaa66cfd07df7b5be60047963dda24ece4` | Clips sample display times and Context intervals to capture end |

These are two concrete layout entries, not a wildcard ABI or speculative provider interface.
Qt compile version remains 6.8.1. Unknown binaries fail closed. Research-native calls and generic
discovery remain under `NSIGHT_TIMELINE_RESEARCH`, OFF in normal builds and forbidden in packages.
The source/header/binary hashes are retained in the bridge build manifest.

## Facts and limits

- Catalogs preserve repeated row/series labels and source order. Single-frame counts are 844
  series on 2026.2 and 2,062 on 2026.3.1; multi-frame counts are 844 and 2,672 respectively.
  Keys include the decoder UI hash and capture-clock discriminator; trace identity remains a
  separate request/result identity. Cross-decoder keys are rejected.
- Sampling timestamps are exact decimal ns strings in the decoded clock domain. Relative offsets
  and mapped display times are separate. The single-frame last sample is 3,296 ns beyond capture
  end; both hosts retain its original timestamp, and only the new host clips its display time.
  No interpolation, range-average reconstruction or aggregate-counter equivalence is claimed.
- Percent suffixes establish percent units. Other units remain `unknown`; descriptor names/suffixes
  are preserved. Invalid values remain unavailable, not zero. Every requested series is paged.
- Context labels include other processes: new-host multi-frame has 65 captured-context and
  22 other-process intervals. Old-host has 69 and 24, including seven intervals extending beyond
  capture end. The first 86 intervals agree across hosts. Native process/context IDs and whether
  an interval is scheduler-recorded versus Viewer-synthesized are not established. The contract
  exposes unknown identity and `collectionOrigin: viewerDecoded`; a single full-span bar does not
  certify scheduling collection.
- Synchronization uses the full backend collection. The earlier visible scan returned only
  91 Wait / 233 Signal candidates; the complete collection has 95 / 245. Stable object occurrence
  keys replace captured handles. Zero/missing starts are null/unknown; boundary records remain
  present with `intersectsCapture`. Signal/end intervals carry 10 ns Viewer display padding.
- The wrapper's exact join is not an independently supplied causal graph. It retains all duplicate
  matches as ambiguous, does not choose a nearest Signal, and preserves unresolved or partially
  matched waits. Endpoint subtraction is labelled `intervalStartToSignalNs`, not hardware stall time.
  Determining whether a dependency caused a pass spike remains the Skill's job.
- Atom pages allow 1..10,000 items; wrapper pages 1..500. The actual 1 MiB JSON bound may shorten
  a page and supply a smaller `nextCursor`. Traversals, strings, reads, runtime and lifecycle are bounded.

## Reproduce the product gates

```powershell
pwsh tools/probes/qt-model-bridge/build-and-install.ps1 -ViewerPath $viewer
pwsh tools/verification/verify-timeline.ps1 -TracePath $single -ViewerPath $viewer `
  -ExpectedContexts 1 -ExpectedSynchronizationEvents 26 -IncludeSourceRoundtrip -ScanAllSamples
pwsh tools/verification/verify-timeline.ps1 -TracePath $multi -ViewerPath $viewer `
  -ExpectedContexts 87 -ExpectedSynchronizationEvents 340 -RequireAllMatches -ScanAllSamples
# Use ExpectedContexts 93 for the older Viewer. Add -CliPath for the packaged executable.
```

`verify-timeline.ps1` checks catalog/sample counts, exact paging, optional full sample continuity,
Context/sync coverage and exact joins, optional Timeline/Shader Source/Timeline equality, session
close and caller-report SHA-256. Successful runs retain JSON summaries under `.local/verification`.
`verify-timeline-product.py` additionally compares product samples and complete sync identities
with independent retained native-call evidence, excluding process-local pointers from results.
`tools/fixtures/sanitize-timeline.py` freezes bounded semantic fixtures for both reports and hosts;
paths are omitted and other-process labels are aliased. Numbers and source order are preserved.

Offline tests cover decoder/scope/key mismatches, incomplete/reordered pages, raw versus clipped
timestamps, unknown values/starts, old-host boundary rows, duplicate labels, 95 exact matches,
missing/ambiguous Signals, cross-host equality, CLI bounds and byte-budget continuation.
See [testing.md](testing.md) for final package and lifecycle gates.

## Research reproduction

Only for maintaining the independent oracle:

```powershell
pwsh tools/probes/qt-model-bridge/build-and-install.ps1 -TimelineResearch -ViewerPath $viewer
pwsh tools/probes/qt-model-bridge/probe-timeline.ps1 -ViewerPath $viewer -ReportPath $trace `
  -EventOrdinal $realPassOrdinal -Probe samples -OutputPath .local/timeline/samples.json
pwsh tools/probes/qt-model-bridge/build-and-install.ps1 -ViewerPath $viewer
```

The native-call oracle is proven on 2026.3.1 only; that does not restrict the separately verified
bounded product reader on 2026.2. The `sync-context` research filter remains incomplete and must
not be used to claim complete Context or synchronization coverage.
