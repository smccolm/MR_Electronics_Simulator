# M6 · Connecting XOR to board geometry

[PCB guide](pcb.md) · [Acceptance criteria](../ROADMAP.md#m6) · [Hosted checks](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51808062374)

**25 December 2026.** Lab B implements one parametrically routed SN74HC00 teaching family. The same pin map drives F8, F9 and the board queries. The model includes 14 IC pads, five test pads, two mechanical holes and two or four copper layers. The board and the three original procedural meshes use nanometre coordinates before conversion to camera-relative millimetres.

## Exit exercise

| Check | Evidence |
| --- | --- |
| Follow Y | A connectivity search goes from U1.11 through a top track, VY and a bottom track to TP1. The four-layer version passes both internal planes with 0.30 mm radial clearance |
| Compare packages | The same P probe lands on 3, 5 and 9. Changing from PDIP to TSSOP leaves the original board intact and flags `FOOTPRINT_MISMATCH`. An explicit refit replaces the lands |
| View invariants | Two flips, four quarter turns, opacity, separation and saved views leave the serialized board and design revision unchanged |
| Hidden short | An L2 ground contact merges the Y and GND islands even with L2 invisible. The corresponding power-plane fault reaches VCC. Opening the bottom route separates TP1 |
| Constraints | Locks prevent rerouting. Tests exercise intersecting tracks, a pad clearance violation, a via over a mounting hole and rejected blind, buried and reversed spans |
| Proposal acceptance | The Godot trial checks the old route before applying Compact, then reopens the saved TSSOP compact build and the second camera bookmark |

The [core suite](../tests/Bench.Tests/PcbTests.cs) checks all 18 combinations of package, stack and route. The [Godot trial](../src/GodotClient/PcbTrial.cs) operates the real controls. The [process tests](../tests/session.py) compare CLI and MCP data, replay a faulty revision after undo, exercise the packaged Windows application and inspect a reopened file. Rendering uses hosted software OpenGL. The tests do not measure performance on a physical desktop GPU.

## Comparing the default PDIP proposals

The [hosted proposal measurement](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51808919576) uses the same API as the Routes panel. It measures planar track centerlines, excluding vertical barrel length. Via counts exclude component leads and test holes.

| Layout | Area | Track length | Signal vias | Access to TP1 | Right edge distance |
| --- | ---: | ---: | ---: | --- | ---: |
| Back | 1,144 mm² | 123.574 mm | 1 | Underside | 5 mm |
| Front | 1,144 mm² | 123.574 mm | 0 | Component side | 5 mm |
| Compact | 936 mm² | 117.735 mm | 1 | Underside | 3 mm |

Front removes a via but changes probe access. Compact saves 208 mm² and 5.839 mm of track while giving up 2 mm of edge distance. The default Back layout preserves the underside connection for the lesson.

## Independent KiCad checks

The [external job](../tests/kicad.py) runs Ubuntu 24.04's KiCad 7.0.11 `pcbnew` library. It loads text from the workshop exporter, rebuilds connectivity, fills copper zones, saves a second board, reloads it and runs the native design rule checker. The workshop then reads the saved text and compares the supported fields. Download **Lab-B-KiCad** from a successful [Workshop run](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml) for both versions and the raw reports. Files named Ground, Power and Open contain deliberate faults.

| Examples | Count | Observed in KiCad |
| --- | ---: | --- |
| N2, N4, D2, D4, PW2, PW4 | 6 | All three land patterns with front and back routing on two and four layers, zero unconnected pads and zero design rule errors |
| Front, Compact | 2 | PDIP on four layers, also clear of errors and unconnected pads |
| Ground, Power | 2 | Zero clearance and hole clearance at VY on In1.Cu and In2.Cu respectively |
| Open | 1 | Dangling via and missing connection to TP1 |

All eleven resaved examples match for the fields below. **Every report also includes eight library lookup warnings.** The three types of footprints are embedded in each example. The runner has no installed MRLab footprint library for comparison, so the reports cannot establish footprint catalogue parity.

The external check caught a 0.1716 mm B-to-P clearance on the first SOIC route. The same geometry intersected on TSSOP. The revised fanout separates both signals and uses a 0.20 mm spacing limit. The first external fault example used a free stub that KiCad reassigned to Y. The final exporter anchors the deliberate connection at the supply test pad so the two different net identities survive reload.

<a id="exchange"></a>
## Exchange scope

- The writer emits a KiCad 7 board with its rectangular outline, eight embedded footprints including test and mounting points, through or outer-face pads, straight outer tracks, plated through vias and internal supply zones when present. The deliberate short examples include extra inner copper to model direct barrel contact.
- The [bounded reader](../src/Instruments/KicadRead.cs) compares the ordered copper layer names, pin IDs, pad nets, pad centers, copper membership, track endpoints and widths, through-via locations, diameters and drills, and zone layer/net pairs. KiCad millimetres convert back to integer nanometres. Ordering and trace direction can change.
- Import is a read-only semantic inspection. Unknown root objects, external models, unsupported pads, layer spans and rotated footprints are flagged or rejected. The reader never resolves library paths, loads external models, executes scripts or opens user-supplied data in KiCad.
- A match excludes rules, pad shapes and drill dimensions, zone contours, exact stack thickness, text, mask, component models, mechanical outlines, presentation and schematic behavior. Retain the original board for those details. The workshop models plane contacts and clearances explicitly. KiCad computes its own zone fills.
- The external work covers board connectivity and DRC. It does not include schematic ERC, schematic parity, supplier footprint qualification, impedance, signal integrity, thermal analysis, process tolerances or fabrication approval. Supply pins and input test pads represent ideal external sources. No physical equipment was used.
