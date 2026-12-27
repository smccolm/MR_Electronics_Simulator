# Draw and measure

[Download and run](getting-started.md) · [Project files and MCP setup](projects.md) · [Measured results](m2-results.md)

Open **Schematic** with **Ctrl+Tab**. Use **Load RC example** for a starting point or draw from an empty grid below. Switch to the [3D bench](assembly.md) to place these symbols. The two workspaces share component values, a revision, autosave and an undo stack. Their connections and probe positions remain independent. A populated sheet with no seated parts opens automatically. Launch with `-- --draw` or `-- --bench` to choose a workspace.

![A loaded RC schematic captured from the Godot editor](figures/schematic.jpg)

## Draw Lab A by hand

Predict what happens when a 5 V step feeds two equal resistors in series with a capacitor across the lower resistor. Choose **Lesson** to show the guided notes. Use **Write prediction** to keep your answer. **Next** advances the lab notes. Press **Esc** to return from the selection inspector.

Use **Home** to center the grid. Positions below are grid points shown as X and Y near the top left. Positive Y goes down. Symbol coordinates refer to their center except for the ground and junction, which sit on a terminal. The positions are a guide. Only explicit wires and named connections set the netlist.

| Keys before clicking | Place | Suggested X, Y |
| --- | --- | --- |
| 1 | V1, a vertical 5 V step | −14, 0 |
| 2 | R1, a horizontal 1 kΩ resistor | −7, −6 |
| 3 | C1, a vertical 10 µF capacitor | 0, 0 |
| 2 then R | R2, a vertical 1 kΩ resistor | 13, 0 |
| 4 | G1, ground | 0, 6 |
| 5 | J1, an explicit junction | 0, −6 |

Press **W**, then click each pair of terminals. Hover a pin to read its ID. The first pin of an unmirrored horizontal symbol is on the left. After one clockwise rotation it is at the top.

| Start | Finish | Purpose |
| --- | --- | --- |
| R1.1 | V1.1 | Connect the input |
| R1.2 | J1.1 | Connect the output |
| J1.1 | C1.1 | Charge the capacitor |
| J1.1 | R2.1 | Add the parallel load |
| G1.1 | R2.2 | Return the load |
| G1.1 | C1.2 | Return the capacitor |
| G1.1 | V1.2 | Ground the source |

