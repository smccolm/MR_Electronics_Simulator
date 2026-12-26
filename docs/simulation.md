# Simulation, instruments and programming

[Overview](../README.md) · [Reference labs](labs.md) · [Proposed tests](verification.md)

The [RC solver and instruments](drawing.md#instruments) now operate on two targets. In the [3D bench](assembly.md), actual strips, jumpers and clips determine the network. In the schematic, drawing pins and links determine it. Each capture identifies its target and revision. The following sections include the longer-term instrument plan.

The [digital lab](logic.md) runs ideal and timed four-state logic. It can classify recorded scope voltages on a nanosecond grid. The [boundary comparison](m5-results.md) covers a one-way conversion. The analog circuit receives no feedback from the logic engine.

## Choose the model that answers the question

A truth table can tell a learner what an XOR does. It cannot establish whether a brief glitch appears during a transition or how much current a loaded output supplies. Every experiment identifies its target, assumptions, model fidelity and time scale.

| Representation | Appropriate questions | Boundary |
| --- | --- | --- |
| Analog component or transistor | Bias, gain, current, power, charging, filtering, device behavior | Accuracy depends on supplied models, source and load, tolerances and solver settings |
| Ideal combinational logic | Boolean behavior and truth tables | No propagation delay or physical voltage |
| Timed gate logic | Races, contention, clocks and sequential state | Delays and thresholds require explicit models |
| Mixed signal | Analog thresholds, digital switching and feedback | Requires coordinated time and electrical interface models |
| Register-transfer or HDL | Datapaths, CPU cycles, peripherals and buses | Implementation timing depends on the selected simulator |
| Instruction-level | Fast software development, registers, memory and interrupts | No automatic claim about intermediate pin transitions or transistor behavior |
| Behavioral device | Replace an expensive subsystem with a specified response | Valid only for the documented inputs, conditions and observable outputs |

Use a detailed model for a small subsystem and faster models for the rest only after verifying the interfaces. A zoom operation cannot manufacture missing detail. When switching fidelity, start from a verified checkpoint or re-run from known inputs. Compare observable results across models at defined boundaries.

## Time and execution

1. Freeze the project revision, intended or actual connectivity, model and parameter versions, initial conditions, stimulus, solver settings, seeds and probe bindings in a run manifest.
2. Compile supported models. Map generated nodes, diagnostics and vectors back to persistent IDs. Reject incomplete models or ask explicitly for an identified substitute.
3. The coordinator owns simulated time. Rendering, physical manipulation, electrical solvers, digital events and processors advance at different rates. A frame may display thousands of edges or many frames may display one inspection step.
4. Communicate samples in chunks with timestamps, units and quality flags. Preserve raw traces. Decimate for display using per-pixel extrema or an equivalent representation that does not erase narrow pulses.
5. Allow pause, step, run-until, breakpoint, cancellation and replay where the backend supports them. Rewind by checkpoint and deterministic forward replay when available. Label unsupported operations.
6. Publish a complete result, partial capture with reason, or failure. An edit starts a new run or follows an explicitly recorded live event. Never attach historical readings to a newer revision as if current.

**Analog.** Begin with ngspice in a separate process. Validate operating point, transient response, DC sweep and AC analysis in that order. Add shared-library streaming inside the worker when interaction requires it. Retain input, model hashes, warnings, log and result references. Non-convergence is a result requiring investigation. Never fabricate a plausible waveform.

**Digital.** Use a priority queue ordered by simulation tick, delta cycle and stable event order. Resolve drivers before evaluating dependent gates. Define undriven Z, unknown or conflicting X, pull behavior, sequential initialization, transport or inertial delays and reset. Limit zero-time iterations and surface oscillations. Enumerate small combinational circuits, require a declared bound or selected vectors for large inputs, and use transition tables for memory.

**Mixed signal.** Evaluate XSPICE as a coordinated solver first. Define low/high thresholds, hysteresis, drive impedance, supply references, conversion delay and initial states for each boundary. For multiple engines define synchronization points and crossing detection. Test feedback loops, disagreement, missed edges and cancelled steps. A mixed run must fail clearly when required coordination is unavailable.

**Reproducibility.** Expect exact logical traces for the same deterministic configuration. Compare floating-point results using declared tolerances. Record platform and tool versions. A saved seed alone is insufficient to guarantee identical analog results across systems.

## Virtual workbench

The [M4 guide](instruments.md) lists implemented modes, connection rules and fixture boundaries. The table below includes longer-term goals. Dedicated teaching fixtures are separate from the programmable source that drives a project.

Each instrument has a physical control surface, a programmatic interface and a saved configuration. Each measurement carries terminal or probe references, units, time interval, target revision and uncertainty or resolution where applicable.

| Instrument | Essential controls and observations |
| --- | --- |
| Multimeter | Pair of leads, voltage, current, resistance and continuity. Model input impedance, series insertion or a specified ideal sensor. Guard resistance tests on powered circuits |
| Adjustable supply | Voltage setting, output enable, current limit, voltage/current readback and modeled limiting behavior |
| Function generator | Shape, frequency, amplitude, DC offset, duty cycle, source impedance, phase and repeatable stimulus |
| Oscilloscope | Channel binding, reference, attenuation, volts per division, offset, timebase, trigger source, threshold, slope, pre-trigger, single shot, hold, cursors and exports |
| Logic analyser | Logic domains, digital triggers, grouped buses, clock alignment, state history and later protocol decoders |
| Spectrum analyser | Sample rate, bandwidth, window, scale, resolution, noise floor and aliasing indication |
| Frequency counter | Input edge, threshold, gate time, period and uncertainty |
| Electronic load | Operating mode, target, compliance limits and load-step stimulus |
| Component tester | Isolated test fixture, supported model type and inferred versus declared parameters |
| Curve tracer | Bounded stimulus sweep, measured axes and model operating limits |

### Scope behavior

Use a two-channel scope from the first analog milestone. Place each probe on a schematic node, physical socket or test pad, and show its reference. Display sample rate, units, current trigger and simulated time. Keep controls usable from the 3D instrument, a larger docked view and the API. In a before/after comparison, identify the two revisions and align to the same trigger.

Separate channel scales and display offsets from saved measurements. A clipped screen, solver failure, true circuit saturation and missing samples must be distinguishable. Include raw numerical export alongside any rendered view. Preserve a cursor's target timestamp while zooming. A logic trace rendered as a square wave must identify itself as logic.

### Imperfections and safety of interpretation

Introduce tolerances, leakage, ESR, internal resistance, parasitic elements, thermal response, noise, probe loading and component limits progressively. Only report temperature, damage or lifetime when a corresponding model exists. A ratings check can flag a risk without claiming a component has failed. A passing simulation does not certify a physical build.

## Programming pathway

The [F11 firmware lab](firmware.md) models a HiFive1 Rev B with a bounded RV32 program. Each retired instruction advances the selected teaching clock. The virtual timer uses a separate 32,768 Hz timebase. Input events arrive at instruction boundaries. An enabled timer interrupt redirects the next fetch to the handler. GPIO19 drives the active-low LED and, together with GPIO2, a frozen logic truth table that feeds GPIO3. Waveforms, memory, registers and the terminal share a cursor. The [tested scope](m8-results.md) covers digital levels. There is no analog or breadboard co-simulation for these pins yet.

The application language and the languages used inside simulated machines are independent choices. Design targets around a versioned device interface supporting reset, time advance, I/O, state access, interrupts, memory and optional debug operations.

| Level | Proposed capabilities |
| --- | --- |
| Lab automation | Repeatable command scripts, sweeps, stimuli, validation and exports without embedding an unrestricted shell in blueprints |
| Microcontroller | Start with one validated virtual board. Compile firmware, load a binary, attach GPIO, LEDs and sensors, and capture serial traffic |
| HDL | Use a compatible Verilog/SystemVerilog subset and a Verilator worker. Define supported timing and logic-state semantics. Evaluate VHDL separately |
| Custom CPU | [Bench-8](computer.md) uses an eight-bit datapath, two clock cycles per instruction, a project-defined adder option, keyboard, display and latch. The [reference interpreter](m9-results.md) checks each retirement. |
| System software | Add monitor, keyboard, screen, storage and interrupts. Later investigate compiler backends, a small operating system, filesystem and an original game |

Provide an integrated Godot code editor with syntax services, file tree, build errors and, where useful, Language Server Protocol integrations. Support source, instruction and hardware breakpoints. Link disassembly, registers, memory, nets, code lines and waveforms through a common run timeline. If a backend exposes only instruction boundaries, show exactly that granularity.

For the FE310, Renode checks fixed binaries in CI. Wokwi would require an external service for automated use and does not list this target in the reviewed catalogue. Select a backend by verified peripheral behavior and automation support. In Bench-8 a learner can substitute a three-input, two-output adder from the logic lab. [Clock edges](bench8-isa.md) model synchronous transfers. Physical delays, asynchronous hazards and metastability are outside this model.

Keep build tools and code execution isolated from authoring. Record binary and source hashes, toolchain version, options and required external libraries. Use the firmware `review` operation to read an unfamiliar saved source before opening the project. Normal session replay recompiles recorded builds and advances the model.

## Later physical integration

A separate driver boundary may one day connect compatible instruments through SCPI, USB or networking. Retain a distinct live mode, explicit equipment identification, independent limits, authorization and a tested stop procedure. Do not assume equivalent APIs imply equivalent safety characteristics. No physical control is part of the initial build.
