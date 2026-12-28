# Build and troubleshoot on the 3D bench

In the scope panel choose **Details** on a wiring difference. Read the strip and net for each contact. For an open, verified single-end jumper moves are alternatives. Choose one and rerun. On the board map Tab to Ports → Add port, enter its name and socket, then activate one port on each board to connect.

[Start the app](getting-started.md) · [Draw by hand](drawing.md) · [Project files](projects.md) · [Measured results](m3-results.md)

For free play choose **File → New Project**. The [board-first divider](build.md#build-a-voltage-divider-entirely-on-the-board) uses the same simulator without a drawing. In a guided exercise, select the existing part by ID. The + buttons create extra parts.

## Try Lab A

1. On a fresh bench choose **Start Lab A**. The app draws a loaded RC circuit. Teal parts show a proposed layout. Hover over any hole to see its address, the other holes sharing its metal strip and the occupying lead.
2. Choose **Apply all** or **Fit next**. The latter commits the first edit and plans again. To place everything manually, choose **Hide** and use the socket table below.
3. Choose **Run board** or press **F5**. Channel A is the input. Channel B settles at 2.5 V and takes about 5 ms to cover 63% of the change. Choose **Save capture**.
4. Choose **Top view** to look down on the board. Drag the orange jumper's **B10** end to **B11**, keeping C12 in place. Read the **OPEN** diagnostic and press **F5**. B now settles at 5 V. **Ctrl+Tab** to the schematic and press **F5** there. It still settles at 2.5 V.
5. Return to the board. Choose **Plan** and hover over B10 to see where J1 belongs. Switch to **Propose repair**. While the suggestion is pending, move R2's D12 lead to E12, then choose **Lock**. This changes the socket without changing the strip. The old proposal expires. Lock R1 and C1 too.
6. Choose **Learn → Save exercise**, then **Propose repair** again. The one change returns J1 to B10. **Apply all**, run again and check that R2 stayed at E12. **Learn → Restore exercise** brings the fault back. **Undo** reverses the restore.

![The actual open load and the two-channel response in Godot](figures/misplaced.jpg)

**Why the voltage rises.** In the working divider R2 draws current from the output to the return. Moving J1 disconnects R2 from the output. The capacitor can now charge through R1 toward the full supply. Moving R2 from D12 to E12 alone has no electrical effect. Those holes share a strip. See the [calculation and tolerances](labs.md#rc-bench).

## Manual placement

**Plan** toggles the blueprint from the schematic at any stage of the build. Green rings mark the planned sockets. Hover over one to see the intended part or clip. The blueprint stays visible as you place parts by hand. **Fit next** and **Apply all** can add missing items when they fit without disturbing your work.

**Propose repair** checks the actual wiring and previews changes, including moves. Review them before choosing **Fit next** or **Apply all**. Editing the wiring expires the repair. Either preview leaves the camera and wiring alone until you apply an edit.

Hover over a part, lead, jumper or probe to inspect it without selecting it. **Plan** and **Repair** show proposed connections. **Built** shows the actual wiring. When a green preview overlaps a placed part, both cards can appear together.

Each row gives a lead number, its socket and the other contacts it connects to. For example, **R1.2** means the second lead of R1. The list follows jumper wires to other strips. On a jumper itself, each row lists the contacts on that end's strip so you can see what it bridges. The jumper measurement is the straight distance between sockets.

**Right-click**, **Esc** and **Cancel** stop the current tool and keep the preview visible. **Hide** clears either overlay.

**Learn → Back to overview** opens the exercise overview. **Resume exercise** returns to the build. Neither action changes the circuit or the undo history. If you reopen the original Lab A drawing before placing any parts or clips, the bench restores the green preview automatically.

The bench and schematic use the full window. Extra width goes to the canvas, with the instruments docked on the right. Resizing keeps your zoom and pan. Press **0** to fit the board to the new space.

Press **Ctrl+Tab** to draw a different circuit or inspect a component's value. Return to the bench, choose the part in **Components** or the supply in **Power**, click its first hole and then its second. Use **Jumpers → Add jumper** to create a link. In **Oscilloscope**, each probe tool takes one click on the board. See the [Build panel guide](build.md).

| Item | Lead 1 | Lead 2 |
| --- | --- | --- |
| V1, 5 V step | P1 | N1 |
| R1, 1 kΩ | P5 | A10 |
| C1, 10 µF | C10 | N8 |
| R2, 1 kΩ | D12 | N15 |
| J1, jumper | B10 | C12 |

Use **Clip A** at P3, **Clip B** at D10 and **Reference** at N2. The source's second pin defines the circuit ground. The reference clip sets the voltage against which the two channels read. A clip is a high-impedance tap and can share a hole with a lead.

The Compact deck has 30 numbered rows. At each number, A–E form one conductor and F–J another. The central trench separates the banks. Each long rail runs continuously from 1 through 30. P, N, Q and S are four separate conductors. For example, a supply at P1 reaches P30 directly. A jumper from P30 to Q30 also powers Q15. Use **Contacts** to see the strips.

This applies to saved boards too. If an older board used opposite halves of a rail for different voltages, move one of those connections to another rail before running it. Existing jumpers across 15 and 16 are redundant.

| Gesture | Result |
| --- | --- |
| Drag an occupied hole, a body or a clip handle | Move one lead, translate the pair or move the probe |
| Select a part, then **Reroute** | Choose two replacement sockets |
| **Rotate** or R, **Reverse** | Turn lead 2 around lead 1 by 90°, or exchange the leads |
| K, Delete, W | Toggle physical lock, remove the selected part, start a jumper |
| A, B, G | Attach channel A, channel B or the reference. Press Delete while placing a clip to detach it |
| Esc or right-click | Cancel the current tool and keep the preview |
| Z, Y or Shift+Z | Undo or redo the last committed change |
| Drag empty space, wheel, middle drag | Orbit, zoom around the pointer, pan |
| Shift + wheel | Make fine zoom adjustments around the pointer |
| **Focus** or F | Center the selected part or jumper and orbit around it at the current angle and zoom |
| **Fit** or 0 | Bring the entire build into view at the current angle and restore the board pivot |
| **Side** or V | Look along the board at exactly 0° tilt, centered at 100% zoom |
| P, T, Shift+F, L, Home | Top view, quarter turn, inspect underside, expose contacts, reset view |
| F5, F6 | Run the built-in solver or request the optional ngspice check |

Select a part or jumper on the board or in the side panel. Press **F** or choose **View → Focus selection** to jump to it, even if it is off screen. Drag empty space to orbit around the component body or the raised middle of the wire. A quarter turn, flip or contact view keeps that point centered. Panning or zooming toward the pointer lets you move away. Press **F** again to return to the selection.

**Orbit** shows perspective. The ends of the board can move outside the work area. Press **0** to fit the current angle, **Home** to reset the camera, or **P** for an orthographic top view with uniform socket spacing.

Drag upward to reduce tilt all the way to **0°**. Drag down to tilt back up. **Side** preserves the current rotation and contact separation. At 0° the sockets overlap, so the view is for inspection. Use **Flip** to choose which face to reveal on the next drag. Before opening a project with an older build that requires at least 20° tilt, press **Home**.

For close placement, point at a socket and scroll up to **1,200%**. Use **Shift + wheel** for 5% steps. After placing the first lead, middle-drag to find the second socket or press **0** to see the entire board. The first lead stays selected. Before opening the project in an older build with a 165% limit, press **Home** to save a compatible camera view.

The underside is for inspection. Flip back to edit. Opening **Contacts** separates the strips from the deck. Select a part to see where its leads meet the metal. Camera changes save with the project independently of electrical undo.

## What can go wrong

Use **Next** below the meter to cycle through multiple diagnostics. Run blockers appear first.

- **Near miss or occupied hole**. The original wiring stays in place. Zoom in and check the hover address. Each socket accepts one component or jumper lead.
- **Lead span or body clearance**. The pitch is 2.54 mm. Resistors span 3–11 pitches and capacitors 1–9. Their center points must stay at least two pitches apart. These are simplified placement checks. Flexible wire paths have no mechanical collision solver.
- **Open, short or swapped pins**. The workshop keeps the build and explains the difference from the drawing. You can reverse a resistor, exchange identical parts and route jumpers through different sockets. The checker compares the connected nodes, component types and exact values, preserving source and capacitor polarity. It also checks where A, B and Ref measure. A matching output voltage alone cannot establish a match. Replacing several parts with one equivalent resistance is outside this check.
- **Missing power, floating return or shorted source**. Check the rails, source and clips. A measurement needs one step source and defined DC paths. An open load can still be measured when all modeled nodes have a DC return.
- **Stale part**. Deleting or replacing a drawing symbol leaves its physical component in place. Remove it on the bench or restore the matching symbol. Moving a symbol on the drawing leaves its physical sockets unchanged.
- **No fit**. The planner tries to preserve existing placement and route around occupied sockets and package bodies. [Synchronize](build.md#synchronize-the-board-and-drawing) reviews both directions, supports catalogue parts and regulated supplies, and plans up to 32 components and 128 existing seats with a budget of 4,096 placement attempts. A failed search returns constraints. Try a manual bridge or a different position. Nested blocks require separate supported symbols.

A held trace belongs to its displayed revision. Rerun after making a change. **Recall latest** looks for the current target's most recent saved trace. **Save exercise** stores one drawing and assembly together inside the project. A new save replaces that slot and remains undoable. Restore respects current locks. Copy the project to keep multiple exercises.

To keep several named physical builds, press **F10 → Save layout**, enter a unique **Library ID** such as `MyFirstRC`, then choose **Review changes → Save locally**. The [library](library.md) keeps the placements, jumpers and probe sockets. Component values come from the drawing.

## Automation

The CLI and [MCP server](projects.md) use the same revisioned edits as the workshop. Run these PowerShell commands in an extracted Windows build. They inspect and preview a repair without modifying the example.

~~~powershell
$cli = Join-Path $PWD 'tools\cli\Cli.exe'
$lab = Join-Path $PWD 'examples\Open-load.mrlab'
function Invoke-BoardRequest($Request) {
    $Request | ConvertTo-Json -Depth 24 -Compress | & $cli project $lab | ConvertFrom-Json
}
$state = Invoke-BoardRequest @{operation='inspect'}
$state.assembly.differences
$state.assembly.contacts
& $cli measure $lab
& $cli measure $lab --assembly
$plan = Invoke-BoardRequest @{
    operation='plan'
    projectId=$state.projectId
    baseRevision=$state.revision
}
$plan.proposal.edits
$trial = @{
    operation='preview'
    projectId=$state.projectId
    baseRevision=$state.revision
    edits=$plan.proposal.edits
}
(Invoke-BoardRequest $trial).assembly.matches
~~~

To **apply** that repair to the open example, use the same revision and a new request ID. The example includes the saved faulty exercise.

~~~powershell
$trial.operation = 'apply'
$trial.requestId = [guid]::NewGuid().ToString()
$fixed = Invoke-BoardRequest $trial
if ($fixed.ok) {
    & $cli measure $lab --assembly --revision=$($fixed.revision) --save
} else {
    $fixed.code
}
~~~

Use `dotnet run --project src/Cli -- project FILE.mrlab` with JSON on stdin from a checkout. The `measure` command accepts `--revision=N`, `--trigger=V`, `--save` and `--spice`. Omit `--assembly` to measure the sheet.

After `project_inspect`, call `assembly_blueprint(projectId, baseRevision)` (JSON operation `blueprint`) for **Plan**. A `PLAN_CONFLICT` keeps the reference in `proposal.preview` with no applicable edits. For **Propose repair**, use the existing `assembly_plan(projectId, baseRevision)` (JSON operation `plan`). Check `proposal.complete`, `constraints`, `attempts`, `preview` and the ordered `edits`. An empty successful list needs no commit. Preview or apply the edits through `project_edit`. On `REVISION_CONFLICT`, inspect and plan again. Never resubmit an old layout against a newer revision. Compare `assembly_measure` and `schematic_measure` for the same revision.

The project reply contains `circuit.board` for seats, clips and locks, `assembly.contacts` for pin, socket, actual group and intended net, `assembly.differences` for mismatches and `assembly.actual.issues` for run blockers. Physical jumper pins use the prefix `wire/`. A junction named J1 in a drawing never acts as an electrical connection on the board.

When an alternative assignment proves the wiring equivalent, `assembly.equivalentNets` maps physical groups to drawing nets. The checker keeps the original part IDs and contacts. Simulation uses the physical network. Check `assembly.matches` for the overall result, including probe checks. If the bounded search cannot confirm a complete match, the checker falls back to pin diagnostics.

### Physical edits

| Kind | Fields and effect |
| --- | --- |
| `fit` | `target` is a supported drawing component, `first` and `second` are ordered socket names |
| `jumper` | Insert or move a physical link by ID with `first` and `second` |
| `clip` | `target` is A, B or Ref. Use `first` to attach or omit it to detach |
| `unseat` | Remove a placed part or jumper by ID |
| `clamp`, `unclamp` | Lock or unlock a physical item by ID |
| `keepBuild`, `recallBuild` | Save or restore the exercise using `target` of `lesson` |

For example, submit this edit array to move the lead, keep R2 in place and remember the fault.

~~~json
[
  {"kind":"jumper","target":"J1","first":"B11","second":"C12"},
  {"kind":"clamp","target":"R2"},
  {"kind":"keepBuild","target":"lesson"}
]
~~~

Use `assembly_view(projectId, baseRevision, camera)` or the JSON operation `orient` to save the view. Yaw is within ±360°, tilt spans −90° to 90° with 0° edge-on and negative angles underneath, separation is 0–1 and zoom is 0.45–12. Optional panX and panY are offsets from the canvas center in the original 1440 × 900 design units. Each axis allows up to `480 × max(1, zoom)` units in either direction. Positive values move the board right and down. A view update leaves the revision unchanged.

### Verifying the work light

The 2026-12-28 check on Godot 4.8 reproduced missing shadows on the compact counter at 85.5° tilt and 123% zoom. The orbit camera was about 663 units away, beyond the [100-unit directional shadow limit](https://docs.godotengine.org/en/stable/classes/class_directionallight3d.html#class-directionallight3d-property-directional-shadow-max-distance). A second check at 1200% found that a panned view could still lose individual casters. The [directional shadow pass](https://github.com/godotengine/godot/blob/6b1d9928daae3867beddb1110a99468b4b09cf34/servers/rendering/renderer_scene_cull.cpp) builds a centred projection for culling.

The bench now fits one shadow map to a camera depth interval centred on the deck, ±16 units for the compact board and ±50 for the station. Each caster's render bounds reach the orbit axis even with the contacts separated. This keeps more objects eligible for shadow rendering in close-ups. The collision and picking geometry stays unchanged.

Run `--assembly-test --capture` with `BENCH_SCREENSHOT` ending in `assembly.png`. The trial compares frames with the work light's shadows enabled and disabled on the same Lab A geometry. Check for three `BENCH_SHADOW_OK` lines covering Top view, steep Orbit and a 1200% close-up at N8. The test passed locally with both Forward+ and OpenGL Compatibility.

## Jameco ValuePro

Choose the 3,220-socket option in **New Project**. With the binding posts at the top, sections 1–4 and rail pairs 1–5 run from left to right. Row numbers increase down the board. Zoom with the wheel or press Ctrl+L to enter socket addresses.

| Address | Contact |
| --- | --- |
| `A3-1` | A3 on section 1. It connects to B3–E3 on that section only. |
| `J63-4` | J63 in section 4. It shares the F–J strip. |
| `P1-5`, `N50-5` | First red socket and last blue socket on pair 5. The sockets on each conductor are numbered consecutively across the gaps between groups of five. |
| `P1-6`, `P1-7` | Leftmost red sockets on the outer and inner cross rails respectively. |
| `VA`, `VA-L` | Top jack and wire lug of the same binding post. VB, VC and GND work the same way. |

To power a linked station, place a supply from VA to GND. Run a jumper from VA-L to P26-6 and one from GND-L to N50-6. Enable the output. Probe P50-5 relative to N50-5 to check the far end. Each post is isolated until wired. The labels do not set a voltage. The ten starter jumpers form a single undoable edit and can be moved or removed individually.

### Model reference

Reviewed 28 December 2026 against the [Jameco WBU-208-R listing](https://www.jameco.com/z/WBU-208-R-Jameco-ValuePro-3220-Point-Solderless-Breadboard-7-3-Lx7-5-W_20812.html), the [catalogue entry for 20812](https://www.jameco.com/Jameco/catalogs/c142/EssentialsCatalog.pdf#page=24) and the supplied photograph. The simulation uses 2.54 mm pitch, a 9.5 × 8.3 inch base and four independent binding posts. Each of the fourteen rail lines is continuous as requested. The case contours, post profiles, markings and jumper bends are visual approximations. The contact model uses ideal conductors. No removable external equipment or loose test components from the photograph are baked into the board.
