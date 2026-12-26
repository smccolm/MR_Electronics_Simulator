# Architecture and engine decision

[Overview](../README.md) · [Technical evidence](research.md) · [Automation contracts](automation.md) · [Verification](verification.md)

## Bench OS

The [static linker](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/src/Core/Bench8/BenchOs.cs) combines guest assembly with a relocated Byte client before boot. A revision tag on the linked ROM selects the new stack and keyboard status hardware. The host starts a launch by queueing the named selector at an actual guest prompt. Guest instructions perform dispatch, console work, all device operations and return to the prompt. Each retirement is checked against the independent interpreter. A bounded view derives service events and caller addresses from those transfers.

A boot retains one suspended standalone workspace. Recall of another OS slot preserves that recovery point. Reboot reconstructs reset state for the same image. Recovery restores the previous hardware, draft, diagnostic, input and cursor. The event journal reconstructs the stack and keyboard arrivals in edge order. See the [ABI](system-abi.md), [automation contract](system.md#automation) and [stack comparison](system-results.md).

## Byte compiler

The [compiler](https://github.com/smccolm/MR_Electronics_Simulator/tree/main/src/Core/Bench8/Compiler) is a bounded in-process transformation in Core. A hand-written scanner and recursive descent parser keep original token spans and check definite assignment. Learn emits assembly directly. Compact lowers expressions to a postfix list and folds pure literal subtrees. Both preserve key order, reserve scratch bytes for live operands, generate symbolic branches and use the existing assembler. Only the virtual machine executes the resulting words.

The compiler records a primary source location and related locations per ROM address. Assembly line numbers remain available independently. A source seek resolves an address, replays to the next matching retirement or stop and preserves a later live edge when selecting history. A separate statement evaluator supplies a second check above M9's per-instruction comparison. It shares the parser and evaluates the original tree independently of code generation. See [measured tradeoffs](compiler-results.md) and [project compatibility](projects.md).

## Computer implementation in M9

[Bench-8](computer.md) lives in [Core](https://github.com/smccolm/MR_Electronics_Simulator/tree/main/src/Core/Bench8). A hardware revision pins a flattened M5 adder, its eight settled rows and the open carry links. The machine uses eight copies of the cell. Two four-bit register banks supply the output mux and flip-flop paths. The other registers, ROM, control and devices use register transfers. The [specification](bench8-isa.md) maps every visible signal to a clock phase.

The independent interpreter decodes raw words using its own switch, arithmetic, flags, branch and device logic. At retirement the workshop compares every architectural register, all RAM and every display character. A mismatch stops on the first bad transfer. [Verification](m9-results.md) covers the full word space at reset, two hardware designs, interactive programs and deliberate divergence.

A Bench-8 command uses the same project revision, preview and undo paths as firmware. Restoring a slot replays its stored inputs to its recorded edge. Cursor inspection does a separate prefix replay. Saving a project pins the active hardware and program together. The M8 board and Bench-8 can coexist in one project.

## Firmware implementation in M8

Godot CodeEdit, the CLI and MCP send the same [firmware commands](firmware.md#automation) through the project lease and revision checks. A project stores the two source files, build profile, last successful image, diagnostic and debugger history through its journal and active image. The editor keeps a local draft until a save, build or normal return to the bench. A concurrent source edit requires an explicit reload or save. The passive `review` operation reads the saved file without creating a session.

[Workshop.Firmware](https://github.com/smccolm/MR_Electronics_Simulator/tree/main/workers/Firmware) builds only with an embedded import-free WebAssembly assembler. A new metered Wasmtime store handles each source pair. The managed FE310 model executes the resulting little-endian words in bounded simulated memory. Opening a session replays build commands and verifies the saved image. Future compiler upgrades must preserve a compatible replay path or migrate these records explicitly.

Run and inspect replay a prefix from reset with the recorded inputs, logic truth table and profile. A breakpoint pauses before execution. A cursor reads historical state without changing the live PC. Captures map word addresses to source and output changes. The [M8 checks](m8-results.md) compare fixed examples with GNU binutils, Renode and Verilator on hosted runners. These external tools receive no user projects.

## Library implementation in M7

Godot, CLI and MCP use the Catalogue library. A directory-scoped [collection](library.md) supplies immutable manifests. The derived SQLite FTS5 index holds cards and filter columns. Queries return small pages and the client generates sketches only for visible cards. Content selection and sharing re-read the manifest and its dependency closure. They never execute source text.

Project proposals carry normalized devices and port names through the existing revision and undo protocol. A project can replay without SQLite or a library folder. The two stores use independent write leases. Layouts hold bounded seating commands and experiments hold resolved Instrument settings. See the [scale measurements and scope](m7-results.md).

## PCB implementation in M6

The [Lab B board](pcb.md) is a parameterized layout bound to the four-NAND XOR. Core derives pads from the logic pin map and the selected land pattern. Tracks, test pads, vias and mounting holes use signed nanometres. `CopperCheck` compares geometric contacts and connected islands with intended pad groups. PCB edits use the existing atomic journal. The independent `boardView` operation stores orientation, layer settings and two bookmarks.

Godot builds the plan, exploded stack and package from the same geometry in a separate 3D viewport. The section reads the via's plane contacts. The Instruments library emits self-contained KiCad text and reads a bounded semantic subset. The hosted KiCad job fills the exported zones, saves, reloads, checks design rules and hands the resaved text to the comparison reader. See [validation limits](m6-results.md).

## Logic implementation in M5

`LogicDesign` flattens instance-local cells into a bounded netlist. `DigitalEngine` produces ordered changes, diagnostic records and vector results. `LogicTables` uses that same engine to enumerate input and prior-state words. These types live in Core without Godot dependencies. `LogicTools` in Instruments reads a revision through the project bridge and exposes the same queries to the CLI and MCP. The Godot panel draws the resulting trace independently of the frame clock. The [logic contract](logic.md#automation) describes limits and replay.

## Decision record 001 · Godot for the workshop

**Decided on 25 December 2026.** Use Godot for the visual application. Keep the circuit domain independent of scene objects, rendering and the physics clock. The first delivery target is a local Windows desktop application. Confirm other targets through export and integration tests.

**Proposed baseline.** Godot 4.8 .NET with C# 14 and .NET 10 LTS. Pin the exact engine patch, export templates, SDK and dependency versions during M0. Godot's standard non-.NET build cannot run the proposed C# client. Verify the current compatibility matrix before installation.

The project needs responsive manual drafting and a persistent, richly rendered workshop in the same application. Godot offers custom 2D drawing, native 3D rendering, UI controls, instancing, shaders and an accessible engine codebase. Its MIT licence fits a low recurring cost goal. C# can serve the client, test harness, headless tools and most integration code.

| Alternative considered | Strength | Why Godot was selected for this project |
| --- | --- | --- |
| Unity | C#, mature 3D tooling and industrial application workflows | Godot offers the preferred combination of open engine source, cost predictability and dedicated 2D tools |
| Unreal Engine | High-end scene rendering and large production workflows | Precise editing, instrument UI and headless development carry as much weight as visual fidelity |
| Custom native or web stack | Rich document UI and potential browser distribution | It would require integrating scene editing, asset workflows, cameras and interaction systems ourselves |
| Browser simulator as the entire product | Low barrier to entry and fast demonstrations | The intended workshop needs shared local state, headless solver control and deep 2D/3D editing |

These are design judgments. No comparative performance benchmark has been run. The main trade-offs are bespoke CAD tools, managed/native boundary costs and no direct web export for the current Godot 4 C# workflow. A future web client could reuse the command contract and saved designs.

## System boundaries

~~~mermaid
flowchart TB
    UI["Godot client · 2D, 3D, instruments, code"] --> S["Local session · commands, queries, revision checks"]
    CLI["CLI and test runner"] --> S
    AI["AI assistant"] --> MCP["C# MCP adapter"]
    MCP --> S
    S --> D["Engineering core · circuits, builds, constraints, history"]
    S --> V["View controller · camera, selection, overlays"]
    V -.-> UI
    D --> Store["Project files and asset store"]
    Store --> Index["Rebuildable SQLite catalogue"]
    D --> SIM["Simulation coordinator · immutable run input"]
    SIM --> Analog["ngspice worker"]
    SIM --> Digital["Digital event engine"]
    SIM --> CPU["HDL and firmware workers"]
    SIM --> Trace["Captures, diagnostics, run manifests"]
    Trace -.-> S
~~~

A single local session owns writes for an open project. The client and CLI can host or connect to a session. Multiple independent writers must not silently replace the same project file. A headless session can edit, solve, diagnose, import and save. Camera commands require a view or a saved preset target. An absent capability returns an explicit result.

## Proposed stack by responsibility

| Boundary | First choice | Development rule |
| --- | --- | --- |
| Client | Godot .NET, Control nodes, themed widgets, Forward+ with Vulkan on supported hardware | Keep renderer-specific types in the client. Test a lower-cost render profile before promising broad GPU support |
| Drawing | Batched custom 2D drawing, cached geometry, spatial index, level of detail | Hit-test engineering coordinates independently of pixels and line thickness |
| 3D workbench | Spatially grouped MultiMesh instances, procedural meshes, shaders, Blender and glTF/GLB | Reuse meshes and materials. Keep identity and anchors in engineering data |
| Engineering | Plain C# libraries and immutable job inputs | No dependency on Godot assemblies, camera state or wall-clock frame rate |
| Simulation | Isolated ngspice worker, C# digital engine, selected XSPICE models | Start with batch solves. Add streaming API control after cancellation and data integrity tests |
| Compute extensions | Native C++ or Rust only when profiling justifies it | Require a measured hotspot, stable interface, test oracle and deployment plan |
| Storage | Versioned JSON manifests, separate binary assets and traces, SQLite FTS5 | Source data survives a complete index rebuild |
| Automation | Typed .NET operations, local IPC, CLI, official C# MCP SDK | No essential GUI-only editing or diagnostic path |
| External engineering | KiCad formats and CLI, optional format adapters | Define supported subsets and surface losses explicitly |
| Programming | Godot CodeEdit, restricted RV32 assembler, managed FE310 model, Renode and Verilator qualification | Separate source editing from executing supplied code |
| Verification | xUnit, fixture-driven headless runs, Godot interaction tests and GitHub Actions | Keep fast domain tests independent of GPU or native solver availability |

## Domain model

| Record | Owns | Key invariant |
| --- | --- | --- |
| Project revision | Blueprint references, implementations, tests, workspace state | Stable project ID and explicit schema version |
| Component definition | Electrical behavior, variants, model references, units and provenance | Logical terminals have identities independent of package numbering |
| Logical instance | Parameter overrides, hierarchy and terminal references | Instance state is distinct even when definitions are shared |
| Intended net | A set of connected logical terminals | Label and drawing coordinates are separate from identity |
| Schematic layout | Symbols, wire paths, junction presentation and annotations | An edit to appearance cannot change connectivity implicitly |
| Physical implementation | Part selection, contacts, placements, wires, layer stack, tracks and vias | Actual connectivity is derived from this implementation |
| Mapping | Logical terminal to package pin to contact, pad or probe point | Ambiguous or missing mappings remain explicit |
| Run manifest | Target revision, solver, models, options, initial conditions and time | Results remain tied to the run that produced them |
| Workspace | Views, layer presets, selected IDs, bench and instrument placement | A view change never mutates geometry |

Use persistent IDs for references and readable designators for people. A pin lookup includes its instance path. One package can contain several schematic units, such as four NAND gates with common power pins. One wire may span many physical segments. A net split or merge needs an explicit identity mapping or a diagnostic for affected probes.

### Precision and transforms

Use signed 64-bit integer nanometres for stored physical distances. Keep units explicit at import and export. Allow a separately scaled schematic grid. Keep package-local pin positions, part pose and board coordinate frame separate. Validate transforms, grid rounding and overflow, especially for rotations and geometry predicates.

Convert to camera-relative rendering coordinates close to drawing time. Never reconstruct saved geometry by reading a rendered transform back from a moving camera. Transient explosion distances, mesh detail, wire sag and UI animation belong to presentation. A package flip that changes the mounting side is a real design operation.

### Intended and actual connectivity

Compile the proposed circuit from ideal terminal groups. Separately build conductive groups from strips, jumpers, pads, tracks, vias and valid physical contacts. Compare partitions over the mapped terminals.

- One intended group split across islands indicates a likely open.
- One actual group covering different intended nets indicates a likely short.
- A missing or ambiguous pin mapping is unresolved evidence. Avoid inventing a connection.
- Component behavior comes from a model between terminals. Do not merge a resistor's two pins into one conductive group.

Select the intended graph or a named build explicitly when running a simulation. Report both revision and target with every capture. A user can retain several deliberately broken implementations for lessons.

### Execution and recovery

A transaction validates the expected revision, locks and constraints, computes a diff and produces one accepted change set or a structured error. Keep view state independent of document undo. The [automation design](automation.md) specifies retries and conflicts.

The coordinator compiles an immutable snapshot. Workers own native solver or toolchain lifetimes and support deadlines, cancellation and bounded output. A crashed worker returns a failed run. A new document revision marks old results as historical. Deliver decimated traces to the screen and retain raw data for measurement. A worker boundary improves fault containment but is insufficient isolation for untrusted code.

## Planned repository layout

The workshop implements Core, Projects, Catalogue, Instruments, GodotClient, Cli, Mcp, the built-in linear solver, an ngspice worker and tests. Remaining boundaries are planned as their responsibilities grow. See [project design](projects.md) and [current evidence](m4-results.md)

### Instrument rack in M4

The [instrument workspace](instruments.md) acquires a frozen project reply or a dedicated fixture. `DrivenNetwork` factors the passive conductance matrix once per load state. Each sample combines capacitor history and a unit-voltage solution. This gives an affine current response at the driven port, allowing a source-resistance drop and a current clamp without a new matrix factorization per sample. `Acquisition` derives statistics, crossings, spectral bins and display envelopes from the same uniform samples. `Studies` owns project-relative evidence files and the operation contract for both automation clients. The original drawing and assembly solvers remain available with F5 and F6 outside the rack.

### Editable assembly in M3

`BoardMap` supplies the socket geometry and conductor IDs for one board. The UI projects these positions through the Godot camera. `Placement` validates the ordered socket pair, package limits, occupancy and physical locks. `Continuity` joins strips through jumpers, then matches terminal IDs to the independent schematic network. `Planner` returns ordinary edits for preview or commit. Both solvers consume a frozen snapshot of the chosen network. See [assembly contracts](assembly.md#automation).

~~~text
src/
  Core/                Domain, units, constraints and connectivity
  Projects/            Session, command history, pipes, storage and migration
  Catalogue/           Local manifests, import review and disposable SQLite indexes
  Instruments/         Headless measurement, trace files and readback
  Simulation/          Later scheduling and mixed-model coordination
  GodotClient/         Scenes, drawing, instruments and input
  Cli/                 Headless operations
  Mcp/                 AI adapter
workers/
  Ngspice/             RC analysis, generated decks and native worker
  Firmware/            Later toolchain and emulator hosts
assets/                Reviewed artwork and generated asset recipes
fixtures/              Reference circuits and reproducible tests
tests/                 Domain, integration and interaction suites
docs/                  Specifications, decisions and evidence
~~~

Start with ordinary libraries and a single local session. Add process boundaries for fault isolation or explicit interoperability needs. Avoid introducing a remote backend, permanent daemon, network login or multiple languages as startup dependencies.
