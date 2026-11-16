# Documentation

- [Survey](survey.md): what real GPU Trace probing proved and the remaining hard boundaries.
- [Goal](goal.md): the atom-layer completion target and acceptance criteria.
- [Architecture](architecture.md): semantic DAG, Viewer-hosted adapter, contracts, and ownership.
- [Capability matrix](capability-matrix.md): one evidence-backed status per atomic fact family.
- [Graphics Capture](graphics-capture.md): exact metadata/Offline/Live Replay paths, current atoms and RT fixture boundary.
- [Graphics Capture matrix](graphics-capture-matrix.md): 24-family completion ledger and fixture-driven fill order.
- [Agent interface comparison](agent-interface-matrix.md): RenderDoc MCP interaction patterns,
  current coverage and scoped gaps across GPU Trace and Graphics Capture.
- [Performance data](performance-metrics.md): metric, shader, instruction, and scope semantics.
- [Roadmap](roadmap.md): active Viewer coverage completion plan, atom-first implementation order,
  then wrappers and dogfood.
- [Probe corpus](probe-corpus.md): local real reports and fixed oracle facts.
- [Verification](testing.md): offline contract tests and optional real-Viewer closure.
- [Decoded Timeline](timeline-probing.md): original curves, Context intervals and complete queue synchronization, with exact-host boundaries.
- [Comparative hotspot workflow](comparative-hotspot-workflow.md): resolve, inspect, compare, and
  evidence-weighing boundaries for the first dogfood path.
- [Multi-capture pass regression workflow](../packaging/skill/nsight-analyzer/references/pass-regression.md):
  the packaged Agent procedure for timing-first investigation, workload/shader evidence and source-history attribution.

The committed probe README remains the detailed low-level experiment log. Product documentation
does not promote generic Qt model access into a public operation.

The current catalog has 34 atoms, ten deterministic wrappers, three discovery commands
(`describe`, `doctor`, `version`) and one transport entry. `capabilities` is the
machine-readable source of truth and labels each entry by layer; the matrix records
evidence and boundaries, not a second hand-maintained API schema.
