# Editors, layers and physical assembly

[Overview](../README.md) · [Build workspace and free-play design](build.md) · [Data model](architecture.md) · [Worked board example](labs.md#xor-and-four-layer-board)

The [schematic editor](drawing.md) and [3D bench](assembly.md) share component IDs, values and history. M3 derives actual connections from occupied strips and jumpers, and can preview a layout from the sheet. [PCB studio](pcb.md) now implements the Lab B package comparison, copper stack and layer views. The remaining general editing and assembly interactions describe longer-term goals.

## One project, several representations

A schematic is free to place connected symbols where they read clearly. A physical implementation has dimensions and contacts in three dimensions, even when viewed from straight overhead. Maintain both layouts. Changing schematic spacing must never move a chip on a board. Moving the chip may change actual connections or invalidate routes, and those effects belong to that physical variant.

| Workspace | Authoritative edits | Linked feedback |
| --- | --- | --- |
| Schematic | Symbols, values, ports, nets, references, annotations | Pin mapping, predicted voltages, logic and physical mismatches |
| Breadboard | Hole occupancy, jumpers, supply rails, orientation, probes | Actual electrical paths and discrepancies from the drawing |
| PCB plan and stack | Stack-up, placement, footprints, tracks, vias and constraints | Net highlighting, clearance checks, layer spans and 3D geometry |
| 3D workshop | Bench layout, instruments, physical placement, inspection | The corresponding schematic, net and live measurement |
| Instruments and code | Probes, stimulus, captures, sources and breakpoints | Circuit revision, simulation time, registers and device pins |

Selection is bidirectional. Select a wire to locate all related physical segments, or click an underside pad to find its package pin and schematic symbol. A split net can correspond to several actual islands. Preserve each island and warn before treating them as equivalent. If an assembly has no board layout, identify unplaced parts and unrouted connections.

## Drawing by hand

- Pan and zoom around the pointer on a grid with adjustable snapping. Provide keyboard navigation, numeric entry, alignment, multi-selection, rotate, mirror, duplicate, paste and a consistent cancel action.
- Start a wire from a terminal, show the proposed connection, offer bends and distinguish crossing from joining with a visible junction. Use explicit net labels and off-sheet ports. Flag accidental dangling ends.
- Preserve terminal identity while rearranging symbols. Preview a net merge or split before committing a topology change. Keep undo granular within an edit and grouped for a larger operation.
- Select a region, identify its external connections and name the exposed ports. Save it as a reusable blueprint. Open an instance to descend into its implementation, with a breadcrumb path back to the parent.
- Attach a meter, scope or logic probe to a terminal or a deliberate test point. Show whether it refers to intent or a specific physical build. A removed target leaves a visible unbound probe.

## Assembly workflow

Choose an implementation and package assignment. Move between the diagram and bench while retaining selection, probes and view bookmarks. Inventory is unrestricted. The learner can inspect markings, footprint, pin 1, polarity and datasheet before placement.

| Mode | Interaction and guarantee |
| --- | --- |
| Manual | Pick up, rotate, insert, remove and wire parts. Predict valid fit without quietly fixing wiring mistakes. |
| Guided | Show translucent placement suggestions and highlight the next socket pair. Allow a different choice. |
| Collaborative | The learner positions or locks some parts. The assistant proposes the remainder and accepts corrections. |
| Automatic | Generate a complete placement and wiring proposal for supported constraints. Report why a partial proposal remains incomplete. |
| Optimised | Compare alternatives against named objectives such as length, crossing count, area, probe access and clearances. Show trade-offs and the search budget. |

A placement solver treats locked components, permitted board area, conflicting occupied holes, package orientation, lead pitch, reserved regions and required connections as constraints. Wire neatness and total length can be preferences. A solver may return a feasible design without proving global optimality. Manual work can retain an electrically faulty build for diagnosis. Mechanical impossibility and electrical disagreement have different warnings.

A breadboard defines its actual internal contacts, center trench and power rail segments as data. Wire insulation crossing another wire has no electrical effect. A reversed IC retains its physical pin numbers. A loose lead remains open. Each of the four rails on the 420-socket board connects all 30 positions. Use exact contact rules for connectivity. Physics can animate a flexible wire, but incidental mesh overlap cannot close a circuit.

## Layer manager

The intended interaction borrows visibility, opacity, selection, locks and groups from image editors. Several independent categories can be shown together.

| Category | Examples | Editing rule |
| --- | --- | --- |
| Physical stack | Substrate, copper, solder mask, paste, silkscreen, board outline | Manufacturing order, thickness and material changes are explicit design edits |
| Parts | ICs, passives, heatsinks, connectors, enclosure | Display by side, height, package family or reference |
| Electrical | Supply, return, buses, clock, selected signal | Derived from net membership and actual connectivity |
| Functional | Power supply, oscillator, processor, memory, I/O | Named groups can span physical layers |
| Simulation | Voltage, current, logic activity, temperature when supported | Show units, source model, time and legend |
| Engineering | Clearances, dimensions, keep-outs, violations, fabrication notes | Overlays can expose constraints without modifying them |
| Annotation | Learning notes, hypotheses and review markers | Store separately from conductive geometry |

Each group supports hide, solo, dim, color, lock, selection filtering and named visibility presets where meaningful. A display lock and a design edit lock are different. Hiding an object never disables simulation, deletes copper or suppresses a rule violation. Reordering visual overlays does not reorder the fabricated stack.

### Navigation

| Action | Expected result |
| --- | --- |
| Schematic to plan | Map selected symbols to their footprints, preserving independent coordinates |
| Overhead orthographic to isometric or perspective | Tilt around the selected object without changing grid-space distances |
| Front to back | Mirror the view, reverse near-to-far display order, keep physical layer numbers and pin identities |
| Rotate or orbit | Keep a selected pad as the pivot. Allow exact quarter turns and continuous orbit |
| Explode | Separate rendered surfaces with a continuous spacing control while preserving real thickness |
| Depth scroll or X-ray | Select a depth range, fade obstructing layers and inspect a hidden route |
| Cross-section | Position a cutting plane through a via or package and show actual spans and clearances |
| Restore view | Recover camera, visibility, annotations and selected objects from a named bookmark |

A separate **move component to opposite side** command changes the physical design. It must revalidate pad mapping, orientation, clearance and routing. A camera flip never does this.

### Following a signal through a board

A schematic can show a compact route overlay on a selected electrical wire, including physical layer labels and via markers. A via is an annotation on the logical connection. It must not introduce a new logic gate or imply a new electrical net. Branching routes need a path choice and endpoint labels.

In the [XOR output study](labs.md#xor-and-four-layer-board), toggle L1 directly from the wire. Its copper becomes hidden while the connection from U1.11 to TP1 stays visible. A cut through the via reveals why its plated barrel can traverse two planes without contacting them. Show start and end layers explicitly for blind or buried vias. Distinguish unrouted, isolated, connected and shorted cases with labels and patterns.

## Persistent physical environment

Support multiple benches, drawers, shelves and instruments with saved controls, lead bindings and camera poses. Build toward a navigable hierarchy of room, device, enclosure, assembly, board, component, package and available internal representations. Use different levels of detail. Display an abstract fallback when no accurate interior is available.

The asset pipeline should combine hand-built instruments and furniture with parameterised devices. Generate resistor bands, capacitor markings, DIP/SOIC/QFP/QFN/BGA bodies, connector pins, boards and flexible cables from dimensions and metadata. Verify that pin anchors still match the footprint after every asset revision. An attractive mesh cannot substitute for an electrical model.

## Review scenarios

- Place an IC, lock it, ask for a shorter jumper route, move an unrelated part and check that a stale proposal is replanned.
- Open a saved faulty build. Compare the intended capture with the actual one, identify the wrong contact, repair and undo.
- Keep a scope attached to a pin while alternating between schematic, board plan, underside and exploded views. Removing the pin must invalidate its binding.
- Swap a through-hole package for a surface-mount alternative. Keep logical pin roles, flag the old holes or pads and request a new placement.
- Turn off sound, reduce motion and repeat the same operations using keyboard navigation and non-color cues.
