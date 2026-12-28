# P3 · Protect experiments and make the controls understandable

[Roadmap](../ROADMAP.md#human-factors) · [Earlier work](human-factors.md) · [Original 37 findings](human-factors-register.md)

## What changed after P2

On 27 December 2026 the expert reassessment of [Windows build 12acb06](https://github.com/smccolm/MR_Electronics_Simulator/commit/12acb06fabf5ca9c84821f034a38be36c4d9544d) compared all 37 earlier findings. Evidence supported 18, partially supported 15 and left 4 open. The follow-up grouped remaining and newly observed risks into **4 high, 6 medium and 3 low** findings. P3 addresses those 13. The old ratings below describe the baseline. A scripted success cannot establish independent use by a learner.

The reassessment used disposable projects on private Windows desktops, 24 completed sessions and 114 Windows UI Automation tree snapshots. It combined project journal comparisons, control inspection, measurement replays, screenshots and source walkthroughs. P2 also supplied 25 rendered workflows, 185 captures, ten automation cases and [CI evidence](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/52147747054). No personal projects, machine paths or captured desktops are required to repeat these tasks.

### Controls before P3

| Surface | 1280 × 800 | 1920 × 1057 | Observation |
| --- | --- | --- | --- |
| Breadboard | 30 | 30 | Build, ideal parts and camera |
| Schematic | 29 | 29 | Tool buttons and net readout |
| Saved modules | 17 | 17 | Search and edit fields also exposed |
| Board map | 0 | 0 | Keyboard shortcuts remain |
| F7 · Rack | 38 | 42 | Four additional pane buttons on wide |
| F8 · Logic | 0 | 4 | Wide also exposed four truth rows |
| F9 · PCB | 0 | 4 | Layer and package actions absent by name |
| F10 · Library | 0 | 4 | Wide also exposed six catalogue rows |
| F11 · Firmware | 0 | 4 | Unnamed code editor |
| F12 · Bench-8 | 0 | 4 | Unnamed code editor |

### Method and limits

The assessment used [WCAG2ICT](https://www.w3.org/TR/wcag2ict-22/), [focus visibility](https://www.w3.org/WAI/WCAG22/Understanding/focus-not-obscured-minimum.html), [status messages](https://www.w3.org/WAI/WCAG22/Understanding/status-messages.html) and [Windows keyboard interaction guidance](https://learn.microsoft.com/en-us/windows/apps/develop/input/keyboard-interactions), checked on the review date. These guide the trials. They do not establish compliance. Compare saved content before and after navigation, check the active electrical revision separately from display state and follow focus through completed tasks. Counting controls alone misses all three failures.

## Decisions and repeatable checks

### R01 · A PCB shortcut replaces the saved logic test

**High · Logic & PCB** · [Windows · four branches](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/PcbInput.cs#L110) · Earlier findings D02 D04

Start with a 19-vector counter at r7. F9 alone left it intact. F9 then F8 wrote a six-vector XOR test at r8 in both counter trials. F9 then F9 left the original intact. On a blank project the XOR route created a test as well. A learner exploring a teaching board can replace a carefully timed sequence without realizing an edit was saved. One Undo restored the exact counter. Permanent loss was not observed.

**P3** · From the PCB, F8 opens an XOR preview. Probe signals and inspect rows without editing the test. F8 leaves. Choosing **Use XOR in project** shows the outgoing module, vector count and probe. Confirmation writes one logic edit. Cancel leaves history alone and Undo restores the previous experiment. An existing XOR keeps its vectors. Returning from PCB with a changed signal also uses preview. Choosing a different kit in the regular logic editor still loads its demo.

**Repeat** · Repeat the four paths and reopen each file. Inspection must leave the module, full vector sequence, probe and revision unchanged. Only explicit replacement may add one undoable event.

### R02 · A disconnected reference still has a voltage reading

**High · Measurements** · [Windows · two runs and saved state](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/Connections.cs#L18) · Earlier findings M03 A04 B04

Build a divider by address. F5 reported A 5.000 V, B 2.500 V and reference N2 at r9. Undo removed Ref at r10. The accessible output before and after Undo was identical. Retrying F5 kept those numbers and N2 alongside an instruction to attach Ref. The measurement was blocked correctly. The learner can treat remembered values as proof that the new wiring works. The panel changes color and reports a blocker separately. The same Held label and the old pin names still describe both situations.

**P3** · The graph and its cursors can remain as history. An electrical revision change puts **Previous result**, the captured revision, reason and current revision above it. **Now** shows the current clips. The DC meter blanks its old numbers. The same warning precedes readings in Ctrl+L and appears on pinned and detached graphs. A valid held capture or a recolor alone does not trigger the warning.

**Repeat** · Undo a reference, move a resistor, then recolor a wire. Invalidate only electrical changes. Require a correct current-versus-previous explanation in the dock, detached scope, F5 retry and socket readout.

### R03 · Keyboard access drops away on entry to several tools

**High · Access** · [Windows · two sizes and source review](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/WorkbenchAccess.cs#L22) · Earlier findings A01 A03 A05

On a blank bench Windows exposed 30 named focusable buttons and 29 on the schematic. At 1280 × 800 it exposed zero such buttons on Boards and F8 through F12. At 1920 × 1057 the latter five had four each, all for the reading pane. Boards still had none. Some tools expose rows, editing fields and shortcuts. A user can wire and measure a circuit, then encounter a tool where the next required command cannot be identified by name. Boards needs pointer input for port and connection actions. F11 and F12 editors both appeared unnamed.

**P3** · Use Tab and Shift+Tab, then Enter or Space on the board map and F7–F12. Choose Ports → Add port, enter a name, press Enter, enter the socket and confirm. Select two named endpoints to join them. Inspect a logic row separately from applying it. In a PCB section choose **L2 hidden · Show** to reveal a plane without repairing the short. Native controls share canvas bounds and commands. Disabled controls stay out of the tab sequence. Ctrl+Tab switches between a visible source editor and commands. Exit returns to Boards or Tools. This covers commands. Free drawing, dragging and graphic inspection still have pointer-specific interactions.

**Repeat** · Complete those tasks without a mouse in compact and wide layouts. Repeat with Narrator and an experienced screen reader user. Check output, focus location and recovery, not just button counts.

### R04 · An arrow key silently clears two module names

**High · Libraries** · [Windows · repeated with typed characters](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ModuleBrowser.cs#L186) · Earlier findings L01 L02

Search a folder with nine divider boards. Down six times reaches result seven. Edit both names and Tab between them. With the board-name field focused, Down changed the result to eight. Up restored result seven with Main and Main_2. The typed Mainq and Main_2w were gone. Direct value entry showed the same reset. An incidental arrow while editing discards input, changes what Place targets and offers no obvious recovery. It did not alter the original module.

**P3** · Up and Down stay in a module name or instance field. Esc releases that field. Navigate the list and return to recover both names, even across pages. Drafts are keyed by the result token for the current browser session. **Preview names** recomputes destinations before import or placement. Closing the browser clears these drafts.

**Repeat** · Type both names, include an invalid space, navigate away and back, then preview and place. Verify the corrected names in the new project and ensure Esc has a clearly stated effect.

### R05 · Canceling Open strands the first resistor lead

**Medium · Build & schematic** · [Windows · two independent files](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ProjectDialog.cs#L77) · Earlier findings B01 P04

Select a resistor, use the socket address field for A3 and close that panel. Choose File → Open Project → Cancel. The placement prompt reverted to choosing a part, but the message still asked for lead 2. Use socket was unavailable and entering A8 produced no resistor. The journal stayed at zero edits. The learner has no reliable indication of which click comes next. This specifically affects an unfinished action. Already mounted parts were safe.

**P3** · Open and Save As leave an in-progress socket pair intact on cancel. If the project changed while the dialog was open, the incomplete placement is cleared with instructions to reselect the part. Switching projects creates a separate workspace.

**Repeat** · Try pointer and address placement with a resistor, polar part and jumper. Cancel Open and Save As. Finish the second click exactly once or get an explicit conflict. Verify no extra edits.

### R06 · An unavailable source looks like a 5 V step

**Medium · Measurements** · [Windows · UI and instrument engine](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/StationView.cs#L28) · Earlier findings M02 M04

An empty rack said Breadboard · 5 V Step beside No trace. A board with an enabled 2.5 V regulated supply produced 2.500 V in F5 but announced 5 V Step alongside DC_SUPPLY in F7. F5 inside the rack retried the rack. Returning to the breadboard and running F5 worked. A learner can change a working supply, infer that the circuit has a second source, or repeat the wrong command. Both blocked cases correctly produced no new rack trace.

**P3** · The F7 project trace distinguishes a missing source, a regulated DC setpoint and the rack preset. For an enabled regulated supply choose **Return and measure board**. This opens the board scope and runs the board solver. A wiring blocker is still respected. The RC example remains an explicit choice.

**Repeat** · Open F7 with a blank project, missing reference, regulated 2.5 V, linked 3 V step and explicit 5 V override. Ask for actual power, proposed drive and the next command before touching anything.

### R07 · Search and channel controls lose their meaning outside the drawing

**Medium · Access** · [Windows · control names and input](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/WorkbenchAccess.cs#L35) · Earlier findings A01 A02 P05

Find → Parts exposes named results, but opening its search box removed the workbench buttons and exposed no Windows edit control or typed value. Sending actual text for nand still filtered correctly. In the blank rack, Visible, Probe 1×, 1 V and 2 V each occurred twice, with no A or B in those names. It is possible to type without knowing whether the field owns the input, or modify the wrong channel. Windows names alone are insufficient to report how a particular screen reader speaks these controls.

**P3** · Find parts opens a named text editor with caret, selection and clipboard support. Enter or Tab applies the filter. Esc cancels. The search control regains focus and the status reports the result count and first selection. In F7, channel, property and value identify inputs such as A and B input volts per division.

**Repeat** · Without sight, search NAND, correct a typo and select the result. Change B sensitivity by name and verify A remains unchanged. Repeat after changing panels and closing a dialog.

### R08 · The diagnosis hides the contact the learner needs to move

**Medium · Build & schematic** · [Visual and source inspection](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/BenchPanel.cs#L288) · Earlier findings B04 B05

In the misplaced jumper fixture the meter correctly says Can run · differs from drawing. J1 spans B11 to C12. The explanation begins with C1.1 and is cut off after R2.1. The status uses a single fitted line. The connections readout takes the first run issue, which is a different list from wiring differences. A beginner can replace a good capacitor or conclude that a successful simulation means the drawing matches. Locate, Show intended and Preview repair help, but a complete explanation is difficult to scan.

**P3** · Choose **Details** on the wiring warning to read the full diagnosis, contacts, strips and nets. For an open, the app tests one end of an unlocked jumper against a free socket on a relevant strip. It checks up to 64 candidates against the full continuity check and lists verified alternatives. For Lab A leave C12 in place and move J1 from B11 to B10. This is advisory. Multiple faults or locked wires can require the separate repair preview.

**Repeat** · Ask the learner to explain why B11 differs from B10, locate the relevant wire, cancel a repair and make one edit. Repeat with electrically interchangeable resistors and no unnecessary warnings.

### R09 · The project identifier crowds out its name

**Medium · Projects & learning** · [Visual and source inspection](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/BuildWorkspace.cs#L51) · Earlier findings P03 P06 A03

At 1280 × 800 the compact header starts with an eight-character ID and renders Fresh bench as Fre… and Free divider as Fr…. A completed run with the panel hidden replaces that slot with Show trace. The window title and Project records remain available. Several similar builds become difficult to tell apart during Save As or after an external edit. The display is least informative just before a user inspects a run.

**P3** · The title precedes the board name. Activate it or open File → Project Properties for the path, persistent ID, revision and copy warning. A successful hidden-panel run replaces the Panel button with Show trace and keeps the project label visible.

**Repeat** · Open two projects with the same prefix in different folders. At both sizes, identify the active file and automation target before an edit, after Save As and while Show trace is visible.

### R10 · Breadboard previews imply PCB and code content

**Medium · Libraries** · [Visual and source inspection](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ModuleLayout.cs#L27) · Earlier findings L04 L05 D04

The module preview for a two-resistor stage says 4 PCB layers. The preview reads the unit layout default. Its footer says saved code is included without testing whether there is any. The separate PCB tool is explicitly a Lab B XOR example. A builder can mistake a breadboard copy for generated copper or expect firmware to be present. The import itself was not shown to be defective.

**P3** · Preview lists the unit's parts, ports, schematic presence and saved firmware or computer state. PCB layers describe the independent XOR example. Adding a definition creates no board instances. Place lists its proposed destinations. Module preview also exposes the additive hasSchematic flag to automation.

**Repeat** · Compare a plain divider, a linked group and a board with saved code. Before importing, ask which artifacts will appear and how many boards will be added. Inspect the result after each action.

### R11 · The experiment summary still uses implementation shorthand

**Low · Measurements** · [Visual and source inspection](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/StationPlot.cs#L12) · Earlier findings M05 D01 A04

The filter example offers a clear Missing capacitor control. The overlay summarizes that same change as Fault None → MissingCap. The digital timing axis begins at 0 ns and continues in ms in the six-decimal crossing view. Conflicting vocabulary adds interpretation work during a first comparison. Cursor synchronization was correct in the checked example.

**P3** · Rack comparison uses the same fault names as the controls and reports channel visibility, probe factor, volts per division and offset separately. The line-style control identifies the reference. The analog threshold axis uses ms including zero. Gate delay remains in ns.

**Repeat** · Change only the capacitor fault. Identify the old and new traces without color, then move T2 to a threshold and read the same time in the rack without converting units.

### R12 · The first suggested sockets are hard to count from the starting angle

**Low · Projects & learning** · [Visual inspection](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/BuildDock.cs#L172) · Earlier findings P04 B02

The empty bench suggests A3 and A8. At default zoom the rows are lettered, with periodic column numbers. The target sockets are between landmarks. Hover, Top view, zoom and direct address entry all help. Someone unfamiliar with the five-hole strips can understand the instruction before knowing where either socket is. This is a prediction to test with new builders.

**P3** · Choose an ideal resistor on an empty board for optional A3 and A8 markers. A3 through E3 share a strip. Choose another socket to depart from the suggestion. The cue ends with placement or cancel and never moves the camera.

**Repeat** · On an empty board, ask a new user to connect two different strips, predict which holes are joined and remove the part. Repeat with the cue enabled and a different socket pair.

### R13 · Firmware leaves the instruction budget and numeric base implicit

**Low · Code & computer** · [Visual and source inspection](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ComputerView.cs#L35) · Earlier findings C01 C05

Bench-8 labels each execution unit and gives a decimal value for the inspected hexadecimal register. F11 also runs up to 128 instructions but shows Run 128, tick-based history and bare hexadecimal CPU values. The source and live ticks are now clearly separated. Switching between the virtual computer and firmware can invite an incorrect assumption about timing, numeric base or the effect of a step.

**P3** · F11 explains the F5 limit of 128 instructions and F6 single instruction. Registers show hexadecimal with a 0x prefix. Hover or focus for unsigned decimal, activate for both bases, or read CPU registers with Ctrl+R. Execution can stop early on a breakpoint or fault. F12 retains its own machine controls.

**Repeat** · Predict the next position at a breakpoint and at an earlier history cursor in both tools. Interpret one hex register in each, then return from the OS without resetting the suspended program.

## Verification and remaining work

The Godot input trials under [GodotClient](../src/GodotClient) use disposable projects. Run the [verification workflow](verification.md) including the project, logic, PCB and rack trials. P3 adds navigation, explicit replacement, cancel and undo checks in PcbTrial, focused activation in LogicTrial, the displaced lead explanation in AssemblyTrial and checks for placement cancellation, obsolete readings, native search, board commands and name editing in FreeBuildTrial. Keep the project open for measurement comparisons and reopen a clean copy for persistence checks. Separately verify the installed Windows accessibility tree, labeled fields, focus return and visible layout at both sizes.

The next study should include first-time builders, keyboard-only operation, Narrator, touchpad use and Windows scaling at 125% and 150%. Start with an unprompted divider and a mislabeled or misplaced lead. Ask which circuit and revision the scope describes, then observe recovery. Record independent completion, hints, errors and recovery steps using the [study plan](human-factors.md). Test a long title, a crowded module, a held capture and a failed Run. Keep open questions about reachability and comprehension until participants can demonstrate these tasks.

## Reassessment of the original 37 findings

| ID | P2 evidence | What was observed | P3 links |
| --- | --- | --- | --- |
| [P01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ProjectDialog.cs) | Supported · Packaged trial | The packaged busy-file trial and both damaged-file cases reached a usable project. The valid backup produced a separate recovery copy and the source hashes were checked. | — |
| [P02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ProjectDialog.cs) | Supported · Packaged trial | Browse opens a file picker and Examples opened a Bench OS copy. External files still need Browse on a future launch. Test a long unfamiliar path with learners. | — |
| [P03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ProjectDialog.cs) | Partial · Visual review | Project records and the Save As destination are visible. Ctrl+S still means a project, rack study or source draft by context. The saved object and its destination still depend on the active workspace. | R09 |
| [P04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/Connections.cs) | Partial · Windows observation | The prompt and marker work after A3. The suggested A3 and A8 are between numbered landmarks at normal zoom. A new user still has to count, hover or learn address entry. | R05 R12 |
| [P05](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/BuildWorkspace.cs) | Supported · Windows observation | Find exposes the three routes. Typing NAND with text events filtered five products to the SN74HC00N. Place then proposed pin 1 at F1. Test whether learners predict the three destinations. | R07 |
| [P06](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ProjectDialog.cs) | Open · Source inspection | Save As warns that attached clients stay on the original. The integration suite checks copy identity and stale requests separately. Switching an attached, already running client between the two copies still needs a dedicated trial. | R09 |
| [B01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ProjectDialog.cs) | Partial · Windows observation | Opening a project, then canceling midway through R1 placement, lost A3 on two independent runs. The old instruction stayed visible to Windows. No edit was saved. The separate Lab A open-and-cancel path retained its controls. | R05 |
| [B02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/PartsBrowser.cs) | Supported · Packaged trial | The rotated NAND trial rejected A13, explained row E, offered E7 and accepted E13. The ideal resistor trial distinguished the two clicks. Recheck whether learners can explain the different methods. | R12 |
| [B03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/FreeBuildTrial.cs) | Supported · Packaged trial | The project trial selected two checkboxes and activated Recolor 2 wires by keyboard. Only the targeted colors changed. Endpoints, measurement and undo were checked. | — |
| [B04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/BenchPanel.cs) | Partial · Windows observation | The open-load board legitimately reads 5 V on both channels at equilibrium. The status separates a mismatch from a blocker but a contact list is truncated in the compact view. The old result remains ambiguous after a blocking edit. | R02 R08 |
| [B05](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/FreeBuildTrial.cs) | Supported · Visual review | The locked example shows C1 in the selected row, contact highlights, placement instruction and Apply C1. R1 has its own lock row. A separate issue count still requires interpretation. | R08 |
| [B06](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/GenerateDrawing.cs) | Supported · Packaged trial | The preview marks P15 and P16, explains the split, highlights the same OUT net across surfaces and offers Cancel. The generation trial also covers undo and replay. | — |
| [M01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/StationView.cs) | Supported · Windows observation | Each active board produced the same two DC values at 3 V. The rack identified 3 V on each and the packaged instrument engine gave identical peaks. The deliberate 5 V override changed all three pairs as expected. | — |
| [M02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/StationInput.cs) | Supported · Windows observation | Missing power and an unbound reference blocked the acquisition. No filter example ran automatically. A preset still appears in the source label while the rack is empty. | R06 |
| [M03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/LiveAcquisition.cs) | Partial · Windows observation | A saved step, live 20 Hz, hold, a pending 50 Hz choice and recall retained the right stimulus attribution. A held shot and one invalidated by Undo have identical spoken status until the next run. | R02 |
| [M04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/PowerPanel.cs) | Partial · Windows observation | The packaged trial lowered the setpoint, cleared the alarm with the output still off and then enabled it. The rack still identifies a 5 V step when this 2.5 V regulated supply is rejected. | R06 |
| [M05](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/StationPlot.cs) | Partial · Packaged trial | The hidden F5 result links to the plot and the reference style switches. The rack example identifies a change with the internal name MissingCap. Independent selection and retrieval of a specified older reference after relaunch still needs testing. | R11 |
| [L01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ModuleBrowser.cs) | Partial · Windows observation | Tab preserved both names. Down with Board name focused changed the result and Up returned with both fields reset. Reproduced with direct field values and again with typed characters. | R04 |
| [L02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ModuleBrowser.cs) | Supported · Windows observation | Six Down commands reached result seven of nine. The page changed from six entries to the final three. Import and navigation were exercised separately. Repeat the combined task with wheel and keyboard users. | R04 |
| [L03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/LinkedBoards.cs) | Open · Source inspection | The board editor offers port creation during reuse. There is no independent result here for naming OUT on a zero-port board, preserving a partly typed module name and finishing in one attempt. | — |
| [L04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ModuleViewPanel.cs) | Partial · Windows observation | The module browser distinguishes named modules, boards, groups and folder scope. Nine same-folder boards and the folder picker worked. The preview adds PCB and code claims to a breadboard search. Test unit-equivalent queries with a second folder. | R10 |
| [L05](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/FreeBuildTrial.cs) | Supported · Packaged trial | The packaged project trial covers placing the group, undo, redo, wiring and import only. The map has a separate access gap after placement. Test reading the next Undo target without help. | R10 |
| [L06](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/LibraryReview.cs) | Partial · Visual review | The review separates two electrical omissions from six missing credit fields. Both descriptions end in ellipses with a details action. Keyboard-only review and recognition of omissions after a new session remain open. | — |
| [D01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/LogicTrial.cs) | Supported · Packaged trial | The selected crossing at 0.378885 ms aligned the analog and digital T2 marker and survived the return to the rack. Unknown is explicit. The origin still reads 0 ns on an otherwise millisecond axis. | R11 |
| [D02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/LogicTrial.cs) | Supported · Packaged trial | Inspecting a row preserves the counter vectors. Deliberately starting a test changes them and Undo restores them. A different path through F9 still changes the saved module. | R01 |
| [D03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/PcbTrial.cs) | Supported · Packaged trial | The PCB test distinguished hidden L2 from a removed short and checked undo. Showing a plane changes what can be seen. Repair changes connectivity. | — |
| [D04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/PcbInput.cs) | Partial · Windows observation | F9 says Lab B and distinguishes view bookmarks. Returning via F9 preserved the 19-vector counter. The adjacent XOR F8 action saved a new six-vector test in the project without a replacement prompt. | R01 R10 |
| [C01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ComputerView.cs) | Supported · Visual review | The displayed firmware snapshot separates viewing tick 103 from execution tick 132. Bench-8 shows inspected edge 8 and live edge 16. Predicting the next step without hints remains a participant task. | R13 |
| [C02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ComputerTrial.cs) | Supported · Packaged trial | Example-loading labels and a slot confirmation are present. The computer trial verifies that an occupied slot prompts before replacement. Test choosing a free slot with a novice. | — |
| [C03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ComputerInput.cs) | Supported · Packaged trial | The failed byte-range build shows the prior image and an actionable fix. Ordinary advance is guarded. Confirm that learners can distinguish the old assembly from the invalid source. | — |
| [C04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/SourceGuard.cs) | Open · Packaged trial | Both editor close prompts passed cancel and discard on disposable drafts. An interrupted process plus a concurrent external edit and exact source recovery was not replayed in this review. | — |
| [C05](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ComputerView.cs) | Partial · Windows observation | A displayed register now pairs 0x10 with 16, and control units and OS destinations are explicit. F11 still shows bare hex words and a less explicit run budget. Neither editor exposed a useful name in the compact control tree. | R13 |
| [A01](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/WorkbenchAccess.cs) | Partial · Windows observation | An entire divider was built and read through named Windows controls. Board map, advanced actions and custom fields lose those semantics. A screen reader user still needs an end-to-end trial. | R03 R07 |
| [A02](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/WorkbenchAccess.cs) | Supported · Windows observation | The first Tab reached Build, Enter and Down reached New build, and Escape returned focus to Build. A complete cycle returned in 30 more Tabs. Unmodified Z and Y are no longer the bench history commands. | R07 |
| [A03](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/ReadingPane.cs) | Partial · Visual review | The wide captures use the former side margins for a reading pane. On the PCB it contains little context. The compact header abbreviates even short project names. OS scaling and long-name tests remain open. | R03 R09 |
| [A04](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/PanelView.cs) | Partial · Windows observation | The border is stronger and checkmarks, names and outlines help. Acquisition validity can still change without a wording change. The focus and palette checks do not establish performance under glare or reduced color discrimination. | R02 R11 |
| [A05](https://github.com/smccolm/MR_Electronics_Simulator/blob/12acb06fabf5ca9c84821f034a38be36c4d9544d/src/GodotClient/Connections.cs) | Open · Windows observation | Socket entry worked and Pan, fit and zoom are exposed. A real touchpad user still needs to move one lead at high zoom, avoid the body and return to the original view. | R03 |
