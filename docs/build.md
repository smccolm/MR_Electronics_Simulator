# Build workspace

[Start the simulator](getting-started.md) · [B1–B8 development plan](../ROADMAP.md#build) · [3D bench](assembly.md) · [Drawing](drawing.md)

## Parts catalogue · B3

In **Breadboard → Components → Catalogue**, choose a part or search for a name, order number, package, value or pin count. Try **NAND**, **10 uF** or **14 pin**, then press Enter. **Clear** restores the full list. The drawing shows the package from above, with pin 1 in amber. Use **Turn**, choose **Place**, then click the socket for pin 1. **R** also turns the part during placement. A red ring signals a blocked footprint. Click for the specific reason. **Esc** cancels.

The two-row packages bridge the center gap. Start on F and extend right, or turn 180° and start on E extending left. The other parts turn in 90° increments. The complete footprint moves together. Drag the body or use **Reroute** to choose a new anchor. Hover for each contact, its socket and its connections. Select **Specs** or **Pinout** to inspect a mounted part. **Project parts** returns to the installed list and the editable ideal components. Manufacturer values are fixed. Pick **Place** again for another copy.

### Five reference parts

The first five through-hole models use catalogue version 1. Sources and drawings were checked on 27 December 2026. The interactive geometry uses nominal dimensions or the stated envelope, with stylized markings. Socket patterns for flexible leads reflect the simulated 2.54 mm grid. The model checks socket occupancy and rectangular body clearances in plan view. It does not predict lead stress, insertion force, variation between manufactured samples or every possible collision between flexible wires.

| Group and source | Package and identification | Model and check |
| --- | --- | --- |
| Capacitors · [Panasonic ECEA1EKS100](https://industrial.panasonic.com/ww/products/pt/aluminum-cap-lead/models/ECEA1EKS100) | Polar KS-A, 5 mm diameter × 5 mm, 2 mm lead spacing formed to 2.54 mm. Pin 1 positive, stripe negative. | Nominal 10 µF ±20%, 25 V. Ideal capacitance. With 1 kΩ in series on a 5 V step, expect about 3.16 V at 10 ms. Reversed DC bias raises an error. |
| Chips · [TI SN74HC00N](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf) · [mechanical drawing](https://www.ti.com/lit/ml/mpdi002c/mpdi002c.pdf) | PDIP-14. Model body 19.3 × 6.35 mm, height 4.3 mm. Rows 7.62 mm apart, 2.54 mm pitch. Dot marks pin 1. | Power pin 14 at 2–6 V, return 7. Gates 1,2 → 3 and 4,5 → 6 and 9,10 → 8 and 12,13 → 11. A NAND output is low only with both inputs high. Wire every input directly to a rail or another driven gate. |
| Diodes · [Vishay 1N4148-TAP](https://www.vishay.com/docs/81857/1n4148.pdf) | DO-35, 3.4 × 1.75 mm envelope, leads formed to 7.62 mm. Pin 1 anode, band on cathode K. | 75 V reverse, 300 mA continuous forward absolute limit. Teaching approximation of 0.65 V plus 10 Ω above the knee with 1 GΩ shunt. Expect about 0.693 V across the conducting diode with 5 V and 1 kΩ in series. |
| Resistors · [Yageo CFR-25JB-52-1K](https://www.newark.com/yageo/cfr-25jb-52-1k/res-1k-0-25w-axial-carbon-film/dp/49AK4870) · [CFR drawing](https://www.mouser.com/datasheet/2/447/Yageo_08272021_CFR_Series-2530393.pdf) | 6.3 ±0.5 mm by 2.4 ±0.2 mm, 10.16 mm formed span. Brown, black, red, gold. | Ideal 1 kΩ, ±5% nameplate, 0.25 W. Either direction gives 2.5 V in an equal pair across 5 V. |
| Switches · [Omron B3F-1000, p. 4](https://components.omron.com/us-en/datasheet_pdf/A070-E1.pdf) | 6 × 6 mm body, 4.3 mm tall. Drawing pitch 4.5 × 6.5 mm formed to 5.08 × 7.62 mm in this simulation. | Normally open, 3–24 V DC at 1–50 mA resistive load. Pins 1 and 2 are permanently paired, as are 3 and 4. **Press** holds the button down until **Release**. Run again after each change. |

**Try a switch.** Start a blank build. Place the switch at F7 and the catalogue resistor at G9, both unrotated. Add the 5 V step from D7 to H13. Clip A to D7, B to D9 and Reference to H13. Run with F5. B should read 0 V. Select the switch, choose **Press**, then F5. B should read 5 V. Release it and run again. Try placing a second switch on F9 to see the occupied socket message.

**Model boundaries.** The circuits above are calculated examples covered by automated tests. The built-in solver uses static NAND levels with a nominal 25 Ω driver. It rejects unpowered chips, undriven inputs, feedback and tied drivers. It omits propagation delays, analog thresholds, output load effects on downstream logic and contact bounce. DC checks cover the catalogue capacitor, resistor and diode. Limits are not a complete protection model. There is no tolerance sampling, leakage model for the capacitor, diode recovery or thermal simulation. F6 can check the same reduced deck in ngspice. For chips and diodes use F5 or F6 on the board. The separate rack supports linear circuits. The **Datasheet** button needs internet access. Part records, original model code and project replay work offline. Vendor documents remain with their owners and are linked only.

## Free build · B2

Choose **Build → New build** (Ctrl+N), enter a unique name and press Enter. You get an empty board and drawing in a separate file. You can also continue an existing board. **Build → Open recent** (Ctrl+O) lists the projects in the current folder. **Build → Save As** switches to an independent named copy, including the drawing, values, board, history and saved measurements. **Save** writes the current project. The exercise checkpoint under Learn is a separate operation. See [project ownership and recovery](projects.md).

**Breadboard** and **Schematic** share the window. Use **Tab** to switch. Select a placed component before switching to find its counterpart. The two views have independent probes and readings. Move the divider at the left edge of the panel to resize it. **Panel** hides it or brings it back at the previous width. Both canvases expand into the available space. Width and tab belong to the window session, survive Open and Save As, and reset on restart. They create no project revisions.

| Right panel | On the breadboard | On the schematic |
| --- | --- | --- |
| Power | Add a 5 V step or select an existing source. Click positive first, then negative. Rack source settings opens the separate instrument experiment. | Add a step source. Select its row, then Edit value. |
| Components | Add a 10 µF capacitor or 1 kΩ resistor, or pick an unplaced part from the drawing. Click two sockets. Press E to edit board-only values. Select an installed part to move, rotate, reverse, reroute, lock or remove it. | Place symbols or select a listed part to center it and edit its properties. |
| Jumpers | Choose a color, then **Add jumper** or **W**. Click two sockets per wire and press Esc to finish. | Use **Wire** for schematic connections or switch back to inspect physical jumpers. |
| Oscilloscope | Attach Clip A, Clip B and Reference to sockets. Run measures the occupied contacts. | Bind the probes to terminals. Run measures the drawing. |

The short menu bar keeps the project name visible. **Edit** contains undo and redo plus actions for the active editor. **View** contains orientation, fit and panel controls. **Tools** opens independent verification (F6), the instrument rack (F7), logic (F8), PCB (F9), library (F10), firmware (F11) and the computer (F12). **Learn** contains Lab A, the exercise overview, checkpoint and restore on the board. In Schematic, use **Lesson** to show or hide the guided notes. Only implemented commands appear.

**F5** selects Oscilloscope when the panel is open. When it is hidden, reopen it and select Oscilloscope to see the result. Drag a cursor to read a sample. **Shift** selects Y. The DC meter shows the settled voltages. Rack settings apply to the selected rack experiment. Inspect its target before changing a waveform. The normal project source remains a step.

For a first build, choose **Start Lab A → Apply all → Run build**. A is the 5 V input and B approaches 2.5 V. A capacitor stores energy in its electric field, with charge related to the voltage across its terminals by Q = CV. A single step produces one charging curve. Use the [repeating square-wave exercise](getting-started.md) to watch charge and discharge. The [worked lab](labs.md#rc-bench) explains the time constant.

### Build a voltage divider entirely on the board

Start a new build. Use **P** for the overhead view and hover to read socket addresses. For each row, click the control first, then the two holes. There is no stock counter. Add each new part using its **+** button. Selecting an existing row inspects or places that specific part.

| Control | First | Second |
| --- | --- | --- |
| Power → + 5 V step | P1 | N1 |
| Components → + Resistor | A3 | A8 |
| Components → + Resistor | D9 | D14 |
| Jumpers → Red → W | P3 | B3 |
| Blue, with W still active | B8 | B9 |
| Black, then Esc after placing | B14 | N14 |

Under **Oscilloscope** put Clip A on P2, Clip B on C8 and Reference on N2. Press **F5**. A should read 5.000 V and B 2.500 V. Set R1 to 1500 Ω with **E**, then run again. B should read 2.000 V. Add a 10 µF capacitor from C8 to N8 to see a charging curve. A clip can share a lead's socket. Save As makes an independent copy.

- **Values** Press E or click Value before placing or while inspecting a board-only part. Use plain numbers in ohms (1–10,000,000), µF (0.001–10,000) or volts (0.01–100). Edit schematic-linked values on the sheet. A physical-only part stays on the board until removed. Press Undo to return it.
- **Wires** Pick a labeled swatch or enter a six-digit RGB color in Custom. The current color stays selected for the session. Use the board or list to select a wire, then **Apply color**. Use the + beside each wire for a batch. A batch is one undo step. Click Clear to clear the batch. Unlock a wire before changing it. Reroute retains insulation. Each new wire shows a live preview after the first click.
- **Measurements** Painting, undoing paint and redoing paint preserve the validity and original revision of a live reading. Moving either end or editing a rating makes that reading historical. A disconnected board saves normally. The solver currently needs one step source, DC return paths and all three clips. Address any run blockers and press F5 again.
- **Design intent** Free placement never creates or moves schematic symbols. A board without a drawing has no target comparison. With a drawing, extra physical parts receive BOARD_ONLY diagnostics and still count in the measured network. Automatic repair stops before replacing them. Drawing generation is planned for B6.

### Keep the bench predictable

- The native window uses the available screen width. Wheel zoom centers on the pointer, Shift gives smaller increments, middle drag pans, and **0** fits the board. Inspect the edge at 0° with **V**, the underside with **F** and the square grid from above with **P**. The physical step stays 2.54 mm.
- **Plan** shows the schematic blueprint. **Propose repair** considers what is installed. Check the proposed changes, then use Fit next or Apply all. **Hide** dismisses the preview. Right-click and Esc cancel the active tool and leave the preview available.
- Hover over either a green proposal or a real component for its identity, value, pins, socket addresses and connections. The three single-ended items at P3, D10 and N2 in the example are A, B and reference clips. They are measurement points.
- The wiring checker can recognize equivalent connections even with identical resistors exchanged. Keep stable part IDs for editing. Compare electrically significant values, polarity and probe nets. A positioning difference alone need not be a fault.
- B2 uses ideal components. Use Catalogue for the fixed manufacturer parts. Existing files open with their original values, wiring and orange jumpers.

## Product decisions for the next builds

The goal is a personal, affordable virtual workshop. A learner should be able to build for hours without buying equipment, counting pieces or earning access. Use the visual polish, immediate manipulation and clear feedback of a building game. Avoid scores, rarity, unlocks, loot, fixed title cards and permanent instruction banners. Keep Godot as the interactive client. Keep electrical meaning, persistence and simulation in testable services. The [original product goals](product.md), [architecture](architecture.md) and [automation contract](automation.md) still apply.

### Build and project lifecycle

Offer a named blank build, recent files, Open, Save, Save As and project settings. Let someone continue a guided build as a personal project. Adding or moving a part should work equally well on blank and existing boards. Preserve undo, redo, collision checks, autosave, locks and recovery across a restart. Never overwrite a project by guessing a name. Keep reusable circuit blueprints distinct from full project copies and individual component stock.

Expand Edit with duplicate and multi-selection as the physical model allows it. View should expose layer visibility and display choices. Learn should hold lessons and reference material. Put graphics, accessibility and control preferences in Settings. A useful default is a clear workspace at 1920 × 1080 with no letterboxing, distortion or forced lesson. Check smaller windows, display scaling, widened windows, keyboard navigation and legible hover labels.

### Jumpers

Keep the present orange insulation, raised arch, exposed metal ends, socket snapping, flexible span, lead dragging and rerouting. Give jumpers their own tab. B2 offers red, black, orange, yellow, green, blue, purple, white, brown, grey and a custom color. Label swatches and visibly mark the selection. Optional conventions such as red for positive and black for return are hints. The user decides what each color means.

W repeats placement until canceled and remembers the last choice in the session. Preview the chosen color before the second click. Recolor one wire or a selection without moving its ends. Keep colors through undo, redo, reopen, Save As, checkpoints, AI edits and automatic routing. Default older projects to orange. Preserve colors on retained wires. Store color as appearance data, exclude it from electrical comparisons and reuse still-valid measurements. Keep green placement previews visually distinct from real green insulation. Later consider adjustable bend height, routing style, gauge and labels.

### Components

Offer unlimited quantities of breadboard-compatible parts. Group types alphabetically, then sort entries A–Z within each group. Support filtering by name, part number, value, pin count and package. Start with capacitors, chips, diodes, resistors and switches. Show a rotatable preview, dimensions, pitch, pinout, polarity, markings, schematic symbol, ratings, model limits and source datasheet. Give each catalogue entry an exact manufacturer and orderable part number. Keep ideal teaching elements clearly identified.

B3 includes the five [reference parts](#five-reference-parts). Future work will carry pin identity into symbols, package choices and PCB footprints. Keep the [blueprint library](library.md) available for whole circuits, adaptations, provenance and reuse.

### Power and measurement

Place independent virtual supplies with explicit positive and return connections. Show configured and measured voltage and current, output enable, compliance and conflicts. Keep batteries, regulated supplies and signal generators distinct. Model a single Extech 382260 with selectable 0–16 V / 5 A, 0–27 V / 3 A and 0–36 V / 2.2 A ranges. Include constant voltage/current operation, the shared upper voltage limit and trip state. Changing range switches the output off. Additional independent outputs require additional supplies. Validate the limits, output terminals and sensing behavior before claiming instrument fidelity. Sources reviewed 27 December 2026 include the [FLIR product specification](https://www.flir.com/products/382260/) and [Extech user guide, pp. 3–5](https://assets.testequity.com/te1/Documents/pdf/extech/manuals/382260_UM.pdf). This is a virtual model, with no hardware control.

Keep A, B and reference visible on the board while editing. Allow the scope to remain pinned beside another tab, resize or detach it, run continuously in simulated time, trigger, hold, capture once, compare traces, adjust scales and inspect cursor values. Retain the [rack](instruments.md) for deeper investigation. Show the circuit, revision, timebase and acquisition state. Editing a real connection should clearly mark old results as held. Continuous RC simulation should preserve capacitor state between time steps.

### From board to drawing and back

Keep one project with stable part and pin identities, separate physical and symbolic layouts, and explicit electrical intent. A drawing may describe a goal while the physical build contains an error. Running either view must say which one it measured.

1. **Generate schematic** reads actual socket occupancy, five-hole strips, split rails, jumpers and device pin maps. Derive connected nets, preserve disconnected islands and map probes. Place readable symbols, power and ground, route wires and label junctions. Preview the result alongside the board. Retain traceable links from drawn nets to physical paths.
2. **Generate breadboard** maps symbols to compatible parts, reserves valid sockets, checks spans, polarity, body clearance and split rails, then routes jumpers. Keep locks and manual edits. Show the green proposal with specific explanations for anything that cannot fit. Allow hand changes, one step or all, and undo as a group.
3. **Compare and synchronize** reports additions, changed values, opens, shorts, ambiguous matches and conflicts. Ask which changes to apply and in which direction. Keep manual symbol positions and routes where possible. Never silently rewrite a target drawing to agree with a mistaken wire. Compare connectivity and measurements after round trips.

Extend the same selection and inspection model to [layered PCB views](workspaces.md), footprints, via spans, flip and depth controls, logic truth tables, programmed devices and the [Bench-8 computer](computer.md). Eventually a reusable assembly can span several boards, cables and instruments.

### AI and verification

Every electrical operation must be accessible through a typed internal API and, where useful, CLI and MCP. The assistant should inspect the same project, propose placements, explain differences, edit and measure through the same validation as manual input. Use project IDs, expected revisions, bounded previews, explicit commits and undoable batches. Return part IDs, affected pins, before/after nets, warnings and solver limits. Keep the workflow fully usable offline. See [existing assembly operations](assembly.md) and [project commands](projects.md). Future catalogue, color, source and conversion operations need equivalent tests before release.

B2 adds [board-first project edits](projects.md#board-first-edits) and preserves the window-local B1 layout. The Godot assembly trial drives real menus, tabs, the divider, scope cursors and component picking. The project trial uses the Build menu to copy and reopen a drawing and board, then builds the three-wire divider and checks the reading after recoloring, rerouting and reopening both copies. Run [the integration suite](getting-started.md) for both paths. The [roadmap](../ROADMAP.md#build) lists exit demonstrations for later work.
