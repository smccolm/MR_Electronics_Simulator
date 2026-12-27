# PCB studio · Lab B

[Get started](getting-started.md) · [XOR logic](logic.md) · [PCB checks](m6-results.md) · [Project files](projects.md)

## Follow Y from a gate to a physical test point

Open **F8 → XOR** and select the input row **1 0**. Click **Y**, then **PCB F9**. You can also press **F9** directly from the schematic or 3D bench. This opens the Lab B teaching board in the current project. It does not convert the analog drawing.

![Four physical layers, a through-hole NAND package and its plated signal connection](figures/pcb.jpg)

1. Start in **3D stack**. Solid yellow follows the near face and dashes trace the selected far-side copper. Rings mark separated internal crossings. The same Y appears at the output of U1D, pin 11 of the SN74HC00 and the U1.11 land. A top track runs to the plated through via VY. The back trace continues to TP1.
2. Click **Save view A**. Increase separation, flip underneath with **F** and rotate twice with **R**. Use **Save view B**. Select **A** and **B** to switch between the two views. **Reset** restores the default camera and keeps the net selection.
3. In **Layers**, select L1 to hide top copper. Click a layer name to isolate it. Click again to release isolation. Adjust opacity, use the wheel to focus one depth, or hide the components. Focus fades the other layers. Physical order stays fixed.
4. Select **Via section** to inspect what VY crosses. L2 carries ground and L3 carries +5 V. A clearance opening around the barrel separates it from each plane. The hole conducts from front to back without connecting to either plane.
5. With L2 hidden, choose **Package and faults → Ground**. Use **Show L2** in Section to reveal the plane. The fault remains until you repair or undo it. The intended Y value still describes the logic model. A shorted board cannot be verified from that value. Press **Ctrl+Z** to undo. Try **Open**, then **Repair**. The open removes the rear trace.
6. Return to F8 and probe **P**. On **F9 → Package**, pins 3, 5 and 9 belong to that one internal node. Select another signal pin and return to the XOR circuit to follow it in the timing trace. The power rails are physical references outside the six digital probes.

![Section through the plated via with two plane clearances](figures/section.jpg)

### Views and editing

| Control | Effect |
| --- | --- |
| F9 or Esc | Return to the workspace you entered from |
| XOR · F8 | Inspect XOR and follow a signal temporarily. Only **Use XOR in project** followed by confirmation replaces the saved experiment. Undo restores it |
| Top view, 3D stack, Via section, Package | Inspect the same teaching circuit from different perspectives |
| F, R, Home | Flip, turn by 90 degrees or reset the view |
| Wheel or Page Up and Page Down | Focus a depth in physical stack order |
| Free or Fixed | Toggle a physical copper lock. It remains in force when that layer is hidden |
| Save view A and Save view B | Store the current camera, visibility, isolation, opacity, depth, separation, component and label flags and selected net |
| Z, Y, Ctrl+S | Undo, redo and save the project |

View changes persist separately from electrical revisions. A physical lock, a package choice and a placement are project edits. Rerouting touches both outer faces and plane clearances, so the template conservatively blocks copper changes while any layer is fixed. Selecting a different package is still possible. A two-layer build uses L1 and L4 to keep the two outer faces identifiable across comparisons. Layer count changes clear injected faults.

## Compare three packages

Choose **Package**. The fourteen named pins keep their numbers while the package and land pattern change. Select a different package under **Package and faults**. The viewer previews the new part, and the existing board keeps its old pads. Its mismatch must be resolved before ordinary routing or KiCad export. **Replace lands and place U1** rebuilds the fanout at the default position. Undo returns to the incompatible selection, then undo again to restore the original assignment.

![TSSOP preview alongside an incompatible placed footprint](figures/package.jpg)

| Part | Body length × width | Pitch | Pad row separation | Teaching land |
| --- | ---: | ---: | ---: | --- |
| SN74HC00N · PDIP-14 | 19.30 × 6.40 mm | 2.54 mm | 7.62 mm | 1.60 mm round land, 1.00 mm drill |
| SN74HC00D · SOIC-14 | 8.70 × 3.90 mm | 1.27 mm | 5.40 mm | 1.55 × 0.60 mm |
| SN74HC00PW · TSSOP-14 | 5.00 × 4.40 mm | 0.65 mm | 5.80 mm | 1.50 × 0.45 mm |

Use **Copy TI datasheet link** in Package to get the source URL. The [TI datasheet](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf) gives gate assignments and package data. The [design notes](research.md) describe the reference patterns. Pin 14 is VCC and pin 7 is GND. PDIP has through leads on a breadboard pitch. The SMD variants would require an adapter on an ordinary solderless breadboard. The teaching meshes simplify body height, fillets, lead bends and marking. The separate M3 breadboard editor has no IC insertion tool yet.

## Compare routing proposals

