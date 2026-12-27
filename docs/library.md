# Blueprint library

Module names belong to each result for the current browser session. Esc releases a name field. Revisit a result to resume a draft. Preview names before placing. Add definition only creates no board instances. Closing the browser discards name drafts. The PCB example is independent of a breadboard preview.

[Start here](getting-started.md) · [Project commands](projects.md) · [Results and limits](m7-results.md)

For complete projects, boards and saved module versions, open the [module library](build.md#module-library) with **Ctrl+M**. You can also reach it from the **Module library** button in this view.

Press **F10** from the 3D bench or the drawing. The library shares a collection between projects in the same folder. **Return** takes you back to the previous view. **Schematic** opens the drawing.

![The blueprint library in Godot](figures/library.jpg)

## First exercise

1. Start with a blank sheet. In the library, select **Loaded divider v1** and choose **Place X1**. Repeat with **v2** to place **X2**. Both blocks have IN, OUT and GND ports.
2. Choose **X1** under **On the sheet**. The comparison runs each block separately from the same ideal 5 V step, with no external load. Predict how increasing the input resistor will affect the steady output and the charging time. Read the two results.
3. Choose **Upgrade X1**, then **Undo**. X1 should return to v1 and X2 should stay on v2. **Redo** reapplies that exact edit. Changing a library entry never updates the project automatically.
4. Select v1 and **Fork design**. Keep R1 and enter 2200 for its new value in ohms. Change the suggested ID to `MyDivider`. Choose **Review changes → Save locally** and place the new version. Compare it with its parent.
5. Choose **Schematic**. Each block is an ordinary drawing symbol. Move it, rotate it or connect its named terminals. A placement alone supplies no voltage or ground. To run one block, remove unused blocks, connect a step source from ground to IN, connect GND to ground and wire OUT to a label. Probe IN, OUT and ground with A, B and Ref. Press **F5**.

![Comparing the response before upgrading X1](figures/variants.jpg)

The comparison is an isolated test with a discharged capacitor. It does not predict the rest of a loaded sheet. A lock or a different port contract prevents the upgrade. The schematic keeps wires, orientation and probe bindings when the version changes. To create more copies after importing a version into the project, use **9** in the drawing to cycle through its block definitions.

## Find and reuse a design

Type a free-text prefix or combine filters in the search box. Use **/** to focus, **Ctrl+A** to replace the text and **Clear** to reset. The filter buttons narrow the kind. Page arrows request six more entries.

| Search | What to look for |
| --- | --- |
| `fn:filter part:C1 tag:rc` | A filter that includes capacitor C1 |
| `part:resistor v:1-5` | A declared range containing 1 through 5 V. Unknown ranges are excluded |
| `truth:0110 pkg:PDIP-14` | XOR with outputs 0, 1, 1, 0 in binary input order |
| `pkg:SN74HC00PW` | The same logical design by a part number |
| `from:adapted` | Forks with adapted origin |
| `tag:local` | Entries saved in the Godot review screen |

The search range is an author declaration for a simulation, never a hardware rating. Combinational truth keys concatenate output words in port order for ascending binary inputs. For example the half adder uses S then C. Sequential blocks require state and timing, so they have no combinational key. The logic cards use the same definitions as [F8](logic.md). Follow **Related** from XOR to Half to Full. The inspector also shows versions, exact model candidates and parent links. The API lists each relationship separately. No candidates are merged automatically.

**Save drawing** makes a reusable block from the current flat resistor and capacitor sheet. Label at least two distinct nets. A grounded step source can identify IN, its reference identifies GND and probe B can identify OUT. Without a step, probe A can identify IN. Explicit net labels take priority. Other nets stay private. The source, probes, screen positions and physical build remain in the original project. A drawing containing nested blocks, buses or unresolved parts must be simplified before capture. To try this, load the standard RC drawing and save it under a new ID. It should be flagged as a duplicate candidate of the matching built-in version.

**Save layout** records seats, jumpers and probe sockets separately from a drawing. Press **F10 → Save layout**. Replace the proposed **Library ID** with an unused name such as `MyFirstRC`. Start with a letter and use up to 48 ASCII letters, digits, hyphens or underscores. Select **Review changes → Save locally**. To reuse the layout, open **F10 → Layouts**, select the saved entry and choose **Fit to drawing** on an empty board with matching schematic IDs and component models. The built-in RC layout pairs with the [loaded RC drawing](drawing.md). Check continuity before running.

**Save experiment** captures the last configured rack setup, including the source, acquisition settings and meter. Select **Run experiment** to run it on the chosen fixture or current project. Traces stay in their original [instrument archive](instruments.md).

## Import and review

**Import** opens a sample. **Unsupported parts** shows how a diode and a file include are handled. **Paste** reads text only on that click. It detects a KiCad PCB starting with `(kicad_pcb`, a Circuit JSON array or a SPICE subcircuit. Assign a unique ID and enter a source citation. Review again after changing a field. The screen saves a private version and discards the original text. Full rights metadata and optional original retention are available through the API.

![Reviewing a SPICE file with an unsupported diode and include](figures/review.jpg)

Copy the text of `examples/divider.cir` from the Windows package, or use this supported example with the paste button.

~~~spice
* Divider example
.subckt stage IN OUT GND
R1 IN OUT 1k
R2 OUT GND 1000
C1 OUT GND 10u
.ends stage
~~~

- Use one subcircuit with 1–16 distinct named ports and up to 128 two-terminal R and C devices. Use identifiers beginning with a letter. The parser uppercases names. Numeric ground 0, models, expressions, continuations and other directives are outside this subset. A leading asterisk introduces a full-line comment.
- Unsuffixed values use ohms and farads. Supported multipliers are G, MEG, K, M, U, N and P, case insensitive. M means milli. Capacitors normalize to µF. The drawing accepts 1–10,000,000 Ω and 0.001–10,000 µF. A partial conversion cannot be placed.
- KiCad supplies a [read-only board map](pcb.md) with pads, nets, layers, tracks, vias, planes and losses. It does not supply a simulation model. Circuit JSON supplies an experimental inventory only.
- Unknown models and missing licences remain visible. No imported directives, included files or code execute. No URL is fetched. Only keep source material you are permitted to retain.

## Storage

The hidden `.mr-library` folder contains immutable `.mrblueprint` records, an advisory write lock and the disposable `cards-v1.sqlite` search index. Keep the manifests backed up with the projects. **Rebuild** regenerates the index from built-in definitions and intact local files. The API reports damaged filenames. Restore those files from a known good copy, then rebuild. The index cannot reconstruct lost source records. An existing project contains the passive models and pin bindings it uses and can replay independently.

The project history includes earlier edits even after undo. Permission checks apply to the library's **share** result only. Review the contents of a project and its backups separately before copying them outside the workspace.

## Automation

Use `Cli.exe library FILE.mrlab` with JSON on standard input, or pass the same object as `request` to the stdio MCP tool `library_lab`. The project must exist. The response carries `ok`, `projectId`, `revision` and `result`. A failed request includes a machine-readable `code`. The library API accepts an optional project ID and historical revision for reading a particular project state.

~~~json
{"operation":"search","filter":{"component":"Nand","package":"SOIC-14","truth":"0110","limit":6}}
~~~

| Operation | Request fields and result |
| --- | --- |
| `search` | Optional `filter` with text, kind, function, component, tag, package, truth, minV, maxV, origin, family, digest, uses, offset and limit. Default page 24, maximum 100. Search is a list of cards |
| `inspect` | `key` such as `Full@1`. Returns manifest, closure, warnings, versions, duplicates, reverse links and sharing status |
| `preview` | `key`. Returns strokes and captions in a 256 × 112 sketch. Only create these for visible cards |
| `compare` | `key` and `other`, in that order. Returns changed member IDs, port compatibility and both test outcomes when supported |
| `place` | `key` plus optional `target` and `at` grid coordinates for circuits. Returns proposed project edits. Logic sets the active module and layout proposes seating commands |
| `upgrade` | Destination `key` and existing sheet `target`. Returns a comparison and proposed install and repin edits |
| `review` | `info`, `format` and the corresponding source fields. Returns a normalized manifest, report and digest without publishing a version |
| `save` | Repeat the review with the same fields and returned `digest`. The new version must be unused. Any changed reviewed content requires another review |
| `share` | `key`. Returns a dependency-closed array of reviewed manifests to the caller. No network transfer or third-party publication occurs |
| `rebuild` | Returns the number indexed and damaged filenames |

For a proposal, pass the returned edits to [project_edit](projects.md) with the returned project ID, observed revision as `baseRevision`, a fresh request ID and `preview:true`. Check the result before applying the same batch with `preview:false`. A stale revision is rejected. Use `project_undo` to revert one applied batch. Library saves are independent of project undo.

~~~json
{"operation":"place","key":"Divider@1","target":"X1","at":{"x":-8,"y":-4}}
~~~

~~~json
{"operation":"upgrade","key":"Divider@2","target":"X1"}
~~~

Here is a private review with a source citation. Replace the citation and rights fields with verified information for your own work. The workshop records assertions and hashes. It cannot verify ownership.

~~~json
{
  "operation":"review",
  "format":"spice",
  "info":{
    "id":"FirstFilter",
    "version":1,
    "title":"First RC filter",
    "function":"low pass",
    "tags":["practice","rc"],
    "minV":0,
    "maxV":5,
    "credit":{
      "origin":"third-party",
      "source":"Local teaching example",
      "revision":"1",
      "reuse":"local",
      "retain":false
    }
  },
  "document":".subckt LowPass IN OUT GND\nR1 IN OUT 1k\nC1 OUT GND 10u\n.ends LowPass"
}
~~~

For `spice`, `kicad` and `circuit-json`, supply the original UTF-8 text as `document`. The limits are 1,000,000 document characters and 1,500,000 request characters. For `fork` give the parent key and an optional `target` member and `value` in its existing units. For `definition` give the key of a passive project blueprint. For `drawing` capture the flat passive network from the selected project revision. For `layout` use the current board. For `experiment` supply an [instrument setup](instruments.md#automation) as `experiment`. To rerun from automation, inspect the saved entry and pass `manifest.model.experiment` as the `setup` of an instrument study.

~~~json
{"operation":"review","format":"fork","key":"Divider@1","target":"R1","value":2200,"info":{"id":"MyDivider","title":"My divider","credit":{"changes":"Raised R1 to 2200 ohms"}}}
~~~

Use exact `id@version` strings in `info.dependencies` and `info.parent`. The credit fields are `origin` (original, third-party or adapted), `author`, `source`, `revision`, `retrieved` (YYYY-MM-DD), `licence`, `reuse`, `attribution`, `changes`, `retain` and `reviewed`. Record attribution obligations and any restrictions in `attribution`. Use `reference` for citation and hash only, `local` for private material or `redistribute` when that permission is established. Set `retain:true` only when the original may be kept. A retained source accompanies a successful share result. Incomplete review, missing provenance, unresolved licences, unsupported conversions, cycles and missing dependencies block the share result. Forks inherit a parent link, so the parent must also pass. Built-in lessons are local by default.

When values differ only in decimal formatting or device order, the passive model fingerprint still matches. The review digest also covers the source, authorship and metadata. A digest detects accidental change and does not authenticate the author.
