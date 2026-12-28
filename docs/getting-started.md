# Run the workshop

From [Home](home.md), choose **New Project**. In the workbench use **File → New Project** (Ctrl+N) to start a named blank project. Follow the [board-first divider](build.md#build-a-voltage-divider-entirely-on-the-board) to place parts and color wires. Drag the vertical divider to resize the panel or choose **Panel** to hide it. **Tools** opens the advanced workspaces. On a fresh 3D bench choose **Start Lab A → Apply all → Run board**. Press **Ctrl+Tab** to see the drawing. Press **F5** in either workspace to measure that target. A populated assembly opens on the board. The unplaced Lab A example reopens with its green preview. Other drawing-only projects open in the schematic editor. See the [assembly exercise](assembly.md) or [drawing exercise](drawing.md).

## Save an independent project

On the bench or schematic choose **File → Save As…** or press **Ctrl+Shift+S**. Type a new name such as `Capacitor study` and press **Enter**. Spaces are fine. The app adds `.mrlab` and switches to the copy. Check the title bar before editing. **File → Open Project** or **Ctrl+O** lists the projects in the same folder. Type part of a name to filter them, then click the file you want. Use **Browse** for other folders and **Examples** for editable copies. **File → Project Properties** lists saved work and shows the active file and identity. The original starter project is `LabA.mrlab`.

Press **Ctrl+W** to close a project and return to Home. Enable **Reopen last project on startup** in Home settings to resume when you exit with a project open. Launching with an explicit `--lab-file` always opens that file. The copy preserves component values, the drawing, seats, jumpers, clips, saved exercise, camera, all other project workspaces and undo history. It also copies saved scope and rack records. Library entries stay shared in the folder. Save a trace before switching projects if you want to keep it.

For a first experiment with your copy, [watch the capacitor charge and discharge](instruments.md#watch-c1-charge-and-discharge).

## Boot Bench OS

On the bench or schematic press **F12** and choose **OS** beside Byte. Try Echo, Monitor, a linked Byte client and Landing. Click **Recover** to restore your previous computer session. The [system lab](system.md) explains the guest prompt, nested calls and deliberate stack faults. From the extracted directory, open the three saved exercises with

~~~powershell
.\MRLab.exe -- --lab-file "$PWD\examples\Bench-OS.mrlab"
~~~

Press **F12**. Slot 1 is at the prompt, slot 2 is a paused game and slot 3 is a stack overflow. Cycle the slot number then click **Recall**. Run [the PowerShell preview](system.md#automation) from the same folder with `.\examples\Bench-OS.ps1`.

## Follow a Byte program

Press **F12**, choose **Load Byte** beside the logo and press **F5**. Select the plus sign in Carry and press **F1**. The [compiler exercise](compiler.md) explains how to follow the sum through the adder, watch variables and run an independent check. To open all three saved Byte programs from the extracted directory, run

~~~powershell
.\MRLab.exe -- --lab-file "$PWD\examples\Byte.mrlab"
~~~

Press **F12**. The computer has already halted and the cursor is on the addition. Use **Slot** and **Recall** for Counter or Echo. The [headless exercise](compiler.md#automation) uses `examples\Byte.ps1`.

## Build a computer

Press **F12** on the bench or drawing. **F6** steps a Bench-8 instruction, **F3** finishes a clock cycle and **F2** advances one edge. Follow the [Carry exercise, RAM monitor and Landing](computer.md). The Windows example has all three stored as computer blueprints. From the extracted directory run

~~~powershell
.\MRLab.exe -- --lab-file "$PWD\examples\Bench-8.mrlab"
~~~

Press **F12** to see the paused computer. Use **Slot** and **Recall** to switch experiments.

## Program a virtual board

Press **F11** from the bench or drawing. **F4** builds the two open assembly files. **F5** runs up to 128 instructions and **F6** steps one. In **Blink**, a breakpoint beside `main.s` line 6 stops before the first write to the GPIO output value. Step once and inspect GPIO19 at 4 µs. [Follow the four exercises](firmware.md) or [reproduce that edge from the CLI](firmware.md#automation). The Windows archive includes the assembler and runtime. No board, login or external toolchain is required.

## Open the library

Choose **Library** or press **F10** from the bench or schematic. Try [placing and comparing two versions](library.md) on a new sheet. **Import** starts with a sample SPICE subcircuit. Saving a library entry is separate from editing the project. Keep the hidden `.mr-library` folder with your collection when moving it. Placed passive blocks stay in the project even if that folder is unavailable.

## Open PCB studio

Choose **PCB** or press **F9** from the bench, drawing or four-NAND XOR. Try the [Lab B board](pcb.md) without installing KiCad. **F** flips the view, **R** rotates it, and the wheel changes the depth of focus. Choose **Via section** to inspect the plated hole. Return with **F9** or **Esc**.

## Open the logic lab

Press **F8** from the bench or schematic for the [logic lab](logic.md). On a fresh project, the four-NAND XOR opens immediately. No wiring, ngspice installation or external service is required. Use **F8** from a completed instrument capture to inspect its thresholds. Return with **F8** or **Esc**.

## Open the instruments

Choose **Rack** or press **F7** from the schematic or 3D bench. On a blank project, the rack opens the [RC filter exercise](instruments.md). On a connected project, it can drive the selected drawing or physical assembly. Press **F7** again to return. Saved studies live beside the project in a separate `.studies` directory.

## Windows x64

Download **MRLab-windows-x64** from a successful [Workshop run](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml) while its artifacts are available. Extract the entire archive and keep the executable, PCK and data directory together. Launch `MRLab.exe`. This is an unsigned prototype. Godot Editor is unnecessary for the packaged application.

For Start menu and desktop shortcuts, run `.\Install-Shortcuts.ps1` in PowerShell from the extracted folder. Repeat from the new folder after upgrading. Windows keeps a separate copy of a pinned shortcut. The script also updates existing taskbar links named **MR Electronics Simulator** or **Electronics Simulator** that point to `MRLab.exe` without custom arguments. It never pins the app for you. Shortcuts use the icon embedded in `MRLab.exe`. The running app loads the same MR logo from the PCK for the Windows taskbar. Portable launches leave your shortcuts alone.

ngspice is optional. For the independent simulation check, install a console build of [ngspice](https://ngspice.sourceforge.io/download.html) and ensure `ngspice` is on PATH before starting the app. If absent, the built-in linear solver still works. The package includes a local `START-HERE.txt`, a `guides` folder, five editable projects, `examples/divider.cir` for the F10 import exercise and `examples/Blink.ps1` for a headless firmware trace.

## Project files

**Ctrl+M** opens the [offline module library](build.md#module-library). Browse saved projects, review the parts and connections, and place a copy without AI or a network connection.

The first launch shows Home. Existing projects remain in place. On Windows an earlier Lab A project typically lives at `%APPDATA%\Godot\app_userdata\MR Electronics Simulator\LabA.mrlab`. Accepted edits save automatically and preserve undo across launches. Firmware and computer source text stays in a draft until **Save source**, **Build** or **Return**. Save before quitting. Projects written by this build use schema 18. Keep a copy before upgrading if you need to reopen a file with an older release. To open another existing file, use `MRLab.exe -- --lab-file "C:\Labs\first.mrlab"`. An explicit missing file is an error. Add `--draw` or `--bench` after the separator to choose a starting workspace. To experiment without saving, launch with `-- --fault` and press J to reconnect the jumper.

The package includes the CLI and MCP adapter in `tools`. See the [project walkthrough](projects.md) for creating projects, sharing a session with an assistant, searching and recovery.

## Try the editable breadboard

Follow the [misplaced jumper exercise](assembly.md) from the empty bench, or open one of the two bundled examples. To preserve the originals, copy the example file to a new directory before editing it. From the extracted folder, this PowerShell command opens the fault directly.

~~~powershell
.\MRLab.exe -- --lab-file "$PWD\examples\Open-load.mrlab"
~~~

Use `Loaded-RC.mrlab` for the working version. On the faulty board choose **Top view**, then **Plan** to see the blueprint. Move the end of J1 from B11 to B10 or choose **Propose repair** to preview a correction. Run the build and check the DC reading.

## Original fixed demonstration

These shortcuts apply only to the M0/M1 fixture. Launch `MRLab.exe -- --legacy` or use `-- --fault` for a temporary copy starting at B11. The white sample rings use optional ngspice.

1. On a new project start at B10. The load is connected. Drag on the graph and inspect OUT at 5 ms. Expect about 1.58 V and a final value of 2.5 V.
2. Select the B11 hole or press J. The open jumper end isolates the load. The capacitor now charges toward 5 V. The dashed curve shows the other build.
3. Press Z to undo. Rotate the board, separate the contacts and flip it to see the connected strips. These operations leave the electrical state alone.
4. Click **R1** above the schematic or press **1**. With R1 at 1.5 kΩ and R2 at 1 kΩ the output settles at 2 V, with a 6 ms time constant. Press **Ctrl+Z** to undo, even after restarting the app.
5. With ngspice available, press S to check the three samples against the ideal curve. A new edit invalidates these points. The verifier runs in a separate process with a ten-second deadline.

| Input | Action |
| --- | --- |
| Drag on the board | Orbit |
| Plan / P, Flip / F, 90° / R | Inspect from above, from underneath or at quarter turns |
| Show contacts / L, or drag the spacing control | Separate the metal strips from the deck |
| Home | Restore the default camera and spacing |
| B10 or B11, J | Place or move J1.1 |
| R1, R2, C1 or keys 1, 2, 3 | Cycle through the kit values |
| Save or Ctrl+S | Checkpoint the current project |
| Z, Y or Shift+Z | Undo or redo |
| Graph drag, left/right arrows | Position the time cursor |
| C | Toggle comparison |
| S | Verify with ngspice |

## Build from a checkout

Use [Godot 4.8 stable .NET](https://godotengine.org/download/archive/4.8-stable/) and the .NET SDK family in `global.json`. Run these from the checkout root, with the .NET editor executable available as `godot`. The editor project is `src/GodotClient/project.godot`.

~~~sh
dotnet build Workshop.slnx
dotnet test tests/Bench.Tests --no-build
godot --headless --path src/GodotClient --import
godot --headless --path src/GodotClient -- --smoke
godot --path src/GodotClient
~~~

The headless smoke run checks the legacy fixture. Run `godot --headless --path src/GodotClient -- --assembly-test` to exercise the editable board in memory. For the original fixture use `-- --legacy --spice` to request verification on startup.

## Use without a window

See [assembly automation](assembly.md#automation) for a saved project. The commands below operate on fresh independent snapshots of the original fixture. They require the .NET SDK and do not load Godot. Only the last two require ngspice.

~~~sh
dotnet run --project src/Cli
dotnet run --project src/Cli -- --fault
dotnet run --project src/Cli -- --fault --spice
dotnet run --project src/Cli -- --fault --repair --spice
~~~

JSON contains the before and after states, sample times in milliseconds, expected volts and optional solver evidence. Exit codes are 0 for success, 1 for out of tolerance, 2 for invalid arguments and 3 for solver failure. These legacy calculations start fresh. Use the CLI’s `project` command or MCP to share edits with Godot.

## Scope

A schematic can contain resistors, capacitors, one grounded step, wires, junctions, named labels, bus lanes and compatible project blocks. The editable bench supports top-level steps, resistors, capacitors, jumpers and probe clips on one board. F9 opens the separate Lab B XOR board with three package choices. Its layout shares project history. General schematic-to-PCB conversion remains future work. No hardware is controlled.


## Render benchmark

Use `godot --path src/GodotClient --disable-vsync -- --benchmark` to run the fixed camera paths. Add `--large` after the separator for the optional 100,000-object case. Use the same renderer and display size when comparing variants. Output includes setup duration, frame intervals and projected selection errors. A headless dummy renderer cannot measure graphical performance. See [results](m0-results.md) for the CI environment.

The Linux packaging script uses a scratch directory, the pinned .NET export templates, a prebuilt project and a Godot editor path. See the [hosted workflow](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/.github/workflows/bench.yml) for exact commands.
