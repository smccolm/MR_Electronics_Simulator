# Verification and release evidence

The [human factors plan](human-factors.md) separates scripted checks from participant sign-off. Run the linked-source regression in InstrumentTests, the offline rack and logic trials, the project socket-entry trial and the CLI/MCP study tests. On Windows verify names and invocation through UI Automation and repeat the manual divider check with a screen reader.

[Roadmap](../ROADMAP.md) · [Reference labs](labs.md) · [Architecture](architecture.md)

**Status.** This is the full test plan. See [M0 evidence](m0-results.md), [M1 evidence](m1-results.md), [M2 evidence](m2-results.md), [M3 evidence](m3-results.md), [M4 evidence](m4-results.md), [M5 evidence](m5-results.md), [M6 evidence](m6-results.md), [M7 evidence](m7-results.md), [M8 evidence](m8-results.md), [M9 evidence](m9-results.md), [Byte compiler evidence](compiler-results.md) and [Bench OS evidence](system-results.md) for the measured subset and its limits. Thresholds are provisional until checked on representative hardware.

### Display check, 2026-12-26

In a 1920 × 1057 Windows client area on a 1080p display, the old viewport mode rendered a 1634 × 900 texture. The same bench rendered at 1920 × 1057 with [Godot's Canvas Items scaling](https://docs.godotengine.org/en/stable/tutorials/rendering/multiple_resolutions.html). The 1440 × 900 reference still defines spacing and pointer coordinates. Keep [font oversampling](https://docs.godotengine.org/en/stable/classes/class_projectsettings.html#class-projectsettings-property-gui-fonts-dynamic-fonts-use-oversampling) enabled. In side-by-side captures, nearest sampling kept the antialiased glyphs sharp without snapping the vertices of rounded controls. Compare the toolbar and parts tray at both startup size and full screen.

<a id="acceptance"></a>
## Acceptance matrix

| ID | First milestone | Exercise | Required evidence |
| --- | --- | --- | --- |
| DISPLAY | M3, M6 | Capture the bench and PCB at 1280 × 800 and on a 1080p display | The framebuffer matches the window client area. The PCB texture matches its on-screen size to the nearest pixel. Socket and copper picks stay aligned. |
| CORE | M1 | Change a value, rename a symbol, split and merge a net, move the camera | Correct connectivity, stable unaffected IDs, explicit remaps, no camera-induced changes |
| API | M1 | Execute a manual operation and equivalent CLI/MCP transaction on identical copies | Same engineering state and diagnostics, single undo step, stable duplicate retry, stale revision rejected |
| SAVE | M1 | Interrupt a write, migrate a fixture, remove the index, reopen | Last-good project recoverable, versions pinned, catalogue rebuildable, missing assets identified |
| LIB | M1, M7 | Instantiate twice, fork, upgrade one instance, attempt a cycle | Unrelated instance unchanged, cycle rejected, provenance and old revision reproducible |
| DRAW | M2 | Draw crossings, intentional junctions, breaks and a nested block | Correct net partitions before and after undo, unbound probes identified |
| ANALOG | M2 | Run Lab A from a frozen snapshot | DC, transient samples and time constant pass the published [RC tolerances](labs.md#rc-bench) |
| FAULT | M3 | Move J1 to the wrong row, preview a repair, edit while pending, replan | Actual capture changes, intent stays fixed, stale edit fails, locks survive, repaired capture matches |
| BENCH | M3 | Reverse a package, feed P1 and bridge P30 to Q30, try two pins in one socket | Physical mapping and constraints distinguish a miswire from an impossible fit |
| SCOPE | M4 | Feed known square and sine signals, move cursors, zoom, compare two runs | Trigger crossings, units, frequency and amplitude checked against raw samples, brief pulses retained |
| LOGIC | M5 | Exhaust Lab B, then exercise clocked storage, conflicting drivers and a zero-delay loop | Exact truth table, stable event order, explicit X/Z and bounded oscillation diagnostic |
| MIXED | M5 | Cross an analog threshold slowly and with a brief pulse | Transition times and levels checked against the declared boundary model, limitations visible |
| BOARD | M6 | Toggle layers, flip twice, rotate four times, explode, section and change package | Geometry and net identity preserved by views, invalid placement after an incompatible package swap |
| VIA | M6 | Compare clear planes and a deliberately shorted via | Correct layer span and plane contact, including a hidden short, independent of visual opacity |
| IMPORT | M6, M7 | Round-trip a supported board, then import an unsupported model | Semantic connectivity and units match, all losses declared, no unrequested script execution |
| SEARCH | M7 | Query a generated collection cold and warm, rebuild and repeat | Stable results, package and truth-table filters correct, source metadata preserved |
| MCU | M8 | Compile, halt, inspect a register, change GPIO and reproduce a failed build | Correct binary hash and source location, event aligned with simulation time, no silent binary swap |
| CPU | M9 | Execute [Lab C](labs.md#programmable-machine) at different fidelities | Matching retired state, latch transition and output trace, recorded gaps in cycle accuracy |
| RECOVERY | M0 onward | Kill a worker during a run, cancel a job and disconnect the assistant | No lost edits, incomplete results labelled, independent restart and useful failure report |

## How to run a comparison

1. Record fixture revision, model hashes, tool versions, OS, CPU/GPU, renderer, resolution, initial state, random seed and time settings. Use a synthetic fixture without personal paths or private assets in public reports.
2. Keep stimulus, camera path, selection sequence and validation checks identical across alternatives. Measure cold startup separately from warmed interaction. Run each comparable case at least three times and retain raw timings.
3. Check correctness before accepting a speedup. Compare branch-independent engineering data, excluding timestamps, generated IDs that have explicit equivalence maps and viewport preferences.
4. Report wall-clock throughput separately from simulated time. Use numerical tolerances for analog results and exact comparisons for discrete states under a deterministic model.
5. Review the visual result at multiple display scales. Verify labels, color-independent cues, keyboard paths and reduced motion. Include a manual review of clarity and enjoyment alongside performance measurements.
6. Publish the result, trade-offs, failed cases and decision date. An untested optional backend stays labelled unverified.

<a id="performance"></a>
## Performance experiments

These are benchmark designs and provisional budgets. Calibrate on a declared reference machine and a more modest profile before making user-facing claims.

| Scenario | Compare on the same input | Record |
| --- | --- | --- |
| Dense schematic | 10,000 visible wire segments and 1,000 symbols, individual objects versus cached batches | Frame time, memory, picking errors, edit latency |
| Workshop | Repeated connectors, holes and pins at 1,000, 10,000 and 100,000 instances | Per-object versus spatial batches, CPU/GPU time, culling and click accuracy |
| Layer inspection | Four-layer route under rotation, isolation, flipping and a cross-section | Retained selection, coordinate error, geometry hashes and frame time |
| Capture | One million samples including a single-sample pulse, several zoom levels | Time to first visible trace, raw versus rendered extrema, memory and cursor accuracy |
| Blueprint search | 1,000, 10,000 and 100,000 synthetic manifests | Import rate, catalogue size, cold and warm query latency, rebuild cost |
| Logic | Fixed adder chain and clocked register bank at several render rates and headless | Events per second, peak queue size, state hashes and time drift |
| Solver isolation | Normal run, deliberately non-convergent case and forced timeout | UI responsiveness, cancellation latency, diagnostics and worker recovery |

Initial aims are a 60 Hz interaction target at 1080p for the representative scene, p95 input-to-feedback below 50 ms and p95 warm local search below 200 ms at 100,000 manifests. A 60 Hz frame has about 16.7 ms available. Report frame misses, p95 and p99 times alongside averages. Do not hide dropped samples or simplify electrical behavior to meet a frame target.

## Test layers and release review

- **Every change.** Build the affected targets. Run deterministic unit tests for units, transforms, connectivity, transitions, persistence and command validation. Check links and parse example payloads.
- **Integration.** Run reference netlists and headless Godot smoke tests. Exercise worker failures and IPC with pinned versions. Report missing dependencies as skipped coverage rather than passing results.
- **Before a release.** Verify a clean desktop install, first launch offline, manual and assistant-assisted workflows, migration from the previous format, recovery, keyboard navigation, dependencies and notices. Run GPU tests on suitable hardware.
- **Learning review.** Ask a tester to predict, build, identify the fault, repair it and explain the difference using the saved evidence. Observe where help is needed. A solved exercise that conceals the cause warrants a UX revision.

Archive fixture IDs, exact reproduction commands, expected and observed results, tolerances, screenshots where useful, run manifests, date and unresolved limitations. Keep large generated traces out of the source tree unless they are deliberately curated fixtures.
