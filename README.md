# MR Electronics Simulator

**A virtual electronics workshop for learning by building.** Draw a circuit, assemble it on a breadboard, probe it, find a fault and save the working design as a reusable blueprint. The long-term goal is to build a computer from those blueprints, then write and debug software on it.

**First playable experiment · Lab A**. Move a jumper, compare the measured and expected RC response and inspect the underside of a breadboard. This is a working Godot 4.8 .NET prototype with one constrained circuit. General schematic authoring, project storage, the complete blueprint library and live MCP control are upcoming.

[Run Lab A](docs/getting-started.md) · [Windows builds and CI](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml) · [Engineering evidence](docs/m0-results.md)

![Running Godot Lab A with a 3D breadboard, two-channel scope, schematic and three independent solver samples](docs/figures/rc-bench.jpg)

Press **J** to move the orange jumper to B11. The lower resistor disconnects from the output, the time constant doubles and the capacitor charges toward 5 V. Press **Z** to undo. The colored curve is analytical. The white rings are independent ngspice samples when the optional solver is available.

[Development roadmap](ROADMAP.md) · [First build](docs/labs.md#rc-bench) · [Architecture](docs/architecture.md) · [AI and automation](docs/automation.md)

## Future board inspection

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
| [Projects and blueprint library](docs/blueprints.md) | How do we save, find, adapt and safely upgrade thousands of reusable circuits? |
| [AI and automation](docs/automation.md) | How can a human and an assistant edit the same bench without losing work? |
| [Simulation, instruments and programming](docs/simulation.md) | How do we handle electrical time, logic, waveforms, firmware and a home-built CPU? |
| [Reference labs](docs/labs.md) | What should the first physical fault, XOR truth table, board route and CPU test demonstrate? |
| [Verification plan](docs/verification.md) | What evidence counts as working, fast, accurate and recoverable? |
| [Technology review](docs/research.md) | Which capabilities already exist, what are their limits and what do we need to build? |
| [Development roadmap](ROADMAP.md) | What ships together, what depends on what and when is a milestone complete? |

## Where development starts

The first end-to-end demonstration is a **loaded resistor–capacitor circuit with a misplaced jumper**. It exercises schematic drafting, a 3D breadboard, analog simulation, a two-channel scope, AI-assisted diagnosis, undo and blueprint replay. It is deliberately small enough to check by hand. The next reference build connects a four-gate XOR circuit to its package pins and PCB layers.

See the [M0 results](docs/m0-results.md) and the [next engineering work](ROADMAP.md#m1). The roadmap defines delivery order and acceptance tests. It makes no release-date promises. Hardware control, industrial manufacturing validation and arbitrary processor emulation are outside the first release.

## Reading the plan

**Decided** identifies the product direction or an explicit choice. **Proposed** marks an implementation, interface or budget to test. **Later** identifies a capability with prerequisites. Example paths, API calls and numerical targets describe planned behavior unless a test report establishes otherwise.
