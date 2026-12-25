# M1 · Owning a circuit and its history

[Project guide](projects.md) · [Milestone](../ROADMAP.md#m1) · [Verification plan](verification.md)

**25 December 2026.** The [acceptance run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51774308171) exercises Godot 4.8 stable .NET, .NET 10, the ModelContextProtocol 2.5.0 stdio server and Microsoft.Data.Sqlite 10.0.16. The [workflow](../.github/workflows/bench.yml) uses GitHub-hosted Ubuntu 24.04 and Windows Server 2025. Linux builds the solution, runs the tests, checks the electrical response with ngspice, renders the bench in software OpenGL and packages the Windows build. Windows exercises the exported executable and bundled tools. No local desktop or physical circuit is required.

**Observed results.** All 15 library cases passed. Both hosts negotiated MCP 2025-11-25 and discovered eight tools including the typed edit array. Both emitted `LIVE_EQUIVALENCE_AND_STALE_REJECTION_OK`, `INSPECTOR_UNDO_OK` and `MCP_EDIT_AND_CATALOGUE_OK`. On Windows, wait for the durable edit before issuing requests and inspect the exported app's log after shutdown. Waiting for an immediate log flush produced a false timeout.

## Exit demonstration

[The process test](../tests/session.py) starts with a temporary directory. Linux uses the built CLI, Godot editor in headless mode and the actual MCP adapter. Windows uses the self-contained binaries from the archive. No mock protocol or network service is involved.

1. Create and checkpoint a new RC project using the CLI. Save an identical input for a separate CLI edit.
2. Open the saved project in Godot. Inject the **1** key into the inspector input path. R1 changes from 1000 to 1500 Ω at revision 1. The ideal final output falls from 2.5 V to 2 V and the time constant grows from 5 to 6 ms.
3. Negotiate MCP, discover the tools and compare circuit state, contact diagnostics, electrical parameters and undo availability against the standalone CLI. Send stale CLI and MCP edits against revision 0. Both must return `REVISION_CONFLICT`.
4. Call `project_undo` through MCP while the app is open. Godot must see R1 restored at revision 2 with redo available. Close the app, retry the same request and verify that it still returns the original receipt. Read revision 1 without rewinding the project.
5. Preview an MCP edit without advancing the head. Apply it, compare with the CLI reference, checkpoint and rebuild the catalogue. Compare the project bytes before and after indexing.

## Engineering checks

| Gate | Evidence |
| --- | --- |
| CORE | [Project tests](../tests/Bench.Tests/ProjectTests.cs) cover integer transforms, stable IDs through rename, split and merge remaps, physical opens, shorts, unresolved models and edited values in the generated netlist. [Godot smoke](../src/GodotClient/Lab.cs) exercises socket picking and view independence |
| API | An invalid second edit rejects the group. A lock blocks a direct mutation. One of twelve contenders at a single revision succeeds. Undo restores the prior snapshot and a branch discards redo without deleting historical revisions |
| SAVE | A failing writer leaves revision and state unchanged. A stray interrupted temporary file is ignored. A malformed primary recovers from the validated backup. Schema 1 migrates on save. A future schema stays untouched. Index deletion, rebuild and malformed input leave original projects unchanged |
| LIB | Select R2 and C1, name the two ports, place twice, override, fork, publish a new version and upgrade only X1. Verify X2 still has its own value and pin names. Reject recursive and absent dependencies. Reopen and replay a saved definition |

For a clean source run follow [the build instructions](getting-started.md#build-from-a-checkout). After import on Linux, set `GODOT` to the .NET editor executable and run `python3 -u tests/session.py` at the checkout root. The Windows test expects the unpacked artifact in `lab`. Python orchestrates CI only. Running the shipped programs requires no Python installation.

## Boundaries

This milestone delivers one editable assembly and a logical project model. It does not simulate new topologies, place blueprint copies on a board, provide an import browser or implement the M2 drawing tools. The UI shows the RC assembly and a count of findings. Detailed pin groups, locks and blueprint operations are available via the shared API. The generated inspector key event exercises the application but does not measure personal desktop performance. Save tests inject failures and corruption in controlled files. Power-loss testing and very long journals remain open. There is no automatic editing of hardware or background AI service.
