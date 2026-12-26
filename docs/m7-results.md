# M7 · Blueprint reuse, import coverage and scale

[Library guide](library.md) · [Acceptance criteria](../ROADMAP.md#m7) · [Hosted run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51882584832)

**26 December 2026 UTC.** All 64 engineering tests passed in the linked run. The directory library exposes 13 original starter entries and user-saved versions to Godot, the CLI and the stdio MCP adapter. The load test generates additional data in temporary storage. No synthetic entries are shipped in the collection.

## Exit exercise

| Check | Observed behavior |
| --- | --- |
| Find a design | The same four NAND gates are discoverable by component, package aliases and XOR table 0110. Half and Full retain their exact dependencies. Range queries exclude designs with unknown limits |
| Place and adapt | X1 and X2 pin versions 1 and 2 on the same sheet. A new fork changes one member and records its parent. The original remains unchanged |
| Upgrade and undo | A model comparison precedes the proposal. Repinning preserves X1.OUT on a wired test. Undo restores the pre-upgrade drawing and definitions together |
| Recover | Damage the SQLite file, query to regenerate it, rebuild explicitly and compare the project bytes. Remove the fork manifest and replay the older project. Previously placed models survive independently |
| Review before sharing | An unknown licence, missing dependency, parent cycle or unsupported device blocks the share response. A verified test fixture returns the whole parent chain. Resaving an installed block preserves its source pin |
| Reuse other work | A flat RC sheet produces the same normalized model as the starter. A saved bench layout restores the sockets on a matching empty board. An instrument preset replays without copying the original traces |

The Windows job starts the exported executable headless and exercises the packaged CLI and MCP server. The Ubuntu job also runs the library in a fresh profile with networking disabled and renders the [library](figures/library.jpg), [comparison](figures/variants.jpg) and [import review](figures/review.jpg) through Godot and software OpenGL. The tests send real key and click events. Desktop GPU speed, physical component tolerances and end-user usability remain unmeasured.

## Import coverage

| Input | Checked | Boundary |
| --- | --- | --- |
| SPICE | Two versions of the repository RC subcircuit normalize to the matching starter model. The absent package declarations remain visible in the comparison. See the independent results below | A single named passive R/C subcircuit. No source execution, active device models or include resolution |
| KiCad | 11 boards exported, filled and saved by the hosted KiCad 7.0.11 job. Each library mapping preserves the same 19 electrical pads and comparison data. Covers N, D and PW on two and four layers, two alternate routes and three fault cases | Inspection only. Model behavior, text, rules, dimensions of pad drills, exact contours and mechanical detail remain outside the map. See [M6](m6-results.md) |
| tscircuit Circuit JSON | A trial array yields an inventory of source components, ports and traces | Evaluation only. No code execution, validated pin model, placement or exchange guarantee. See [technical review](research.md) |
| Local manifests | Version 1. Hash verification, explicit retention, duplicate candidates and repair after damage | A checksum detects change. Provenance and permissions require human review. No registry, automatic licence interpretation or signature verification |

### Independent electrical comparison

The test instantiates a fixed, repository-owned copy of the divider as a subcircuit in ngspice. The library imports the same text and runs the drawing's linear solver. Both use a 5 V step, a 1 kΩ shunt, 10 µF and an initially discharged capacitor. The ngspice pulse has a 1 µs rise. The tolerance at 5 ms is 2 mV.

| R1 | Library at 5 ms | ngspice at 5 ms | Absolute difference |
| --- | --- | --- | --- |
| 1000 Ω | 1.579383 V | 1.580209 V | 0.826 mV |
| 1500 Ω | 1.130201 V | 1.130731 V | 0.530 mV |

The steady output changes from 2.5 V to 2.0 V. The ideal time constant changes from 5 to 6 ms. This test covers two reference cases only. A user-provided import is never passed to ngspice by the library.

## Search measurements

Medians of three trials on hosted Ubuntu 24.04. Times are in milliseconds. The [raw results](m7-benchmark.csv) record each trial, including the first runtime warm-up.

| Entries | Build | Entries/s | Index bytes | Cold | Warm median | Warm p95 | Six sketches | Rebuild |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1,000 | 59.1 | 16,934 | 1,073,152 | 0.566 | 0.301 | 0.362 | 0.058 | 41 |
| 10,000 | 425.2 | 23,520 | 10,334,208 | 0.68 | 0.334 | 0.428 | 0.082 | 435.1 |
| 100,000 | 4314 | 23,180 | 104,734,720 | 0.811 | 0.518 | 0.58 | 0.086 | 4271.5 |

The benchmark streams deterministic three-device manifests through validation, hashing, card extraction and SQLite FTS5. Each trial creates a new database for each size. The cold query is the first lookup through a fresh SQLite connection after the build. The operating system file cache is not flushed. Runtime warm-up can dominate the first small case. Each warm series contains 50 repetitions on fresh connections. The query combines a selective tag, component, declared 1–5 V range and origin and must return exactly the final row. A negative provenance query must return none.

The preview timing covers vector generation for six requested models and excludes display rendering. The recovery step overwrites the index with invalid bytes, checks rejection, regenerates from the same source stream and verifies the result. Real sidecar corruption and automatic repair are separate integration tests. The synthetic rates exclude enumerating and reading 100,000 individual files. They do not predict latency for every free-text search, large circuit or desktop.

## Reproduction

From the repository root with the pinned .NET SDK, run the engineering tests and scale trial. CI also installs ngspice, KiCad and the Godot .NET build on the corresponding hosted jobs.

~~~sh
dotnet build Workshop.slnx
dotnet test tests/Bench.Tests --no-build
dotnet run --configuration Release --project tests/Scale
python3 tests/library_spice.py
~~~

See `tests/Bench.Tests/LibraryTests.cs`, `tests/session.py`, `tests/kicad.py`, `tests/Scale/Program.cs` and the Workshop workflow. The scale trial and integration tests use temporary projects. The library test flag is intended for a scratch session or a new, explicitly marked test project.
