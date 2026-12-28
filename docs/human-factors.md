# Human factors overhaul

[P3 reassessment and implementation](human-factors-p3.md) covers all 37 earlier outcomes and the 13 follow-up findings. Use the individual repeat checks before participant testing.

[Development roadmap](../ROADMAP.md) · [All 37 findings and retests](human-factors-register.md) · [Manual bench guide](build.md) · [Instruments](instruments.md)

The learner should be able to name the circuit being measured, predict what a command changes, then recover from an error. Keep the large breadboard, small menu, collapsible instruments, close zoom and one-click camera recovery. Preserve the separate Built and Repair hover cards, the explicit destination in Save As, quantitative variant comparison and the OS fault explanations. Put guidance next to the task. Leave the workspace clear. Manual, offline operation is the baseline. Automation can use the same project operations and results without a required AI service.

## Baseline and evidence

On 27 December 2026 an expert walkthrough of the installed Windows B9 build `4ac84ee` identified **3 P0, 23 P1 and 11 P2 findings**. Two startup surfaces and nine input workflows ran at each of 1280 × 800 and 1920 × 1057 on a private Windows desktop with audio disabled. All 22 sessions reached their expected markers. The 72 new captures covered the empty bench, drawing, RC response, rack and export, logic thresholds, PCB and fault injection, blueprint review, firmware, Bench-8, Byte and Bench OS. Earlier same-revision physical and module trials supplied further examples. Passing a scripted workflow only establishes that its specified path completed.

- **Windows** means an application observation or a Windows UI Automation inspection. The two starting surfaces exposed zero named workbench actions even with accessibility forced on.
- **Comparison** means an isolated harness with the rack setup code, actual capture engine and display calls stubbed out. **Replay** means project operations against disposable copies. The five bundled examples passed inspection. A damaged test project was restored byte for byte from backup using the CLI.
- **Handler** means scripted input and inspection of resulting state. **Measured** covers source sRGB contrast, native pixel insets and estimated size after uniform scaling. Eight advanced views each left 114 px unused per side in the wide captures.
- **Visual** and **Source** entries describe potential difficulties based on screenshots and code paths. The evidence and possible effects are separate in the register. No user data loss was induced. No participant study, fatigue measurement, physical model validation, high-DPI or multi-monitor qualification, or end-to-end AI evaluation was performed.

<a id="p0"></a>
## P0 · Reliable measurements and access

### M01 · Match the source to the measured network

In the two-stage linked example put B on B/OUT, set Main/V1 to 3 V and switch the active board without touching the circuit. Both the rack and the build calculation should use the connected source. The original setup looked only on the active board and retained a 5 V preset when the source was elsewhere. The following table gives the baseline and acceptance values for the two channels.

| Active board | Build | B9 fresh rack | Corrected default | Explicit 5 V override |
| --- | --- | --- | --- | --- |
| Main | 1.2 / 0.6 V | 1.2 / 0.6 V | 1.2 / 0.6 V | 2 / 1 V |
| A | same network | not sampled in initial comparison | 1.2 / 0.6 V | 2 / 1 V |
| B | 1.2 / 0.6 V | 2 / 1 V | 1.2 / 0.6 V | 2 / 1 V |

The isolated candidate restored agreement for Main and B. The implementation resolves project defaults from the network used by capture and initializes the trigger halfway up the source step. Explicit drive and trigger choices and saved studies retain their settings. In **Source** change the DC supply for a deliberate override. The plot identifies the captured target and drive. Reselect the project target to restore defaults. The test `RackUsesLinkedSourceRegardlessOfActiveBoard` covers Main, A, B, overrides and replay.

### M02 · An example requires a choice

Previously an empty board opened a 128 Hz filter with 1.581 V peak to peak on B. F7 now starts on the current project surface. If there are blocking issues, return to the project and follow the diagnostic or deliberately choose **Try RC filter example**. The example is identified on the plot and in study history. Closing it and reopening F7 returns to the project. A valid held capture of the same project target can be retained. The saved setup and CSV retain their fixture identifiers.

For CLI and MCP, **run and sweep now require an explicit setup target**. Use `{"operation":"run","setup":{"target":"assembly"}}` or `drawing` to inherit project voltage. An explicit drive overrides the inherited voltage. Use `filter` for the independent example. A missing setup returns `TARGET_REQUIRED`. A setup object without its required target is invalid. Existing records store their original settings. See [instrument requests](instruments.md). The rack trial checks blank startup, explicit selection, saved history, returning to the bench and reopening. Retest a missing probe too.

