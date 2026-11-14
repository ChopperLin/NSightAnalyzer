# GPU Trace performance data semantics

## Capture metadata

`trace.metadata` reads the decoded report's Trace Info fields at whole-trace scope. Values describe
the captured environment and collection settings; the current Viewer/Qt/bridge identity remains in
provenance. In particular, a report produced by 2026.1 and decoded by 2026.2 must keep both versions.

Fields retain named section paths with zero-based occurrences, duplicate field occurrences, source
ordinals and the original display text. Section-only rows are not counted as fields. Null is absent,
an empty string is empty, and the text `0` remains an available value. Memory figures retain their
reported unit and formatting. Recorded clock policy, hardware scheduling and sampling settings are
capture settings, not continuous telemetry or proof of an effective clock frequency.

The fixed reader waits for stable metadata independent of selected events, metrics or Shader panels.
It rejects ambiguous views, incomplete exports and malformed hierarchy instead of returning a
successful empty page. Public cursor/limit paging is over the complete verified field collection.

## Timeline facts

`trace.timeline-metrics` and `trace.timeline-samples` return original sampling arrays at whole-trace
scope. They are separate from range aggregates. Use the returned metric key and cursor; duplicate
labels retain row/series ordinals. Values carry percent units when proven, otherwise unknown units
with the original descriptor suffix. Absolute ns strings preserve integer precision; original
relative times and Viewer-mapped display times are distinct, including version-specific clipping.

`trace.context-intervals` retains target/other-process labels and exact decoded intervals. Native
context identity and recorded-versus-synthesized classification remain unknown. Old-host intervals
may extend beyond capture end and carry an explicit flag. Do not infer scheduling recording from a
single full-span bar.

`trace.queue-sync-events` returns all decoded Wait/Signal records, including capture-boundary ones.
`match-queue-sync` joins exact object/type/value/end identities across queues; unresolved, partial
and ambiguous matches remain visible. Signal/end padding is a Viewer display convention, and
unknown starts remain null. Endpoint subtraction is not an independent hardware stall measurement.
See [the evidence and limits](timeline-probing.md) and the [caller contract](../packaging/skill/nsight-analyzer/references/cli.md).

## Scope first

Range performance values belong to an exact EventKey; Timeline uses the explicit whole-trace clock scope.
Pass/marker ranges are the supported grain for
Warp Metrics and PC sampling. Event parameters may use a draw EventKey, but shader PC-sampling
claims must reject the known unreliable single-draw scope.

Atoms never expose mutable GUI selection. They select the requested key internally and return both
the requested and observed scope so stale data cannot masquerade as success.

## Range metrics

Warp Metrics are dynamic tables. They are represented as long-form values rather than fixed DTO
fields:

| Field | Meaning |
|---|---|
| tableName/tableOccurrence | exact table identity in stable discovery order |
| rowName/rowOccurrence | exact metric row and duplicate occurrence |
| columnName/columnOccurrence | value dimension such as Occupancy %, Bytes, or GB/s |
| sourceOrdinal | stable flattened ordinal before paging |
| displayValue | Viewer display text |
| preciseValue | Tooltip precision when present |
| valueType | original Qt value type projected to a safe name |
| unit | exact header-derived unit when separable |
| description | row description/tooltip |
| availability | available, absent, unavailable, or unknown |

NVIDIA names are preserved. NSightAnalyzer does not rename register allocation to AMD VGPR. A later
semantic catalog may map exact versioned metric names to higher-level evidence, but it is not an atom
source.

Two register concepts remain distinct:

- shader static register count from the shader row;
- range-level SM register-file allocation/average registers per SM from Warp Metrics.

## Shader facts

Range shader inventory returns stage, entry/name, exact hash, range-local pipeline context,
correlation availability, samples, warps, static registers, shared memory, CTA dimensions, live
registers, static instruction count, instruction-mix vector, dependency samples, and stall columns
as exposed by the safe view.

ShaderKey is stage plus hash, with range-local occurrence where duplicates exist. Rows without a hash
remain explicit internal/unattributed entries rather than fabricated shader identities.

The shader row's instruction vector is shader-specific. The separate InstructionMixModel is a
range aggregate exposed by `trace.range-instruction-mix`; it returns pipe/family/operation,
dynamic samples, instruction count, and the 17 named stall buckets.

Schema 2.2 adds `stallBreakdown` to Shader facts. The focused `trace.shader-profile` returns it;
`trace.range-shaders --detail` and detailed pass inspection retain it alongside the shorter Top 3.
Its 17 buckets keep the sampling-vector source ordinal and every observed zero. Their sum equals
the Shader's sample count. `Selected` and `Not Selected` retain NVIDIA's sampling-state names and
must not be interpreted as elapsed stall duration. A scalar total has an `unavailable` distribution,
an empty vector is `empty`, and an unrecognized vector layout is `unknown`; none creates 17 zeroes.
Comparisons include the full distribution, even if the Top 3 and total sample count are unchanged.

## Source and instruction correlation

For an exact range and ShaderKey, the source atom may return:

- HLSL/function rows when matching PDB data exists;
- DXIL rows with samples, stalls, instruction mix, dependency samples, and live registers;
- SASS addresses and SASS-to-DXIL association;
- full SASS opcode text only when the licensed Viewer surface actually exposes it.

Missing PDB and Pro-only SASS are capability states with diagnostics. They are not empty lists and
are never reconstructed from guesses.

`trace.shader-source-relations` takes an exact pass, ShaderKey and `--source-line` (DXIL). It returns
the Viewer's self-instruction, input-dependency and output-stall-location rows in one stable page.
Each category row and its location rows share a category identity; source ordinals are retained.
Category totals and locations are different aggregation levels and must not be added together.
For output locations, the category describes the selected producer while a location's instruction
mix describes the related consumer; their instruction counts need not sum to the same denominator.
Dependency-attributed samples may count the same self sample against multiple producers and are
not elapsed time. Empty input/output tables are accepted only after the exact source line's self
samples and instruction count match its independent summary. Missing models or stale scope fail.

## Raw counter export

The Viewer's counter export is a second projection of GPU Trace facts. Duplicate header names use
name plus occurrence plus source ordinal. Repeated marker names use EventKey/range occurrence.

The current export path may copy the original trace. Transport records every created artifact and
only cleans files it created under its run directory. User reports are never overwritten or deleted.
The tested export has one range-name column plus 646 counter columns (647 total columns), 226 rows,
and TSV encoding despite the `.xls` extension.
