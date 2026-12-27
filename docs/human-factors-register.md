# Human factors register · B9

[Overhaul and validation plan](human-factors.md) · [Roadmap](../ROADMAP.md)

This is the 27 December 2026 baseline for revision `4ac84ee`. These 37 entries describe the inspected version, including the eight earlier module and bench findings. Check the [delivery log](human-factors.md#p0) for current behavior. Priority reflects impact and recoverability. The initial assessment does not establish frequency or participant success rates.

## Projects & learning

### P01 · P1 · There is no in-app recovery path after a bad startup file

Windows · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/Lab.cs#L47)

Open a deliberately malformed test project with an intact backup. The app reports INVALID_PROJECT, suggests closing other copies or using the CLI and disables normal input. The packaged recovery command restored the disposable backup byte for byte.

**Risk** — One bad last-opened file can block access to other healthy projects through the usual shortcut.

**Change** — Keep New, Open another project and Retry available. Validate the backup and offer Restore as copy. Give busy files and unreadable files different remedies.

**Retest** — Start with a busy file, a broken file with a valid backup and one without. Reach a healthy board without a terminal or overwriting the failed original.

### P02 · P1 · Open recent is the only visible project browser

Windows · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ProjectDialog.cs#L31)

Open Build. Project commands sit below board generation and synchronization. Ctrl+O lists files in the current project folder, sorted by write time. The five packaged example projects passed inspection on copies, but they live in a separate folder.

**Risk** — Someone who saved a board, received a file or wants to try Byte must know where the app looks. “Recent” suggests a history that the list does not represent.

**Change** — Group New, Open, Save and Save As at the top. Add Browse, a folder indicator and a read-only Examples list that opens editable copies.

**Retest** — Find an older project, a file outside the folder and the shipped Bench OS example from inside the app. Confirm that the source files remain unchanged.

### P03 · P1 · Save means different things in different windows

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/StationInput.cs#L337)

Compare Ctrl+S on the bench, in the F7 rack and in F11. The commands save the project, archive a study and save source respectively. Learn offers Save exercise, the dock offers Save capture, PCB offers Save A/B and the computer offers Store.

**Risk** — A familiar shortcut can create a record the user cannot find, or leave a draft outside the saved material they expected.

**Change** — Use explicit object names and show the destination in the confirmation. Add one project view of captures, studies, exercise checkpoints, code and board versions. Explain which edits were already saved.

**Retest** — After each save, the user can predict what survives restart, find it again and tell what Save As includes.

### P04 · P2 · The first two socket clicks leave room for guesswork

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/BuildDock.cs#L150)

The board says “Choose two sockets” and explains shared strips. The blank sheet also shows movement and edit gestures along the bottom. The board offers Start Lab A and fixed camera views but leaves the details of lead order and camera gestures to discovery.

**Risk** — A learner can try dragging a catalogue item, click twice on one strip, or enter an exercise just to learn the controls.

**Change** — Keep the open bench. Show a short contextual prompt in the existing side panel, a first-lead marker and a discoverable Controls sheet. Include mouse, touchpad and keyboard alternatives.

**Retest** — With no manual, place a resistor between two different strips, orbit, recover the view and remove it. The prompt disappears when no longer needed.

### P05 · P2 · Three places to look for reusable items

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ModuleViewPanel.cs#L31)

Components → Catalogue offers real parts, F10 opens blueprints and Ctrl+M opens modules. The blueprint screen also has a Boards filter and a Module library button. A circuit in F10 can place a block on the schematic. A module can create whole boards.

**Risk** — A user searching for a previous breadboard may browse schematic blocks instead, or expect a part to appear on the wrong surface.

**Change** — Provide a common Find entry with task names “Parts to place”, “Saved boards and modules” and “Circuit blueprints”. Show the destination next to each primary action.

**Retest** — Give a user a real resistor number, a saved board title and a schematic divider. They can find all three and predict what Place will create.

### P06 · P1 · Save As can separate the desktop from an attached assistant

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/docs/projects.md#L146)

The project contract switches the desktop to the new file after Save As. A CLI or MCP connection stays bound to the original path. Both projects retain revision numbers. The bench can report an external edit without a detailed, persistent explanation of what changed.

**Risk** — An operator who occasionally uses an assistant could ask for a change to the wrong copy. Identical revision numbers alone cannot distinguish the projects.

**Change** — Show the current project name and short identity after copying. When automation is in use, tell the user which copy the connection targets. Offer an external-change summary and a manual way to inspect or undo it. Keep all ordinary workflows independent of AI.

**Retest** — With two disposable copies, confirm the target name and identity before an external edit. Switch between them, inspect the change, and complete the same task manually with no client connected.

## Build & schematic

### B01 · P1 · The active tool can change or disappear during navigation

Handler · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/LinkedBoards.cs#L19)

Open the module library from the schematic and cancel. The first Esc reaches Linked boards. The second reaches Breadboard. The entry handler also closes the plan and drops live acquisition. The circuit itself remains intact.

**Risk** — A temporary look at the library feels like abandoning the task. A disappearing green plan can look like lost components.

**Change** — Remember the origin and selection. Restore the previous view directly on cancel when no field is active. Preserve the plan and make a paused acquisition explicit.

**Retest** — Open and cancel from a schematic, a green preview, a running scope, the board map and F10. Return to the same context with no project edit.

### B02 · P2 · The two placement methods need different instructions

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/BuildDock.cs#L98)

Project components shows ideal capacitor and resistor buttons alongside Catalogue. Ideal parts use two socket clicks. A real package uses a pin 1 anchor and rotation, with fit constraints. The installed list prioritizes long model numbers over nominal values.

**Risk** — A beginner can misread a rejected fit as a bad component or repeatedly open Inspect to compare values.

**Change** — Display the part type, value, package and pin 1 marker before placement. Show the next click, fit reason and a legal example socket. Preserve part numbers and the hover comparison.

**Retest** — Place both a generic resistor and a real package. Intentionally start a chip on the wrong row and correct it from the on-screen guidance.

### B03 · P2 · The jumper row’s plus sign has two plausible meanings

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/BuildDock.cs#L117)

On Jumpers, + Add jumper starts wiring. A separate + on each existing wire marks it for recoloring. Color names are visible for placed wires, while several palette choices use hue alone. Black against the dark panel is especially faint.

**Risk** — A user may start another wire while trying to change one, or pick the wrong color without seeing the name first.

**Change** — Replace row plus signs with checkboxes. Display a selected count and an action such as “Recolor 2 wires”. Add accessible names and a light outline for dark swatches.

**Retest** — Select two existing wires and recolor them without adding a wire or moving either endpoint. Repeat using keyboard navigation.

### B04 · P1 · A comparison warning looks like a failed simulation

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/BenchPanel.cs#L267)

In the repair view, a valid 5 V result appears beside OPEN / C1.1, one difference and zero run blockers. The drawing and the occupied sockets can legitimately disagree. A green plan can overlap the actual parts.

**Risk** — The user may discard a useful experiment or try to fix a circuit that is behaving exactly as wired.

**Change** — Separate “This board can run” from “Differs from drawing”. State which circuit produced the trace. Offer Locate, Show intended wiring and Preview repair in that order.

**Retest** — Reproduce the misplaced jumper. A learner can point to the occupied and proposed holes, explain the changed output and return to the original without guessing.

### B05 · P1 · Synchronize points to two different components at once

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/SyncPanel.cs#L187)

In the reverse build, R1 is selected and its sockets are circled. The advice below asks for C1. The proposed changes show 1–6 of 7, while the issue control shows 1 of 8. The two indices move independently.

**Risk** — Apply selected can affect a different component from the one named by the nearest advice.

**Change** — Link the primary explanation to the selected change. Put unrelated warnings under “Other issues” with a jump action. Name the target on Apply.

**Retest** — Choose R1 then C1, page forward, and apply one change. Row, board rings, text and action all refer to the same object.

### B06 · P2 · Generated drawings assume familiarity with net names

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/GenerateDrawing.cs#L261)

The rail-break exercise displays separate component symbols joined by matching net names. The preview supports tracing, yet VIN, N1 and contact groups such as AE8 are not self-explanatory to a first-time schematic reader.

**Risk** — A novice may reconnect an already connected net or miss an open power rail when the symbols look disconnected.

**Change** — Show a brief net-name key and highlight every member on both surfaces. On rail breaks, mark both physical endpoints and explain the split before replacement.

**Retest** — Identify the two disconnected rail halves and trace the output from socket to drawing before committing any changes. Cancel leaves the drawing intact.

## Measurements

### M01 · P0 · Choosing another board changes the rack’s starting voltage

Comparison · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/StationInput.cs#L43)

Set the two-stage demo’s Main source to 3 V. Initialize the F7 rack with Main active, then repeat with B active in the isolated test harness. The first measurement uses 3 V and reads 1.2 V / 0.6 V. The second uses 5 V and reads 2 V / 1 V. Run build gives the same 1.2 V / 0.6 V in both cases.

**Risk** — A learner can attribute a measurement change to the circuit when only the active board changed.

**Change** — Initialize the rack from the effective linked network. Label intentional overrides beside the graph, including the drive voltage and board group.

**Retest** — Repeat at 3 V with Main, A and B selected. Both tools agree before any override. A deliberate 5 V experiment is visibly labeled.

### M02 · P0 · An empty bench can produce a convincing waveform

Windows · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/StationInput.cs#L49)

On a fresh, empty project, open Tools → Instrument rack. The selected RC filter example immediately produces a 128 Hz signal and a 1.581 V peak-to-peak output. The label identifies the filter, but the app does not explain the fallback.

**Risk** — A first-time builder can think the trace came from their board, or that the rack repaired a wiring error.

**Change** — Keep the project selected with a specific next step. Offer “Try the RC filter example” as an explicit choice. Mark demo traces with “Example” in the plot and archive.

**Retest** — From a blank board and from a board missing a reference, no project trace appears. A user can open and leave the example deliberately.

### M03 · P1 · The graph can show one step while the controls say 20 Hz

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/DrawingScope.cs#L214)

The idle chart explains Live and F5. After an F5 run, the hint disappears. The graph shows one rising edge and a curve approaching 2.5 V. The 20 Hz control remains alongside Live. The time cursors show other voltages.

**Risk** — A learner expecting repeated charging and discharging can misread 20 Hz as the signal already on screen, or assume the DC meter disagrees with the trace.

**Change** — Keep the acquisition label on the chart. For example, “Held · one 5 V step” or “Live · 20 Hz square wave”. Distinguish the final DC level from samples at the two cursors. Show the next stimulus separately.

**Retest** — Run Lab A once, start Live, freeze it, change frequency and recall a capture. At each stage, identify the stimulus that produced the displayed trace and predict whether the voltage will fall.

### M04 · P2 · Power, signal stimulus and rack settings compete for attention

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/PowerPanel.cs#L155)

The Power tab combines the simulated bench supply with a separate 5 V step source and a path to Rack settings. In the trip example the setpoint is 5 V and the upper limit is 3.00 V. The disabled output and the recovery instructions are in different places.

**Risk** — A learner may reset the alarm repeatedly, change the stimulus instead of the supply, or confuse a setpoint with a voltage actually delivered.

**Change** — Show “Output off · 5 V setting exceeds 3 V limit” next to the setpoint. List the correction, alarm reset and separate output switch in order. Expand CV and CC on demand and name the sockets each source drives.

**Retest** — Identify the offending setting, clear the simulated trip, verify the output stays off until enabled, then distinguish voltage regulation from current limiting and from a step input.

### M05 · P2 · Pin can keep a panel visible or save a reference trace

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/StationInput.cs#L265)

On the bench, Pin controls panel visibility. In the rack, Pin sets a comparison baseline and can save a study in a persistent project. Two captures can both say r0 despite different test settings. F5 also respects a hidden dock, so the graph may remain out of sight.

**Risk** — A user can create an unexpected record or confuse different experiments from one revision. Running with the panel collapsed can feel unresponsive.

**Change** — Use “Keep scope visible” and “Save reference trace”. List the settings that differ beside the overlay. Offer a compact “Run complete · Show trace” when the panel is hidden.

**Retest** — Hide the scope, run, reveal the result, compare two settings on the same revision and retrieve only the intended saved study after reopening.

## Libraries & boards

### L01 · P1 · Switching fields can silently discard a module name

Handler · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ModuleBrowser.cs#L108)

Type Pair in Project version. Click Board name, enter Lab and press Enter. The proposed local version reverts to AllBoards@5. Pressing Enter in the first field instead retains Pair@5. Clicking back into an invalid name also removes the correction text. Left twice then X appended X at the end.

**Risk** — The placed group can use an unintended name, making copies hard to find or distinguish.

**Change** — Use the normal editable field behavior from Save As. Label this “Local module name”, show the version separately, keep both drafts and validate without clearing on focus changes.

**Retest** — Edit both names in either order, correct a space in place, use arrows, paste and Tab, then inspect the final name before committing. Esc deliberately discards a draft.

### L02 · P1 · Search and keyboard navigation stop at the first page

Handler · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ModuleBrowser.cs#L140)

Open Ctrl+M and type. The query stays empty until search has focus. After editing the search, the first click on Groups applies the text but leaves All selected. With nine results, seven Down presses and wheel scrolling stopped on item six. Tab and Enter did not reach the action buttons.

**Risk** — A keyboard user can miss every result after page one. A prior large-library trial returned 502 matches, which would occupy 84 pages at six per page.

**Change** — Focus search at entry. Apply a filter on the same click, move across pages with arrows and the wheel, support Tab to preview and actions, and announce result position.

**Retest** — In a nine-result fixture, reach item seven and import it with keyboard alone. Try the same with a wheel. In the larger set, jump to the last result and back.

### L03 · P1 · A populated board fails Save module without a port

Handler · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/Core/BoardSet.cs#L97)

The six-item Free divider has two resistors, a source and three jumpers. Save module returned MODULE_EMPTY even with all six items present. Naming socket C8 as port OUT made the same operation succeed as Example@1. The core message combines missing parts and ports.

**Risk** — A person trying to reuse a working build may question whether the board was saved or understand a port as another component to add.

**Change** — Explain the missing requirement before naming. Offer “Choose a connection for this module” with a highlighted socket and a name field. Keep “Save board as project” available without ports.

**Retest** — From a populated board with zero ports, save the board normally, then create a reusable module by naming OUT without losing the draft or leaving the task.

### L04 · P1 · Saved does not include every saved board

Replay · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/Projects/ModuleLibrary.cs#L68)

Before any imports, Free divider produced one match under All and none under Saved. That filter selects named modules. Power test in a child folder appeared only when searched from there. In the same initial set, 1 kΩ and 1000 Ω found seven matches each. 1000Ω found zero.

**Risk** — A user can conclude that a design is missing, recreate it, or incorrectly infer that a resistor value is unavailable.

**Change** — Use “Named modules”, “This project” and “All in this folder”. Show the folder, offer other locations explicitly, normalize unit spacing and suggest how to broaden an empty result.

**Retest** — Find a saved board, its named module and a project in another directory. Confirm equivalent value formats produce the same result set without expanding file access silently.

### L05 · P1 · Opening a placed board takes the first Undo

Handler · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/LinkedBoards.cs#L128)

Place the Lab group. The map now lists Main, Lab.A, Lab.B and Lab.Main with Main still active. Selecting Lab.A changed revision 15 to 16. Undo at 17 returned to Main with four boards. A second Undo at 18 finally removed the group. Import only added no physical boards.

**Risk** — A user can think Undo failed and press it again after an unrelated edit. The words Import and Place give little warning about how many boards will appear.

**Change** — Preview “Add definition only” and “Place 3 boards”. Offer Open Lab.A after placing. Keep navigation out of edit history or label exactly what the next Undo and Redo will do.

**Retest** — Place a group, visit each board and undo placement in one predictable edit. Redo restores all links. Independently verify import-only leaves the board count unchanged.

### L06 · P1 · Import review mixes missing circuit behavior with missing credit

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/LibraryReview.cs#L122)

The SPICE review shows unrepresented entries such as .include and D1 alongside metadata warnings and allows a local save. It says the original text will not be retained. The combined list displays at most six issues. Some provenance edits direct the user to the API.

**Risk** — A learner can mistake a saved subset for the original functioning design, especially when a technical omission falls below the visible items.

**Change** — Separate omitted electrical behavior from attribution. Show the full list, count what is retained and label the action “Save partial draft”. Offer manual attribution fields and preserve a way to compare with the original.

**Retest** — Review an import with more than six issues, locate every omitted electrical element, correct metadata without AI or a terminal and identify the draft’s limitations after reopening.

## Logic & PCB

### D01 · P2 · X names both a time cursor and an unknown logic value

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/LogicTiming.cs#L172)

The F8 threshold screen shows X at 10.213 ms in the analyser and X at 10212500 ns in Scope cursors. The Y cursor reports ADC X. The crossings table correctly spells out Unknown, while the cursor panel relies on the letter alone.

**Risk** — Reading across three panels requires converting time units and deciding which X means a time and which means an indeterminate voltage.

**Change** — Call time cursors T1 and T2, synchronize the displayed unit and keep full precision on demand. Spell out Unknown and high impedance beside their symbols. Link crossings to the same time on both plots.

**Retest** — Find the sample at T2, explain why the digital value is unknown, and match it to a threshold interval without manual conversion.

### D02 · P1 · Selecting a table row can replace the test sequence

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/LogicInput.cs#L156)

F8 presents clickable rows for both combinational logic and state transitions. Selecting an XOR row appends input. For a circuit with memory, UseRow sets the starting state and replaces the vector list with a short test. The counter hint describes a rising clock. The right-click hint for X and Z depends on input count.

**Risk** — A user exploring the table may overwrite a carefully built sequence while expecting to inspect it, or compare the settled truth value with a transient at the cursor.

**Change** — Separate inspecting a row from “Append inputs” and “Start new test from this state”. Preview any replacement and offer Undo. Add a keyboard-accessible 0, 1, X, Z selector and distinguish settled output from cursor time.

**Retest** — Create a three-event counter sequence, inspect a row without edits, deliberately run it, restore all original events, then compare an XOR truth row with the delayed trace.

### D03 · P1 · A hidden layer reads as if the short were off

Windows · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/PcbDetail.cs#L199)

In the F9 via section, the Ground fault is selected. The L2 label says “SHORT · Off” while the lower check reports “Y shorts to GND on L2.” Off refers to layer visibility. The fault remains present.

**Risk** — A builder can think hiding a layer repaired it. The contradictory labels appear in separate parts of the screen.

**Change** — Say “Short to GND · layer hidden” and offer Show L2 beside the fault. Keep visibility and electrical status in separate columns. Recheck after Repair.

**Retest** — Hide L2, inject Ground, locate and reveal the short, then repair it. Ask when connectivity changed. The answer should be the repair alone.

### D04 · P2 · PCB studio reuses familiar words for unfamiliar actions

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/PcbView.cs#L16)

F9 opens Lab B, a specific SN74HC00 XOR board. Its Plan is a top projection, unlike the green breadboard Plan. Build contains package controls and fault injection. Save A and Save B sit under Views and store viewpoints.

**Risk** — A free-build user can expect a conversion of their current circuit, mistake a view bookmark for a project copy or search for a missing blueprint.

**Change** — Label the workspace “Lab B · XOR example”. Use Top view, Package and faults, Save view A and Save view B. Show the active net and layer consistently on flip, section and routes.

**Retest** — Starting from a personal RC board, identify which design is displayed in F9, compare package fit, save a view and return without mistaking it for a project conversion.

## Code & computer

### C01 · P1 · Run and Step can operate on a different program or time

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/FirmwareView.cs#L13)

The firmware editor explicitly warns that a failed build left the previous binary active. Run 128 and Step remain available with a loaded image below the tick limit. Selecting an older time inspects history while execution advances from the current machine state.

**Risk** — A person fixing a program can misattribute old output to the new source or expect to resume at a cursor in the past.

**Change** — Attach “Run previous build” and its identity to the execution controls. Distinguish the inspected time from the live head, show where Step will resume, and offer Return to live.

**Retest** — Break a running example, inspect an older frame and predict which image and tick F6 will use. Fix the source and verify Run switches to the rebuilt image.

### C02 · P1 · Language buttons load examples and Store replaces a slot

Replay · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ComputerInput.cs#L255)

ASM and Byte look like view tabs. Switching language with a clean draft sends a command to load the Carry example. In a separate command replay, Store put Monitor in slot 1. Loading Byte Carry and storing in slot 1 replaced its contents. The dot only shows occupancy. Unsaved drafts have a guard.

**Risk** — A user can replace the current example or a wanted checkpoint while trying to see the same program in another language. Undo helps only after noticing the change.

**Change** — Separate “View generated assembly” from “Load Byte example”. Identify occupied slots by program and revision. Preview a replacement and offer an empty slot or Undo.

**Retest** — Starting with Monitor in slot 1, view generated code without substituting Carry. Store a different program, cancel an overwrite and recall the original unchanged.

### C03 · P1 · A failed Byte compilation still leaves executable code

Replay · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ComputerByte.cs#L39)

Build the Carry example, then compile the invalid statement out(256). The diagnostic is BYTE_RANGE. In a command replay the same ROM hash remained active and Run advanced from edge 0 to edge 16 and halted. In the editor the error branch replaces the previous-ROM warning with the diagnostic.

**Risk** — Correct output from an older ROM can be attributed to the failed edit. Preserving the working ROM is valuable, but the execution target needs to be explicit.

**Change** — Keep “Build failed · previous ROM active” beside the error. Offer Fix source and an explicit Run previous ROM. Keep the active source one click away and mark traces with the image used.

**Retest** — Create an error before the old program has run. Verify ordinary Run cannot silently execute the old image. Choose the previous ROM explicitly, rebuild, and check which program each trace names.

### C04 · P1 · Return and closing the window have different draft protections

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/Lab.cs#L455)

F11 and F12 check local edits on their Return paths. The main window exit path releases the session without an equivalent draft check in the reviewed client. Reload can replace local text. The assessment did not close a real unsaved editor or observe user data loss.

**Risk** — A developer accustomed to automatic saves on the bench can assume that a recently typed source edit is equally protected on exit.

**Change** — Use one draft guard for Return, Reload and closing. Offer Save draft, Discard and Cancel. Preserve a recovery copy after an unexpected exit and compare conflicting versions before overwriting.

**Retest** — On disposable projects in both editors, exercise Return, Reload, window close and interrupted restart with local edits and an external change. Verify exact source contents after each decision.

### C05 · P2 · Execution controls require several mental models at once

Visual · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/ComputerView.cs#L28)

Bench-8 offers Clock, Cycle, Step and Run 128. They advance an edge, a cycle, an instruction or an instruction budget. Register values such as 10 are hexadecimal. Bench OS adds Reboot and Recover alongside Reset. A lower hint explains how to restore a suspended workspace.

**Risk** — A beginner can compare the wrong time scale, read a hexadecimal value as decimal or restart the OS while looking for the previous program.

**Change** — Label the units under the execution controls, mark hexadecimal values with 0x and show decimal on focus. Explain Reset CPU, Restart OS and Resume previous workspace adjacent to the actions. Show where typed keys go.

**Retest** — Predict each step’s effect, interpret 0x10, send a key to the running client and return from the OS to the prior program without resetting it accidentally.

## Access & layout

### A01 · P0 · Windows accessibility tools cannot identify the main controls

Windows · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/PanelView.cs#L69)

At 1280 × 800, inspect the empty breadboard and schematic with Godot accessibility set to always. Both return six system controls, a Lab group and an unnamed text element. Neither exposes the visible Build menu, component tabs or Run button as named actions.

**Risk** — People relying on accessible names, roles or voice targeting cannot discover the core workflow through these trees.

**Change** — Expose named controls with roles, values, selection, focus and status announcements. Give the board an addressable socket list, the schematic a net list and the trace a numeric alternative.

**Retest** — Inspect both trees and test with Narrator. A participant can reach Build, select a part, place by address, run, read both channels and undo.

### A02 · P1 · Menu navigation and single-letter shortcuts can conflict

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/BuildWorkspace.cs#L240)

On the main bench a key press closes an open menu. Down does not move through its entries. Tab changes surfaces outside editing fields. Plain Z and Y trigger undo and redo on the bench, drawing, logic and PCB paths. F6 verifies on the bench and steps in code.

**Risk** — A missed focus change can turn a keystroke into a project edit. Knowing shortcuts still leaves actions that require pointing.

**Change** — Use conventional menu arrows, Enter, Esc and visible Tab focus. Scope shortcuts to the active view, use Ctrl+Z and Ctrl+Y by default and make single-key actions optional or remappable.

**Retest** — Without a mouse, open a menu, choose a command, dismiss it and return to the originating control. Type Z and Y after a missed focus change and verify the project stays intact.

### A03 · P1 · Eight advanced views leave display space unused

Measured · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/PanelView.cs#L89)

On the 1920 × 1057 client area, rack, logic, PCB, blueprint library, firmware, computer, compiler and OS each had 114 px of background on each side. The first differing pixels on the home bench appeared at 16 and 14 px. At 1280 × 800 the 1440 × 900 tool layout scales to 0.889. A 12-unit label is about 10.7 px, and a 21-unit assembly row is about 18.7 px high.

**Risk** — Small, closely stacked rows make long reading and precise selection harder. The wider window has room for more readable source, tables and waveforms.

**Change** — Give the active work area the extra width. Allow resizing, large-text settings and a denser optional layout. Enlarge short rows or provide a spacious equivalent action. Preserve the aspect ratio of physical objects.

**Retest** — At both resolutions, check long names, zoomed text and adjacent rows using mouse and keyboard. Repeat at Windows 125% and 150%. Use spare width for content without stretching the board.

### A04 · P2 · The text is strong, but subtle states can be missed

Measured · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/PanelView.cs#L69)

The main button text pair measures 11.66∶1 and muted text on a panel 7.21∶1. The normal border against the header measures 1.94∶1. Active versus normal button fill is 1.29∶1. Active text and border also change. The jumper palette relies heavily on hue.

**Risk** — A selected tab, cable or swatch may be harder to identify with glare or reduced color discrimination. These samples do not by themselves establish an accessibility violation.

**Change** — Keep the dark palette and light text. Add checkmarks, shapes, a distinct focus ring, text for wire colors, and line-style options for overlay traces. Keep state independent of hover.

**Retest** — Identify the active tab, current tool, both channels, selected wires and a simulated fault with color removed. Check the focused control remains visible at every step.

### A05 · P1 · Panning and precise edits depend on mouse gestures

Source · [Baseline source](https://github.com/smccolm/MR_Electronics_Simulator/blob/4ac84eeab8e47a84e6b96641079bf67bbf4489e0/src/GodotClient/BenchInput.cs#L403)

On the physical canvas, middle drag pans, the wheel zooms and Shift changes zoom increment. The primary drag depends on what is under the pointer. Right-click cancels. Fit, Top view and Side are visible, but they do not provide fine positional adjustment or direct socket entry.

**Risk** — A touchpad user can zoom into a dense cluster and then struggle to reposition it without restarting the view. Small motion near an occupied hole can begin an unintended edit.

**Change** — Add a temporary pan tool or Space-drag, visible zoom steps, keyboard nudges and an address entry for both lead positions. Show whether a drag will move a lead, move a body or orbit before committing it.

**Retest** — With a touchpad and no middle button, zoom into a corner, move one lead beside another, back out without moving the body and return to the previous view. Repeat by socket address.
