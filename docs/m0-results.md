# M0 technical results

[Run the bench](getting-started.md) · [Roadmap](../ROADMAP.md#m0) · [Verification plan](verification.md)

**25 December 2026.** One fixed breadboard, a two-state jumper and an analytical scope are running in Godot. The engine-independent .NET CLI can run the same circuit and optionally compare it to an isolated ngspice process. No physical device was used.

## Reproduction

The [Linux render and Windows export run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51768877984) used Godot 4.8 stable .NET (6b1d9928d), .NET SDK 10.0.405 and ngspice 42. The workflow downloads the official .NET editor and export templates with SHA-256 checks. Ubuntu 24.04 exercises the engine, CLI and native solver. A separate Windows Server 2025 runner launches the exported x64 executable without an editor and checks the smoke marker.

The [render comparison](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51769085405) used the same scene and added a synthetic comparison. Refer to [the workflow](../.github/workflows/bench.yml) and [the trial code](../src/GodotClient/RenderTrial.cs) for the commands and workload. The interactive application defaults to Forward+. Hosted image and timing checks use the Compatibility renderer in an isolated virtual display.

## Electrical checks

Compare the [Lab A equations](labs.md#rc-bench) to a transient analysis with 1 µs source rise and a maximum 10 µs step. The static deck is an independent check on the generated healthy circuit. The CLI generates the healthy, open-load and repaired cases. Times are relative to the ideal step at zero.

| Build | 5 ms | 10 ms | 50 ms | Estimated τ |
| --- | ---: | ---: | ---: | ---: |
| B10 connected | 1.580209 V | 2.161628 V | 2.499886 V | 5.00080 ms |
| B11 misplaced | 1.967195 V | 3.160511 V | 4.966309 V | 10.00255 ms |
| Repaired to B10 | 1.580209 V | 2.161628 V | 2.499886 V | 5.00080 ms |

The maximum sampled difference from the ideal reference is under 0.16 mV and the maximum relative time constant error is under 0.026%. Both pass the provisional 5 mV and 1% limits. The estimate uses two equally spaced nonzero samples of a first-order response. It is not a general fitting routine.

The regression suite checks preview and stale revisions, undo and redo, a missing load, parser errors and a deliberately stalled worker killed after 250 ms on Linux. The smoke test projects B10 and B11 at four quarter turns, three elevations and two contact spacings. It verifies all 48 round trips and checks that view changes leave the build untouched. The visual test captures the powered reference with its solver samples and the faulty build from underneath.

## Rendering comparison

The hosted runner used Mesa llvmpipe (LLVM 20.1.2), software OpenGL at 1440 × 900. Each case repeated three times on the same path, with six warm-up frames and thirty measured frame intervals per repetition. Columns summarize the median of the three per-run values in milliseconds. Setup times cover object creation. Frame intervals include the scheduled work between process calls. This short run is useful for selecting techniques, not for forecasting discrete GPU performance.

| Scene | Variant | Setup | Median frame | p95 frame |
| --- | --- | ---: | ---: | ---: |
| 1,000 symbols and 10,000 lines | Canvas node per object | 41.98 | 26.20 | 29.36 |
| 1,000 symbols and 10,000 lines | Cached drawing batch | 0.88 | 8.02 | 8.64 |
| 1,000 pins | Mesh node per pin | 4.72 | 20.04 | 21.62 |
| 1,000 pins | 20 × 20 instance tiles | 0.62 | 19.14 | 21.41 |
| 10,000 pins | Mesh node per pin | 26.61 | 49.05 | 50.61 |
| 10,000 pins | 20 × 20 instance tiles | 1.98 | 37.00 | 38.28 |

[Raw timing and picking results](m0-trial.txt) are preserved with this report. The test checks twenty projected grid positions each frame, including warm-up. All 12,960 rounded screen-to-grid samples returned the intended cell. The worst observed distance was 0.07104 of a cell. The test does not establish correctness for overlapping wires, occluded geometry or arbitrary zoom factors. The 100,000-instance option has not been measured.

**Decision.** Use cached drawing for dense schematic geometry, with separate dynamic overlays. Use spatially grouped MultiMesh instances for repeated contacts. Reevaluate tile sizes for real device geometries and avoid putting a whole room in one batch. Both 3D workloads exceed the provisional 16.7 ms frame budget on this software renderer. Recheck on a modest hardware profile and a high-end desktop before setting performance guarantees. Measure memory, input latency and frame tails under mixed solver and rendering load in a longer run.

## Scope and next boundary

Keep the solver as a child process with generated netlists and captured stdout/stderr. The main thread consumes revision-bound results without waiting on a running process. The fixture has no general netlist importer or arbitrary user scripts. Future live instrumentation requires bounded streaming and stronger process isolation.

M0 proves the minimum interaction and solver paths. It does not qualify physical safety, arbitrary circuits, interactive Windows graphics performance or a complete editor. M1 should generalize the current two-state model into stable project identities, contact graphs, saved revisions, a single-writer session and local MCP access. Retain this exercise as a regression test.
