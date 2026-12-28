# Build workspace

Click the project title for the full name, ID, path and revision. After a hidden-panel run use **Show trace** at the right. Canceling Open resumes an unfinished lead pair. Try the optional A3 and A8 cues with an ideal resistor on a blank board. In Find parts, Enter applies the search and Esc cancels.

[Start the simulator](getting-started.md) · [B1–B9 development plan](../ROADMAP.md#build) · [3D bench](assembly.md) · [Drawing](drawing.md)

## Module library

**Ctrl+M** or **Tools → Module library** opens an offline browser. You can also choose **Module library** on the board map or in the F10 blueprint library. Every step works with the app alone. The [API and MCP](projects.md#module-library) are optional.

### Bring a circuit into another project

1. In a new project named **Linked stages**, open **Boards → Two-stage demo**. It includes Stage@1 and two independent copies. Changes save automatically.
2. Create another project with **Ctrl+N**. Open **Ctrl+M**, type **Linked stages** into the search box and press Enter. **AllBoards** is the complete assembly. **Stage@1** is the named module. The individual boards are available separately.
3. Select **AllBoards**. Use the arrows in **Preview** to see each board. The colored rings correspond to named sockets. **Parts** shows values, packages and lead locations. **Connections** shows the cables, any open connections and the groups of pins that share a net. The miniature is a placement guide. Read ratings in Parts.
4. Enter **Pair** in **Local module name**. The source version number stays pinned. Set **Board name** to **Lab** and press Enter. Check the proposed names at the bottom. Choose **Place 3 boards** to add the definition and the three boards in one undo step. **Add definition only** saves a definition without creating boards. The Place action reuses an available definition. The button shows how many boards will be created.
5. Choose **Probes** on the board map. Connect A to Lab.A/OUT, B to Lab.B/OUT and Ref to Lab.Main/GND. **F5** gives 2 V and 1 V. Open Lab.K3 and repeat to see 2.5 V and 0 V. Select any board header and **Edit this board** to make changes. Other copies and source files remain independent.

### Search, versions and limits

The library looks in the folder containing the open project. Projects made through **Ctrl+N** share this folder. Use **Change folder** to search another directory for this desktop session. Search stays local to that directory and includes the open project. Arrow keys and the wheel cross result pages. Esc or Back returns to the originating view. Search terms are combined. Try `resistor 1k GND`, a part number, or a project title. **Named modules** shows named module and group versions. **Boards** shows individual boards and unplaced schematics. **Groups** includes complete assemblies. **Kits** lists built-in examples. **This project** restricts the results to this project.

**Boards → Save module** or **Save group** pins a version. Saving under the same name adds a new one. Ordinary boards and AllBoards are snapshots of a project's current revision. If you change the source, refresh the library and review the new snapshot. Earlier imports stay pinned. A project can hold 16 module versions and eight boards. To add a copy later, select its **Place** button in Boards or find the version again with **Ctrl+M**.

Import copies the selected boards' local edit sequences, including any saved program edits and local clips. Internal cables travel with a group. Global scope probes belong to the destination. An imported module does not depend on the original file. Check the edit history for private material before sharing a project. If replay cannot reproduce the selected state, the library blocks import. A complete assembly may be a better choice when a board depends on another supply or load.

## Linked boards

**Try the connector test.** Press **Ctrl+N**, name the build and choose **Boards → Two-stage demo**. Main supplies a 5 V step. The project saves one divider as Stage@1 and places copies A and B. Each contains two 1 kΩ resistors. The two scope clips straddle the signal cable K3 and share Main/GND.

| Action | A at A/OUT | B | What happened |
| --- | --- | --- | --- |
| Press **F5** | 2.000 V | 2.000 V | B loads the first divider. Both clips touch the same electrical node. |
| **Open K3**, then **F5** | 2.500 V | 0 V | The first divider loses its load. B still has a return through its resistors and K4. |
| **Reconnect K3**, then **F5** | 2.000 V | 2.000 V | The connection and load return. |
| **Probes → B**, click OUT on board B, press **F5** | 2.000 V | 1.000 V | The second stage halves the loaded input. |

Choose **Oscilloscope** for the traces. Click a board header and **Edit this board** to inspect or change that instance. The title shows which board owns the drawing, PCB, logic, firmware and computer workspace. The shared project keeps your camera and PCB view preferences. **Save As** makes a separate project with all boards and their history. **Ctrl+O** reopens one offline.

### Build your own module

1. On any populated board, open **Boards → Ports → Add port**. Give it a name such as OUT, press Enter, type a socket such as B8 and press Enter again. Check its strip. This is a logical tap and can share a socket with a lead.
2. Choose **Boards → Save module** and enter a name. Each save under the same name adds a version to this project's library. **Place** a specific version twice with distinct board names. Editing one leaves the other and the saved definition intact. **Save group** captures all boards, their ports and internal cables. Placing the group prefixes each child name. Reassign the measuring clips separately.
3. Click **Cables**, choose a color and click two ports on different boards. Connect returns as well as signals. Select a cable to see its endpoint nets, open it for a test or unplug it. Opening one of two parallel paths still leaves continuity through the other. The map shows four boards and four ports per card at a time. Change pages between clicks to connect more distant boards.
4. In **Probes**, choose Ref and any of A, B and C and click a port for each. **F5** on the map always measures the linked build. In the breadboard editor you can also clip a socket directly. Use the top **Linked** switch on the map to return to the active board's local clips. Schematic generation, sync and schematic runs always operate on that board alone.

The three built-in modules use the simulator's existing part models. Try Step5V@1 with LowPass@1, VIN to IN and GND to GND. Probe IN and OUT relative to GND. The 1 kΩ, 10 µF filter has a 10 ms time constant. Only conductive breadboard paths and closed cables connect boards. PCB layers and CPU or firmware state travel with their board but do not drive the analog solver. The solver still permits one step stimulus, with regulated DC sources available for additional rails.

**Design note, 27 December 2026.** The [KiCad schematic editor manual](https://docs.kicad.org/10.0/en/eeschema/eeschema.html) describes hierarchical sheets and their interfaces. Here each board has a local namespace and exports explicit contacts. The open K3 test is the regression case for accidental connections between repeated names. See [automation and limits](projects.md#linked-boards).

## Synchronize the board and drawing

**Generate a breadboard.** Open a schematic and choose **Generate board** in the top bar or **Tools → Generate breadboard…**. You can start with ordinary drawing tools or use **Components → Catalogue → Draw symbol** for one of the five physical packages. Connect the numbered pins with **Wire**. Add probes in **Oscilloscope** if you plan to measure. A green preview can be built in stages even if probes are missing.

**Choose what to change.** On a populated board or drawing, open **Synchronize**. The arrow points to the side that will change. The list shows each item before and after the proposed edit. Select a row to highlight its destination sockets in amber. Scroll the list or use the arrows. **Apply selected** commits that row and recalculates what remains. **Apply all** records the remaining batch as one undo step. Close leaves every unapplied change alone. Hand edits and applied rows have their own history.

- **Schematic → Board** shows new and moved parts in green. Drag an installed lead or body, then select the part and choose **Lock** or press **K**. The router keeps locked positions and tries to preserve other work, including wire colors and valid probe locations. If it cannot place a package, read the constraint and free a socket, move an obstacle or unlock the conflicting part.
- **Board → Schematic** can update independent values, supply settings, switch state and scope taps in place. A pin can be rerouted when its destination is unambiguous and rechecking the contacts succeeds. A structural change or ambiguous split can require a fresh drawing. **Review schematic…** opens the full drawing preview. Replacing existing symbols and wires requires a second confirmation. Use **Save As** to keep a separate copy first.
- Exact matches and electrically equivalent resistor swaps need no action. A board-only part stays in place. Several matching candidates with different IDs require a decision. Resolve the IDs or explicitly generate a new schematic. A concurrent edit disables the old preview until **Refresh preview**.

### Try a round trip

1. Start a blank project, open **Schematic** and choose **Load RC example**. Select R2 and press **E** to change its resistance to 2000 Ω.
2. Choose **Generate board**, select R1 and **Apply selected**. Drag one lead to another free socket on that strip and lock R1. Review the remaining green parts and **Apply all**.
3. Run **F5** on the breadboard and on the schematic. Channel B should settle at about 3.333 V in both views. Undo the placement batch to leave just your hand-adjusted, locked R1, then redo.
4. On the board, edit R2 back to 1000 Ω with **E**. Open **Synchronize** and compare the two directions. Choose **Board → Schematic** and apply the R2 row. The original symbol positions and routes remain intact. Channel B now settles at 2.500 V.

**Limits.** Synchronize plans up to 32 components and 128 existing seats, with at most 4,096 placement candidates and 128 edits per committed batch. It uses the catalogue pin spacing, lead limits, body clearance, row groups and rail connections. Jumper plugs reserve sockets and flexible wires can arch over bodies. The search is bounded and may need hand placement. A successful fit can still have simulation warnings. Nested schematic blocks need individual supported parts. Legacy **Plan** placements can share a rating with the drawing. Newly placed ideal parts from **Synchronize** have independent values.

The review workflow was checked on 27 December 2026 against the [KiCad PCB Editor manual on forward and back annotation](https://docs.kicad.org/10.0/en/pcbnew/pcbnew.html). This exercise checks that changing direction is explicit, existing geometry survives a value update and stale proposals cannot commit. See [automation and replay](projects.md#synchronization).

## Generate a schematic

1. Build on the **Breadboard** or open a saved board. Select **Generate schematic** above the board or in **Tools**. The board stays on the left and the proposed schematic appears on the right. This preview leaves the project untouched.
2. Click a connected socket or a drawn pin to follow the same electrical connection in both views. The arrows step through nets. Inspect the part pins, socket numbers, jumpers and scope clips below the drawing. Use **More** for longer lists. Drag the drawing to pan, roll the wheel to zoom and choose **Fit** to recenter.
3. Check the differences from any saved drawing and use **Next** to review warnings. A disconnected part or missing probe can still be drawn. Resolve run blockers before measuring. Choose **Cancel** or press **Esc** to return without changes.
4. Choose **Create schematic** to open the editable result. An existing sheet requires **Replace drawing…** followed by **Confirm replacement**. This replaces hand-routed wires and symbols in one undoable edit. Use **Save As** first to keep both designs. Locked drawings require unlocking. If the project changes during review, refresh the preview before applying it.

The drawing captures the current wiring. Later moves on a free build can be compared by generating another preview. They do not automatically redraw the sheet. The **Plan** button works in the opposite direction for the supported layouts. Use [Synchronize](#synchronize-the-board-and-drawing) to update selected parts or compare both directions.

In the 555 and CD4026 example, follow the clock from pin 3 on the timer to pin 1 on the counter. Each segment has its own row from the driver through its resistor to the display. The generator groups those rows only when it finds the matching electrical connections.

### Try the rail continuity test

Start a new project. Put a 5 V step at P1 and N1, 1 kΩ resistors at A3–A8 and D9–D14, and a 10 µF capacitor at C8–N8. Connect P3–B3, B8–B9 and B14–N14 with jumpers. Clip A to P2, B to C8 and the reference to N2. Run **F5**, generate the schematic and repeat **F5**. Both views should show 5 V at A, 2.500 V steady state at B and about 1.579 V at B after 5 ms.

Back on the board, move the P3 end of the first jumper to P16. The measurement stays the same because P1 through P30 share a conductor. Now move that end to Q16 and generate again. The preview shows an open connection because Q is a separate rail. Cancel, then undo the jumper moves. The previous drawing stays intact throughout.

### Reading generated wiring

Follow the wires from pin to pin. A dot at a branch marks a junction. A crossing without a dot adds no connection. The generator combines jumpers and breadboard strips into the electrical connections they make. Select a net in the preview to inspect its physical jumpers. Moving a scope probe never designates a new circuit output.

On the 555 blinker, follow VIN to pins 8 and 4. DISCH joins R1 and R2 to pin 7. TIMING joins R2 and C1 to pins 2 and 6. OUT runs from pin 3 to R3, then LED_A connects R3 to the LED. Pin 5 (CTRL) has no external connection in this example. The schematic groups pins by function and keeps their physical numbers.

Older drawings keep their original layout until you choose **Generate schematic** and confirm replacement. For other layouts the router favors short paths with few bends and crossings. If a route is blocked or the search budget runs out, matching labels still join that net across the sheet. The generator checks that each original electrical group maps to exactly one distinct drawn group, including isolated contacts and probes. Catalogue identity, switch position and supply settings are retained. Simulation still uses the models and limits described in this guide.

The routing conventions were reviewed on 27 December 2026 against the [KiCad Schematic Editor manual](https://docs.kicad.org/10.0/en/eeschema/eeschema.html). The rail continuity exercise checks that physical contacts determine the result even when the existing schematic says otherwise.

<a id="live-scope"></a>
## Live oscilloscope · B5

### Watch Lab A charge and discharge

1. Open the completed Lab A build and choose **Oscilloscope**. Connect **A** to the positive input strip, **B** to the junction of the resistors and capacitor, and **Reference** to the return. The standard plan uses P3, D10 and N2. Other sockets on those same strips work too. In Schematic, use the corresponding terminals.
2. Choose **Live**. At the default **20 Hz**, the step source alternates between 0 and 5 V every 25 ms. Amber shows A. Teal shows B rising toward 2.5 V, then falling toward 0 V. One 50 ms sweep takes about one second to watch. The **High-state DC** reading is the settled result with the input high.
3. Click **Single** for a fresh 50 ms record at 5 ms/div. Drag X to 5 ms and Shift-drag Y to 25 ms. Expect about 1.58 V and 2.48 V on B. At 50 ms about 0.017 V remains. **Resume** continues from that charge. Move B to another socket on the same strip. The graph starts a new record at the current simulated time.
4. **Hold** freezes the sample clock. **Save capture** keeps the raw channels, leads, revision, settings and cursors. Change **Next 20 Hz** to **Next 50 Hz**, start **Live** and click **Compare**. The violet line is the saved B trace. ΔB at X is the current reading minus the saved reading. **Clear ref** removes the overlay. **Recall latest** restores a held record after reopening the project. Save As copies the capture folder too.
5. **Keep scope visible** keeps a smaller scope on the work surface when you change tabs or hide the panel. Drag its header to move it or its lower right corner to resize. **Detach** opens a resizable window you can move to a second monitor. Both displays use the same two cursors and sample buffer. **Dock** returns to the full controls.

### Count from zero to nine

Open the [555 and CD4026 counter](555-CD4026-counter.mrlab). Choose **Oscilloscope → Live** and compare the rising edges on A with the digit. [Wiring, drivers and display pinouts](displays.md) cover the twelve displays and nine drivers in **Components → Catalogue → Displays**.

## Blink an LED on the breadboard

For a self-running flasher, [wire an NE555P](timers.md) or open [555 DC blinker](555-DC-blinker.mrlab). An enabled 5 V DC supply runs the timer. **Oscilloscope → Live** follows it. The steps below use an externally pulsed source instead.

1. On a blank board place a **1 kΩ** resistor from **A3 to A7**. Place a green **WP710A10GD** from **B7 to B8**, anode first. Add a **5 V step** from **D3 to D8**. A constant bench supply gives steady light.
2. In **Oscilloscope**, connect A to C3, B to C7 and Reference to C8. Select **Roll**, **5 ms/div** and **Live**. The default 20 Hz input drives about 3.07 mA through the LED for 25 ms, then zero for 25 ms. At the desktop playback rate that looks like roughly one blink each second. The white rings show the latest measured voltages. The high-state DC readout stays fixed.
3. Add a **10 µF** capacitor from **E7 to E8**, positive first. Restart Live. B rises before the LED lights and the LED keeps drawing current briefly after A goes low. Try a larger capacitor to extend this delay. With a sufficiently short pulse B may never reach the LED's forward voltage.
4. **Hold** freezes the light and graph together. **Resume** continues the same circuit. **Single** freezes at the end of its sweep. In triggered mode a complete sweep can lag the circuit. The rings then move just beyond the right edge to show the current voltages. Return to **Roll** to watch the newest trace and lamp together.

During a breadboard run each visible LED follows its own forward current, including lamps outside the probed branch. Changing the camera, hiding the panel or moving a valid probe preserves the run. A circuit edit ends it. Outside live acquisition the board previews settled DC, including during F5 analysis, schematic work and recall of a historical trace. Saved traces and comparison overlays never power a changed board. The 10 µs electrical steps stay fixed. The display updates up to 30 times per second and can miss pulses shorter than a frame. Slower machines may play back more slowly.

**Rendering check, 27 December 2026.** The previous lighting scaled all three work lights with the brightest LED. With fixed lighting, a Lab A trial using a 3 mm green indicator across the capacitor drew 1.17647 mA at 15 ms and zero at 48 ms. The disconnected indicator stayed dark. To reproduce a held frame, append `--live-tick 1500` or `--live-tick 4800` to the assembly capture command (`--assembly --capture --lab-file ABSOLUTE_PATH` after Godot's `--`). The existing [fixed-step clock](https://gafferongames.com/post/fix_your_timestep/) publishes a single solution for the screen. Each lens uses a separate [ShaderMaterial](https://docs.godotengine.org/en/stable/classes/class_shadermaterial.html) so changing its power cannot affect another lamp.

### Independent scope channels

Open **Oscilloscope**. Select **Reference** and click the return socket. Select **Clip A**, **Clip B** or **Clip C** and click a signal socket. In the schematic, use the same controls on terminals. Any one channel is enough. Press **F5** for a single step or **Live** for repeated cycles. Select a clip and press **Delete** to detach it. Keyboard shortcuts are **A**, **B**, **C** and **G** for reference.

On the standard Lab A layout, try only A on P3 and Reference on N3. Add C on C10 to watch the capacitor charge. A is amber with circles, B teal with squares and C pink with diamonds. An unused, floating or isolated input has no trace. A driven socket at the reference potential draws a real 0 V line. A missing or floating reference affects every channel. Moving a probe during Live starts a fresh record and preserves the circuit state.

**Compare** overlays a shared signal, preferring B, then A, then C. The separate F7 experiment rack still uses inputs A and B.

### Acquisition controls

**Roll** scrolls as samples arrive. Click it to cycle through rising and falling edges on A, B and C. Click the adjacent voltage to set the trigger level. For Lab A try **B rise** at **1.25 V**. Triggered mode aligns complete sweeps and rolls if the selected crossing is absent. Single waits up to one extra cycle. **Restart** resets the simulated time and starts continuous acquisition. The scale buttons cycle through 0.1–10 ms/div and 0.2–20 V/div.

The frequency button cycles through 20, 50, 100 Hz, Step, 5 and 10 Hz. A new frequency restarts a running sweep. On Hold the old trace keeps its original frequency until you start Live. Only the existing step port is driven. An Extech-only circuit stays at DC. **F5** always returns to the original single-step or DC measurement. With ngspice installed, **F6** during a live square-wave experiment checks a fresh run at the same frequency. Regulated DC plus a varying stimulus uses the internal solver. The **F7** rack retains its own waveform and settings.

Moving valid probes starts a fresh record without resetting the capacitors. A wiring or rating change leaves the old trace held at its source revision. Resolve any wiring warnings, then start Live again. Acquisition itself creates no project edits. Keep the adjacent `.captures` folder for recall and [deterministic replay](projects.md#live-scope).

### How the trace is checked

Lab A has two 1 kΩ resistors and 10 µF. The resistance seen by the capacitor is 500 Ω, giving a 5 ms time constant. During each half-cycle the analytical voltage is `Vfinal + (Vinitial − Vfinal) × exp(−t / 5 ms)`. Use the previous half-cycle's ending voltage as the next starting voltage. LiveScopeTests checks four half-cycles within 1 mV of this result and 2 mV of an independent ngspice solve at selected points.

The solver uses fixed 10 µs backward Euler steps, at most 500 per desktop frame, with a time budget checked every 16 steps. A slow machine slows simulated time. The circular buffer holds just over 200 ms. Very fast edges and time constants near the sample interval need a finer model. Reviewed 27 December 2026 against [Tektronix trigger controls](https://www.tek.com/en/documents/primer/oscilloscope-systems-and-controls) and [Godot native windows](https://docs.godotengine.org/en/stable/classes/class_window.html). The desktop trial checks that the secondary view actually opens as a native window on Windows.

## DC supplies · B4

Choose **Breadboard → Power → + Extech 382260**. Click the positive socket, then the return. The new output starts off. Click a setting to type a value and press Enter. You can also prepare the first unit before placing its leads. Choose **Turn output on** to energize the virtual circuit. The panel shows the loaded voltage, delivered current and watts without requiring scope clips. Settings below the display are targets. Hover over the plugs to check polarity and connections.

Each unit has one output. Use **+ Extech 382260** again for a second unit. The arrows beside the unit number select it. **Select leads** exposes routing and lock controls. A supply remembers its settings when moved. An off output is disconnected. The simulator uses ideal leads and local sensing, so there is no cable drop between the output and the chosen sockets. Nothing connects to physical hardware.

| Range button | Adjustable voltage | Current limit |
| --- | --- | --- |
| 16 V | 0–16 V | 0–5 A |
| 27 V | 0–27 V | 0–3 A |
| 36 V | 0–36 V | 0–2.2 A |

Changing range turns the output off and reduces settings above the new maximum. The upper voltage limit (UVL) stays the same across the three ranges. Each additional instrument has its own limit. The default simulation starts at 5 V, 1 A and 36 V UVL. **CV** holds the set voltage. **CC** reduces voltage to keep current at the limit. A shorted output shows CC at zero volts. **ALM** means the settled terminal voltage exceeded UVL and the output switched off. **Reset alarm** clears the latch and leaves the output off. Correct the settings, then turn it on again. Undo, Save As and reopening preserve the instrument state.

### Try the load test

1. Start a new project. In **Components** choose the editable ideal resistor. Press **E**, enter **10** Ω, then click D4 and D9. Use the ideal resistor for this simulated 2.5 W load.
2. Place the Extech leads at A4 and A9. Turn the output on. Expect **5 V, 0.5 A, 2.5 W** in CV. Current equals voltage divided by resistance.
3. Set the current limit to **0.2 A**. Expect **2 V, 0.2 A, 0.4 W** in CC. Set the upper limit to **3 V**. The actual voltage is still below the threshold.
4. Select **27 V / 3 A**. The output switches off. Set the current limit back to **1 A** and turn on. The requested 5 V now exceeds UVL under load. Reset the alarm, set **2.5 V** and enable. Expect **0.25 A**.
5. In the simulator, add another unit at B4 and B9 and enable it. Both outputs are driving the same two strips. The panel reports a source conflict. Disable the second unit, then move its positive lead to another strip. Reuse a return deliberately or keep circuits isolated. A scope reference cannot span isolated circuits.
6. In **Oscilloscope**, clip A to E4, B to D4 and Reference to E9. Press **F5**. A steady supply gives a flat trace. Use **Power → Signal stimulus** to place a separate rising edge on its own signal net. The rack source is a separate experiment. The existing schematic and Lab A retain their step source.

### Model and evidence

The board solves each connected circuit with modified nodal analysis. Output current is positive when delivered. A voltage constraint changes to a current constraint at the configured limit. Separate islands retain separate references. Parallel source loops, reverse power into a supply and ambiguous or nonconverging solutions produce diagnostics. A board can use several DC units and one step. With a step, F5 starts from the DC bias and recomputes regulator modes as the RC circuit evolves. The panel and UVL use the settled operating point. Use [Live](#live-scope) for continuous acquisition. For a steady circuit, F6 uses ngspice to check the board at the calculated CV or CC operating point. It holds the selected modes fixed. Use F5 for combined DC and step runs.

The standalone model uses the nominal ranges in the [FLIR specification](https://www.flir.com/en-eu/products/382260/?segment=solutions&vertical=condition+monitoring). Range interlock, output enable and shared UVL follow the [Extech guide, pp. 3–6](https://assets.testequity.com/te1/Documents/pdf/extech/manuals/382260_UM.pdf), reviewed 27 December 2026. The manual also lists adjustment margins outside the nominal ranges. The simulator uses nominal endpoints, an explicit reset and simplified readouts. It omits remote sense wiring, master/slave sharing, supply dynamics, meter error, thermal shutdown and ripple. [Automation](projects.md#power-supply-edits) provides the same controls.

## Parts catalogue · B3

Open **Breadboard → Components → Catalogue**. Choose a family above the quick picks, or search all families with **LED**, **330 ohm**, **10 uF**, **14 pin**, **blue** or an order number and press Enter. Use **Prev** and **Next** within results. **Reset** restores the six quick picks. The top view marks pin 1 in amber.

### Choosing both sockets

Click **Place on board**, then choose two free sockets for a resistor, capacitor, diode or LED. The green preview follows the second socket. Try **P5 → A10** and **C10 → N8** on an empty board to reproduce the diagonal spans from Lab A. Place the positive lead first for a capacitor and the anode first for a diode or LED. Click a different second socket if the first choice fails. Esc cancels. Drag a lead to move just that end. Drag the body to translate the pair. Reverse swaps the pins. R rotates a seated part around its first lead where the grid permits. Check the strip as well as the span. F14 through J14 already share one conductor.

The drawn body stays the same size as the leads change. Old adjustable resistors use the 6.3 × 2.4 mm CFR-25 outline, and adjustable capacitors use the 5 × 5 mm KS-A outline. These are representative packages for the ideal parts. They retain their original values and identities. No journal rewrite is required. A typed value that cannot be represented by the standard bands has no bands. The original green plan and fitted parts share the renderer.

The catalogue checks projected body clearance, minimum formed span and conservative lead reach. The maximum span reserves 6 mm of each lead for insertion and bends. Radial bodies rise as the leads spread. The clearance test permits a raised radial body over a lower axial body. Stock clearance uses a rotated rectangle for the axial body. Legacy placements retain their original validation rules. This is a fit estimate, without metal strain or full wire collision analysis.

Chips and switches bridge the center gap. Start on F and extend right, or turn 180° and start on E extending left. The complete footprint moves together. Select **Reroute** for another anchor. Hover for contacts and connections. **Project parts** returns to the installed list and editable ideal components.

### Catalogue sources and model checks

Reviewed 28 December 2026. The offline catalogue contains **19,879** simulated order codes across sixteen groups, plus 117 layout-only entries and 49 references. See [the 555 example and support levels](timers.md). Many parts share a body and a model. The total includes different values, voltage ratings and tolerances. Manufacturer ordering tables define these variants. Stock, lifecycle and availability of each combination are unverified. Distributor spot checks include [KEMET at DigiKey](https://www.digikey.com/en/products/detail/kemet/C315C100J5G5TA/6562319), [onsemi at DigiKey](https://www.digikey.com/en/products/detail/onsemi/2N5064G/918224), [Vishay at Mouser](https://www.mouser.com/en/ProductDetail/Vishay-Semiconductors/1N4007-E3-54?qs=N4vtoAxH%2FSppeqF1vKPe4w%3D%3D) and [TCST2103 at Mouser](https://au.mouser.com/en/ProductDetail/Vishay-Semiconductors/TCST2103?qs=%2Fjqivxn91cc%252BOKE9BUKCsA%3D%3D).

Open **Components → Catalogue** in either view. Search for an order code or a value with units. **100 nF X7R** and **0.1 µF X7R** give the same results. Click **Datasheet** to open the manufacturer's document online. Choose **Place on board** for the physical package, or **Place on sheet** for the symbol. Package sizes use nominal dimensions or conservative envelopes, with illustrative lettering and internal details. Each group has a defined behavioral approximation for experimenting with a circuit.

- **16,794 radial ceramics** follow [KEMET C1049](https://content.kemet.com/datasheets/KEM_C1049_GOLDMAX_C0G.pdf) and [C1050](https://content.kemet.com/datasheets/KEM_C1050_GOLDMAX_X7R.pdf), ordering key, dimension table and tables 1A/1B. C315/317/318 and C320/322/323/328 use maximum body envelopes, 2.54 or 5.08 mm spacing and matte tin bulk codes. The selection stops at 2.2 µF and observes the table-specific omissions and tolerance restrictions. The circuit uses nominal capacitance without voltage, frequency, thermal drift or ESR. Either end may be positive.
- **22 rectifiers** span [1N400x](https://www.vishay.com/docs/88503/1n4001.pdf), [1N493x](https://www.vishay.com/docs/88508/1n4933.pdf), [UF400x](https://www.vishay.com/docs/88755/uf4001.pdf) and [Schottky 1N581x](https://www.vishay.com/docs/88525/1n5817.pdf). The DC approximation uses a knee and resistance fitted to the 1 A forward limit. Reverse recovery and surge are outside the model.
- **71 Zeners** use [BZX55](https://www.vishay.com/docs/85604/bzx55.pdf) and [1N4728A–1N4761A](https://www.vishay.com/docs/85816/1n4728a.pdf). The reverse segment reaches rated voltage at the table test current with an estimated 1% slope over that current range. Try BZX55C5V1-TAP with the band at the positive side of a 10 V source through 1 kΩ and the other end at the return. Expect about 5.10 V.
- **15 op-amps** use TI [LM358 family](https://www.ti.com/lit/ds/symlink/lm358.pdf) PDIP-8 and [LM324 family](https://www.ti.com/lit/ds/symlink/lm324.pdf) PDIP-14 maps. Each amplifier has gain 100,000, a 50 Ω output stage and nominal unloaded swing from 5 mV above the negative rail to 1.5 V below the positive rail. Use 3–30 V and stay within the input common-mode range. The simplified model omits input bias, offset, supply idle current, slew rate, bandwidth and overload protection. Unconnected sections do not drive a signal.
- **Ten optical devices** include seven [VO617A](https://www.vishay.com/docs/83430/vo617a.pdf) minimum current transfer ratio bins and three [TCST](https://www.vishay.com/docs/81147/tcst2103.pdf) slot sensors at typical transfer. The input LED uses a 1.05 V knee plus 5 Ω. The optically controlled collector current is limited by a 50 Ω saturation branch. The returns stay electrically separate. Delay, continuous beam position and leakage variation are omitted.
- **Four thyristors** use [onsemi 2N5060G, 61G, 62G and 64G](https://www.onsemi.com/download/data-sheet/pdf/2n5060-d.pdf). The formed TO-92 leads spread from 1.27 to 2.54 mm. Place K, gate and anode along a row. F5 and Live use a 0.8 V / 200 µA trigger and 5 mA holding threshold with a 0.85 V + 0.5 Ω conducting approximation. A new run resets the latch. F6 reports the unsupported stateful model. Turn-off timing, temperature and dv/dt are omitted.

- **2,398 resistors** include the original Yageo part and 2,397 Vishay family codes. [Vishay 28766](https://www.vishay.com/docs/28766/mbxsma.pdf), pages 3–6 and 13, defines the E24 and E96 series, ±1%, ±50 ppm/K, order fields and package limits. MBA0204, MBB0207 and MBE0414 use the common 1 Ω to 10 MΩ range. CT packing applies to the first two, C1 to the third. The codes follow the manufacturer's tables. They have not each been confirmed against a distributor listing.
- **62 radial electrolytic capacitors** include 33 [Panasonic KS-A](https://media.digikey.com/pdf/Data%20Sheets/Panasonic%20Corporation/KS-A_Series_DS.pdf), 26 [Rubycon MH5](https://www.rubycon.co.jp/wp-content/uploads/catalog-aluminum/MH5.pdf) and three Würth Elektronik parts. The simulator uses nominal capacitance, checks polarity and omits leakage and ESR.
- **13 switches** use [Omron B3F](https://components.omron.com/us-en/datasheet_pdf/A070-E1.pdf) plunger heights, colors and operating forces. The model uses ideal contacts.
- **The original four HC chips** implement [NAND](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf), [AND](https://www.ti.com/lit/ds/symlink/sn74hc08.pdf), [OR](https://www.ti.com/lit/ds/symlink/sn74hc32.pdf) and [XOR](https://www.ti.com/lit/ds/symlink/sn74hc86.pdf). Compare the [SN74HC00N reference photo](https://www.digikey.ca/en/products/detail/texas-instruments/SN74HC00N/277209) with the N package drawing 4040049/E in TI's data sheet. The illustration shows 16 pins. Use the **14-pin** column, 18.92–19.69 mm long, 6.10–6.60 mm wide and at most 5.08 mm above the seating plane. The model uses 19.3 × 6.35 mm, top at 4.3 mm, seven leads on each side, 1.42 mm paddles, 0.46 mm stems and 0.25 mm stock. The notch faces pins 1 and 14. Mould draft, notch depth and lettering are illustrative.
- **Three switching diodes** include [1N914TAP](https://www.vishay.com/docs/85622/1n914.pdf) and [1N4448TAP](https://www.vishay.com/docs/81858/1n4448.pdf) alongside the original diode. They share the same simplified switching model.
- **21 Kingbright LEDs** include [3 mm](https://www.kingbrightusa.com/images/catalog/spec/WP710A10ID.pdf) and [5 mm](https://www.kingbrightusa.com/images/catalog/SPEC/WP7113ID.pdf) diffused red, green and yellow types, plus clear [blue](https://www.kingbrightusa.com/images/catalog/spec/wp7113qbc-d.pdf) and [white](https://www.kingbrightusa.com/images/catalog/SPEC/WP7113QWC-D.pdf) 5 mm parts. The additional clear types include [WP7113GC](https://www.kingbrightusa.com/images/catalog/SPEC/WP7113GC.pdf) and [WP710A10QBC/D](https://www.kingbrightusa.com/images/catalog/SPEC/WP710A10QBC-D.pdf). The flange flat marks the cathode. The clear or diffused lens surrounds a reflector, die and bond wire. Each lit LED creates a colored shadow-casting light at the die in addition to the work light. Light falloff, scattering and apparent brightness are illustrative, without calibrated luminous intensity. Brightness follows [instantaneous forward current during Live](#blink-an-led-on-the-breadboard) and the settled DC point during editing. The diode model uses a 10 Ω slope through the documented typical voltage at the test current. Current and reverse limits are checked at run time.

### Finding the blue capacitor

In **Components → Catalogue**, type **1 µF blue** or **1uF can** and press Enter. **1 µF** shows both packages. Blue cans are polarized electrolytics and yellow blocks are nonpolar ceramics. The colors identify the simulator models. Real sleeve colors vary. When placing a can, click the positive socket first and the negative (striped) side second.

The [555 counter example](displays.md) puts C1 between A8 (+) and N6 (−). A8 to N8 also works when N8 is free because both return sockets share the same rail. Both sizes fit either way. In a 60,000-step test, replacing the ideal 1 µF capacitor with either size preserved all three scope traces and all eight display currents.

The short **50MH51MEFC4X5** is 4 mm in diameter and 5 mm high, with a 1.5 mm lead pitch. The MH5 series is discontinued. The taller alternatives are 5 mm in diameter and 11 mm high, with a 2 mm pitch. Choose [860010672005](https://www.we-online.com/components/products/datasheet/860010672005.pdf) or [860020672005](https://www.we-online.com/components/products/datasheet/860020672005.pdf) for 50 V, or [860010772005](https://www.we-online.com/components/products/datasheet/860010772005.pdf) for 63 V. These four 1 µF parts have ±20% tolerance. The straight-lead MH5 size table and Würth drawings were reviewed on 28 December 2026.

### Logic and transistor experiments

Reviewed 27 December 2026 against manufacturer pin diagrams, packaging addenda and electrical tables. Use **Components → Catalogue** on either the breadboard or the schematic. The **Chips** group now has 225 order codes. Other new groups are **Transistors** (63), **MOSFETs** (59), **Regulators** (16) and **Drivers** (3). Search retains exact order numbers. The **Datasheet** button opens the source document for the selected part. Availability varies.

**Try a transistor switch.** Put **2N3904BU** at B10. The leads run E, B, C from B10 to B12. Add an enabled 5 V bench supply from D17 to D10. Place a 1 kΩ resistor from E12 to E17 and a 10 kΩ resistor from E5 to E11. Apply a 5 V step from D5 to E10. Probe C12 with the reference at D10. The collector starts near 5 V and falls to about 0.07 V as base current turns the transistor on. Click **Generate schematic** and compare the traces. **BC547BG** has its emitter and collector at opposite ends compared with 2N3904BU. Turn it 180° and start at B12 to reuse this wiring.

**Try a decoder.** Place **SN74HC138N** at F10. Connect a 5 V step P1 to N1. Wire B10 and I15 to the positive rail. Wire I17 and I10 through I14 to the negative rail. Probe D11 and D12 relative to N1. The selected output is low. Move I10 from low to high to select the other output. A slash before a pin name denotes active low.

| Family and primary sources | What the model does |
| --- | --- |
| TI 74 series and CD4000, including [HC138](https://www.ti.com/lit/ds/symlink/sn74hc138.pdf), [HC283](https://www.ti.com/lit/ds/symlink/cd74hc283.pdf), [CD4023](https://www.ti.com/lit/ds/symlink/cd4023b.pdf) and [HC245](https://www.ti.com/lit/ds/symlink/sn74hc245.pdf) | PDIP-14, 16 and 20 with 2.54 mm pitch and 7.62 mm rows. Rail-level combinational gates, multiplexers, decoders, comparator, adder, encoder and buffers. Each resolved output drives a rail through a family resistance estimate. Disabled and indeterminate outputs are undriven. Open outputs need an external pull-up. Use direct supply rails or driven logic outputs for inputs. The solver evaluates states at the high endpoint. Analog thresholds, Schmitt hysteresis, timing, weak pull-up sensing and sequential state are outside this model. |
| [onsemi 2N3904](https://www.onsemi.com/download/data-sheet/pdf/2n3904-d.pdf), [BC547](https://www.onsemi.com/download/data-sheet/pdf/bc546-d.pdf) and [TIP120](https://www.onsemi.com/download/data-sheet/pdf/tip120-d.pdf) | NPN and PNP with base loading, representative fixed gain, cutoff and saturation, including a higher knee for Darlingtons. Actual gain varies with current and temperature. Reverse operation, breakdown and storage time are omitted. |
| [2N7000](https://www.onsemi.com/download/data-sheet/pdf/2n7000-d.pdf), [FQP12P20](https://www.onsemi.com/download/data-sheet/pdf/fqp12p20-d.pdf), [FQP27P06](https://www.onsemi.com/download/data-sheet/pdf/fqp27p06-d.pdf), [IRF540](https://www.vishay.com/docs/91021/irf540.pdf), [STP55NF06](https://www.st.com/resource/en/datasheet/stp55nf06.pdf) | Enhancement N and P channels. A square-law approximation uses a representative threshold and low-voltage slope from on-resistance at 10 V gate drive magnitude. The body diode is a separate junction. A floating gate defaults off. No gate charge, avalanche or thermal simulation. |
| [ST L78](https://www.st.com/resource/en/datasheet/l78.pdf), [L79](https://www.st.com/resource/en/datasheet/l79.pdf), [TI LM7800](https://www.ti.com/lit/ds/symlink/lm7800.pdf), [ULN2003A](https://www.ti.com/lit/ds/symlink/uln2003a.pdf) | Positive and negative fixed outputs with estimated 2 V dropout and 50 mΩ output resistance. Seven Darlington sinks with input resistors and clamp diodes to COM. No stability, thermal shutdown or overload dynamics. |

For source review, check the exact order code inside the linked document. A filename alone can be misleading. The onsemi file named fqp16n25c-d.pdf describes the insulated FQPF16N25C. The catalogue excludes that entry. FQP12P20 uses the TO-220 case and its own electrical model.

The TO-92 body uses a flat face, 1.27 mm leads formed to 2.54 mm, and a nominal 4.83 × 3.69 × 4.825 mm envelope. The TO-220 uses a nominal 10.16 × 4.5 mm section with a 15.5–15.6 mm tabbed height and 3.7 mm mounting hole. Individual case tolerances, tin finishes, bends, and tab connections outside the three pins are omitted. Consult each linked outline for fabrication. Pin order takes precedence over a similar package name.

**Lighting check.** Compare a clear WP7113GC with 220 Ω in series at 5 V and below the forward knee. The powered model adds a concentrated die highlight, a bright dome and a broad halo. Its own point light casts shadows and mixes with neighboring lights. The ambient, key and fill lights stay at 0.44, 0.79 and 0.29 throughout the run. The shader uses the unshaded colour output for lens glow. This keeps the dome visible even when the material bypasses lighting. The glow illustrates current without a photometric calibration. A second comparison at about 1.18 mA through a 3 mm green indicator found the original square-root mapping too dim to read against the work light. The display now uses the square root of 1.2 × I / (3 mA + I), capped at full brightness. This lifts the low-current highlight while retaining exact darkness at zero and the same 15 mA ceiling. The circuit equations and scope readings are independent of this display curve.

**Regression checks.** SemiconductorTests checks an electrical vector per logic order code and each new three-lead part and driver in both views. Dedicated tests exercise high-side and low-side switching, decoder select, load current and regulator dropout. These checks validate the documented approximations. They cannot establish agreement with physical samples across their operating range.

**Try a voltage follower.** Seat LM358P at F10. Supply 5 V from A10 to J13 with an enabled bench supply. Connect H10 to H11 for negative feedback. Use a 1 V step J12 → H13. Clip A at I10 and the reference at I13. Expect 1 V. A 5 V step clips near 3.5 V. Test the same connections with **Generate schematic**.

**Interrupt a beam.** Place TCST2103 at F10. Keep both flanges clear by using rows J and A. Use a 5 V step J4 → J11, a jumper I4 → I5 and 1 kΩ J5 → J10. Add an enabled 5 V bench supply A5 → A10, a jumper B5 → B6 and 4.7 kΩ A6 → A11. Clip A at A11 and reference at A10. Run F5 with the slot clear, select the sensor and block the beam, then run again. Expect about 1.31 V clear and 5 V blocked. For an isolated VO617A-3, swap the collector and emitter connections. See `ExpansionTests.cs` for the exact circuits, the SCR gate pulse test and the board-to-sheet agreement checks.

**Latch a lamp.** Place 2N5064G at B12, a 5 V enabled supply A19 → A12 and a 1 V gate step C13 → C12. Fit a WP7113GC LED E15 → E14 and 330 Ω D15 → D19. Probe A at C13, B at C14 and reference at C12. In **Live** at 20 Hz, A drops to zero after 25 ms. B stays near 0.85 V because the load still carries enough current to hold the SCR on. Replace 330 Ω with 2.2 kΩ and restart. Check B again after the gate pulse ends.

**Try a red LED.** Place MBB02070C3300FCT00 (330 Ω) at A3 → A7 and WP710A10ID at B7 → B8. Connect a simulated 5 V step D3 → D8. Clip A at D3, B at B7 and reference at D8. Run the build. Expect about 1.89 V on B. Reverse the LED and compare.

**Unpowered chips and the scope.** A 14-pin HC logic chip without a modeled supply across pins 14 and 7 contributes no output drivers. A disconnected spare part has no source. Neither stops the live scope or F5 from measuring the powered RC circuit. Lab A with a spare U1 should still show 5 V at P3 and a rise to 2.5 V at C10 relative to N3. A floating probe has no defined voltage. Only that channel goes blank unless the reference itself is floating. A generated schematic retains spare components and their probe points. Fully disconnected islands stay out of the solve in both views. An external pull resistor can still determine a voltage at an undriven output. Phantom powering and protection diodes are outside this model.

### Five reference parts

The first five through-hole models use catalogue version 1. Sources and drawings were checked on 27 December 2026. The interactive geometry uses nominal dimensions or the stated envelope, with stylized markings. Socket patterns for flexible leads reflect the simulated 2.54 mm grid. The model checks socket occupancy and rectangular body clearances in plan view. It does not predict lead stress, insertion force, variation between manufactured samples or every possible collision between flexible wires.

| Group and source | Package and identification | Model and check |
| --- | --- | --- |
| Capacitors · [Panasonic ECEA1EKS100](https://industrial.panasonic.com/ww/products/pt/aluminum-cap-lead/models/ECEA1EKS100) | Polar KS-A, 5 mm diameter × 5 mm, 2 mm lead spacing formed to 2.54 mm. Pin 1 positive, stripe negative. | Nominal 10 µF ±20%, 25 V. Ideal capacitance. With 1 kΩ in series on a 5 V step, expect about 3.16 V at 10 ms. Reversed DC bias raises an error. |
| Chips · [TI SN74HC00N](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf) · [mechanical drawing](https://www.ti.com/lit/ml/mpdi002c/mpdi002c.pdf) | PDIP-14. Model body 19.3 × 6.35 mm, height 4.3 mm. Rows 7.62 mm apart, 2.54 mm pitch. The notch faces pins 1 and 14. | Power pin 14 at 2–6 V, return 7. Gates 1,2 → 3 and 4,5 → 6 and 9,10 → 8 and 12,13 → 11. A NAND output is low only with both inputs high. Wire every input directly to a rail or another driven gate. |
| Diodes · [Vishay 1N4148-TAP](https://www.vishay.com/docs/81857/1n4148.pdf) | DO-35, 3.4 × 1.75 mm envelope, leads formed to 7.62 mm. Pin 1 anode, band on cathode K. | 75 V reverse, 300 mA continuous forward absolute limit. Teaching approximation of 0.65 V plus 10 Ω above the knee with 1 GΩ shunt. Expect about 0.693 V across the conducting diode with 5 V and 1 kΩ in series. |
| Resistors · [Yageo CFR-25JB-52-1K](https://www.newark.com/yageo/cfr-25jb-52-1k/res-1k-0-25w-axial-carbon-film/dp/49AK4870) · [CFR drawing](https://www.mouser.com/datasheet/2/447/Yageo_08272021_CFR_Series-2530393.pdf) | 6.3 ±0.5 mm by 2.4 ±0.2 mm, 10.16 mm formed span. Brown, black, red, gold. | Ideal 1 kΩ, ±5% nameplate, 0.25 W. Either direction gives 2.5 V in an equal pair across 5 V. |
| Switches · [Omron B3F-1000, p. 4](https://components.omron.com/us-en/datasheet_pdf/A070-E1.pdf) | 6 × 6 mm body, 4.3 mm tall. Drawing pitch 4.5 × 6.5 mm formed to 5.08 × 7.62 mm in this simulation. | Normally open, 3–24 V DC at 1–50 mA resistive load. Pins 1 and 2 are permanently paired, as are 3 and 4. **Press** holds the button down until **Release**. Run again after each change. |

**Try a switch.** Start a blank project. Place the switch at F7 and the catalogue resistor at G9, both unrotated. Add the 5 V step from D7 to H13. Clip A to D7, B to D9 and Reference to H13. Run with F5. B should read 0 V. Select the switch, choose **Press**, then F5. B should read 5 V. Release it and run again. Try placing a second switch on F9 to see the occupied socket message.

**Model boundaries.** The circuits above are calculated examples covered by automated tests. The built-in solver uses static logic levels with a nominal 25 Ω driver. Unresolved gates remain undriven. Conflicting output drivers are rejected. It omits propagation delays, analog thresholds, output load effects on downstream logic and contact bounce. DC checks cover the catalogue capacitor, resistor and diode. Limits are not a complete protection model. There is no tolerance sampling, leakage model for the capacitor, diode recovery or thermal simulation. F6 can check the same reduced deck in ngspice. For chips and diodes use F5 or F6 on the board. The separate rack supports linear circuits. The **Datasheet** button needs internet access. Part records, original model code and project replay work offline. Vendor documents remain with their owners and are linked only.

## Free play · B2

Choose **File → New Project** (Ctrl+N), enter a unique name and press Enter. The default Compact option gives you an empty board and drawing in a separate file. You can also continue an existing board. **File → Open Project** (Ctrl+O) lists the projects in the current folder. **File → Save As** switches to an independent named copy, including the drawing, values, board, history and saved measurements. **Save** writes the current project. **File → Project Properties** shows the open file, ID and saved items. The exercise checkpoint under Learn is a separate operation. See [project ownership and recovery](projects.md).

**Breadboard** and **Schematic** share the window. Use **Ctrl+Tab** to switch. Select a placed component before switching to find its counterpart. The two views have independent probes and readings. Move the divider at the left edge of the panel to resize it. **Panel** hides it or brings it back at the previous width. Both canvases expand into the available space. Width and tab belong to the window session, survive Open and Save As, and reset on restart. They create no project revisions.

| Right panel | On the breadboard | On the schematic |
| --- | --- | --- |
| Power | Add DC supplies or a step. Choose positive and return sockets. Rack settings opens the separate instrument experiment. | Add a step source. Select its row, then Edit value. |
| Components | Add a 10 µF capacitor or 1 kΩ resistor, or pick an unplaced part from the drawing. Click two sockets. Press E to edit board-only values. Select an installed part to move, rotate, reverse, reroute, lock or remove it. | Place symbols or select a listed part to center it and edit its properties. |
| Jumpers | Choose a color, then **Add jumper** or **W**. Click two sockets per wire and press Esc to finish. | Use **Wire** for schematic connections or switch back to inspect physical jumpers. |
| Oscilloscope | Attach Reference and any of Clip A, B or C to sockets. Run measures the occupied contacts. | Bind the probes to terminals. Run measures the drawing. |

The short menu bar keeps the project name visible. **Edit** contains undo and redo plus actions for the active editor. **View** contains orientation, fit and panel controls. **Tools** opens independent verification (F6), the instrument rack (F7), logic (F8), PCB (F9), library (F10), firmware (F11) and the computer (F12). **Learn** contains Lab A, the exercise overview, checkpoint and restore on the board. In Schematic, use **Lesson** to show or hide the guided notes. Only implemented commands appear.

**F5** selects Oscilloscope when the panel is open. When it is hidden, reopen it and select Oscilloscope to see the result. Drag a cursor to read a sample. **Shift** selects Y. The DC meter shows the settled voltages. Rack settings apply to the selected rack experiment. Inspect its target before changing a waveform. The normal project source remains a step.

For a first build, choose **Start Lab A → Apply all → Run board**. A is the 5 V input and B approaches 2.5 V. A capacitor stores energy in its electric field, with charge related to the voltage across its terminals by Q = CV. A single step produces one charging curve. Use the [repeating square-wave exercise](getting-started.md) to watch charge and discharge. The [worked lab](labs.md#rc-bench) explains the time constant.

### Build a voltage divider entirely on the board

Start a new project. Use **P** for the overhead view and hover to read socket addresses. For each row, click the control first, then the two holes. There is no stock counter. Add each new part using its **+** button. Selecting an existing row inspects or places that specific part.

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
- **Wires** Pick a labeled swatch or enter a six-digit RGB color in Custom. The current color stays selected for the session. Use the board or list to select a wire, then **Recolor 1 wire**. Check multiple rows to recolor a batch. A batch is one undo step. Click Clear to clear the batch. Unlock a wire before changing it. Reroute retains insulation. Each new wire shows a live preview after the first click.
- **Measurements** Painting, undoing paint and redoing paint preserve the validity and original revision of a live reading. Moving either end or editing a rating makes that reading historical. A disconnected board saves normally. The scope needs an enabled supply or step, DC return paths and all three clips. Address any run blockers and press F5 again.
- **Design intent** Free placement never creates or moves schematic symbols. A board without a drawing has no target comparison. With a drawing, extra physical parts receive BOARD_ONLY diagnostics and still count in the measured network. Automatic repair stops before replacing them. Use [Generate schematic](#generate-a-schematic) to review a new drawing.

### Keep the bench predictable

- The native window uses the available screen width. Select a component or jumper and press **F** to center it and orbit around it without changing the zoom or angle. Wheel zoom centers on the pointer, Shift gives smaller increments, middle drag pans, and **0** fits the board. Inspect the edge at 0° with **V**, the underside with **Shift+F** and the square grid from above with **P**. The physical step stays 2.54 mm.
- The work light stays fixed to the bench as you orbit. For a quick check, follow the capacitor and jumper shadows on the 555/CD4026 counter from 85.5° into Top view, then zoom in on a lead near the edge. The case, leads and jumpers continue to cast shadows. A component can hide its own shadow from some angles.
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

Use the [B4 DC supplies](#dc-supplies--b4) for regulated power. Keep future battery and signal generator models distinct from DC instruments.

Keep A, B, C and reference visible on the board while editing. Allow the scope to remain pinned beside another tab, resize or detach it, run continuously in simulated time, trigger, hold, capture once, compare traces, adjust scales and inspect cursor values. Retain the [rack](instruments.md) for deeper investigation. Show the circuit, revision, timebase and acquisition state. Editing a real connection should clearly mark old results as held. Continuous RC simulation should preserve capacitor state between time steps.

### From board to drawing and back

Keep one project with stable part and pin identities, separate physical and symbolic layouts, and explicit electrical intent. A drawing may describe a goal while the physical build contains an error. Running either view must say which one it measured.

1. **Generate schematic** reads actual socket occupancy, five-hole strips, continuous rails, jumpers and device pin maps. Derive connected nets, preserve disconnected islands and map probes. Place readable symbols, power and ground, route wires and label junctions. Preview the result alongside the board. Retain traceable links from drawn nets to physical paths.
2. **Generate breadboard** maps symbols to compatible parts, reserves valid sockets, checks spans, polarity, body clearance and continuous rails, then routes jumpers. Keep locks and manual edits. Show the green proposal with specific explanations for anything that cannot fit. Allow hand changes, one step or all, and undo as a group.
3. **Compare and synchronize** reports additions, changed values, opens, shorts, ambiguous matches and conflicts. Ask which changes to apply and in which direction. Keep manual symbol positions and routes where possible. Never silently rewrite a target drawing to agree with a mistaken wire. Compare connectivity and measurements after round trips.

Extend the same selection and inspection model to [layered PCB views](workspaces.md), footprints, via spans, flip and depth controls, logic truth tables, programmed devices and the [Bench-8 computer](computer.md). Eventually a reusable assembly can span several boards, cables and instruments.

### AI and verification

Every electrical operation must be accessible through a typed internal API and, where useful, CLI and MCP. The assistant should inspect the same project, propose placements, explain differences, edit and measure through the same validation as manual input. Use project IDs, expected revisions, bounded previews, explicit commits and undoable batches. Return part IDs, affected pins, before/after nets, warnings and solver limits. Keep the workflow fully usable offline. See [existing assembly operations](assembly.md) and [project commands](projects.md). Future catalogue, color, source and conversion operations need equivalent tests before release.

B2 adds [board-first project edits](projects.md#board-first-edits) and preserves the window-local B1 layout. The Godot assembly trial drives real menus, tabs, the divider, scope cursors and component picking. The project trial uses the File menu to copy and reopen a drawing and board, then builds the three-wire divider and checks the reading after recoloring, rerouting and reopening both copies. Run [the integration suite](getting-started.md) for both paths. The [roadmap](../ROADMAP.md#build) lists exit demonstrations for later work.
