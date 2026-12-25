# M2 · Draw and measure

[Drawing exercise and commands](drawing.md) · [Project contract](projects.md) · [Roadmap](../ROADMAP.md#m2)

**25 December 2026.** The [hosted verification run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51780347850) uses Godot 4.8 stable .NET and .NET 10. Ubuntu 24.04 verifies the generated decks with ngspice and renders the Godot views on software OpenGL. Windows Server 2025 runs the packaged app, CLI and MCP server headlessly with the built-in RC solver. The [workflow](../.github/workflows/bench.yml) records the tested commit, application markers and raw point counts.

## What the exercise established

The [Godot trial](../src/GodotClient/DrawingTrial.cs) starts on an empty drawing. It verifies Tab switches workspaces without touching revision history and stays in the editor during numeric entry. It feeds key and mouse events through the application's input path to place six symbols, route seven connections, bind three probes, edit R1 and undo. It box-selects V1 and R1, copies both with their wire, pastes, cuts and undoes the group. Deleting C1 leaves B unbound. Undo restores the probe. F5 runs the circuit and the trial saves and reads back the raw capture.

The [process test](../tests/session.py) independently previews the MCP example and compares it with the actual Godot drawing, including its resolved graph. The CLI and MCP must return the same result for a frozen revision. An assistant then focuses a pin, previews and applies 1500 Ω for R1 and measures again. The expected DC output is 2 V with a 6 ms time constant. Replaying the earlier revision must still reproduce the original response. This test uses real executables and the MCP stdio protocol.

## Electrical results

The [Lab A reference](labs.md#rc-bench) specifies a 5 V input, 1 kΩ divider arms, 10 µF capacitance and an initially discharged capacitor. The DC column is an independent post-step operating point. B readings are in volts at elapsed times from the start of the 1 µs rising edge. The 63% crossing is timed from the 2.5 V input trigger. The ideal step has no rise interval.

| Method | DC B | 5 ms | 10 ms | 50 ms | t63 in ms | Raw points |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Ideal | 2.500000 | 1.580301 | 2.161662 | 2.499887 | 5.000000 | — |
| Built-in RC | 2.500000 | 1.579383 | 2.160985 | 2.499885 | 5.004499 | 5,003 |
| ngspice | 2.500000 | 1.580209 | 2.161628 | 2.499886 | 5.000000 | 5,020 |

For the drawn Lab A circuit the largest sampled voltage error was 0.919 mV for the built-in solver and 0.092 mV for ngspice. The built-in t63 estimate was 0.090% above the ideal value. Both methods passed. The checkpoint log lines beginning with `MEASURE` retain the unrounded results.

Acceptance requires at most 5 mV absolute error at all three sample times and at most 1% relative time error. The [analysis tests](../tests/Bench.Tests/AnalysisTests.cs) check both engines against the connected and open-load cases. They also add a second 2 kΩ and 10 µF stage and compare its output against ngspice at 1, 5, 10, 25 and 50 ms. The second circuit exercises more than one unknown node. It has no single-pole time constant.

The built-in method eliminates the grounded source terminals, factors a passive conductance matrix and uses backward Euler capacitor companion models. The independent method generates numeric element and node identifiers, keeps a source map to drawing IDs and runs separate ngspice processes for operating point and transient. Repositioning a symbol does not alter those decks. Both paths use the same probe bindings. Raw samples remain independent of plot resolution.

## Other acceptance checks

| Area | Evidence |
| --- | --- |
| DRAW | [Drawing tests](../tests/Bench.Tests/DrawingTests.cs) verify unconnected crossings, an explicit join, undo, layout changes, bus lanes, named nets, private pins in two block instances, missing models and unresolved probes |
| ANALOG | [Analysis tests](../tests/Bench.Tests/AnalysisTests.cs) verify the electrical limits, a differential reference, cancellation, a missing ground and reproducible generated decks |
| SAVE | [Project tests](../tests/Bench.Tests/ProjectTests.cs) read an earlier journal without rewriting it, add an empty drawing, save schema 3, preserve the original backup, then undo across versions |
| API | The hosted logs include `WORKSPACE_SWITCH_OK`, `HAND_DRAW_OK`, `DRAW_SCOPE_OK` and `DRAW_REPLAY_AND_ASSISTED_RERUN_OK`. The original stale-edit and live undo tests run as well |

To repeat from a checkout, follow the [build steps](getting-started.md#build-from-a-checkout). Run `godot --headless --path src/GodotClient -- --draw-test` for a temporary input trial. On Linux with ngspice installed, set `GODOT` to the editor binary and run `python3 -u tests/session.py` from the checkout root. On Windows the process test expects the exported bundle in `lab`. Python is a test driver only.

## Scope

The drawing operates independently of the fixed 3D exercise. M3 will map it to a physical assembly. The engine is limited to the [supported passive components and analysis window](drawing.md#instruments). The editor supports placement of project definitions as blocks. The arbitrary-depth hierarchy editor, active components, PCB tools and large library remain future work. The automation proves the input and measurement paths on hosted machines. It gives no performance guarantee for a particular GPU or display.
