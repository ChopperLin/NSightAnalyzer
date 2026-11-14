# Nsight Graphics SDK surface probe

This is a research-only audit of the shipped public SDK, separate from the product adapter.
It does not start an activity, inject a target, create a GPU device, collect/replay a workload,
parse a GPU Trace container, or use a private service. It opens no Viewer window.

`audit-sdk.py <include-directory> <output.json>` inventories every top-level public header,
retaining entry-point signatures, source line numbers and header SHA-256 values. Review this
inventory for an existing-report input and decoded timeline/event output; a function containing
`TraceFilePath` is not necessarily a report reader.

To compile the read-only runtime probe with Visual Studio 2022 and CMake:

```powershell
& $cmake -S tools/probes/sdk-surface -B .local/build/sdk-surface-0.9.2 `
  -G 'Visual Studio 17 2022' -A x64 "-DNSIGHT_SDK_INCLUDE=$sdkInclude" `
  '-DSDK_PROBE_VERSION=0.9.2' '-DSDK_HAS_ARTIFACT_API=ON'
& $cmake --build .local/build/sdk-surface-0.9.2 --config Release
& .local/build/sdk-surface-0.9.2/Release/sdk_surface_probe.exe
```

For SDK 0.9.0, use a separate build directory, set its version and turn the artifact API option off.
Bound the executable to ten seconds when invoking it from automation. It emits one JSON object.

Verified on 2026-11-13:

| Host distribution | SDK | Public headers | Public entry points | GPU Trace entry points |
|---|---|---|---|---|
| Nsight Graphics 2026.2.0 | 0.9.0 | 35 | 57 | 30 |
| Nsight Graphics 2026.3.1 | 0.9.2 | 35 | 63 | 33 |

Both runtime probes return success for injection/initialization queries with both values false,
and success for setting a local defaults structure. `GetStatus` returns `NotImplemented` (1).
In 0.9.2 the two non-waiting artifact queries also return `NotImplemented` in this uninitialized
process. That result is expected from the SDK's unbound activity dispatch and is **not** itself
proof that an offline reader is absent. The complete public signature inventory supplies that evidence.

The six new 0.9.2 functions are completed-artifact count/path/wait-for-path functions for GPU Trace
and Graphics Capture. `filePath` is an output buffer; `artifactIndex` identifies a completed capture
from the activity. No public entry point accepts an existing `.ngfx-gputrace` and returns samples,
queue synchronization pairs or context intervals.

Raw inventories and runtime results: `.local/sdk-surface/0.9.{0,2}-{surface,runtime}.json`.
No full product regression was rerun for this standalone probe; product code is unchanged.
