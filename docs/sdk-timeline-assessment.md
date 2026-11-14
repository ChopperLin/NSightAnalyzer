# SDK routes for the remaining timeline capabilities

The 2026-11-13 SDK probe is documented and reproducible in
[tools/probes/sdk-surface](../tools/probes/sdk-surface/README.md).
It covers the local Nsight Graphics SDK 0.9.0 and 0.9.2 public headers and a compiled,
non-injected runtime probe. Neither public SDK surface provides an existing-report decoder.

## Existing GPU Trace reports

The Graphics SDK controls activity injection, initialization, trace boundaries and status.
0.9.2 adds retrieval of completed artifact paths; those are output paths, not report-open inputs.
This matches NVIDIA's [SDK guide](https://docs.nvidia.com/nsight-graphics/UserGuide/sdk.html).
The audit found no public API for timestamped samples, Wait/Signal pairings or context intervals
from an existing `.ngfx-gputrace`. No report was falsely claimed to have been opened by this probe.

Update: subsequent [Timeline probing and product closure](timeline-probing.md) recovered the decoded
arrays behind parentless Viewer objects. Four semantic Timeline atoms and an exact queue-sync wrapper
now use these data on both admitted hosts. No additional SDK is required. The product starts from a
verified Timeline view/model and uses fixed, bounded reads; native function calls and lifecycle hooks
remain in the research oracle. Container parsing, private RPC and screenshots were not used.

## A fresh recording is a different route

| Requirement | Candidate route | Evidence and limits |
|---|---|---|
| Timestamped hardware metrics | Nsight Perf SDK for Graphics, Device Periodic Sampler | NVIDIA documents high-rate metric sampling and a Timeline Viewer. This collects a new record; it is not a `.ngfx-gputrace` importer. Local runtime/RTX 2060 coverage has not been validated. |
| GPU queue execution and scheduling/context evidence | Windows ETW with GPUView/WPA | Microsoft documents DirectX graphics-kernel events, command-buffer submissions and execution intervals. Exact event availability depends on platform/driver/recording. It requires a new ETL recording. |
| Full application-level Wait/Signal relationships | A suitable system trace plus validated API/engine queue-fence-value events | Kernel queue timing alone is not proof of every API pairing. Establish the available fence identities, execution timing and clock alignment on a real fixture before adding a relation reader. |

Sources: [Nsight Perf SDK for Graphics](https://developer.nvidia.com/nsight-perf-sdk),
[GPUView](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/using-gpuview),
[GPU hardware queues](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/gpu-hardware-queue).

The local workspace/installation search did not find the Perf SDK headers or archive. Its official
Get Started/download page redirects to NVIDIA account login, so that SDK has not been downloaded
or runtime-tested here. No collector, live injection, clock change or other profiling product was
added to NSightAnalyzer. Such a fresh-recording experiment remains separate from the existing-report
product scope and needs a real target/fixture before promotion.

For the periodic multi-pass jitter question, a fresh system trace is a practical alternative to
waiting for an offline report SDK. It can test scheduling/queue hypotheses; a metric sampler provides
the separate hardware-activity evidence. This is a proposed experiment, not a finding about the
cause of the user's jitter.
