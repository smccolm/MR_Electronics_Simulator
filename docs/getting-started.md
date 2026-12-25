# Run the workshop

Press **Tab** to switch between the **Schematic** editor and the **Bench**. A project with a populated drawing opens in the editor. On a new project, switch to Schematic and choose **Load RC example**, then press **F5**. The built-in solver works without installing anything else. See the [drawing exercise](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/docs/drawing.md) for an empty-sheet walkthrough, measurements and shortcuts.

The Bench is the original 3D exercise. One end of the orange jumper can move between B10 and B11. It changes actual contact connectivity. The schematic and the scope both read that state. The scope curve uses the exact ideal step response. If ngspice is available, independent solver values appear as rings at 5, 10 and 50 ms.

## Windows x64

Download **MRLab-windows-x64** from a successful [Workshop run](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml) while its artifacts are available. Extract the entire archive and keep the executable, PCK and data directory together. Launch `MRLab.exe`. This is an unsigned prototype. Godot Editor is unnecessary for the packaged application.

ngspice is optional. For the independent simulation check, install a console build of [ngspice](https://ngspice.sourceforge.io/download.html) and ensure `ngspice` is on PATH before starting the app. If absent, the app still works with the analytical model and reports the unavailable verification.

## Project files

A normal launch opens or creates `user://LabA.mrlab` in Godot's application data directory. On Windows the default is `%APPDATA%\Godot\app_userdata\MR Electronics Simulator\LabA.mrlab`. Edits save automatically and preserve undo across launches. To open another existing file, use `MRLab.exe -- --lab-file "C:\Labs\first.mrlab"`. An explicit missing file is an error. Add `--draw` or `--bench` after the separator to choose a starting workspace. To experiment without saving, launch with `-- --fault` and press J to reconnect the jumper.

The package includes the CLI and MCP adapter in `tools`. See the [project walkthrough](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/docs/projects.md) for creating projects, sharing a session with an assistant, searching and recovery.

## Try the breadboard

1. On a new project start at B10. The load is connected. Drag on the graph and inspect OUT at 5 ms. Expect about 1.58 V and a final value of 2.5 V.
2. Select the B11 hole or press J. The open jumper end isolates the load. The capacitor now charges toward 5 V. The dashed curve shows the other build.
3. Press Z to undo. Rotate the board, separate the contacts and flip it to see the connected strips. These operations leave the electrical state alone.
4. Click **R1** above the schematic or press **1**. With R1 at 1.5 kΩ and R2 at 1 kΩ the output settles at 2 V, with a 6 ms time constant. Press **Z** to undo, even after restarting the app.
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

The headless smoke run verifies socket picking and that camera edits preserve connectivity. Launch with `-- --fault` to start with the open load, or `-- --spice` to request verification on startup.

## Use without a window

These commands operate on fresh independent snapshots. They require the .NET SDK and do not load Godot. Only the last two require ngspice.

~~~sh
dotnet run --project src/Cli
dotnet run --project src/Cli -- --fault
dotnet run --project src/Cli -- --fault --spice
dotnet run --project src/Cli -- --fault --repair --spice
~~~

JSON contains the before and after states, sample times in milliseconds, expected volts and optional solver evidence. Exit codes are 0 for success, 1 for out of tolerance, 2 for invalid arguments and 3 for solver failure. These legacy calculations start fresh. Use the CLI’s `project` command or MCP to share edits with Godot.

## Scope

A schematic can contain resistors, capacitors, one grounded step, wires, junctions, named labels, bus lanes and compatible project blocks. The 3D view still uses the fixed RC teaching fixture with a two-socket jumper. Switching tabs keeps both targets and one undo history. General 3D placement, PCB design and a programmable computer come later. No hardware is controlled.


## Render benchmark

Use `godot --path src/GodotClient --disable-vsync -- --benchmark` to run the fixed camera paths. Add `--large` after the separator for the optional 100,000-object case. Use the same renderer and display size when comparing variants. Output includes setup duration, frame intervals and projected selection errors. A headless dummy renderer cannot measure graphical performance. See [results](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/docs/m0-results.md) for the CI environment.

The Linux packaging script uses a scratch directory, the pinned .NET export templates, a prebuilt project and a Godot editor path. See the [hosted workflow](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/.github/workflows/bench.yml) for exact commands.
