# NSightAnalyzer

NSightAnalyzer is an Agent-facing fact retrieval CLI for existing NVIDIA Nsight Graphics
`.ngfx-gputrace` reports and `.ngfx-capture` files.

The proven data path is deliberately honest:

    Agent -> deterministic wrapper -> semantic atom
          -> exact Viewer compatibility entry -> SolidProbe plugin
          -> report models decoded by the matching Nsight Viewer
          -> exact replayer compatibility entry -> documented capture metadata CLI
          -> exact Capture Viewer entry -> decoded Offline/Live Replay models or built-in export

The admitted hosts are exactly Nsight Graphics 2026.2.0.0 build 37991608 with Qt 6.8.1 and
2026.3.1.0 build 38722833 with Qt 6.10.2, both public-release. No `2026.x` wildcard exists. A
matching Viewer must open the report because no discovered documented NVIDIA SDK exposes the same
existing-report data surface. The adapter is therefore unsupported and version-pinned; it is not
presented as an official report SDK.

Both admitted hosts share one semantic profile; Timeline selects one of two verified UI layouts.
A later patch release that
passes the same real-fixture suite needs a new exact host row, not a copied adapter; untested builds
still fail closed.

Graphics Capture has three exact 2026.2 paths: the documented `ngfx-replay` metadata CLI,
device-free Graphics Debugger Offline Replay, and two narrowly admitted Live Replay atoms through
Viewer 2026.2/Qt 6.8.1. They provide
capture identity, flat API/object identities, hierarchy/parameters, state/bindings/shaders/resources/
targets, object properties/usages, current-target PNG export and pixel values.
Metadata is official/version-pinned; the Viewer model path is unsupported/version-pinned. Raw
metadata is whitelist-projected because it also contains the captured process environment. See
[Graphics Capture support](docs/graphics-capture.md).

The frozen Probe 0.44 oracle and the current `probe-0.75` product bridge have recovered and
validated:

- complete event/pass/marker/action navigation;
- range-scoped register, L2, VRAM, occupancy, stall, latency, queue, draw, and pipeline metrics;
- per-frame refresh and repeated-marker disambiguation;
- event parameters;
- shader inventory, samples, warps, static register/instruction data, stalls, and instruction mix;
- DXIL line hotspots and SASS-address-to-DXIL correlation, including DXR library exports;
- exact DXIL instruction-line producer/consumer locations and independent sample totals;
- RT Live State: per TraceRay call site, the live state bytes/values per calling context and each live value;
- HLSL source hotspots once the Viewer finds the shader PDB (`--shader-pdb-path`);
- Trace Analysis models and the Viewer's raw counter export;
- original Timeline sampling arrays, Context intervals, and complete decoded Wait/Signal records.

The committed probing implementation under tools/probes/qt-model-bridge is the legacy oracle.
The atom layer exposes 34 operations. GPU Trace covers capability/identity, capture metadata, outline, events, event parameters,
range-metric catalog/values, range instruction mix, range shader inventory, exact shader profile,
shader source and instruction relations, RT Live State, Trace Analysis, raw-counter catalog/value retrieval,
and Timeline metric catalog/samples, Context intervals and synchronization records. Graphics Capture adds
`capture.info`, `capture.events`, `capture.objects`, `capture.event-outline`,
`capture.event-parameters`, the five fixed event-state families, `capture.object-details`,
`capture.export-current-target`, and `capture.current-target-pixel`.
The deterministic wrapper
slice adds `find-events`, `find-ranges`, `resolve-event`, `inspect-pass`, `compare-ranges`,
`compare-frame-timing`, `find-metrics`, `find-source-hotspots`, `compare-timings`, and `match-queue-sync`. Agent diagnosis remains intentionally
above those wrappers.

CLI v2 returns concise JSON by default. Pages default to 20 items, shader Top-N to five;
all counts, scope, units, provenance and truncation remain explicit. `--detail` adds metric
descriptions and shader instruction vectors without disabling paging. `--pretty` only indents
JSON; the old `--compact` remains accepted but is unnecessary. Stdout is capped at 1 MiB;
variable-width `trace.range-shaders` and Timeline pages are shortened to a stable prefix when needed and
return an actionable warning plus `nextCursor` instead of failing the whole page.

Start a targeted investigation with `find-ranges` (marker grain by default) or `find-events`.
Reuse exact returned keys. Use `trace.outline` when the tree context is needed, rather than
paging it before every question. `inspect-pass` returns paged metrics and shader Top-N;
`compare-ranges` defaults to metrics only; `--sections timing` reads just the exact event timings.
`--sections metrics,shaders,instruction-mix`
explicitly requests additional families, all of which must succeed. Unrequested families are
omitted and the selected families are recorded in `sections`. Instruction Mix remains uncached.

Comparison metric pages default to changed/unmatched facts, with `deltaFilter` and their own
page total. Overall matched/comparable counts still cover all selected metrics. Use
`--include-unchanged` only when unchanged deltas are needed; `--detail` controls descriptive fields.

`capabilities`, `--help`, or no arguments returns a short operation directory.
`describe inspect-pass` and `inspect-pass --help` return that operation's complete parameter
contract. `capabilities --detail` returns the full catalog when needed. Errors include a stable
code and a bounded structured recovery action. Occurrence arguments are zero-based.

