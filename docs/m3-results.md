# M3 · The editable 3D workshop

[Run the exercise](assembly.md) · [Acceptance criteria](../ROADMAP.md#m3) · [Hosted runs](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml)

**25 December 2026.** The workshop uses Godot 4.8 stable .NET and .NET 10. The [workflow](../.github/workflows/bench.yml) builds on Ubuntu 24.04, runs the electrical suite with ngspice, renders the actual Godot scene on software OpenGL and exports a Windows x64 application. A Windows Server 2025 runner downloads the archive and exercises the app, CLI and MCP adapter headlessly.

The [cross-platform verification run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51786295740) passed 30 library tests and both hosted jobs. The Linux solver check used ngspice 42. Review of the legacy demo log also identified four unused workshop nodes allocated at startup. These are now created only when entering the editable workshop. The legacy smoke test checks for leaked Godot objects at shutdown.

## One circuit, two possible assemblies

The [input trial](../src/GodotClient/AssemblyTrial.cs) drives mouse events through the visible controls. It loads Lab A, cancels the first suggestion, inserts C1 manually, fits one edit, applies the rest and runs the 3D bench. A missed drop leaves the revision unchanged. A second drag moves J1 from B10 to B11. R2 loses its connection to OUT. The source stays at 5 V. The drawing still gives 2.5 V at OUT.

| Actual build | DC B | B at 5 ms | Time to 63.2% |
| --- | ---: | ---: | ---: |
| Connected | 2.500 V | 1.579383 V | 5.004499 ms |
| J1 at B11 | 5.000 V | 1.966589 V | 10.004500 ms |
| Repaired, R2 at E12 | 2.500 V | 1.579383 V | 5.004499 ms |

These are the built-in solver's simulated readings. The [electrical tests](../tests/Bench.Tests/AssemblyTests.cs) independently run the built-in solver and ngspice on all three physical networks. Each is checked against the [analytical response](labs.md#rc-bench) at 5, 10 and 50 ms with 5 mV absolute tolerance, 1% time tolerance and a separate 10 µV DC tolerance. The 50 ms sample alone does not give the steady-state voltage.

![Godot render of the selected capacitor and exposed contacts on the repaired board](figures/contacts.jpg)

## Reproduction and evidence

- **Picking and placement.** The input trial projects each of 420 sockets at 15 camera orientations and checks that picking returns the same socket. The model has 68 conductors before jumpers. Tests cover bank separation, split rails, a bridging wire, body clearance, lead span, collisions, reversed terminals, shorted supply, missing power, floating probes and a second topology.
- **Collaboration.** With a repair pending, the trial moves R2 from D12 to E12, locks it and tries to accept the obsolete layout. It checks that the fault remains, locks R1 and C1 too, saves the exercise and replans. Only J1 needs to change. Restore returns to the fault. Undo returns to the repair.
- **Independent automation.** The [process test](../tests/session.py) repeats the experiment using the CLI and standard I/O MCP server. It compares the entire assembly report at all three stages, the probe measurements, final seats, locks and the saved exercise against the Godot project. This includes a rejected stale edit and a one-edit repair.
- **Persistence.** A second Godot process opens the saved project, checks plan view, pan and locked R2, reverses the jumper and undoes the change. The test compares the resulting circuit and camera with the pre-restart versions. Version 4 retains support for older project formats.
- **Distribution.** The workflow checks first launch using a clean profile. Linux also exercises the bench inside a network namespace without external networking. Windows checks the packaged executable and bundled examples with the built-in solver. Download `MRLab-windows-x64` for the application or `bench-views` for the rendered PNG files. The package contains the commit in `REVISION.txt`.

From a [built checkout](getting-started.md#build-from-a-checkout), run `godot --headless --path src/GodotClient -- --assembly-test` for the nonpersistent input trial. Look for `PHYSICAL_CAPTURE`, `SEPARATE_TRACES_OK` and `ASSEMBLY_INPUT_OK`. The process test also checks `PHYSICAL_PARITY_AND_REPLAN_OK`, `REOPEN_AND_EDIT_OK` and `BUNDLED_EXERCISES_OK`.

## Limits of this result

One virtual board supports the top-level linear RC kit, a step source, jumpers and three clips. Flexible leads and simple envelopes approximate fit. The planner is bounded and can miss a valid layout. The tests use injected Godot input events, hosted rendering and headless Windows execution. They establish electrical behavior, saved-state recovery and packaging. Physical hardware, production GPU performance, desktop ergonomics and installer signing remain unevaluated. M4 expands instrument controls and repeatable investigations.
