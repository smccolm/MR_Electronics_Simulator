# Development roadmap

[Project overview](README.md) · [Acceptance suite](docs/verification.md) · [Reference circuits](docs/labs.md)

## Breadboard selection

- [x] Offer Compact and [Jameco ValuePro](docs/assembly.md#jameco-valuepro) from Home, File, CLI and MCP. Persist the board in the project and in transferred modules. Leave existing projects on the compact board.
- [x] Verify all 3,220 sockets, four independent binding posts, continuous rails, removable links, camera picking, generated schematics, automatic placement, replay and project copies. See `BreadboardTests` and the headless Home trial.

## Project navigation

- [x] **28 December 2026 · [Home and File](docs/home.md).** Home is the default, with rendered recent boards, a project picker, examples, guided exercises and opt-in resume. File manages projects. Tools contains board generation, synchronization and the module library. Close Project releases the editor and automation lease without exiting.
- [x] Cover first launch, project isolation, duplicate names, closing by menu and shortcut, recents, settings, reopening and the packaged counter copy in the offline desktop test.
- [ ] Observe first-time users creating a project, locating a saved board, copying an example and closing it. Check names shared by projects in different folders, keyboard navigation and large project histories.

**Baseline · 27 December 2026.** Godot is decided. The [M7 library](docs/library.md), [M6 PCB studio](docs/pcb.md), [M5 logic lab](docs/logic.md), M4 instruments, 3D bench and schematic editor are available in [getting started](docs/getting-started.md). Milestones describe observable outcomes and dependencies. A later phase can have an early experiment, but an experiment alone does not complete that phase. Checked items refer to the scope in [M0 results](docs/m0-results.md), [M1 results](docs/m1-results.md), [M2 results](docs/m2-results.md), [M3 results](docs/m3-results.md) and [M4 results](docs/m4-results.md), with digital checks in [M5 results](docs/m5-results.md), PCB checks in [M6 results](docs/m6-results.md) and import and scale checks in [M7 results](docs/m7-results.md). Production GPU performance and desktop interaction budgets still need measurement on physical hardware.

**Scope update · 27 December 2026.** [Independent A/B/C inputs](docs/build.md#independent-scope-channels) share a reference on the breadboard, linked boards and schematic. Single sweeps, Live, ngspice, capture replay and automation use the available channels. F7 experiments retain their two-input setup.

## Delivery map

| ID | Outcome a learner can demonstrate | Depends on |
| --- | --- | --- |
| [M0](#m0) | Inspect a representative bench and reproduce a headless calculation | Empty repository |
| [M1](#m1) | Create, save and check a circuit from commands or MCP | M0 |
| [M2](#m2) | Hand-draw a circuit and measure a waveform | M1 |
| [M3](#m3) | Assemble the same design in 3D, introduce a fault and repair it | M2 |
| [M4](#m4) | Run a repeatable instrument-based investigation | M3 |
| [M5](#m5) | Build sequential and combinational logic from reusable blocks | M1, M2, M4 |
| [M6](#m6) | Trace a signal through a layered board and compare packages | M3, M5 |
| [M7](#m7) | Search, import, adapt and validate a large circuit collection | M1, M4, M5, M6 for board round trips |
| [M8](#m8) | Write and debug firmware against simulated hardware | M4, M5, M7 for distribution |
| [M9](#m9) | Build a computer, run a program and explain its execution | M5, M7, M8 |
| [C1–C3](docs/roadmap-compiler.md) | Compile Byte, trace source to the circuit and compare emission strategies | M9 |
| [S1–S3](docs/roadmap-system.md) | Boot a single-task OS, launch linked applications and trace services | M9, C1–C3 |
| [B1–B9](#build) | Build freely, compare physical and schematic designs, then reuse assemblies across projects | M1–M4, M7 |
| [P0–P3](#human-factors) | Measure the intended circuit, work by keyboard, protect edits and recover context | B9, M1–M9, C1–C3, S1–S3 |

The [human factors overhaul](#human-factors) is the current development priority. The original Lab A preview remains available with `--legacy`. M1 introduced project history, subcircuits and assistant control. M2 added schematic editing and the first scope. M3 links the drawing to an editable assembly. Library scale, advanced instruments and processor support build on these foundations.

**First playable workshop** is M0–M3. **Electronics workbench** is M4–M7. **Programmable machines** is M8–M9. The names describe delivery boundaries. Users never unlock equipment by completing lessons.

<a id="human-factors"></a>
## Human factors overhaul · After B9

[Assessment, decisions and validation plan](docs/human-factors.md) · [37 findings with individual retests](docs/human-factors-register.md)

Use the B9 walkthrough from 27 December 2026 as the baseline. Preserve the physical workspace, hover comparison and offline manual workflows. Keep the CLI and MCP aligned with the same project semantics. Treat the priority numbers as work order. Verify automation and observed human outcomes separately.

| Phase | Scope | Exit demonstration |
| --- | --- | --- |
| P0 · Implemented | M01 linked voltage, M02 explicit examples, A01 native control access | Measure the linked 3 V input from Main, A and B. Start blank without an example trace. Build and read a divider by keyboard and socket address. Verify Windows control names and activation. Screen reader participant validation remains open. |
| [P1 · Implementation, 23 findings](docs/human-factors.md#p1) | Protect drafts, save and recover projects, preserve navigation, clarify measurements and revision targets, fix library editing, logic, PCB, keyboard and window layout | Complete the copy, repair, group reuse and interrupted-edit trials. Show which project, trace and binary is active. Retest both window sizes. Participant, touchpad and Windows scaling validation remain separate. |
| [P2 · Implementation, 11 findings](docs/human-factors.md#p2) | Simplify first use, parts, wires, terminology, color and scale cues, power and timing | Place each part type, interpret both scope modes, identify a hidden layer and recover a machine workspace using the app alone. Next, run the moderated study and report assisted and independent outcomes, including keyboard, touchpad and display scaling checks. |
| [P3 · Implementation, 13 findings](docs/human-factors-p3.md) | Protect saved logic, mark previous measurements, extend keyboard access, preserve names and placement, explain sources, wiring, project identity, modules, comparisons, sockets and firmware | Browse an XOR example without changing the counter. Disconnect Ref and recognize the previous graph. Connect boards by keyboard. Navigate and resume a named module. Recover first-lead placement, explain the J1 move and measure regulated DC. |

The [post-P2 reassessment](docs/human-factors-p3.md) records the baseline, priorities and individual acceptance tests. The next milestone is moderated validation of independent completion and recovery, including Narrator, touchpad, scaling and the remaining pointer interactions. Keep participant results separate from automated coverage.

**Placement follow-up delivered** · [Flexible packages, LEDs and measurement](docs/build.md#choosing-both-sockets). Two-click placement covers diagonal resistors, capacitors, diodes and LEDs. Rigid chips and switches keep their pin patterns. Shared meshes, bound versions, physical clearances, an expanded offline catalogue and undriven IC outputs are covered by StockTests and the bench trial. Next, validate more package families against manufacturer drawings, check orderability separately and add independent missing-channel display for floating probes.

<a id="build"></a>
## Build series · From exercise to open workshop

[Workspace design and decisions](docs/build.md) · [Editor and layer model](docs/workspaces.md) · [Testing](docs/verification.md)

The earlier milestones remain available. These follow-ups prioritize the breadboard. All stages include offline manual controls, automation for project operations, undo and recovery, migration of older files, documentation and representative tests. B1–B9 are implemented.

### B1 · Make room for the build

- Replace the permanent header rows and parts tray with a thin menu bar, Breadboard and Schematic switches, context-sensitive actions and a collapsible, resizable right panel.
- Reuse current Power, Components, Jumpers and Oscilloscope capabilities. Make Lab A optional and keep advanced workspaces, project commands, Plan and Propose repair reachable.
- **Exit demo** Open a populated project at 1080p and a smaller window. Collapse, resize and restore the panel. Place a lead, hover a plan, drag a scope cursor, edit a value, save a copy and reopen it. Verify accurate picking at multiple tilts and zooms. Review layout, focus and readability on the target machine.

### B2 · Free play and wire colors

[Manual divider test](docs/build.md#build-a-voltage-divider-entirely-on-the-board) · [CLI and MCP operations](docs/projects.md#board-first-edits). The desktop trial and integration suite drive this workflow. B2 uses the existing single-source RC solver and ideal parts. See B3–B4 for additional models.

- Create a blank named project, reopen a recent one or continue any board. Add unlimited instances of supported primitives directly to sockets. Preserve incomplete work, undo, redo and autosave without requiring a target drawing.
- Add a named wire palette and custom color, sticky W placement, live preview, individual and batch recoloring. Preserve existing orange wires and geometry. Separate appearance changes from electrical result validity.
- **Exit demo** Build a divider board-first, add jumpers of three colors, recolor and reroute, then Save As. Reload both builds, compare voltages and prove that a color edit alone leaves the measurement valid. Replay with the API.

### B3 · Real part catalogue

**28 December 2026 · [Seven-segment displays and drivers](docs/displays.md)** · Twelve Kingbright displays, nine TI decoder and counter ICs, per-segment light and a verified 555 clock example. The first release covers parallel drive and independently wired dual digits. Future work includes multiplexed serial chips, calibrated low-current curves and optical persistence.

**28 December 2026 · [Self-running 555 and 556 circuits](docs/timers.md)** · Added a DC-powered example, timer latch, discharge switch, controls, 23 clocked or buffered logic packages and additional analogue parts. [All 309 requested numbers](docs/catalogue-audit.md) are searchable. Keep model coverage distinct from listing counts. Next, verify remaining pin maps and sources, model additional oscillator and mixed-signal families and add protocol, memory and processor tests before promoting layouts to simulated parts.

**27 December 2026 · [Transient LED lighting](docs/build.md#blink-an-led-on-the-breadboard)** · Individual LED currents, lens glow, local lights and shadows now follow the breadboard scope clock. Hold and single sweeps stop them together. Work lighting stays fixed. The desktop, CLI and MCP expose the same acquisition point, even when the trigger shows an earlier sweep.

**27 December 2026 · [Logic, discrete semiconductors and LED light](docs/build.md#logic-and-transistor-experiments)** · 225 combinational logic chips, 63 bipolar transistors, 59 MOSFETs, 16 regulators and three driver arrays. Includes pin-order-aware symbols, formed TO-92 leads, tabbed TO-220 bodies, physical and schematic electrical checks and a brighter lens with coloured light on the board. Follow-up work includes dynamic digital inputs, sequential ICs, device-specific SPICE parameter extraction, gate charge and thermal limits.

**27 December 2026 · [Catalogue expansion and optical rendering](docs/build.md#catalogue-sources-and-model-checks)** · 19,388 manufacturer order codes across ten groups. Includes formed ceramic leads, rectification, Zener regulation, dual and quad amplifiers, isolated phototransistors, interactive slotted sensors, latching SCRs and local LED lighting. Review the linked assumptions before using simulation values. Future work includes measured curves, amplifier dynamics, switching losses and more families beyond the current package tables.

[Five reference parts and model boundaries](docs/build.md#five-reference-parts) · [Automation](docs/projects.md#catalogue-edits). The project trial checks placement, blocked orientation, inspection, actuation and offline replay. StockTests covers mechanical fit, RC response, diode direction, all four NAND gates and switch connectivity. These are educational models with a single step supply. B6 preserves package identity and the switch position on generated drawings.

- Define versioned manufacturer, package, geometry, pin map, markings, limits, model fidelity, license and datasheet records. Validate against mechanical drawings and reference circuits. Browse alphabetically by type and part, search, rotate and inspect before placement.
- **Exit demo** Pick a verified through-hole part in each initial group. Demonstrate correct polarity, body fit, pin mapping and simulated behavior. Explain a blocked placement. Reopen offline with pinned catalogue versions.

### B4 · Power supplies

[Virtual Extech load test](docs/build.md#try-the-load-test) · [CLI and MCP](docs/projects.md#power-supply-edits). B4 provides separate DC outputs, explicit returns, CV and CC readback, protection, range interlocks and one optional step stimulus on the breadboard. PowerTests and the desktop project trial cover the exit demo. The model uses ideal leads and settled voltage protection. Remote sensing and master/slave hardware are outside this implementation.

- Extend source and network handling to multiple independent supplies, explicit returns and current limits. Model the Extech 382260 ranges, output enable, upper voltage limit and CV/CC indications. Separate stimulus generation from DC power.
- **Exit demo** Compare a loaded supply against a calculated operating point, enter current limit, demonstrate a range change and protection trip, then diagnose conflicting sources. Repeat from saved settings.

### B5 · Live instrumentation

[Live scope exercise](docs/build.md#live-scope) · [Automation](docs/projects.md#live-scope). The dock, pinned panel and native window share a simulation clock and cursors. LiveScopeTests checks both half-cycles against the analytical solution and ngspice. The project trial moves a probe during acquisition and exercises Hold, Resume, Single, comparison and recall. Captures include the revision and sample clock. Existing projects keep their schema.

- Add persistent transient state, bounded stepping, adjustable timebase and acquisition controls. Support pinned and detachable scope views, probes, triggers, cursors, single runs, hold, capture and comparison. Keep deterministic replay.
- **Exit demo** Watch repeated capacitor charging and discharging while placing a probe. Hold, resume and compare with the analytical curve and an independent solve. Verify results survive save and reload with their source revision.

### B6 · Generate a drawing from a board

[Generate a schematic](docs/build.md#generate-a-schematic) · [Automation](docs/projects.md#generate-a-drawing). BoardDrawingTests compares the RC waveform and pin groups, checks independent islands, current limiting and locks, and replays the edit. The project trial creates a drawing, runs the measurement, moves J1 from P to Q, cancels replacement, then checks undo and redo. Generator v2 routes shared wires, prioritizes short runs with few crossings and uses a functional 555 symbol for astable circuits. TimerTests checks pin roles and zero crossings on the blinker. The CD4026 example checks that wire paths reach every pin independently of label matching. Version 1 remains available for replay. B7 covers reverse placement and synchronization.

- Extract physical connectivity including continuous power rails, jumper paths, unconnected pins and probe nets. Generate labeled, routed symbols with explicit junctions. Preview a new drawing or a diff against existing intent.
- **Exit demo** Generate a readable drawing of a hand-built RC circuit. Check graph equivalence, voltages, waveform and probe mapping. Move one jumper to an unconnected rail and show the discrepancy without altering the original drawing.

### B7 · Plan the reverse build and synchronize

[Round-trip exercise](docs/build.md#try-a-round-trip) · [Automation](docs/projects.md#synchronization). SynchronizationTests checks graph partitions, measurement parity, five catalogue packages, regulated supplies, locked obstacles, independent rails, equivalent substitutions, conflicts and replay. The project trial adjusts and locks a proposed lead, applies and undoes the remainder, rejects a stale review and preserves a schematic layout while updating R2. Complex rewiring goes through a separate replacement preview. The bounded search can require manual guidance.

- Expand the existing planner to catalogue packages, constrained placement, obstacles, locks and incremental routing. Review a bidirectional change list, distinguish conflicts from equivalent substitutions and provide actionable failures.
- **Exit demo** Edit a schematic, hand-adjust the proposed board, lock a part and accept the remaining work. Round-trip, compare pin partitions and measurements, and undo the batch. Reject an obsolete preview after a concurrent edit.

### B8 · Reusable assemblies and multiple boards

- Add linked boards, cables, named ports and reusable subassemblies. Expand the validated library. Preserve nested identities across schematic, physical, layered PCB and programmable views.
- **Exit demo** Reuse a saved module twice across boards, probe across a connector, isolate a wiring fault and reopen the complete project offline. Verify independent instances, provenance, reproducibility and interaction performance.

[Linked boards](docs/build.md#linked-boards) · [Automation](docs/projects.md#linked-boards). The offline library includes a divider, low-pass filter and step supply. The project trial places Stage@1 twice, opens and reconnects K3, changes the output probe and reads the far board. LinkedBoardTests also verifies qualified names, immutable module revisions, grouped cables, distinct PCB and program states, alternate paths and replay. Layout, logic and software remain board-specific editors. The cable solver joins physical ports.

### B9 · Cross-project module library

- **Standalone first.** Open **Tools → Module library** or press **Ctrl+M**. Search neighboring saved projects by title, part number, value or port. Review the board, component list and connections. Import only or import and place in a single undoable step. Neither account access nor an AI service is required.
- Preserve version, origin, per-board state and cables. Prevent silent changes when a source is edited or moved. Keep imported assemblies usable offline after the original disappears.
- Expose the same search, preview, import and placement through the [project API and optional MCP tool](docs/projects.md#module-library). Manual and automated actions share validation and revision checks.
- **Exit demo** Save two linked dividers in one project, find the assembly in a blank second project and name the copy. Undo, redo, attach probes and check 2 V and 1 V. Move the second file to an empty folder and repeat the measurement. Import a single stage without placing it.

[Manual workflow](docs/build.md#module-library) · ModuleLibraryTests covers pinned replay, duplicate IDs, stale sources, unreadable neighbors, independent overrides and invalid transfers. The Godot project trial exercises the manual controls. The integration test compares CLI and MCP and reopens the detached copy.

## Rules for finishing work

Each feature needs a manual interaction where relevant, a machine-readable operation, useful diagnostics, an undo or recovery strategy, a saved-state contract and a repeatable example. Test the [headless and interactive paths](docs/automation.md) against the same project revision. Record the tested platform, engine version, solver, fixture, limitations and results. Update docs when the contract changes.

A milestone closes when its exit demonstration works from a clean checkout with documented prerequisites. The person running the demo should never need undocumented editor settings, a developer's private files or an AI subscription. Record regressions and any deferred scope explicitly.

<a id="m0"></a>
## M0 · Validate the foundations

**Question.** Can the selected engine keep precise drawing, 3D interaction and a separate simulator responsive at the same time?

- [x] **0.1** Pin a stable Godot .NET build and compatible SDK. Establish a Windows desktop build, headless test command and CI smoke run. Document reproducible setup and dependency notices.
- [x] **0.2** Create the Godot client and an engine-independent .NET library. Enforce the dependency direction in the build. Run a tiny circuit query without loading Godot.
- [x] **0.3** Compare cached vector drawing against per-object rendering on identical pan, zoom and selection traces. Compare repeated 3D holes and pins with spatially grouped instances. Log exact picking errors as well as frame times.
- [x] **0.4** Demonstrate a coherent transition from overhead view to orbit, flip and separated layers. Check that the selected pad stays selected and board coordinates survive the round trip.
- [x] **0.5** Run the [RC reference](docs/labs.md#rc-bench) through an isolated ngspice process. Capture model version, generated netlist, sample data and diagnostics. Force a timeout and verify the client recovers.
- [x] **0.6** Publish the results and choose rendering batches, worker transport and initial test hardware profiles. Retain sources and dates for decisions.

**Exit** — An interactive scene stays usable during the RC calculation. A headless command reproduces the expected values. A failed worker leaves the design unchanged. Attach [performance evidence](docs/verification.md#performance) before setting hard budgets.

**Scope boundary** — Use a fixture and simple geometry. Avoid investing in a room full of finished assets before validating picking and solver isolation.

<a id="m1"></a>
## M1 · Own the circuit and its history

[Try the workflow](docs/projects.md) · [Review the acceptance run and limits](docs/m1-results.md)

- [x] **1.1** Define stable IDs for projects, revisions, blueprints, instances, pins, nets, physical contacts and instruments. Choose integer distance units, explicit electrical units and package transforms.
- [x] **1.2** Implement a small component set with terminals, models and editable values. Build the intended connectivity graph separately from physical contacts. Represent unresolved parts explicitly.
- [x] **1.3** Establish a single session owner, typed commands and queries, expected revisions, batch previews, locks, idempotent retries and grouped undo/redo.
- [x] **1.4** Implement portable project saving, atomic replacement, last-good recovery, a schema version and the first migration test. Index titles, tags and provenance in a disposable SQLite catalogue.
- [x] **1.5** Extract a selected subcircuit into a blueprint with named ports. Place it twice, distinguish instance state, pin its dependency version and reject a recursive dependency.
- [x] **1.6** Expose create, inspect, edit, compare, save and replay through a CLI and a local MCP adapter. Wire one Godot inspector to the same commands.

**Exit** — Create the RC fixture headlessly, save and reopen it in Godot, edit one value and undo it through MCP. Rebuilding the index preserves the design. A stale change cannot overwrite a newer user edit. Verify [CORE, API, SAVE and LIB](docs/verification.md#acceptance).

<a id="m2"></a>
## M2 · Draw and measure

[Draw the RC exercise](docs/drawing.md) · [Review the measurements and limits](docs/m2-results.md)

- [x] **2.1** Build an infinite-feeling, grid-snapping schematic canvas with mouse and keyboard navigation, placement, rotate, mirror, value editing and selection.
- [x] **2.2** Add wires, intentional junctions, unconnected crossings, labels, buses, visible dangling ends, cut/copy/paste and box selection. Keep layout edits separate from net changes.
- [x] **2.3** Compile supported parts into a reproducible SPICE netlist. Implement operating point and transient runs, cancellation and solver error mapping back to symbols.
- [x] **2.4** Add a grounded step source, virtual voltage meter and two-channel scope with reference, scaling, start trigger, cursors and saved captures. Preserve raw samples separately from display data.
- [x] **2.5** Add the first guided exercise. Predict, draw, run, inspect, change a component and explain the difference. Let the assistant point to a terminal, propose a change and rerun the same test.

**Exit** — Draw the RC example without editing a file. Verify input, output, time constant and steady state within the [lab tolerances](docs/labs.md#rc-bench). Replay the same analysis headlessly. A missing ground or model provides an actionable diagnostic.

<a id="m3"></a>
## M3 · Build it on the bench

[Workshop guide](docs/assembly.md) · [Exit demonstration and limits](docs/m3-results.md)

- [x] **3.1** Model one breadboard with explicit conductive strips, separated banks, four continuous power rails and socket occupancy. Add a small set of dimensioned, pickable components, leads, jumpers and probe clips.
- [x] **3.2** Support drag, rotate, snap, inspect, remove, reroute, lock and undo. Restore camera and bench state on reopen. Give tactile feedback for a valid connection and a distinct indication for a near miss.
- [x] **3.3** Implement manual placement first, followed by guided ghosts, collaborative proposals and a bounded automatic placement solver for supported parts. Preserve locked positions. Report unmet constraints. Defer general optimisation to more complex fixtures.
- [x] **3.4** Derive actual connectivity from occupied contacts. Simulate the build independently. Match schematic pins to contacts and report opens, shorts, swapped pins and missing power. Keep differences until the user edits or accepts a repair.
- [x] **3.5** Demonstrate a user moving a component during an assistant proposal, then replan around the new lock. Save both the intended circuit and faulty build as an exercise.
- [x] **3.6** Package a first desktop build with the RC lesson, basic undo and recovery, and local documentation. Test fresh launch and offline use.

**Exit** — Complete [the misplaced-jumper demonstration](docs/labs.md#rc-bench) using only visible tools, then repeat via the command interface. The two runs agree on the mismatch, probe readings and repair. The circuit remains editable after reload. This is the first end-to-end release candidate.

<a id="m4"></a>
## M4 · Make instruments useful for diagnosis

[Instrument guide and limits](docs/instruments.md) · [Measured results](docs/m4-results.md)

The first electronic load is resistive with a timed step. The tester and DC curve tracer use isolated sockets. LED and common-emitter transistor exercises use dedicated piecewise models. General nonlinear parts in the drawing and a continuous hardware stream remain outside this increment.

- [x] **4.1** Expand the scope with timebase, independent channel settings, trigger source, slope, level and pre-trigger capture, single-shot, hold, capture comparison and export.
- [x] **4.2** Add configurable DC supplies, current limiting, multimeter modes, function generator and frequency counter. Document ideal versus loading models and instrument connection rules.
- [x] **4.3** Add an initial spectrum view with explicit sample rate, window, units and aliasing warnings. Add electronic load, component tester and curve tracer in separately validated increments.
- [x] **4.4** Support parameter sweeps, tolerances, named fault injection, seeded experiments, saved hypotheses and before/after evidence. Keep every run linked to a specific project revision.
- [x] **4.5** Introduce an LED current-limiting exercise, an RC filter and a transistor stage with controlled clipping. Provide optional hints of increasing specificity and fully automated diagnosis.

**Exit** — Measure a known signal, compare it with an independent calculation and diagnose a fault from raw evidence. Test trigger stability and preserved narrow pulses at different zoom levels. Publish the supported modes and limitations for each instrument.

<a id="m5"></a>
## M5 · Build logic and memory

- [x] **5.1** Implement a deterministic event queue with logic 0, 1, X and Z, resolved drivers, propagation delay, initial conditions, stable ordering and oscillation limits.
- [x] **5.2** Generate truth tables for bounded combinational inputs and state-transition tables for sequential devices. Support editable inputs, test vectors, internal probes and Boolean expressions.
- [x] **5.3** Add a logic analyser with grouped buses, clocks, sample markers and shared cursors with the scope. Distinguish ideal logic, timed logic and analog thresholds.
- [x] **5.4** Build the [four-NAND XOR](docs/labs.md#xor-and-four-layer-board), a half adder, full adder, latch, flip-flop, counter and register. Compare nested blueprints with flattened reference results.
- [x] **5.5** Evaluate XSPICE for small mixed-signal cases. Establish explicit thresholds, delay and scheduling rules. Keep unsupported combinations unavailable until results agree with reference fixtures.

**Exit** — Exhaust the XOR and adder input combinations. Demonstrate memory across clock steps, contention and an unconnected input. Repeated runs yield the same logical event history regardless of rendering cadence.

<a id="m6"></a>
## M6 · Connect the schematic to real board geometry

[Try the Lab B board](docs/pcb.md) · [Verification scope and KiCad reports](docs/m6-results.md). This milestone uses a routed XOR teaching board. Blind and buried spans are rejected. KiCad import compares a documented subset without replacing the project.

- [x] **6.1** Map symbols and multi-unit ICs to package pins, footprints, pads, 3D assets and datasheets. Show PDIP, SOIC and TSSOP alternatives for one IC without silently changing a placed board.
- [x] **6.2** Implement top and bottom copper, placement, tracks, holes and net checking before extending to the four-layer fixture. Separate physical stack order from visual grouping.
- [x] **6.3** Add visibility, locks, isolation, opacity, saved views, flips, rotation, depth scrolling, explosion and cross-sections. Preserve selected nets and probe bindings across views.
- [x] **6.4** Model through vias, plane isolation and explicit layer contacts. Add blind and buried spans only with rule checks. Check pad clearances, missing connections, via spans and obvious geometry conflicts.
- [x] **6.5** Prototype KiCad interchange for a documented subset. Run external electrical/design checks on exported examples. Compare pin/net membership and layers after round-trip. Report unsupported constructs and lossy conversions.
- [x] **6.6** Compare legal placement and route alternatives for area, length, via count and accessibility. Make constraints and trade-offs visible before accepting a proposal.

**Exit** — Trace U1 pin 11 to TP1 through the [four-layer board](docs/labs.md#xor-and-four-layer-board). A flip changes the view only. A deliberate plane short is detectable. An incompatible footprint change invalidates placement. Report external validation scope explicitly.

<a id="m7"></a>
## M7 · Grow the library without losing trust

Delivered for the [F10 library](docs/library.md), CLI and MCP. [Coverage and evidence](docs/m7-results.md) distinguish editable passive blocks, inspection-only boards and the experimental Circuit JSON inventory. The catalogue scale test measures synthetic manifest indexing and queries on a hosted runner.

- [x] **7.1** Add machine-generated thumbnails, dependency browsing, reference designators, variant comparison, package aliases and search by function, component, tags, truth table and supported electrical ranges.
- [x] **7.2** Establish import review for original, third-party and adapted designs. Capture exact sources, authorship, licences, permitted reuse, model hashes and missing data. Keep unresolved material local.
- [x] **7.3** Import supported SPICE and KiCad examples, retain originals where permitted, map models and report conversion gaps. Evaluate tscircuit as a further interchange adapter.
- [x] **7.4** Add deduplication candidates, explicit forks, pinned upgrades and rollback. Compare behavior before and after upgrades. Support independently reusable bench layouts and experiments.
- [x] **7.5** Generate a large synthetic catalogue for cold and warm search, lazy preview generation, corruption recovery and rebuild tests. Publish coverage by import format.

**Exit** — Search a clean index, place two versions of a component, adapt one, reopen an older design unchanged and regenerate the entire catalogue. A missing dependency, uncertain licence or unsupported model is visible before sharing.

<a id="m8"></a>
## M8 · Program and debug virtual hardware

[Open the firmware lab](docs/firmware.md) · [Capability matrix and verification](docs/m8-results.md)

The first target is a HiFive1 Rev B teaching model with a defined RV32 assembly subset and ideal instruction timing. The offline worker compiles project source. Renode and Verilator check fixed examples on hosted runners. Wokwi remains an external option for a future board.

- [x] **8.1** Add project source files, Godot code editing, build profiles, compiler diagnostics and reproducible toolchain records. Run untrusted builds in a restricted worker with explicit resource limits.
- [x] **8.2** Choose one documented MCU target after checking emulator coverage. Evaluate Renode first. Define reset, memory, GPIO, serial, timers, interrupts and timing fidelity for that board.
- [x] **8.3** Connect firmware pins to simulated signals. Add register and memory inspection, source and instruction breakpoints, stepping, serial output, disassembly and synchronized waveform cursors.
- [x] **8.4** Test a blinking output, button input, timer interrupt and serial loopback. Evaluate an optional Wokwi adapter for unsupported devices and a Verilator worker for compatible HDL examples.
- [x] **8.5** Publish a capability matrix for instructions, peripherals, timing, unsupported devices and external service requirements.

**Exit** — Build a program, step an output change and trace the instruction to a pin and captured edge. Reproduce the trace without the GUI. A build failure preserves the previous known-good binary and shows which binary is running.

<a id="m9"></a>
## M9 · Design a programmable computer

[Open Lab C](docs/computer.md) · [Machine specification](docs/bench8-isa.md) · [Test results and gaps](docs/m9-results.md)

Bench-8 is a configurable eight-bit teaching computer with reusable adder cells, a clocked datapath, independent interpreter, assembler, virtual I/O and three project blueprint slots. It can use a learner's own full adder. Fetch, control, memory and the instruction set are fixed by this architecture.

- [x] **9.1** Specify a teaching CPU with an instruction encoding, register file, ALU, buses, clock, reset, memory map and observable I/O. Start with the [minimal output program](docs/labs.md#programmable-machine).
- [x] **9.2** Assemble the processor from reusable logic. Develop a small assembler, disassembler and independent instruction-level reference interpreter. Define how undefined operations are reported.
- [x] **9.3** Compare the gate or register-transfer model with the interpreter at instruction boundaries. Support clock, cycle and instruction stepping with an explicit state map.
- [x] **9.4** Add ROM, RAM, virtual keyboard and display. Deliver a monitor and a small interactive program. Save firmware and hardware revisions together.
- [x] **9.5** Investigate compiler targets, a simple operating system and an original game running on the designed machine. Split each into its own scoped roadmap after validating the CPU.

**Exit** — A learner can explain a visible output change by following the executing program into a register, control signal and logic gate. A fast model agrees with the detailed reference over a published instruction and program suite. Document gaps in equivalence.

<a id="after-m9"></a>
## After M9 · Separate investigations

The [Byte compiler](docs/compiler.md) now runs inside the M9 workshop. [Measurements and limits](docs/compiler-results.md) cover all three compiler milestones. [Bench OS](docs/system.md) now supplies the shared services, launcher, hardware stack and recovery path for linked programs. The expanded game remains a separate follow-up.

| Track | Milestone | Acceptance evidence |
| --- | --- | --- |
| [Byte compiler](docs/roadmap-compiler.md) | C1–C3 complete | [F1 source trace, evaluator across both adders, loops, saved projects and profile comparison](docs/compiler-results.md) |
| [System software](docs/roadmap-system.md) | S1–S3 complete | [Leaf services, measured stacks, input scheduling, program dispatch, service trace and recovery](docs/system-results.md) |
| [Landing](docs/roadmap-game.md) | Build a keyboard-driven route puzzle inside the machine | A saved input transcript solves the same level with matching screen and LED transitions |

## Risks and sequencing choices

| Risk | Early evidence | Fallback |
| --- | --- | --- |
| Large scenes obscure input latency | M0 selection and frame traces | Tile the canvas, batch repeated geometry, load visible detail only |
| Electrical and visual models drift | M1 ID round trips and M3 miswire test | Block ambiguous edits, expose a mapping repair flow |
| Multiple solvers disagree about time | M5 threshold and event fixtures | Keep a single solver per experiment until verified |
| Placement search scales badly | M3 locked and unsatisfiable builds | Return a partial proposal and unresolved constraints |
| Imported designs look more reliable than they are | M6/M7 round trips and provenance audit | Offer read-only inspection with explicit coverage |
| Content work overwhelms core engineering | M0–M3 representative parts | Use procedural families and curate a small reference set first |
| Detailed CPU models are too slow | M5/M9 equivalence and throughput tests | Use a validated faster model and replay a short interval in detail |

## Beyond the numbered milestones

Explore workshop furniture, multiple rooms, richly detailed enclosures, advanced board analysis, deeper IC views with documented data and physical instruments through SCPI, USB or network adapters. Treat real equipment as a separate, explicitly enabled operating mode with its own safety and authorization design. Do not imply hardware safety or fabrication readiness from simulated results.

Revisit the roadmap after each exit demonstration. Link the release, test evidence, open defects and revised decisions from the relevant milestone. Preserve completed decisions when superseding them so a contributor can recover the reasoning.
