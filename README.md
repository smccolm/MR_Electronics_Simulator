# MR Electronics Simulator

**A virtual electronics workshop for learning by building.** Draw a circuit, assemble it on a breadboard, probe it, find a fault and save the working design as a reusable blueprint. Put logic blocks together into an eight-bit computer and trace its software all the way to a light.

## Home

In **New Project**, [choose Compact or Jameco ValuePro](docs/home.md#choose-a-breadboard). To resume work choose **Open Project**, pick a board thumbnail under **Recent Projects**, or copy an example. **Guided Exercises** includes Lab A and two 555 experiments. **File → Close Project** (Ctrl+W) releases the project and returns to Home. To resume a project automatically, choose **Settings → Reopen last project on startup**. [Home and project controls](docs/home.md)

## Workbench

[What changed in P3](docs/human-factors-p3.md) · F9 → F8 previews XOR without replacing your saved test. Check **Previous result** before reading an old graph. Open **Details** on a wiring difference for the full contact list and verified single-wire options.

**Keyboard access** · Tab moves focus and Enter activates the selected control. Use Ctrl+L to inspect sockets, enter lead addresses or read the schematic nets and measurements. See the [human factors overhaul](docs/human-factors.md) and [development roadmap](ROADMAP.md#human-factors).

Switch between **Breadboard** and **Schematic** with Ctrl+Tab. Drag the right panel's left edge to resize it, or choose **Panel** to give the whole window to the board. **File** contains New Project, Open Project, Open Recent, Close Project, Save, Save As, Project Properties and Exit. **Tools** opens the instrument rack, logic, PCB, library, firmware and computer. **Learn** keeps Lab A available when you want it.

Press **F1** on the workbench for placement and camera controls. **Find** brings parts, saved boards and schematic blueprints together. See the [P2 guide](docs/human-factors.md#p2) for jumpers, power, trace comparison and time cursors.

See [recovery, editor drafts and keyboard controls](docs/human-factors.md#p1) for the P1 changes.

Try the [555 and CD4026 counter](docs/555-CD4026-counter.mrlab) or [wire a seven-segment display](docs/displays.md). Each digit and decimal point responds to the current through its own pins.

The [Build guide](docs/build.md) explains Power, Components, Jumpers and Oscilloscope. Start a blank project with **Ctrl+N**, place parts directly and choose jumper colors. Open **Components → Catalogue** for [19,879 simulated parts, 117 pin layouts and 49 references](docs/timers.md). Open the [555 DC blinker](docs/555-DC-blinker.mrlab) and choose **Oscilloscope → Live** for a self-running example. Search **1 µF blue** for [radial electrolytics](docs/build.md#finding-the-blue-capacitor). Try **2N3904BU**, **FQP30N06L**, **SN74HC138N**, **LM358P**, **TCST2103**, **2N5064G**, **1N4007**, **100 nF** or **WP7113GC**. Open **Power → + Extech 382260** for [regulated supplies and a load test](docs/build.md#try-the-load-test). Choose **Oscilloscope → Live** to [watch a capacitor charge and discharge](docs/build.md#live-scope) or [blink an LED in sync with the trace](docs/build.md#blink-an-led-on-the-breadboard). Choose **Generate schematic** to [trace your wiring and create an editable diagram](docs/build.md#generate-a-schematic). Use **Generate board** or **Synchronize** to [place packages, lock a hand adjustment and review changes in either direction](docs/build.md#synchronize-the-board-and-drawing). Use **Boards** to [reuse modules and probe across a cable](docs/build.md#linked-boards). Press **Ctrl+M** to [search saved projects and place independent copies](docs/build.md#module-library) offline. All library controls work without an AI service.

## Boot Bench OS

Press **F12 → OS** from the bench or schematic. Choose **Echo** and press **Z**. The guest stores the letter in RAM, prints it, sends it to the lamps and returns to the prompt. Click a **Services** event to see how two nested calls get back to the right instruction. **Recover** restores the program and clock edge you started with.

[Operating system lab](docs/system.md) · [Service calls and memory](docs/system-abi.md) · [CLI and MCP](docs/system.md#automation) · [Verification](docs/system-results.md) · [Windows build](docs/getting-started.md)

![Bench OS program launcher, guest display, return stack and service history](docs/figures/system.jpg)

The resident system runs one application at a time. Use Monitor to read and write RAM, run a linked Byte program or play Landing through the same services. All four programs and two stack fault exercises run inside the simulated machine. The Windows example `examples/Bench-OS.mrlab` has a ready prompt, a paused game and a stack overflow to inspect.

## Write a program and follow it into the circuit

Press **F12 → Byte → Carry**. Run with **F5**, select the `+` in `out(15 + 1)` and press **F1**. The computer highlights the instruction that performed the addition. Select bit 3 and inspect the carry wire to bit 4. The sum is already 16. The lamp lights four edges later.

[Byte walkthrough](docs/compiler.md) · [CLI and MCP](docs/compiler.md#automation) · [Compiler results](docs/compiler-results.md) · [Windows build](docs/getting-started.md)

![Following a Byte addition through emitted assembly to the carry gate in Bench-8](docs/figures/compiler.jpg)

**Learn** keeps the arithmetic visible. **Compact** can evaluate constant expressions at build time. Open the C4 wire and try both. **Check** compares a separate source evaluator with your circuit, including repeated output writes. Try **Counter** for loops and RAM, then **Echo** for keyboard input. The Windows package includes all three experiments in `examples/Byte.mrlab`.

## M9 · Build and debug an eight-bit computer

Press **F12** from the bench or drawing. In **Carry**, press **F6** twice. Why did adding one to `0F` change five bits, yet leave all the lamps dark? Select bit 3, follow the carry into bit 4 and step through the output write. Open the C4 wire and run again to see the first instruction that disagrees with the reference machine.

[Windows build](docs/getting-started.md) · [Bench-8 lab](docs/computer.md) · [CLI and MCP](docs/computer.md#automation) · [Instruction set](docs/bench8-isa.md) · [Verification and limits](docs/m9-results.md)

![Bench-8 tracing the addition through a full adder with the output write visible later on the timeline](docs/figures/computer.jpg)

Swap the full adder for one you designed in the logic lab. Store a hardware and software revision together, try the RAM monitor, or play **Landing** on the engine you just inspected. The Windows package includes all three in `examples/Bench-8.mrlab`.

## Trace a line of code to a pin

Press **F11** on the bench or drawing. Build **Blink** with **F4**, click the breakpoint gutter beside line 6, press **F5**, then **F6**. The store drives GPIO19 high at **4 µs**. The green LED goes dark. Can you find the instruction that turns it on again?

[Windows build](docs/getting-started.md) · [Firmware lab](docs/firmware.md) · [CLI and MCP](docs/firmware.md#automation) · [Supported instructions and evidence](docs/m8-results.md)

![Godot showing the store on line 6 with the matching GPIO19 edge and virtual LED](docs/figures/firmware.jpg)

Write RV32 assembly for the virtual HiFive1 Rev B, connect a logic module, single-step a timer interrupt or loop a byte back through UART0. Inspect the pin capture at any completed instruction. The editor, assembler and debugger work offline.

## Build a blueprint library

Press **F10** from the bench or drawing. Place both versions of **Loaded divider** on the same sheet. Select **X1** to see what changing R1 from 1 kΩ to 1.5 kΩ would do to the output. Upgrade that block, then undo. Fork the circuit to try your own value.

[Windows build](docs/getting-started.md) · [Library guide](docs/library.md) · [CLI and MCP](docs/library.md#automation) · [Import coverage and performance](docs/m7-results.md)

![Godot library with generated circuit previews, a search bar and a model inspector](docs/figures/library.jpg)

Try `truth:0110` to find the XOR circuit. Follow it into the half adder, then the full adder. Choose **Import → Unsupported parts** to see what prevents sharing a circuit.

## Follow a signal through a board

Press **F9** from the bench, schematic or XOR circuit. Follow **Y** from the fourth NAND gate through U1 pin 11, a plated via and the back trace to TP1. Pull the copper layers apart, flip the board, then inspect the clearance between the signal barrel and both internal planes.

[Windows build](docs/getting-started.md) · [PCB studio guide](docs/pcb.md) · [PCB via CLI and MCP](docs/pcb.md#automation) · [KiCad checks](docs/m6-results.md)

![Lab B in Godot with the board separated into four physical copper layers](docs/figures/pcb.jpg)

**Try a fault.** Click **Via section**, hide **L2**, then choose **Build → Ground**. The hidden plane still shorts Y to ground. Undo it. Choose **Package → TSSOP-14** and inspect the footprint mismatch before replacing any copper.

## Digital logic and memory

Press **F8** from the bench or drawing. Select the XOR row **1 0** and probe **P**. Which three package pins see that signal? Now switch to **Counter** and press **Space**. Watch the clock edge move the four-bit output from 8 to 9. A project can also hold your own Boolean expressions, nested blocks and test vectors.

[Windows build](docs/getting-started.md) · [Logic guide](docs/logic.md) · [Logic via CLI and MCP](docs/logic.md#automation) · [M5 evidence](docs/m5-results.md)

![Godot XOR lab with four wired NAND gates, the complete truth table and six timing traces](docs/figures/logic.jpg)

## Measure and diagnose

Press **F7** in the schematic editor or on the 3D bench. Measure the circuit you built, or try the RC filter, LED and transistor exercises. Pin a reference trace, change one thing, compare the captures and export the samples. The CLI and MCP server can run the same experiments.

[Get the Windows build](docs/getting-started.md) · [Instrument guide](docs/instruments.md) · [Experiments via MCP](docs/instruments.md#automation) · [M4 evidence](docs/m4-results.md)

![Godot instrument rack with input and output waveforms of a low-pass filter](docs/figures/rack.jpg)

**First experiment.** Select **RC filter → Pin ref → Study → Inject fault**. The capacitor is now disconnected for this capture. Which trace changed? Choose **Hint** for a clue or **Diagnose** to see the evidence. The original circuit remains editable.

## Draw it, build it and find the fault

Draw a circuit or start with Lab A. Switch between the schematic and your 3D breadboard with **Ctrl+Tab**. Place the parts yourself or preview a layout. The scope reads the contacts you actually wired. A misplaced jumper stays where you put it until you move it or accept a repair.

[Run the Windows build](docs/getting-started.md) · [Assembly guide](docs/assembly.md) · [Drawing guide](docs/drawing.md) · [Projects and MCP](docs/projects.md) · [M3 evidence](docs/m3-results.md) · [Builds and CI](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml)

![Working 3D breadboard and measured response of the loaded RC circuit](docs/figures/assembly.jpg)

**Try it.** On a fresh bench choose **Start Lab A → Apply all → Run board**. Channel B settles at 2.5 V. In **Top view**, drag J1 from B10 to B11 and run again. What stopped drawing current? Press **Ctrl+Tab** and run the schematic to compare. Return to the bench and choose **Plan** to see the blueprint. Save the faulty assembly as an exercise, lock the parts you want to keep, then choose **Propose repair**.

## Draw and measure

![RC circuit drawn through the Godot input path with a measured step response and DC meter](docs/figures/schematic.jpg)

**Try a prediction.** Load the RC example and run it. Change R1 from 1 kΩ to 1.5 kΩ. Will the final voltage rise or fall? Does the capacitor reach 63% of its final voltage sooner or later? Save a capture before changing R1 so you can compare.

## Original breadboard exercise

![Running Godot Lab A with a 3D breadboard, two-channel scope, schematic and three independent solver samples](docs/figures/rc-bench.jpg)

For the original fixed demonstration only, launch with `-- --legacy` and press **1** to change R1 from 1 kΩ to 1.5 kΩ. The final voltage falls from 2.5 V to 2 V. Press **Ctrl+Z** to restore R1, then **J** to move the orange jumper to B11. The lower resistor disconnects from the output, the time constant doubles and the capacitor charges toward 5 V. Press **Ctrl+Z** to undo. The colored curve is analytical. The white rings are independent ngspice samples when the optional solver is available.

[Development roadmap](ROADMAP.md) · [First build](docs/labs.md#rc-bench) · [Architecture](docs/architecture.md) · [AI and automation](docs/automation.md)

## Board inspection study

![One XOR output mapped from a schematic to a chip, a four-layer PCB and a via cross-section](docs/figures/xor-route.svg)

*Design study. Output Y leaves pin 11 of a quad NAND chip and reaches a test point on the back of the board. The plated via passes through two isolated internal planes. [Explore the worked design](docs/labs.md#xor-and-four-layer-board).*

## What building should feel like

Start with an empty bench and a drawer of parts. Route a wire by hand, watch the signal change on the oscilloscope, then lift the board and follow the same connection through its copper layers. Ask the assistant to suggest a shorter route while keeping your chosen parts fixed. Save the design, put the device on a shelf and use it in tomorrow's build.

The reward is a circuit you understand and can reuse. All tools are available from the start. There are no levels to unlock, points to collect or artificial shortages.

## Project commitments

- **Simulation first.** Learn without buying components, test equipment or a cloud subscription. Keep ordinary manual work available offline.
- **One design, multiple builds.** The schematic records intent. A breadboard, a routed board and alternative packages can implement it differently. A wiring error must remain observable.
- **Precision in 2D and 3D.** Draw by hand, change the camera and inspect layers without changing the electrical circuit. Keep probes attached to stable terminals.
- **AI access throughout.** Every meaningful operation gets a typed command or query. The workshop, command line and Model Context Protocol (MCP) interface share the same rules, results and undo history.
- **Blueprints that compose.** Save a selection, expose its ports, make variants and inspect its internals. Preserve attribution and test evidence for original and adapted work.
- **Evidence for each result.** Distinguish a calculated expectation, a logic trace, an analog simulation and a physical measurement. Report unsupported models and unresolved connections.

## Documentation

| Guide | Use it to answer |
| --- | --- |
| [Product and learning experience](docs/product.md) | Who is this for, what should it feel like and how does a learner progress? |
| [Editors and workshop](docs/workspaces.md) | How do drawing, assembly, placement, layers, cameras and probes interact? |
| [Architecture and engine decision](docs/architecture.md) | Why Godot and C#, where does authoritative state live and what can run without a window? |
| [Working project commands](docs/projects.md) | How do I connect an assistant, preview edits, save a blueprint and recover a file? |
| [Bench-8 computer](docs/computer.md) | What connects an instruction to a control wire, gate and output lamp? |
| [Firmware lab](docs/firmware.md) | How do I build, step, inspect registers and memory and explain a pin change? |
| [Blueprint library](docs/library.md) | How do I turn a drawing into a reusable block, inspect sources and pin a version? |
| [Library design](docs/blueprints.md) | How do we save, find, adapt and safely upgrade thousands of reusable circuits? |
| [AI and automation](docs/automation.md) | How can a human and an assistant edit the same bench without losing work? |
| [PCB studio](docs/pcb.md) | Which pins connect, what happens inside a via and how does a package change affect placement? |
| [Logic lab](docs/logic.md) | How do I follow a glitch, step a clock or save and test my own gates? |
| [Simulation, instruments and programming](docs/simulation.md) | How do we handle electrical time, logic, waveforms, firmware and a home-built CPU? |
| [Reference labs](docs/labs.md) | What should the first physical fault, XOR truth table, board route and CPU test demonstrate? |
| [Verification plan](docs/verification.md) | What evidence counts as working, fast, accurate and recoverable? |
| [Technology review](docs/research.md) | Which capabilities already exist, what are their limits and what do we need to build? |
| [Development roadmap](ROADMAP.md) | What ships together, what depends on what and when is a milestone complete? |

## Development status

The first end-to-end demonstration is a **loaded resistor–capacitor circuit with a misplaced jumper**. It exercises schematic drafting, a 3D breadboard, analog simulation, a two-channel scope, AI-assisted diagnosis, undo and blueprint replay. It is deliberately small enough to check by hand. The four-gate XOR now maps its logical nets to chip pins. PCB studio connects the same signals to three land patterns and two- or four-layer boards.

See [M0](docs/m0-results.md), [M1](docs/m1-results.md), [M2](docs/m2-results.md), [M3](docs/m3-results.md), [M4](docs/m4-results.md), [M5](docs/m5-results.md), [M6](docs/m6-results.md), [M7](docs/m7-results.md), [M8](docs/m8-results.md), [M9](docs/m9-results.md), [Byte](docs/compiler-results.md) and [Bench OS](docs/system-results.md) for completed work. The [follow-up roadmaps](ROADMAP.md#after-m9) cover compilers, system software and an original game. The roadmap defines delivery order and acceptance tests. It makes no release-date promises. Hardware control, industrial manufacturing validation and arbitrary processor emulation are outside the first release.

## Reading the plan

**Decided** identifies the product direction or an explicit choice. **Proposed** marks an implementation, interface or budget to test. **Later** identifies a capability with prerequisites. Example paths, API calls and numerical targets describe planned behavior unless a test report establishes otherwise.