![Comparing area, centerline length, via count and access for three layouts](figures/routes.jpg)

Inspect **Routes** before applying a change. Every proposal reports outline area, total centerline length of both faces, via count, probe side and TP1 center distance from the right edge. The last measurement is a proxy for probe access. Each alternative keeps the same schematic membership and selected package. Click a card to review, then **Apply** to rebuild at its stated placement and clear any injected fault. Undo restores the earlier board.

- **Back** uses a 44 × 26 mm outline. TP1 is 5 mm from the right edge on the underside. VY sits at (28, 13) mm.
- **Front** keeps the same outline but brings TP1 to the component side. Y needs no via. Use Back or Compact for the via lesson.
- **Compact** uses a 36 × 26 mm outline. U1 moves 2 mm left and VY moves to (24, 13) mm. TP1 is 3 mm from the right edge.

**Package and faults** moves U1 horizontally or VY vertically in millimetre steps and automatically adjusts attached tracks. Rejecting a conflict leaves the previous project intact. The API also allows two-axis positions. Proposals are checked templates. They do not search all possible placements or establish a global optimum.

<a id="automation"></a>
## Automation

Send JSON on standard input to `tools\cli\Cli.exe pcb FILE.mrlab` or pass the same request object to MCP `pcb_lab` under `request`. Start with an existing project. Every query accepts an optional `projectId` and historical `revision`. A `preview` array of up to 32 steps is temporary. Distances in board JSON are signed integer nanometres from the top-left corner, with positive X to the right and Y down.

~~~powershell
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'Board.mrlab'
'{"operation":"create","title":"Board lab"}' | & $cli project $lab
'{"operation":"inspect"}' | & $cli pcb $lab
'{"operation":"check","preview":[{"action":"fault","value":"Ground"}]}' | & $cli pcb $lab
'{"operation":"plans"}' | & $cli pcb $lab
~~~

- **inspect** returns layout parameters, ordered layers, package catalogue, geometry, intended logic, current views and connectivity. **check** returns the diagnostics, islands, plane contacts and U1.11 to TP1 path. A connected path can coexist with a short. Check `result.ok` before interpreting `verifiedOutput`. That value means the intended bit passed this geometry check. No loaded voltage or electrical performance is predicted.
- **plans** returns three candidate layouts, constraints and metrics. Locked or incompatible alternatives are marked unavailable.
- **export** returns self-contained KiCad board text in `result.document`, in millimetres. Refill zones before checking. Deliberately faulty examples can be exported for diagnosis. **import** takes a `document` string and returns a read-only comparison to the current board or preview. Check `matches`, `unsupported` and `losses`. See the [interchange boundaries](m6-results.md#exchange).

To change a board, pass this array to [project_edit](projects.md) or the equivalent CLI `project` preview and apply operations. Include the observed project ID, base revision and a fresh request ID. Start with preview and apply the accepted group as a single undo step.

~~~json
[
  {"kind":"pcb","target":"U1","boardEdit":{"action":"package","value":"D"}},
  {"kind":"pcb","target":"U1","boardEdit":{"action":"place"}},
  {"kind":"pcb","target":"U1","boardEdit":{"action":"plan","value":"Back"}}
]
~~~

| Action | Parameters |
| --- | --- |
| `package` | `value` of N, D or PW. Changes only the assignment |
| `place`, `move` | `x` and `y` offsets from U1 center (15, 13) mm, in nm. Place also replaces the footprint |
| `via` | Absolute VY `x` and `y` in nm. Requires a rear route |
| `stack` | `layer` of 2 or 4 |
| `lock` | Toggle a present `layer` number from 1 to 4 |
| `fault` | `value` of Ground, Power, Open or None |
| `plan` | `value` of Back, Front or Compact |

For a saved view, use MCP `pcb_view` or CLI `project` with operation `boardView`, the observed project ID, `baseRevision`, optional `bookmark` A or B and a `view` object like the following. Each mask bit represents a physical layer, starting with L1 at bit 0. Zero solo or depth means all layers. Restore a bookmark by sending the saved view without a bookmark name.

~~~json
{"mode":"Stack","net":"Y","turns":2,"back":true,"visible":14,"solo":0,
 "opacity":[100,100,70,100],"gap":100,"depth":0,"components":true,"labels":true}
~~~

To inspect an exported board in PowerShell, keep the file path outside the MCP request. The following commands use the project from the previous example and compare its exported text without writing a file.

~~~powershell
$reply = '{"operation":"export"}' | & $cli pcb $lab | ConvertFrom-Json
$compare = @{ operation='import'; document=$reply.result.document } | ConvertTo-Json -Compress
($compare | & $cli pcb $lab | ConvertFrom-Json).result.matches
~~~

The project stores the latest view independently from the layout journal. Replaying a revision recovers its copper and circuit state with the current camera bookmarks.
