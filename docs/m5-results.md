# M5 · Build logic and memory

[Logic guide](logic.md) · [Acceptance criteria](../ROADMAP.md#m5) · [Workshop runs](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml)

**25 December 2026.** The [hosted end-to-end run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51803500160) exercised Godot 4.8 stable .NET, the core engine, CLI, MCP and exported Windows x64 application. Ubuntu 24.04 ran ngspice 42 and rendered the app with software OpenGL. Windows Server 2025 ran the packaged executable and tools headlessly. The [follow-up](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51804107842) covers the state-table selection, aligned threshold traces and the flat adder comparison.

## Combinational and sequential checks

The [logic tests](../tests/Bench.Tests/LogicTests.cs) exercise the same event engine used by the UI. The arithmetic reference independently counts high input bits. The output order for the adders is sum, carry.

| Exercise | Coverage | Observed result |
| --- | --- | --- |
| Four NAND gates | 4 input combinations, ideal table and timed run | Y in binary row order is 0, 1, 1, 0. All P, Q and R values match [Lab B](labs.md#xor-and-four-layer-board) |
| Half adder | 4 combinations, 5 primitive gates | 00, 10, 10, 01 |
| Full adder | 8 combinations, 11 gates in two half adders and a carry OR | All sums and carries agree with arithmetic and a separate five-gate flat implementation |
| Latch and flip-flop | Change D with the level closed or between rising edges | The latch demo gives 001110. The flip-flop gives 0011100. Ambiguous clocks raise a diagnostic |
| Counter | 16 prior states × 2 enables | 32 transitions match hold or increment modulo 16 |
| Register | 16 prior states × 16 input words × 2 enables | 512 transitions match hold or load. The demo holds 1010 while disabled and later loads 0011 |
| Two bus drivers | Release, drive low, oppose, drive high, release | Z, 0, X, 1, Z. Simultaneous handoff changes 0 to 1 without spurious contention |
| Unconnected input | AND with a floating terminal | Loose stays Z. An explicit 0 resolves the output to 0. A 1 leaves X |
| Feedback | Inverting feedback enabled after a known state | Ideal and timed runs stop with an oscillation diagnostic |
| Timing | 1 ns pulse through a 5 ns buffer | The output rises at 15 ns and falls at 16 ns. A deliberate bad expectation is flagged |

The four-NAND XOR demonstrates a propagation hazard. The 00 to 11 step at 200 ns produces a high output from 204 ns to 206 ns with the common 2 ns gate delay. The ideal result at 204 ns is low.

## Reproducibility and operation

- The [Godot trial](../src/GodotClient/LogicTrial.cs) clicks a row, probes a NAND interconnect and a nested adder, steps the counter to 9, checks faults, enters a parity expression and test vector, then moves a scope cursor in the threshold view.
- The [process test](../tests/session.py) launches separate Godot processes at fixed 30 and 120 FPS. It compares every time, evaluation round, net and value in the **148-event** counter history. The histories matched at both speeds on each operating system. This checks deterministic playback. Hardware performance remains unmeasured.
- The same process test queries the CLI and MCP, compares their JSON, previews and applies a definition plus its stimulus as one group, undoes the group, then reproduces the earlier result by revision. The drawing and physical assembly remain independent of the digital experiment.
- Two instances of a saved expression were composed into a parity block. The tests verify all eight rows, reject recursive definitions and over-wide tables, and check journal replay. The [project tests](../tests/Bench.Tests/ProjectTests.cs) also exercise project migration and recovery.

<a id="boundary"></a>
## Boundary comparison with XSPICE

The [reference circuit](../fixtures/logic/bridge.cir) drives a 0 to 3 V ramp, a return to 0 V, then a short pulse with a 20 ns plateau. The ADC bridge has low and high thresholds of 0.8 V and 2 V and an explicit 1 ns delay in each direction. The [independent check](../tests/xspice.py) measures the digital state via a DAC monitor with a 0.1 ns transition and a maximum analog time step of 0.25 ns.

| State entered | Continuous crossing plus delay, ns | Observed via XSPICE monitor, ns | Workshop event, ns |
| --- | ---: | ---: | ---: |
| Initial 0 | 0 | 0 | 0 |
| X | 1801 | 1801.375 | 1802 |
| 1 | 3001 | 3001.150 | 3001 |
| X | 6001 | 6001.375 | 6002 |
| 0 | 7201 | 7201.375 | 7201 |
| X | 10002.6 | 10002.650 | 10003 |
| 1 | 10005 | 10005.025 | 10005 |
| X | 10029 | 10029.150 | 10030 |
| 0 | 10031.4 | 10031.525 | 10032 |

Both traces have the same nine states, including initialization. The monitor differs from the continuous reference by at most 0.375 ns, within the 0.51 ns fixture tolerance. The workshop differs from the monitor by at most 0.85 ns, within the 1.01 ns comparison tolerance. Leaving an inclusive threshold requires entering the next region, so a crossing exactly on a tick can take one additional nanosecond. The integer rules and sample limits are in the [logic guide](logic.md#timing-and-limits).

This evidence supports one-way interpretation of raw voltage records. It does not validate electrical feedback into the analog solver, transistor timing, analog loading, setup and hold violations, metastability or any particular IC delay. The diagrams link logical signals to the example pin numbers. Placement, package changes and PCB layers are [M6](../ROADMAP.md#m6).