### A01 · Controls, sockets, nets and measurements

The Windows client enables Godot’s AccessKit updates. Native button peers share bounds and actions with the painted bench, schematic and rack. Focus is visible and controls keep their identities across redraws. Core actions work without an assistant.

1. Use **Tab** and **Shift+Tab** to move focus. Use **Enter** or **Space** to activate. Open a menu, use **Down** or **Up** and press **Esc** to dismiss it. **Ctrl+Tab** now changes between breadboard and schematic. The legacy preview retains Tab.
2. Choose a part, wire or probe. Use **View → Sockets and readings** or **Ctrl+L**. Type an address such as A3 and press Enter. For a resistor enter the second address next. A package uses pin 1. The list shows all 420 sockets, shared strips, occupants and probes. Without a placement tool the same address inspects a socket. Esc closes the panel.
3. For a manual check use the [divider example](build.md#build-a-voltage-divider-entirely-on-the-board). Place the step at P1/N1 and two 1 kΩ resistors at A3/A8 and D9/D14. Bridge P3/B3, B8/B9 and B14/N14. Clip A at P2, B at C8 and reference at N2. Run F5, then Ctrl+L. Expect DC A 5 V and B 2.5 V. Undo one change and check the held reading is distinguished from a current run.
4. In Schematic, **View → Nets and readings** or **Ctrl+L** gives text for the nets, pins and the two DC readings. Use these alongside the graphical editor. This release does not implement full keyboard schematic drafting or accessible controls for all advanced labs.

The project trial tests socket entry and the rack trial tests keyboard focus and menu activation. On Windows inspect both surfaces with UI Automation, verify names, roles, bounds and activation, and repeat the divider with Narrator. Record the reader and user outcome separately. A passing automation test is insufficient for participant sign-off.

<a id="p1"></a>
## P1 · Working with confidence

The following changes cover the 23 P1 entries in the [assessment register](human-factors-register.md). They remain subject to the independent learner and accessibility trials below.

### Find and protect a project · P01, P02, P03, P06

- **File → Open Project** lists the current folder. Use **Browse** to work directly on another file. Edits save there. Use **Examples** to copy a packaged example under a new name. The standard shortcut remembers files in the default project folder. Use Browse to return to other folders.
- A failed startup keeps **Retry**, **Open another project** and **New Project** available. Close another owner before retrying a busy file. **Restore as copy** appears for a backup that replays successfully. The copy gets a new ID. The damaged project and backup stay in place.
- **File → Project Properties** shows file path, project ID, revision, archived measurements, exercise checkpoint, saved code, PCB views, board definitions and recent external changes. Undo operates on the latest editable project action. Check **Edit** first.
- Ctrl+S saves the project on the bench, a study in the rack and source in a code editor. **Save As** carries saved state and archives to a new project. Existing automation sessions stay bound to their original file. Compare IDs before editing and reconnect to target the copy. Neither the app nor the user needs an AI connection.

### Inspect wiring and measurements · B01, B04, B05, M03

Open Ctrl+M and cancel to return to the original surface. A running acquisition pauses while the module browser is open. **Can run** describes the occupied contacts. **Differs from drawing** reports a comparison. Use **Locate**, **Show intended** and **Preview repair** to check before changing anything. In Synchronize, select a row and read the target on Apply. Other issues can take you to a related row.

The scope labels a held step separately from a live square wave. The Next setting is for a new stimulus. T1 and T2 sample the displayed trace, while final DC or high-state DC describes a steady level. New measurements retain source voltage and linked-board context. Older records may lack those labels.

### Reuse a circuit · L01–L06

Use **Change folder**, **All in this folder**, **Named modules** or **This project**. The search box accepts spaced and unspaced ratings. Arrows and the wheel cross pages. Edit both names before previewing them. A saved module needs a named port. A project copy needs no port. **Add definition only** leaves the board count alone. Place shows the board count, then offers a shortcut to the new board. Selecting another board remains an undoable change. The map and Edit menu identify the next undo and redo.

In F10, **All issues and source** shows omissions and credit separately alongside the retained model and original text. **Edit attribution** records credit for local use. Save partial draft leaves omitted behavior out. Keep your original file for later comparison.

### Inspect a test, program or board · D02, D03, C01–C04

In F8 inspect a row, then choose to append inputs or start a new state test. Undo restores the previous sequence. In F9 a hidden plane can still be shorted. Show the layer to inspect it, then repair and recheck.

F11 and F12 show the live execution position separately from inspected history. F11 labels prior-binary execution. In F12 a source mismatch blocks ordinary execution keys. Run previous ROM explicitly or rebuild. Listing shows generated assembly. The Load buttons switch examples. Storing over a slot requires confirmation and offers an empty slot when available.

On persistent projects local editor changes are backed up in the user profile by project ID. Reopen the corresponding editor after interruption. Save, discard or cancel when leaving, reloading or closing. Compare conflicting source before replacing it. Saving a draft does not compile it.

### Navigate and read · A02, A03, A05

Use Ctrl+Z and Ctrl+Y for history. On the breadboard choose Pan or hold Space while dragging. Use the arrow keys to pan, Shift for smaller steps, plus and minus buttons to zoom, 0 to fit and Ctrl+L for socket addresses. In advanced tools extra width exposes a reading pane. Ctrl+R toggles it even on a compact display. Drag its left edge or use the width button. Ctrl+plus and Ctrl+minus change reading and source text size. Activate available rows with Enter. This supplements the fixed diagrams. It does not rescale every label.

### Verification and next work

Use the packaged project, firmware, compiler, computer, logic and PCB trials alongside the [individual retests](human-factors-register.md). Windows scaling at 125% and 150%, touchpad ergonomics and independent completion with a screen reader still require manual validation.

<a id="p2"></a>
## P2 · Learning the workbench

### Place and find parts · P04, P05, B02

Press **F1** on the workbench or choose **Learn → Controls** for mouse, keyboard and touchpad instructions. On an empty board, select an ideal resistor and click **A3**, then **A8**. The first lead stays marked until the second click. A3 through E3 are already joined, so a second lead at B3 would bypass that resistor. The simulator still allows this experiment. Drag empty space to orbit, use **0** to fit, then select a part and press Delete to remove it.

**Find** groups three searches. **Parts to place** opens the catalogue for the current surface. **Saved boards and modules** opens reusable builds in a persistent project. **Circuit blueprints** leads to schematic placement. Use **File → Open Project** to continue editing an entire project.

For a real package, inspect the value, part number, package and pin map. Click once for pin 1. The square marks that pin. **R** rotates the footprint. For a chip across the gap, follow the row and free socket example for that orientation. The example checks nearby parts without reserving a socket or changing the drawing.

### Select and trace connections · B03, B06, A04

Check two rows in **Jumpers**, choose the named color and activate **Recolor 2 wires**. Tab and Space work on the checkboxes and action. A checkmark, outline, selected count and focus ring identify the target even when hues are hard to tell apart. Undo reverses the batch without moving the leads.

In **Generate schematic**, follow the selected net from a socket to the highlighted drawing pins. Matching names join electrically, even without a line. For a split rail the preview marks positions 15 and 16. A jumper across that split is only appropriate if the two halves should be connected. Leave the preview to keep the existing sheet.

### Read power and time · M04, M05, D01

Use the **Power** help for constant voltage (CV), constant current (CC) and the difference between a DC output, a step and a rack fixture. If a 5 V setting trips a 3 V upper limit, try 2.5 V, choose **Reset alarm**, confirm the output remains off, then **Turn output on**. The simulator tests the loaded voltage. A current-limited output can be below the setting.

**Keep scope visible** keeps the display over the workbench. After an F5 run with the panel closed, **Show trace** reveals the result. **Save reference trace** in the rack saves a study for a persistent project. A session reference lasts only in memory. Switch the reference between dashed and solid lines. Open the changes summary to compare recorded settings even when the revision is the same.

**T1** and **T2** show elapsed milliseconds from capture start. In F8 threshold analysis, select a crossing to put T2 on it. **Full precision** shows six decimal places in milliseconds. Return to the rack to inspect the same instant. **X** means an unknown logic value. **Z** means high impedance.

### Read the machine and board · D04, C05

F9 opens **Lab B · XOR example**. Inspect **Top view**, **Package and faults**, the selected net and visible layers. **Save view A** and **Save view B** store views of this example. They do not convert a personal breadboard into a PCB.

In F12, F2 advances one clock edge, F3 finishes a cycle, F6 finishes an instruction and F5 runs up to 128 instructions. Hover or click a numbered datapath register to read its decimal value beside the hexadecimal form. For example, 0x10 is 16. Check the typing destination before entering text. **Reset CPU** returns to edge zero. **Restart OS** boots to the prompt. **Resume previous workspace** returns to the suspended machine.

### Validation

The project trial covers the first lead, keyboard selection, unchanged wire endpoints and reading, hidden-panel run, wrong chip row, power interlock and scope comparison. The rack, logic, PCB and computer trials exercise reference styles, threshold cursor transfer, layer visibility, bookmarks and return from the OS. These use the same project operations as manual users. No AI service or project migration is required. Independent completion, physical touchpad use, screen readers and 125% and 150% Windows scaling remain field checks.

## Retest matrix

| Phase | IDs | Completion test |
| --- | --- | --- |
| P1 · Protect the work | P01–P03, P06, B01, B04–B05, M03 | Recover a damaged project, find and save a copy, identify the active file and trace, return from a preview and apply the intended correction. |
| P1 · Reuse and inspect | L01–L06, D02–D03 | Preserve names and sequences, browse beyond page one, save with a named port, undo a group, distinguish hidden layers, reveal partial imports. |
| P1 · Execute and navigate | C01–C04, A02, A03, A05 | Protect drafts, name the active binary and execution time, avoid accidental history edits, use a touchpad, keyboard and larger text in wide and compact windows. |
| P2 · Learn and refine | P04–P05, B02–B03, B06, M04–M05, D01, D04, C05, A04 | Place and identify parts and nets, distinguish power from stimulus, understand pinning and scope time, read non-color cues and recover the intended machine state. |

### Windows regression check for dialogs

In the 27 December 2026 Windows trial, canceling a draft prompt and choosing Discard both completed but logged a focus error on build `3f930a9`. With accessibility enabled, [Godot 4.8 removes the embedded window](https://github.com/godotengine/godot/blob/6b1d9928d/scene/main/viewport.cpp#L500-L547) before [parent focus can redirect to an exclusive child](https://github.com/godotengine/godot/blob/6b1d9928d/scene/main/window.cpp#L936-L955). The shared dialog setup releases exclusivity when the hidden dialog loses focus. A visible dialog keeps its modal behavior.

Test with accessibility on in the packaged app. Type an unsaved change in F11 and request window close. Choose Cancel and check the editor retains the draft. Request close again and discard the test change. Repeat in F12. Check both logs for focus errors even if the button actions succeeded. Also exercise the compiler conflict dialog, the slot confirmation, project records and folder pickers.

## Moderated validation plan

Recruit six learners and three experienced builders or programmers for an initial qualitative study. Include people who use a keyboard, touchpad or screen reader regularly, adding participants when needed. Use fresh files, three or four relevant tasks per session, breaks and counterbalanced alternate projects. Give the goal alone on the first attempt. Before consequential actions ask what the user expects. Record assistance and stop on a hard barrier.

- Build the divider by hand and identify both voltages. Repeat with the participant’s usual alternative input method and find search result seven.
- Show a single capacitor charge, then repeated charge and discharge. Identify which trace is held, which is live and why the DC level differs from a cursor sample.
- Identify the source when opening a blank rack. Measure the linked 3 V example from two boards.
- Explain B11 versus B10, preview a repair, cancel, then apply and undo one change.
- Copy a project, rename a group Pair, identify the second board and undo placement. Repeat from a populated board without a port.
- Explore a counter table without losing vectors. Reveal the short on hidden L2 and explain when it clears.
- Diagnose a failed build, identify the running image, protect a slot and return from Bench OS.
- Open a healthy file after a damaged startup project and restore the backup as a copy.

Record anonymous ID, task, version, experience, display, input method, first action, time to first success, wrong turns, unintended edits, hints, recovery, final state, verbal explanation and 1–7 confidence and ease. Report independent and assisted completions separately by task and access method. Aim for at least five independent completions out of six beginners attempting each core task. Require correct measurement attribution, active program identification and preservation of staged work on every critical trial. Fix and repeat severe failures. These are proposed validation thresholds, not measured success rates.

## References reviewed on 27 December 2026

The review used [Nielsen’s usability heuristics](https://www.nngroup.com/articles/ten-usability-heuristics/), [Windows keyboard guidance](https://learn.microsoft.com/en-us/windows/apps/develop/input/keyboard-interactions), [Windows accessibility tools](https://learn.microsoft.com/en-us/windows/win32/winauto/tools) and [Godot screen reader integration](https://docs.godotengine.org/en/stable/tutorials/ui/creating_applications.html#screen-reader-integration). The [Godot project setting](https://docs.godotengine.org/en/stable/classes/class_projectsettings.html#class-projectsettings-property-accessibility-general-accessibility-support) controls whether a reader must be detected before processing accessibility updates.

[WCAG2ICT](https://www.w3.org/TR/wcag2ict-22/), [text contrast](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html) and [target size](https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum.html) inform screening. Windows device pixels and CSS pixels are different units. Spacing, alternative actions and exceptions matter. This assessment makes no conformance claim.
