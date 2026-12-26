# Technology review and evidence

[Architecture decision](architecture.md) · [Roadmap](../ROADMAP.md) · [Benchmark plan](verification.md#performance)

**Review date · 26 December 2026.** The links below document upstream capabilities and precedents. The initial review preceded implementation. The [first technical results](m0-results.md) document the subsequently tested subset. Stable and latest documentation links can change. Capture the release identifier, matching versioned documentation and test results when a dependency is pinned.

## M7 library review · 26 December 2026

- The [SQLite FTS5 guide](https://www.sqlite.org/fts5.html) covers quoted phrases, prefix terms and column filters. Free text uses quoted prefixes and multiple terms. Electrical range containment and exact output bits use ordinary SQL predicates. The [scale trial](m7-results.md) streams the same projections used by Godot. The older project-title search remains available.
- The [ngspice documentation](https://ngspice.sourceforge.io/docs.html) distinguishes the release manual from the live draft. The [manual consulted](https://ngspice.sourceforge.io/docs/ngspice-manual.pdf) identified itself as 47+ development documentation. The importer accepts an explicit passive subset and never evaluates an uploaded deck. The reference example exposed a useful distinction between 10 µF and its source spelling. Compare the normalized model separately from the hash of the supplied text.
- The [KiCad PCB format](https://dev-docs.kicad.org/en/file-formats/sexpr-pcb/) describes the stored layers and footprint data. The board map reuses the M6 comparison reader. Missing rules and models stay visible even when the pin map matches.
- [Circuit JSON](https://github.com/tscircuit/circuit-json) and the [tsci export guide](https://docs.tscircuit.com/command-line/tsci-export) suggest a data boundary independent of JSX execution. The [table viewer](https://github.com/tscircuit/table-viewer) also shows why counting source records is feasible before mapping layout. The trial recognizes source components, ports and traces. It cannot yet prove alias resolution, complete net membership or equivalent model units. Keep this format in inspection until an exported fixture can be checked against a pinned schema and round-tripped. No JavaScript dependency or generator is required for this trial.

## M6 PCB review · 25 December 2026

- The [TI SN74HC00 datasheet](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf) gives the NAND pin allocation, package choices and land examples. Compare the [PDIP orderable part](https://www.ti.com/product/SN74HC00/part-details/SN74HC00N), the [KiCad DIP-14 reference](https://github.com/KiCad/kicad-footprints/blob/master/Package_DIP.pretty/DIP-14_W7.62mm.kicad_mod) and the TI D0014A and PW0014A board layouts. The lesson uses nominal body dimensions, simplified metalwork and original parametric meshes. Its PDIP holes and round lands are teaching choices.
- The [KiCad PCB format](https://dev-docs.kicad.org/en/file-formats/sexpr-pcb/) provides the S-expression structure. The [KiCad 8 command reference](https://docs.kicad.org/8.0/en/cli/cli.html) describes a board DRC command. On the hosted Ubuntu 24.04 image, the distribution package supplied KiCad 7.0.11. Its CLI offers PCB export only. Use the [KiCad 7 native Python API](https://docs.kicad.org/doxygen-python-7.0/pcbnew_8py.html) to refill zones and write a DRC report in that environment. Recheck CLI support before changing the runner image.
- KiCad found a 0.1716 mm clearance on the first SOIC route. The workshop initially allowed 0.15 mm. The revised path separates B and P, moves Q's fanout and checks 0.20 mm clearance. A loose inner-layer stub originally acquired the Y net. Anchoring the bridge at a supply pad made both plane faults reproducible. The [external results](m6-results.md) record the independent checks and their limits.

## M5 digital boundary review · 25 December 2026

The [ngspice XSPICE ADC bridge](https://nmg.gitlab.io/ngspice-manual/mixed-modeandbehavioralmodelingwithxspice/hybridmodels/analog-to-digitalnodebridge.html) has separate low and high levels, an unknown band and transition delays. The first ramp comparison exposed the effect of the model's default delay. The [fixture](../fixtures/logic/bridge.cir) now names both delays explicitly. It uses the [DAC bridge](https://nmg.gitlab.io/ngspice-manual/mixed-modeandbehavioralmodelingwithxspice/hybridmodels/digital-to-analognodebridge.html) as a measurement tap with three distinguishable output voltages. That tap has finite slew and the transient analysis has a finite sampling step.

On the same input, the [comparison](m5-results.md#boundary) checks the XSPICE trace against continuous threshold calculations, then compares the workshop's integer-nanosecond events directly with the observed transitions. Keep the one-way converter for existing raw records. Before enabling feedback, compare closed-loop timing, loading, initialization and simultaneous events against separate fixtures.

The [SN74HC00 pin diagram](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf) supplies the gate-to-pin mapping for Lab B. The common gate delay in the exercise illustrates propagation. It is independent of the manufacturer's voltage, temperature and load specifications.

## M4 instrument review · 25 December 2026

- The [Tektronix TBS2000 manual](https://download.tek.com/manual/TBS2000-User-RevC-EN-077114701.pdf#page=45) describes the roles of slope, level and pre-trigger history. We search for a crossing with enough samples on both sides first. A partial record receives a warning.
- [SciPy's Hann window reference](https://docs.scipy.org/doc/scipy/reference/generated/scipy.signal.windows.hann.html) distinguishes periodic analysis windows from symmetric filter windows. The rack uses the periodic definition and normalizes by the weight sum for a one-sided peak-voltage spectrum. [SciPy's periodogram documentation](https://docs.scipy.org/doc/scipy/reference/generated/scipy.signal.periodogram.html) also distinguishes power and density. The display reports neither of those quantities.
- Walt Kester's [tutorial on sampled systems](https://www.analog.com/media/en/training-seminars/tutorials/MT-002.pdf) explains spectral folding. In the [test cases](m4-results.md), a 20 kHz tone sampled at 32,768 Sa/s appears at 12,768 Hz. The warning refers to the requested source frequency. An unknown signal cannot be uniquely reconstructed from an aliased record.

## M3 socket placement and projection · 25 December 2026

[SparkFun's breadboard guide](https://learn.sparkfun.com/tutorials/how-to-use-a-breadboard/all?print=1) illustrates the metal strips under groups of five holes and separate power connections. Our board has a specified split in each rail. Do not infer that layout from rail color or assume every commercial board has the same breaks. The test moves a supply lead across a split, then rejoins the two halves with a jumper.

The [Godot Camera3D reference](https://docs.godotengine.org/en/stable/classes/class_camera3d.html) describes projecting world positions into the viewport with `unproject_position`. Use a common socket map for rendering and picking. The orthographic projection permits a two-axis inverse on the deck plane. Reject a drop beyond the snap radius to preserve a near miss. See [the projection and electrical checks](m3-results.md) run with Godot 4.8 .NET.

## M2 drawing and solver check · 25 December 2026

The [schematic editor manual](https://docs.kicad.org/master/en/eeschema/eeschema.html) describes terminals, labels and crossings. Use explicit connections in the workshop so a later camera or symbol movement cannot rewire the design. The manual's development branch is a design reference. The workshop's own drawing tests define its behavior, including the requirement to place a junction before tapping a segment.

The [ngspice control-language tutorial](https://ngspice.sourceforge.io/ngspice-control-language-tutorial.html) demonstrates exporting vectors with `wrdata`. Use separate generated DC and transient decks and a single scale column with two differential voltage vectors. Keep raw samples and compare them at common timestamps. See [M2 measurements](m2-results.md) for the same drawn circuit solved with and without the native process. The built-in solver lets the Windows bundle run standalone within a bounded component set.

## M1 dependency check · 25 December 2026

The [M1 acceptance run](m1-results.md) exercises these published versions in the project. Its CLI, inspector and MCP client start from the same R1 value and produce the same graph. The earlier standalone CLI could only create a fresh calculation on each invocation.

- [ModelContextProtocol 2.5.0](https://www.nuget.org/packages/ModelContextProtocol/2.5.0) supplies standard I/O transport, negotiation and tool discovery. The [tagged builder implementation](https://github.com/modelcontextprotocol/csharp-sdk/blob/v2.5.0/src/ModelContextProtocol/McpServerBuilderExtensions.cs) constructs tool targets via dependency injection. Registering only a finished instance while using generic discovery allowed the handshake but failed on invocation. Register the bound project location, test an actual call and supply the project serializer to generate the edit schema. Keep the host independent of Godot.
- [Microsoft.Data.Sqlite 10.0.16](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.16) supplies the CLI database. The [FTS5 query syntax](https://sqlite.org/fts5.html#full_text_query_syntax) supports quoted phrases. Bind the escaped phrase as data. Verify indexing, deletion, reconstruction and a failed rebuild against the same projects. Revisit tokenization and benchmark a large corpus in M7.

## Application and authoring

| Evidence | Implication | Check during implementation |
| --- | --- | --- |
| [Godot Windows releases](https://godotengine.org/download/windows/), [C# prerequisites](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) and [.NET support policy](https://learn.microsoft.com/en-us/dotnet/articles/core/versions/lts-current) | The review identified Godot 4.8 .NET and .NET 10 LTS as the desktop baseline | Verify exact patch, SDK, export templates and clean build on a fresh machine. Recheck browser export limitations |
| [Godot licence](https://godotengine.org/license/) and [Pixelorama](https://godotengine.org/showcase/pixelorama/) | MIT-licensed engine with a real layered creative application as a precedent | Keep applicable engine and dependency notices. Choose the project's own licence separately |
| [2D drawing](https://docs.godotengine.org/en/stable/tutorials/2d/custom_drawing_in_2d.html), [renderers](https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html) and [MultiMesh](https://docs.godotengine.org/en/stable/classes/class_multimesh.html) | Custom CAD-like drawing, selectable renderers and repeated geometry are feasible | Test zoom, text, picking and culling with the same dense scene. A shared instance batch has shared visibility bounds |
| [Godot asset formats](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html) and [CodeEdit](https://docs.godotengine.org/en/stable/classes/class_codeedit.html) | Blender and glTF support the art pipeline. CodeEdit supplies an editor foundation | Verify units and pin anchors. Build compiler and debugger integrations separately |
| [Unity Industry examples](https://unity.com/campaign/unity-industry-product-walkthrough-demos), [Unreal widget components](https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/UMG/Components/UWidgetComponent) and [Tauri prerequisites](https://v2.tauri.app/start/prerequisites/) | Other credible approaches exist for 3D industrial tools, physical controls and web-based desktop UIs | Revisit if a deployment target, measured bottleneck or required workflow changes the trade-off |

## Electrical models, programming and automation

| Evidence | Implication | Check during implementation |
| --- | --- | --- |
| [ngspice downloads](https://ngspice.sourceforge.io/download.html), [shared library API](https://ngspice.sourceforge.io/shared.html) and [XSPICE](https://ngspice.sourceforge.io/xspice.html) | Local analog solving, feedback, data access and event-driven mixed models are available | Compare the RC oracle, midpoint crossings, cancellation and worker recovery on packaged binaries |
| [SpiceSharp](https://github.com/SpiceSharp/SpiceSharp) and [LTspice](https://ltspice.analog.com/) | A managed solver and a separate analog simulator are candidates for comparison or specialist models | Check model compatibility, automation, distribution terms and numerical agreement on the same fixture |
| [Falstad JavaScript interface](https://www.falstad.com/circuit/jsinterface.html) | Reference for instant visual experimentation and controllable circuit elements | Its browser API has a same-origin constraint. Keep lessons portable |
| [Official C# MCP SDK](https://github.com/modelcontextprotocol/csharp-sdk), [gtnoble/ngspice-mcp](https://github.com/gtnoble/ngspice-mcp) and [pavlol/mcp-ngspice](https://github.com/pavlol/mcp-ngspice) | Build one session-aware project adapter. Compare community wrappers for useful solver operations | Audit source, dependencies, permissions and tests before adopting third-party servers. No wrapper is assumed installed |
| [SQLite FTS5](https://www.sqlite.org/fts5.html) | Full-text indexing can complement structured metadata | Verify the shipped SQLite build includes FTS5, then benchmark catalogue recovery and search |
| [Renode headless use](https://renode.readthedocs.io/en/latest/basic/running.html) and [GDB integration](https://renode.readthedocs.io/en/latest/debugging/gdb.html) | Candidate for firmware replay and source debugging on supported devices | Qualify one board and its required peripherals before expanding coverage |
| [Verilator overview](https://verilator.org/guide/latest/overview.html) | Compiles supported Verilog and SystemVerilog into host models | Check released version, timing, state semantics and build isolation. Use separate tests for unknown and high-impedance behavior |
| [Wokwi MCP](https://docs.wokwi.com/wokwi-ci/mcp-support), [agent skills](https://docs.wokwi.com/wokwi-ci/agent-skills) and [plans](https://wokwi.com/pricing) | Optional MCU workflows can use a CLI token and experimental MCP support | Verify permitted automation minutes, privacy, connectivity and cost before use. Keep core lessons local |

## CAD and worked examples

- [KiCad PCB editor](https://docs.kicad.org/10.0/en/pcbnew/pcbnew.pdf) and [schematic editor](https://docs.kicad.org/10.0/en/eeschema/eeschema.pdf) provide precedents for layer visibility, board flipping and linked selection. Our design extends selection to physical contacts, instruments and code.
- [KiCad file formats](https://dev-docs.kicad.org/en/file-formats/sexpr-intro/), [CLI](https://docs.kicad.org/10.0/en/cli/cli.html) and [IPC API](https://dev-docs.kicad.org/en/apis-and-binding/ipc-api/for-addon-developers/) inform distance units, external checks and interoperability. Validate API coverage for the exact installed version before assuming editable round trips.
- [tscircuit export](https://docs.tscircuit.com/command-line/tsci-export) and [manual edits](https://docs.tscircuit.com/guides/tscircuit-essentials/manual-edits) make it a candidate adapter. A programmable layout workflow alone does not cover the proposed workshop, faulty assemblies and saved instrument bindings.
- [Altium board viewing](https://www.altium.com/documentation/altium-designer/pcb/your-view-of-the-board) and [plane clearance](https://www.altium.com/documentation/altium-designer/pcb/design-rule-types/plane) inform the exploded-view and via example. Use a verified board rule set before manufacturing.
- [Texas Instruments SN74HC00 family datasheet, revision H](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf) supplies the package options, nominal body sizes and pin mapping in [Lab B](labs.md#xor-and-four-layer-board). Confirm the precise orderable part and package drawing when modelling a footprint.

## Future reviews

Recheck fast-moving engine, SDK and AI integration decisions before version pins and upgrades. Revisit a subsystem after a long gap, a regression or a promising release. Distinguish research papers, practitioner demonstrations, source prototypes and packaged releases. Use the same reference project and workload for the incumbent and candidate.

Record date, question, version, primary source, fixture, reproduction steps, correctness, latency, memory, usability, trade-offs and decision. Preserve negative findings. Link each adopted change to its evidence and any migration work.
