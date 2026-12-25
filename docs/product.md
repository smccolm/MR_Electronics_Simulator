# Product direction and learning experience

[Overview](../README.md) · [Workshop interactions](workspaces.md) · [Roadmap](../ROADMAP.md)

## The experience we want

A learner sits down to build a lamp and leaves knowing why it works. A month later, the same lamp is an indicator in a counter. Eventually that counter becomes part of a computer the learner can program. Each project adds to a collection of working parts, experiments and explanations.

Physical equipment, components and mistakes can make electronics expensive to explore. The initial experience needs only a computer. A learner should be able to repeat a destructive experiment in simulation, inspect the failure if the model supports it, reset the experiment and see why the outcome changed.

The workshop takes inspiration from the satisfying construction, visible systems and troubleshooting of *Oxygen Not Included*, *Satisfactory* and *Dyson Sphere Program*. Its art, interface and assets should be original. The appeal comes from understanding real behavior and accumulating useful designs. No currencies, loot boxes, points, artificial scarcity, gated components, daily chores or compulsory tutorials.

## Core design commitments

| Commitment | Observable behavior |
| --- | --- |
| Learn through construction | A blank project is useful immediately. A guided example can be taken apart and rebuilt. |
| Preserve agency | Draw, assemble and debug entirely by hand. Ask for a hint, a preview or an automated solution at any point. |
| Make causes visible | Select a signal and follow it through a symbol, package pin, wire, copper and captured trace. |
| Allow meaningful mistakes | A missing ground lead stays missing until someone repairs it. Automatic assistance respects locks and accepted scope. |
| Teach the limits of the model | Identify ideal components, assumptions, tolerances, missing models and unsupported failure modes alongside results. |
| Reuse everything useful | Keep circuits, named experiments, faulty examples, corrected variants, captures and test cases as independently addressable material. |
| Put AI on equal operational footing | The assistant can inspect, change, measure, diagnose and explain through the same domain operations the learner uses. |
| Stay useful offline | Core drafting, simulation, search and replay work locally. Optional network services declare their requirements. |

## A typical session

1. **Choose a goal.** Open an empty bench, a saved device or a project from the library. Inspect its original author, supported models and previous experiments.
2. **Make a prediction.** Sketch the circuit. Predict a voltage, output bit, delay or waveform. Ask for just enough theory to make a useful prediction.
3. **Build and measure.** Run the intended design, physically assemble a variant and compare captures under identical conditions.
4. **Investigate.** Place a probe, isolate a layer or ask for the smallest experiment that distinguishes two hypotheses. The assistant can introduce a recorded fault for practice.
5. **Revise.** Compare proposed edits, accept individual changes or undo the whole operation. Explain the successful repair with evidence.
6. **Keep the result.** Save selected parts as a blueprint, write notes and record a reproducible test. Leave the device on the bench or shelve it.

The assistant can be a tutor, collaborator, troubleshooter or operator. A tutor should respect requests for hints without revealing the repair. An operator can finish an authorized placement and report decisions, rejected alternatives and remaining uncertainty. The learner can switch roles mid-session.

## An optional learning path

These are project ideas, independent of the engineering release sequence. Every topic can be explored directly when its tools exist.

| Project | Concept to discover | Evidence to collect |
| --- | --- | --- |
| Adjustable LED light | Voltage, resistance, current, power, polarity | Current versus resistance and estimated dissipation |
| Loaded voltage divider | Series and parallel paths, loading | Predicted and simulated node voltages |
| Delay and audio filter | Stored energy, capacitance, time constants, inductance | Step response, cutoff and phase |
| Automatic night light | Sensors, diodes, transistors, thresholds | Switching point and load current |
| Oscillator or synthesizer | Feedback, frequency, harmonics | Scope period and spectrum |
| Amplifier | Bias, gain, operational amplifiers, clipping | Captures at successive stages |
| Binary calculator | Gates, Boolean algebra, combinational logic | Truth tables, adder tests and carry timing |
| Clock and memory | Storage, edges and sequential logic | State transitions and timing captures |
| Programmable controller | Firmware, interrupts, virtual sensors | Source breakpoint aligned with a pin change |
| Regulated supply | Regulation, loss, ripple and transients | Load sweep with explicit model limitations |
| Board assembly | Packages, footprints, placement and routing | Pin mapping, rule checks and annotated layer views |
| Computer from gates | Datapath, control, instruction set, software | Program output checked against an independent model |

Additional directions include robotics, radio, signal processing, repair and reverse engineering. A learner can explore a transistor model underneath a gate or inspect a documented die layout when data exists. A pedagogical reconstruction must be labelled as such. A package marking alone cannot establish its internal manufacturing layout.

## Presentation and feel

Use a coherent industrial workshop with precise linework, legible labels, restrained instrument lighting and credible materials. Controls should feel physical. A knob has a scale, a switch has stable positions and a probe shows where it is connected. A subtle click or snap confirms an action. Sound and motion are optional, with keyboard paths, reduced motion and visual equivalents.

A working circuit supplies the spectacle. Moving signal markers, glowing traces and overlays must correspond to simulation values or be explicitly illustrative. Show a time scale when slowing events down. Convey state with shape, labels and line patterns as well as color. Keep schematic text upright when the camera flips.

The room is persistent. Reserve multiple benches for simultaneous projects, drawers for parts and shelves for completed devices. Save camera bookmarks and tool positions. Reopening a lesson restores its context without silently energizing a physical device or starting a paid service.

## What success looks like

A newcomer can explain the difference between what they drew and what they actually connected. An experienced builder can inspect a large design without surrendering precision. A collaborator can reproduce an experiment from its saved revision and report the same result. The [verification plan](verification.md) turns those outcomes into reviewable evidence.