Use `find-metrics --event-ordinal N --name-contains register` to find metric identities, then
`--source-ordinal N` to retrieve one exact cell. `find-source-hotspots --view dxil` ranks sampled
rows from one complete source view and reports sample coverage. `compare-timings --pairs-file
pairs.json` compares caller-specified EventKey pairs, with statistics over the current page only.
An optional caller `sampleGroup` explicitly groups repeated measurements; equal marker names alone
never establish equivalent context or causality.

`doctor` checks local Viewer/replayer dependencies without starting either process; `version` returns the CLI build and
package content fingerprint. Pass the same absolute `--workspace` to every client to share run/session
roots across working directories. PowerShell, cmd and Python subprocess invocations use the same
JSON protocol; the Skill has no Codex-only tool dependency.

For `.ngfx-capture`, start with `capture.info`, filter the flat stream/object catalog, then call
`capture.event-outline` for exact hierarchy keys and `capture.event-parameters` for one selected
API call; then read event state/bindings/shaders/resources/targets or an exact object's properties.
When offline facts are insufficient, use an exact target ordinal from `capture.current-targets` for
the built-in PNG export or a bounded pixel-value read; both explicitly stop Live Replay before returning.
These atoms also preserve ray-tracing API, typed parameters and acceleration-structure
object identities when a capture contains them; Ray Tracing Inspector hierarchy and BVH export
remain pending a real RT fixture.

Shader source requests now require stage, hash and occurrence, matching the returned ShaderKey.
The adapter resolves the exact row from a verified inventory and verifies its stage, hash,
name and pipeline again after source selection; a sorted proxy row is not an identity.
Source duplicates that this bridge cannot distinguish are explicitly unavailable. Cross-range shader
comparison uses unique stage/hash/name/pipeline tuples and rejects ambiguous matches. Missing sample
data never becomes zero, missing requested metric tables fail, and metric comparisons retain numeric
source and Viewer display resolution. Public envelopes use schema 2.4;
each Viewer-hosted result identifies the exact compatibility entry and `probe-0.75` bridge. Graphics
Capture metadata results identify the exact replayer build and documented source schema; Offline
Replay results additionally identify the distinct exact Capture Viewer profile.
The [Graphics Capture matrix](docs/graphics-capture-matrix.md) tracks 24 useful fact families;
the current release verifies M0, all eight initial Offline Replay families, target PNG export and
pixel values: 14/24, or 58.3%
unweighted breadth (not an effort/readiness estimate).

Analyzer-owned Viewers are concealed and never take focus (transparent, input-transparent,
non-activating windows; `NSIGHT_ANALYZER_VIEWER_WINDOW=visible` shows one for debugging). A dialog
only the user can answer is reported as `viewer.blocking_dialog` and left on screen.

Product atoms reuse one normally launched Viewer process per exact trace snapshot. The normal
CrashReporter pipe guardian is recorded as session baseline rather than treated as a crash; Viewer
exit or any additional/replacement guardian invalidates the session, and the next call rebuilds it.
Within that exact live session, a fully stabilized `trace.range-shaders` snapshot is retained in a
bounded memory cache. A hit still resolves and establishes the requested EventKey before returning
the recorded model; failures, timeouts, incomplete exports, Instruction Mix, and artifact-writing
operations are never cached.

Metric paging and search also reuse bounded, verified snapshots within the exact live Viewer session.
Every hit makes a fresh header-only catalog request to establish scope and verify table structure;
trace identity, process instance, completed request, and snapshot integrity must still match.

```powershell
dotnet build .\NSightAnalyzer.slnx -c Release
dotnet .\src\NsightAnalyzer\bin\Release\net9.0-windows\nsight-analyzer.dll `
  capabilities
```

Build the Agent Skill package and publish it to the sibling `lx6-hub\skills\nsight-analyzer`:

```powershell
pwsh -NoProfile -File .\scripts\build-package.ps1
```

The package contains a self-contained single-file Windows x64 CLI with its .NET 9 runtime,
`SKILL.md`, its analysis/recovery references, and a hash manifest. The target machine does not need
a separate .NET runtime or SDK. Use `-SkipHubPublish` for an independent package build or
`-HubPath <path>` for a non-sibling hub.
The package also contains the matching SolidProbe DLL, its Viewer compatibility table,
and `scripts/ensure-viewer-bridge.ps1`. The skill runs this helper before analysis to
verify and, when needed, back up and install the bridge into the selected Viewer.
Packaging builds the bridge but does not install it on the build machine. Consumers
need a supported NVIDIA Viewer and PowerShell 7, not Qt development files or MSVC.
NVIDIA Viewer files are not redistributed. After changing the bridge protocol, publish
the complete package and validate a real report through its installed reader.

Start with:

- [survey](docs/survey.md)
- [goal](docs/goal.md)
- [architecture](docs/architecture.md)
- [capability matrix](docs/capability-matrix.md)
- [Graphics Capture support](docs/graphics-capture.md)
- [Agent interface comparison](docs/agent-interface-matrix.md)
- [roadmap](docs/roadmap.md)
- [verification](docs/testing.md)
- [comparative hotspot workflow](docs/comparative-hotspot-workflow.md)

Generated reports and outputs stay under .local/ and never enter Git.