Press **A** and click V1.1. Press **B** and click C1.1. Press **G** and click G1.1 for the common probe reference. Run with **F5**. Check the DC meter, then compare the B trace at 5 and 10 ms with [the ideal values](labs.md#rc-bench). Save the capture.

Double-click R1, enter **1500** in ohms and press Enter. Press F5 again. The final output should fall from 2.5 V to 2 V. The time to reach approximately 63% should rise from 5 ms to 6 ms. Explain why the divider ratio decreases while the resistance seen by the capacitor increases. Save your explanation on the final exercise page. **Recall latest** shows the previous capture with its original revision. Run again to return to the current drawing.

To reproduce the open-load response in the editor, select R2 and delete it. Both incident wires disappear. R1 alone now charges C1 toward 5 V. Undo restores the original symbol and wires. This is an electrical equivalent of the broken jumper on the original bench.

## Working on the grid

| Action | Control |
| --- | --- |
| Pan, zoom, reset | Middle drag or arrows, wheel around pointer or +/−, Home |
| Place a shape | Palette or 1–5, 7–9, then click |
| Rotate or mirror | R or M before placement or on selected symbols |
| Edit value or name | Double-click or E. Type a number in the displayed unit or a new name, then Enter |
| Select and move | Q, then click or drag. Drag the background for a rectangle. Shift-click adjusts the set |
| Copy, cut, paste | Ctrl+C, Ctrl+X, Ctrl+V. Paste anchors the first symbol at the pointer and rebuilds internal links. External wires stay behind |
| Delete | Pick a symbol or wire and press Delete. Erasing a symbol also erases its incident wires |
| Lock | Select an item and choose Lock. Unlock before moving or deleting it |
| Wire | W or 6. Click two pins. Space flips the elbow. A blank grid click adds a real joint for the next segment |
| Join wires | Place Junction with 5 at a segment or crossing. Undo restores the original isolated wires |
| Cancel | Esc or right-click exits the current gesture. Previously committed bends remain undoable |
| Undo, redo, save | Ctrl+Z, Ctrl+Y, Ctrl+S. Z and Y also work |
| Probes | A, B and G bind the two channels and their reference to pins |
| Run or stop | F5 for the built-in solver. F6 for ngspice. Stop or F5 cancels a running analysis |

A crossing without a joint stays electrically separate. A salmon ring indicates an unused terminal or unfinished bend. Wires follow pin IDs through layout changes. Dropping one symbol over another cannot silently join nets. Probe bindings survive deletion so you can see a missing target and repair it.

**Labels and buses.** Use 7 to place a label and give it a name such as `DATA1`. Wire its pin to a signal. Equal names on the sheet connect. Use 8 to place a bus. A bus named `DATA` exposes four taps for `DATA0` through `DATA3`. Matching indices connect across buses and labels. Different indices stay independent. Unused taps are allowed. Copying a label keeps its name and therefore its electrical connection.

**Blocks.** Press 9 to choose a project blueprint and press again to cycle versions. Without a compatible definition the editor can extract a shunt block from the original R2 and C1. Click to place the block. Wire each exposed port. Member pins have instance-qualified names and private nets. Only supported electrical members can be solved. The project inspector exposes the definition and member mapping. Editing an instance's internal sheet is future work.

<a id="instruments"></a>
## Instruments

The meter reports the **post-step DC operating point** for both channels relative to Ref. The scope starts with discharged capacitors. The source rises linearly in 1 µs. The default trigger is the first rising A crossing at half the source setting. Click **Rise** to change its voltage. Without a crossing, the plot uses the simulation origin. Drag near a cursor to move it, or Shift-drag to set Y. Cycle the time and voltage divisions for a closer look. Both channels use the same scales.

**t63** is the first crossing by B of 63.212% of its signed DC value, relative to the trigger. It estimates a time constant for this single-pole low-pass exercise. In a multi-pole or nonmonotonic network it is only a crossing time. A missing crossing is shown as a dash. The CLI samples are referenced to the source start for reproducibility. In the default lab the trigger is 0.5 µs later.

Save writes a separate JSON record in the directory named like `First.mrlab.captures`. It contains the project ID, revision, probes, engine, generated decks and symbol map, exact timestamps, both raw arrays, DC readings and trigger. The plot reduces samples to pixel columns while retaining extrema. Cursor interpolation reads the original arrays. The editor recalls the most recent saved trace for this project. Copy the sidecar directory along with the project to keep saved traces. Old captures are held for comparison and labeled by revision.

**Supported domain.** One grounded step from 0.01 to 100 V, linear resistors from 1 Ω to 10 MΩ and capacitors from 0.001 to 10,000 µF. Up to 64 unknown electrical nodes and 256 devices per solve. The built-in engine uses backward Euler after a separate DC calculation. The recording window is 50.01 ms with a maximum 10 µs integration step. Fast transitions and long settling times may need a different analysis window or solver. Use the [published lab tolerances](labs.md#rc-bench) only for the test circuits. There are no arbitrary SPICE imports, active models or hardware outputs.

<a id="automation"></a>
## Automation

Use the [CLI and MCP connection guide](projects.md) for paths, project IDs and revision handling. The project reply contains `circuit.drawing` for symbols, links, notes and probes. The separate `schematic` key contains the resolved net for every pin, modeled devices and actionable issues. The `assembly` field describes the editable physical build. The original `build` and `comparison` fields still describe the fixed bench.

~~~text
Cli.exe measure First.mrlab
Cli.exe measure First.mrlab --revision=18 --trigger=2.5 --save
Cli.exe measure First.mrlab --spice
~~~

Use `dotnet run --project src/Cli -- measure First.mrlab` from a checkout. **Ctrl+C** requests cancellation. The default solver needs no external process. A rejected drawing returns `CHECK_DRAWING` with a code, target and repair advice. For example, connect a ground for `GROUND_MISSING`, replace the named part for `MODEL_MISSING`, or reselect a terminal for `PROBE_UNBOUND`. Never interpret a held trace as a successful new result.

Through MCP, call `project_inspect`, then `schematic_example` to obtain the complete typed RC edit array. Preview it with `project_edit` on an empty drawing. Apply against the same project and revision using a new request ID with preview set to false. Call `schematic_measure` with optional `revision`, `threshold`, `spice` and `save`. To point at R1, preview a change and rerun, pass this array as edits to the same project tool.

~~~json
[
  {"kind":"focus","target":"marker","member":"R1.1"},
  {"kind":"rate","target":"R1","value":1500,"unit":"ohm"}
]
~~~

An applied focus centers the marker in the open schematic. A preview leaves the drawing unchanged. To keep a proposal separate from a pointer, apply just the focus edit and preview the rating against the resulting revision.

| Drawing edit | Example fields |
| --- | --- |
| `draw` | target `R1`, symbol `{"shape":"resistor","at":{"x":-7,"y":-6},"value":1000,"unit":"ohm"}` |
| `route` | target `W1`, link `{"a":"R1.1","b":"V1.1","verticalFirst":false}` |
| `layout` | target symbol, at with integer x and y, turns 0–3, mirror boolean |
| `rate` | target symbol, value and unit, or text for a label or bus |
| `erase`, `protect`, `release` | target symbol or link ID |
| `probe` | target `A`, `B` or `Ref`, member pin ID. Omit member to detach |
| `focus` | target `marker`, member pin ID. Omit member to clear |
| `note` | target `Prediction` or `Explanation`, text of up to 160 characters |

Shape names are `step`, `resistor`, `capacitor`, `ground`, `dot`, `label`, `bus`, `block` and `missing`. A bus takes a name and width from 2 through 16. A block names an immutable definition such as `load@1`. A missing model can be represented and diagnosed without guessing its behavior.
