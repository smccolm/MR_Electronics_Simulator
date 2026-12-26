# Projects and blueprint library

[Overview](../README.md) · [Architecture](architecture.md) · [Worked examples](labs.md)

The [project guide](projects.md) covers the single-file journal, named ports and overrides. The [M7 library](library.md) implements local collections, review, search, portable settings, forks and pinned schematic upgrades. See the [tested scope](m7-results.md) before using the longer-term design below.

## Blueprint behavior

A project is the learner's working environment. A blueprint is a reusable, versioned design with named ports and a defined behavior. An instance places a particular revision of that design in a project. An implementation records how it was built. An experiment records how it was tested.

Select a circuit or subcircuit, identify all wires crossing the selection boundary, suggest ports and ask the author to name or group them. Include power, ground, enable, clock, bus width and direction where applicable. Warn about hidden global dependencies. Preserve test points and the relationship to the original design.

Two uses of the same counter share a definition but have separate state. Opening a block exposes the underlying circuitry. Offer explicit choices to edit the definition, override an allowed parameter or fork a new design. A published update never silently changes older projects.

### Hierarchy

~~~text
NAND gate
  XOR built from four NAND gates
    Half adder
      Full adder
        Multi-bit adder
          Arithmetic logic unit
            Processor
              Complete computer
~~~

This is one path through a dependency graph. A full adder also needs carry logic. Physical packages and logical blocks need not align one-to-one. The four NAND units can share one 74HC00 and a common power connection. Different physical implementations may allocate units differently while meeting the same port contract.

## Proposed portable format

A blueprint is a directory during authoring and may be packaged as a single archive for sharing. Use versioned UTF-8 JSON for structured data and retain large waveforms, meshes and previews as separate content-addressed assets. The following tree is illustrative.

~~~text
xor-four-nand/
  blueprint.json
  circuit.json
  schematic.json
  documentation.md
  models/
  implementations/
    breadboard-dip/
    pcb-soic/
    pcb-tssop/
  tests/
    truth-table.json
  experiments/
  previews/
  sources/
~~~

| Record | Required information at the relevant stage |
| --- | --- |
| Manifest | Schema version, stable identity, revision, title, summary, author, source, licence status, tags, ports, dependencies and asset checksums |
| Circuit | Typed parts, model references, parameter values with units, terminal identities, net membership and nested instances |
| Schematic | Sheet geometry, symbol positions, junctions, routes, labels, groups and notes |
| Implementation | Target type, physical units, packages, pin mappings, placements, contacts, materials, layer stack, locks and known discrepancies |
| Model | Provider, version, provenance, supported analysis, assumptions, limits and availability |
| Test | Initial state, stimulus, expected values, tolerance, required model fidelity and pass conditions |
| Experiment | Target revision, settings, instrument bindings, solver version, seed, captured results, diagnosis and notes |
| Preview | Generated thumbnail, applicable variant, capture date and originating revision |

Store source values and explicit units. Normalize for calculation while retaining display preferences. Use stable machine IDs and readable names. Distinguish an intentionally missing model from a broken reference. A design can be useful for inspection even if only part of it can be simulated.

## Search at scale

SQLite with FTS5 is a proposed local catalogue. Index manifests, descriptions, notes and provenance. Use structured columns and dependency edges for package, pin count, component family, supply range, model coverage and tested conditions. Use a normalized input/output ordering for combinational truth-table lookup. Expose pin permutations as explicit matches. Sequential behavior needs a state specification.

Examples of useful questions include finding implementations of XOR in one through-hole IC, designs using a specific active component, and filters tested over a requested frequency range. Label declared specifications separately from measured or simulated evidence. A search result is a candidate until its conditions are checked.

- Generate thumbnails and extract deeper metadata lazily. Never load the entire circuit collection into the workshop scene.
- Validate content hashes and compare behavior before offering duplicate merges. Similar names or waveforms alone do not establish identical designs.
- Keep collection folders, tags, named searches, favourites and dependency browsing independent of filesystem paths.
- Support exact versions, side-by-side comparisons, dependency impact reports, reviewed upgrades and rollback.
- Rebuild the entire index from project files. A missing or corrupt index must not destroy the collection.

## Sourcing and adapting designs

Keep a clear distinction between an original design, a collaboration, a reproduction from a documented source and an adapted variant.

1. Record the origin URL or citation, author, retrieval date, source revision, declared licence, attribution and known restrictions. Record changes and parent links for adaptations.
2. Preserve a permitted original separately from normalized data. When redistribution is unresolved, store a reference and keep restricted assets outside public exports.
3. Review SPICE control directives, included files, scripts, archives and firmware before running anything. Use the restricted workers described in [automation](automation.md).
4. Parse a documented subset, list unsupported constructs, map pins and units, compare original connectivity and review changes before promoting the import.
5. Save a baseline test and attach its evidence. Show separate statuses for parsed, inspectable, simulated, test-passing and physically measured. Never infer physical validation from a successful import.

## Reliability commitments

Stage writes, verify checksums and atomically publish a complete manifest. Keep a last-good revision and recovery journal. Migrate a copy, compare IDs, dependencies, geometry and test expectations, then retain a rollback path. Reject dependency cycles and incompatible schemas with usable diagnostics. An absent dependency shows a placeholder with its expected identity and version.

For sharing, produce a manifest of included, omitted and externally required files. Exclude local credentials, absolute private paths, caches and unrelated bench contents. Save a snapshot of the exact dependency graph so someone else can reproduce the experiment.
