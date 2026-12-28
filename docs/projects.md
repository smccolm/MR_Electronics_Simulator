# A shared workshop project

[Run Lab A](getting-started.md) · [M1 checks](m1-results.md) · [Longer-term automation](automation.md)

For the editable workshop, start with [assembly commands](assembly.md#automation) and the [schematic API](drawing.md#automation). These workspaces and the [logic](logic.md#automation), [firmware](firmware.md#automation) and [computer](computer.md#automation) labs share one revision and undo history. The first example below still targets the original M1 exercise.

## Choose the starting breadboard

The project API and MCP `project_create` accept `breadboard` and `linkRails`. The CLI accepts one JSON request on standard input via `Cli project <path.mrlab>`. For example, to start with the Jameco rail jumpers, use

```json
{"operation":"create","title":"Large station","breadboard":"jameco3220","linkRails":true}
```

Omit `operation` for the MCP arguments. Omit `linkRails` for an empty board at revision 0. The linked option requires Jameco and creates ten jumpers at revision 1. Use the revision and project ID in the reply when editing. An absent `circuit.board.breadboard` means `compact`. Socket names are layout-specific, including [Jameco sections and posts](assembly.md#jameco-valuepro). Each saved board retains its layout in module transfers. New boards added inside a project inherit the active board type.

## Try a live edit on the legacy fixture

The Windows archive contains the app and both automation programs. Open PowerShell in the extracted folder. This example creates a new project in the current directory. Choose an unused filename. Existing projects are protected.

~~~powershell
$lab = Join-Path (Get-Location) 'First.mrlab'
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
function Invoke-LabRequest($Request) {
    $Request | ConvertTo-Json -Depth 12 -Compress | & $cli project $lab | ConvertFrom-Json
}
$first = Invoke-LabRequest @{ operation='create'; title='First filter'; tags=@('RC','demo'); source='My bench' }
$first.build
.\MRLab.exe -- --legacy --lab-file "$lab"
~~~

In the workshop press **1** once. R1 changes from 1 kΩ to 1.5 kΩ. Leave the workshop open. Read the updated revision and preview the effect of disconnecting the load.

~~~powershell
$now = Invoke-LabRequest @{ operation='inspect' }
$now.build.response
$move = @{
    operation='preview'
    projectId=$now.projectId
    baseRevision=$now.revision
    edits=@(@{kind='move'; target='J1'; member='J1.1'; text='B11'})
}
$trial = Invoke-LabRequest $move
$trial.comparison.findings
$trial.build.response
~~~

The preview reports an open connection. Godot still shows B10. To commit the change, submit the same edits and expected revision with a unique request ID.

~~~powershell
$move.operation = 'apply'
$move.requestId = [guid]::NewGuid().ToString()
$updated = Invoke-LabRequest $move
$updated.code
~~~

Undo in Godot with **Z**. Repeat the exact apply request to retrieve its original receipt. Inspect again to see the actual head. A fresh ID with the old base revision returns `REVISION_CONFLICT`. Re-read the head before proposing a revised operation.

From a checkout, use `dotnet run --project src/Cli -- project FILE.mrlab` and send one JSON object on stdin. The optional next argument can supply the JSON instead. The CLI prints one JSON reply. Exit status 0 means success and 2 means rejection. The old standalone `--spice` examples are separate.

## Attach an MCP client

Start the stdio adapter from your MCP client. Substitute absolute paths for the two examples. An existing project must have the same path in Godot and the MCP configuration. The client can also create a new file at its configured path. The tools have no path parameter and do not launch Godot. There is no network listener or persistent service to install.

~~~json
{
  "mcpServers": {
    "electronics": {
      "command": "C:\\Lab\\tools\\mcp\\Mcp.exe",
      "args": ["--file", "C:\\Lab\\First.mrlab"]
    }
  }
}
~~~

From source after a Debug build, use `dotnet` as the command, followed by the absolute path to `src/Mcp/bin/Debug/net10.0/Mcp.dll`, then the same file arguments. Use stderr for diagnostics. Stdout carries protocol messages.

| MCP tool | Arguments | CLI operation |
| --- | --- | --- |
| `project_create` | Optional title, tags array and source | `create` |
| `project_inspect` | None | `inspect` |
| `project_compare` | None | `compare` |
| `project_edit` | projectId, baseRevision, requestId, edits array and optional preview, which defaults to true | `preview` or `apply` with an edits array |
| `project_undo`, `project_redo` | projectId, baseRevision, requestId | `undo`, `redo` |
| `project_save` | projectId, baseRevision | `save` |
| `project_save_as` | projectId, baseRevision, title (a new file name in the project folder) | `saveAs` |
| `project_replay` | atRevision | `replay` |
| `schematic_example` | None | Returns a reusable edit array |
| `schematic_measure` | Optional revision, spice, threshold and save | `measure` |
| `assembly_measure` | Same options, uses the physical clips | `measure --assembly` |
| `live_scope` | One [live scope request](#live-scope) for a bounded run, raw sample page, comparison or replay | `scope FILE.mrlab` |
| `assembly_plan` | Project ID and base revision | `plan` |
| `assembly_synchronize` | Project ID and base revision | `synchronize` |
| `assembly_view` | Project ID, base revision and camera | `orient` |
| `computer_lab` | One [computer request](computer.md#automation) for logic binding, program assembly, [Byte compilation and checking](compiler.md#automation), [OS boot and recovery](system.md#automation), timing, model comparison and blueprints | `computer FILE.mrlab` |
| `firmware_lab` | One [firmware request](firmware.md#automation) for source, build, debug, replay and pin capture | `firmware FILE.mrlab` |
| `library_lab` | One [library request](library.md#automation) for search, review, reuse, upgrades or sharing checks | `library FILE.mrlab` |
| `pcb_lab` | One [board request](pcb.md#automation) for inspection, checks, proposals or KiCad data | `pcb FILE.mrlab` |
| `pcb_view` | projectId, baseRevision, view and optional bookmark A or B | `boardView` |
| `logic_lab` | One [logic request](logic.md#automation) for catalogue, probes, events, tables or thresholds | `logic FILE.mrlab` |
| `instrument_study` | One [study request](instruments.md#automation), including its operation | `instruments FILE.mrlab` |

Try asking an assistant to inspect the revision, preview R2 at 2.2 kΩ and explain the change in final voltage. Give it permission to apply the change, then undo that group from the bench. An example `project_edit` argument object follows. Replace the sample project ID and revision.

~~~json
{
  "projectId": "388b89cf-b33f-43e9-a6e5-465d4cb38620",
  "baseRevision": 1,
  "requestId": "experiment-42",
  "edits": [{"kind":"set","target":"R2","unit":"ohm","value":2200}],
  "preview": true
}
~~~

## Edit reference

See [physical edits](assembly.md#physical-edits) to place a symbol, wire sockets, attach a clip, lock a part or save an exercise. The original `move` and `lock` commands below belong to the legacy model.

An accepted batch of 1 to 128 edits makes one revision. Every item needs a kind and target. Target IDs are case-sensitive. IDs start with an ASCII letter and contain at most 48 letters, digits, underscores or hyphens. Pin names add a dot and pin number. A revision belongs to a project UUID. Changing a label leaves references intact. Distances in the package transform are integer nanometres. Back placement reverses local X and Z, then rotates by quarter turns about Z before translation. Moving the camera never enters the journal.

| Kind | Target and additional fields |
| --- | --- |
| `set` | R1 or R2 with `unit` of `ohm` and `value` of 1000, 1500, 2000, 2200, 3300 or 4700. C1 uses `uF` and 4.7, 10, 22 or 47 |
| `rename` | Part ID and new display label in `text` |
| `rewire` | Part ID, pin ID in `member` and intended net ID in `text`. Use a fresh name to split or an existing one to merge. Inspect `remaps` |
| `move` | J1 with `member` of `J1.1` and `text` of B10 or B11. Changes assembly only |
| `unresolved` | New ID, description in `text`, intended net in `member`. Adds a one-terminal placeholder and reports the absent model and contact |
| `lock`, `unlock` | Part or instance ID. A lock blocks direct changes until explicitly unlocked or undone |
| `extract` | Blueprint ID, integer version starting at 1, selection of top-level part IDs and ports mapping boundary names to nets. Optional title in text, source and array of pinned dependencies |
| `fork` | New blueprint ID and original `definition` such as `load@1`. The fork records its origin |
| `place` | New instance ID, pinned definition and port-to-parent-net bindings |
| `override` | Instance ID, member part ID, value and unit |
| `upgrade` | Instance ID and newer definition of the same family with compatible port names. Preserve supported overrides |

### Make two independent copies

Use this array as `edits` on a new project. Extraction leaves the original intact. Every net shared with an unselected part has exactly one named port. These two copies share a definition. The second uses a different load resistance and a different parent signal.

~~~json
[
  {"kind":"extract","target":"load","version":1,"text":"Shunt load","selection":["R2","C1"],"ports":{"input":"out","return":"gnd"},"source":"My RC exercise"},
  {"kind":"place","target":"X1","definition":"load@1","ports":{"input":"out","return":"gnd"}},
  {"kind":"place","target":"X2","definition":"load@1","ports":{"input":"second","return":"gnd"}},
  {"kind":"override","target":"X2","member":"R2","value":2200,"unit":"ohm"}
]
~~~

Check `circuit.instances` and `comparison.intended`. The two input pins are `X1/R2.1` and `X2/R2.1`. Internal nets are instance-qualified too. The pins have no breadboard placements yet, so comparison reports `UNMAPPED`. The legacy scope and verifier measure the original RC circuit. The Schematic tab can place compatible definitions as blocks and measure them independently. Logical copies, additional intended wiring and unresolved parts do not acquire a physical model automatically. M1 stores pinned dependency references and checks for cycles. A graphical hierarchy editor and simulation of arbitrary networks come later.

## Persistence and recovery

For M4 studies, keep the adjacent `.studies` folder with the `.mrlab` file. Each record carries a project UUID, revision, settings and raw evidence. The independent F5 and F6 traces use `.captures`.

The portable source is one UTF-8 `.mrlab` file. Schema 18 records a project UUID, title, tags, source, camera and accepted operations from Lab A and its initially empty drawing, assembly and logic workspace. Camera changes persist independently of electrical history. Replaying reconstructs every revision and undo boundary. Save a copy to preserve private experiments before sharing. The file includes earlier edits even after undo. Schema 1 held the identity, title and jumper position. Schema 2 held the M1 bench journal. Schema 3 added the M2 drawing. Schema 4 added the assembly. Schema 5 added logic definitions and the active module, stimulus, probe, initial memory and delay model. Schema 6 adds the Lab B layout journal, active PCB view and two camera bookmarks. The views are independent of electrical revisions. Schema 7 adds self-contained passive block definitions (`install`) and upgrades on the schematic (`repin`). The latter requires an unlocked block, the expected old key, a higher version of the same family and matching named ports. A library proposal can group both operations into a single undo step. Schema 8 adds firmware commands and the active program image. The journal retains drafts saved by the user, failed builds, inputs and cursor positions. Opening a project rebuilds recorded programs and checks the active image against replay. A mismatch fails with `FIRMWARE_IMAGE_MISMATCH`. Schema 9 adds the Bench-8 command journal and an explicit hardware and ROM pair. On reopen the reconstructed pair must match the saved one or the session reports `COMPUTER_IMAGE_MISMATCH`. Replaying the journal restores all three blueprint slots, keyboard input, live edge and trace cursor. Schema 10 adds [Byte](compiler.md) commands, language and profile, and a compiler record on the active blueprint. It contains the original source, its hash, word map, variable addresses, spill budget used, target and version alongside the assembled image. Assembly-only blueprints omit that record. Replaying Byte uses the installed compiler and verifies the resulting active pair. An incompatible change requires a migration or retention of the old compiler. Schema 11 adds [Bench OS commands](system.md#automation), a revision 2 ROM and a versioned resident map with its linked Byte client. Replay reconstructs the suspended workspace, slots, timed keyboard deliveries, live edge, stack and trace cursor. The active hardware and linked image are checked against replay. There is no saved native executable or mutable RAM dump to trust. Schema 12 journals board-only parts, ratings and insulation. Schema 13 adds versioned package placement and held switch state. Schema 14 adds independent bench supplies, setpoints and protection state. Schema 15 adds versioned drawing generation and symbols for catalogue parts and regulated supplies. Schema 16 adds the syncPart edit for controlled transfers between corresponding parts. Schema 17 adds named boards, nested module versions, cables and cross-board probes. Schema 18 adds portable module imports with pinned source identities and board-local edit sequences. Earlier versions migrate in memory and the next successful write saves schema 18. Keep a copy before upgrading if you need to return to an older build. Future schemas fail closed.

**Save As** creates a sibling `.mrlab` with a new project ID. The copy keeps revision numbers, undo and redo history, exercise checkpoint, views, assemblies and embedded programs. Saved `.captures` and `.studies` records are copied with the new ID. CSV exports, backups and unsaved readings stay separate. The shared library stays in place. Use a unique filename of up to 80 characters without directory separators. Existing files and backups are protected. For example, send `@{operation='saveAs'; projectId=$now.projectId; baseRevision=$now.revision; title='RC trial 2'}` through `Invoke-LabRequest`. The reply reports `SAVED_AS` and the new project ID. CLI and MCP remain bound to their original path. In the [desktop interface](getting-started.md#save-an-independent-project), Save As immediately switches to the new file.

Godot holds an exclusive lease on the adjacent `.lock` file and exposes a same-user named pipe. The lock file may remain on disk after exit. Ownership depends on the open handle. With Godot closed each CLI or MCP request briefly acquires that lease. Use a single canonical path on a local filesystem. External text edits, file aliases, network shares and concurrent sync clients are outside this coordination scheme.

Edits validate against the displayed project and revision. A write flushes a temporary file beside the target and replaces the primary before publishing the new state. The previous file becomes `.bak`. The last successful save may have the same revision as the primary. A failed save leaves the session unchanged. To recover a missing or invalid primary, close the app, preserve a copy of damaged data and pass `{"operation":"recover"}` to the CLI. Recovery validates the backup, refuses to replace a valid or future-schema primary and retains the backup. An interrupted save can leave an unused temporary file. Filesystem replacement does not guarantee survival of every power loss.

Use a fresh request ID for each apply, undo or redo. After a lost response or `BUSY`, retry the identical request including its ID. Using that ID for a different payload gives `REQUEST_ID_REUSED`. Replay reads a historical snapshot without moving the head. New edits after undo clear redo, while older revisions remain readable.

## Search the catalogue

For versioned entries, imports, tags, behavior and packages, use the [F10 library](library.md). The older project file search remains available separately.

Run `Cli.exe index DIRECTORY`, then `Cli.exe search DIRECTORY filter`. The index covers immediate `.mrlab` files and their blueprint versions. Titles, tags and source text are searchable as literal FTS5 phrases. Search returns up to 100 hits. The hidden `.mr-catalogue.sqlite` file is disposable. Rebuild it after edits or restores. The rebuild validates every journal in a temporary database before replacing the old index. Deleting the index never deletes a project.

## Synchronization

Inspect the project and use `assembly_synchronize(projectId, baseRevision)` or send this request to `Cli project file.mrlab` with the observed ID and revision.

```json
{"operation":"synchronize","projectId":"00000000-0000-0000-0000-000000000001","baseRevision":7}
```

This returns a read-only `sync` review. Choose **one** of `toBoard` and `toDrawing`. Each has a proposed board or sheet where available, `conflicts`, `steps` with action, target, before, after and ordered edits, and the full ordered `edits`. The report also has `findings`, `equivalent` and candidate `attempts`. Inspect `assembly.contacts` and `schematic.nets` for current pin membership. Use `preview` with the chosen edits to see the new contacts and warnings. A set of interdependent moves can occupy one row. Review removals and replacements first. An empty list requires no commit.

Use `project_edit` with `preview=false` or CLI `apply` to commit a chosen step or an unblocked direction with the same project ID, base revision and a fresh request ID. Reinspect after a partial application or revision conflict. A `replacesDrawing` result requires review of the generated drawing and explicit approval before committing. The desktop provides a separate confirmation for this case. Compare `assembly_measure` with `schematic_measure` on the accepted revision. Undo and redo operate on whole submitted batches.

The journal stores concrete placements, routes and probe edits. A `syncPart` edit with member `board` copies the corresponding symbol's rating or supply settings to the specified first and second sockets. Member `drawing` copies the physical rating, output settings or switch state into the existing compatible symbol while retaining its position. Package placement uses `mountPart` with a pinned version. Locks, output protection and physical validation apply during preview and replay. See the [round trip](build.md#try-a-round-trip).

## Generate a drawing

Call `assembly_generate` with the observed `projectId` and `baseRevision`. The CLI equivalent sends `{"operation":"generate","baseRevision":1}` to `Cli project file.mrlab` for revision 1. This is a read-only preview. The reply includes `draft.sheet`, the independently resolved `draft.network`, `draft.changes` relative to the current drawing, `draft.warnings` and `draft.paths`. Each path identifies the physical net, schematic anchor pin, contact strips, leads, jumper endpoints and colors, and probe channels.

Review `draft.edit` before submitting it as the only entry in `edits` to `project_edit` or CLI `apply`. Use the same project and revision and a new request ID. MCP defaults to preview. Set `preview` to false to commit. An empty sheet produces `{"kind":"generate","target":"sheet","member":"create","version":2}`. An existing sheet requires explicit `replace` and a locked drawing has no edit. A stale revision requires a fresh preview. Replay uses the recorded generator version at the original board revision. Submit the version from the preview. Old version 1 events retain their symbol and route IDs. Version 2 builds editable wire trees, with one label per named signal where space permits. A path anchor can be a device pin. Undo restores the entire previous sheet. See the [manual RC exercise](build.md#try-the-rail-continuity-test).

## Live scope

Pass the same JSON object to `Cli scope FILE.mrlab` on stdin or to MCP `live_scope` as `request`. Use the [loaded RC board](build.md#live-scope) with the three probes attached.

```json
{"operation":"run","assembly":true,"ticks":12500,"hertz":20,"msDiv":5,"edge":"A-","level":2.5,"save":true,"start":500,"length":2}
```

Use a shared `Ref` and any subset of `A`, `B` and `C`. For example, apply `{"kind":"clip","target":"C","first":"C10"}` or a drawing `probe` with `member` set to a pin. Omit the location to detach. Missing samples and DC values are null or omitted. Check `probeIssues` for attached signals that could not be measured. A capture stores empty arrays for missing inputs. Old A/B captures remain readable.

New frames include `result.frame.head`. It contains the available `a`, `b` and `c` voltages and a `leds` array of `{id, amps}` readings at `headTick`. A disconnected LED outside the solved network is absent and dark. Linked devices use board-qualified IDs. Only the current point is stored for LEDs. A triggered window may end earlier. Replay checks these readings as well as the raw traces when present. Older captures without this field still load.

The request solves a frozen revision from the low state. It leaves the open window and journal alone. Each tick is 10 µs. The example selects the falling edge at tick 7500. Sample 500 is 5 ms later, about 0.914 V on B. `result.frame.startTick` is the first raw sample and `headTick` is the simulation clock. The interpolated trigger time is relative to the first raw sample. Inspect `rows` for exact samples. Request a page with zero-based `start` and `length` of 1–512. With length zero only the summary is returned.

* **run** supports an optional historical `revision`, `assembly:false` for the drawing, 1–500000 ticks, 0.1–10 ms/div, `hertz` of 0 (step), 5, 10, 20, 50 or 100, and `edge` of `roll`, `A+`, `A-`, `B+`, `B-`, `C+` or `C-`. The level defaults to half the step height. Only `save:true` writes a record.
* **latest** reads the latest saved capture for this project and target, including long desktop acquisitions. **compare** runs a new simulation and returns each available signal minus its latest baseline at common trigger-relative times. Check both sets of probe names and references.
* **replay** resolves the saved revision and recomputes all active channels to the recorded tick. It checks the raw time and voltage arrays for exact equality. Recalculation is bounded at 500000 ticks (5 simulated seconds). Longer records remain available with **latest** and **Recall latest**. Stored SPICE decks are never executed.

## Power supply edits

Use CLI project requests or MCP `project_edit` with the observed project ID and revision. For example, preview this group on a blank project. The result should show 2 V at 0.2 A in CC for a 10 Ω load.

```json
[
  {"kind":"addPart","target":"R1","member":"resistor","value":10,"unit":"ohm","first":"D4","second":"D9"},
  {"kind":"addSupply","target":"PS1","first":"A4","second":"A9"},
  {"kind":"power","target":"PS1","member":"amps","value":0.2},
  {"kind":"power","target":"PS1","member":"on"}
]
```

The first terminal is positive, the second the return. Each `addSupply` accepts an optional `supply` object with `range`, `volts`, `amps`, `uvl`, `enabled` and `alarm`. Use the defaults to start with output off. To adjust a unit, specify `power` and a member of `range` (16, 27, 36), `volts`, `amps` or `uvl` with a numeric value in V or A. Actions `on`, `off` and `reset` omit value. Use `fit` to move the terminals. Protection runs after each board edit, so connect the load before enabling output.

Read `circuit.board.seats.PS1.supply` for controls and `assembly.actual.power` for each unit's id, mode, volts, amps and watts. Only CV and CC have valid energized readbacks. A fault has no solved values. Probe diagnostics are separate from panel readback. For a scope run, connect Ref and at least one of A, B or C within one island, then call `assembly_measure`. Watch for `SOURCE_CONFLICT`, `SOURCE_BACKFEED`, `OUTPUT_OFF` and `ISOLATED_PROBE`. [Worked example](build.md#try-the-load-test).

## Catalogue edits

Use the same [logic and transistor models](build.md#logic-and-transistor-experiments) from the desktop or API. Query `NPN`, `PMOS`, `decoder`, `driver` or a full manufacturer number. For three-pin packages use one socket and zero or two quarter turns. Read `pins` in order. A 2N3904BU at B10 puts E at B10, B at B11 and C at B12. A BC547BG reverses E and C. On a schematic `bjt`, `mosfet`, `driver`, `regulator` and `logic` have numbered physical terminals and take the selected package version and value. Use the returned package model for existing HC gates as well.

Use MCP `part_catalogue` with optional `query`, zero-based `offset` and `limit` (default 100, maximum 250) or the in-process `PartCatalogue.Search` to list the [offline parts](build.md#catalogue-sources-and-model-checks). Each entry contains ordered pins with offsets in socket pitches relative to pin 1, dimensions in mm, manufacturer, model, limits, markings, source and version. The MCP `project_edit` tool and CLI project requests accept the same edits. Search by exact manufacturer number or combine terms such as `100 nF X7R` or `8 pin opamp`. For an optical switch, mount `TCST2103` on F10 and use the same `actuate` payload as the pushbutton. Press blocks the beam and release clears it. SCRs mount along a row with cathode first. Use `kind: mountPart` with a single starting socket for rigid packages. Preview first with the observed revision. For example, this places a pushbutton and holds it down.

```json
[
  {"kind":"mountPart","target":"S1","definition":"B3F-1000","version":1,"first":"F7","turns":0},
  {"kind":"actuate","target":"S1","text":"press"}
]
```

Use `release` to open the button. For flexible two-terminal parts add an explicit `second` socket to choose the end of each lead. For example, `{"kind":"mountPart","target":"R1","definition":"CFR-25JB-52-1K","version":1,"first":"P5","second":"A10"}`. Omitting `second` uses the original formed pattern and turns. For rigid parts omit `second`. Read actual contacts from the seat's sockets. Catalogue offsets describe the default only.

 Repeat `mountPart` with the same identifier, number and version to move a package. Turns are clockwise quarter turns from the displayed default. Two-row parts accept 0 or 2. A seat's first and second fields are only the first two pins. Read all actual contacts through project inspection. Ratings are fixed and the journal resolves the exact stored version. An unknown version fails with `PART_VERSION`. Placement, lock, undo, Save As and replay preserve package identity. Use `unseat` before exchanging types.

## Board-first edits

A CLI project create or MCP `project_create` starts an empty editable board and sheet. The desktop command **File → New Project** creates a separate named project in the same directory. Use `project_inspect` and pass its projectId and revision as baseRevision for `project_edit`. Preview before committing. Use a unique requestId for the atomic group. Example edits for the [divider exercise](build.md) follow.

```json
[
  {"kind":"addPart","target":"V1","member":"step","value":5,"unit":"V","first":"P1","second":"N1"},
  {"kind":"addPart","target":"R1","member":"resistor","value":1000,"unit":"ohm","first":"A3","second":"A8"},
  {"kind":"addPart","target":"R2","member":"resistor","value":1000,"unit":"ohm","first":"D9","second":"D14"},
  {"kind":"jumper","target":"J1","first":"P3","second":"B3","color":"#e84836"},
  {"kind":"jumper","target":"J2","first":"B8","second":"B9","color":"#297ada"},
  {"kind":"jumper","target":"J3","first":"B14","second":"N14","color":"#191f28"},
  {"kind":"clip","target":"A","first":"P2"},
  {"kind":"clip","target":"B","first":"C8"},
  {"kind":"clip","target":"Ref","first":"N2"}
]
```

Measure with `assembly_measure` or CLI `measure <project> --assembly`. Check `assembly.actual.issues` for blockers. Without a target, `hasDrawing` and `matches` are both false. Board-only seats have their own value. Use member `capacitor` with unit `uF`, or the exact pairs above. Use `boardRate` with target, value and matching unit to change the rating. Use `fit` with the same ID to move a part, `jumper` to reroute and `unseat` to remove.

Use `{"kind":"recolor","target":"J2","color":"#9556d8"}` for one wire or `{"kind":"recolor","target":"board","selection":["J1","J3"],"color":"#055aaa"}` for a group. Invalid RGB strings, duplicates, non-wires and locked targets fail the group. Colors are stored as six lowercase hex digits. Missing color means the original orange FC8E25. A routing edit without color keeps the existing insulation.

Use revision for optimistic concurrency. Within a single project, a live reading at revision r is current across appearance edits when electricalRevision ≤ r ≤ revision. The capture retains its original revision. Electrical edits conservatively invalidate earlier results, including a reroute to another socket on the same strip.

## Linked boards

Read `{"operation":"boards"}` with the project CLI or use MCP `assembly_boards`. It returns the built-in kits and ordinary project inspection. The active circuit stays at `circuit`. Once a board operation is applied, `circuit.boards` holds its active ID, boardInfo (ports and origin), detached others, modules, cables, probes and linked mode. `linked.network` contains qualified pins and net representatives, devices, supply readings and run blockers. `linked.connections` reports actual continuity. `linked.warnings` includes deliberately opened cables, which may still have a parallel path. Local comparison remains available under `assembly`.

Use normal preview and apply requests with projectId, baseRevision and edits, adding a unique requestId to commit. For example, on a blank project use the following edit, then inspect the result with `measure file.mrlab --assembly`.

```json
{"kind":"assembly","target":"boards","assembly":{"action":"demo"}}
```

| assembly.action | Other fields |
| --- | --- |
| new, select, remove | id is a new name or an existing board path |
| port, removePort | id names the active board port. For port set first to a socket. |
| save, saveGroup | id names the family. Optional source records provenance. A new immutable version is assigned on each save. |
| place | id is a fresh instance name, module is the exact key such as Stage@1 or LowPass@1 |
| connect | id names the cable, first and second name endpoints such as A/OUT and B/IN. Optional color uses six hex digits. |
| open, close, removeCable | id selects a cable such as K3 or Pair.K3 |
| tap | id is A, B, C or Ref. Set first to a port or socket such as Pair.A/OUT or Pair.A/#B8. Omit first to detach. |
| linked, local | Select the physical measurement target. Connecting or tapping enables linked mode. Ordinary clip edits remain local. |

Each board has its own drawing, placement, PCB layout, logic and software. Selecting a board swaps these together. A group instance may expose a pin such as Pair.A/R1.2. Names are case sensitive. Up to eight boards, four path levels, twelve ports per board, 32 cables and 16 project module versions are supported. Remove attached cables and probes before removing a port or board. One step source, 256 devices and 64 unknown nodes remain the analysis limits. Inspect the [worked example](build.md#linked-boards) for expected values.

## Module library

[Manual controls](build.md#module-library) and the optional MCP tool `module_library` use the same file-bound project service. No AI connection is needed. Use `Cli.exe project FILE.mrlab` with a JSON request on stdin. For MCP pass the fields in `modules` directly, together with projectId, baseRevision and requestId for writes.

```json
{"operation":"modules","modules":{"action":"search","scope":"saved","query":"resistor gnd","offset":0,"limit":12}}
```

The result includes the destination project ID and revision, `modules.items`, total matches and skipped files. Choose an exact item token, then request a preview. The token pins the source project, revision, key, kind and content fingerprint. It never supplies a file path.

```json
{"operation":"modules","modules":{"action":"preview","token":"TOKEN","alias":"Stage","instance":"Left"}}
```

Read `modules.preview` for board metadata, sockets, package numbers, nets, cables, proposed destinations, warnings, importBlock and placeBlock. A missing block field indicates that check passed. Review any solver warnings before committing. Search supports scopes `all`, `saved`, `boards`, `groups`, `kits` and `here`. The page limit is 1–100. Use the same token and names in the write request.

```json
{"operation":"modules","projectId":"PROJECT_UUID","baseRevision":0,"requestId":"copy-1","modules":{"action":"place","token":"TOKEN","alias":"Stage","instance":"Left"}}
```

- `import` pins the reviewed module in the project. `place` also creates an independent board or group and can reuse an existing pin. Both require a matching destination revision. Retrying a successful request with the same request ID and arguments leaves history unchanged.
- Optional alias and instance names must be valid identifiers. Defaults choose available names. Never reuse an old preview after `MODULE_CHANGED` or `REVISION_CONFLICT`. Resolve `ID_TAKEN` by choosing a fresh name and previewing again. Use ordinary undo and redo for the entire operation.
- Only neighboring project files are read. Discovery skips reparse points, unreadable files and sources over 8 MiB or 4,096 journal events. An import supports up to 8,192 local edits. The in-memory search index can be rebuilt from these files. No paths, external project references or executable images are needed for replay. Each board is reconstructed with the normal edit validators. A mismatched fingerprint blocks import. A digest checks consistency and does not establish authorship.
- Use trusted project folders. Search reads neighboring projects, and a copy includes local edit history and saved code for selected boards. Named modules preserve their source version. Individual boards and whole assemblies use the reviewed project revision as the version. The copy can be moved to an empty folder and opened offline.
