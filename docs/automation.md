# AI operation and troubleshooting

[Overview](../README.md) · [Architecture](architecture.md) · [RC exercise](labs.md#rc-bench)

## One operation contract

Every tool needs a reliable programmatic path for control and observation. An assistant must be able to diagnose an incorrect build without reading values from screenshots. The same operation also has to work when a learner uses the interface without an assistant.

**Implemented through Bench OS.** The [project commands](projects.md), [drawing API](drawing.md#automation), [assembly API](assembly.md#automation), [instrument API](instruments.md#automation), [logic API](logic.md#automation), [PCB API](pcb.md#automation), [library API](library.md#automation), [firmware API](firmware.md#automation) and [computer API](computer.md#automation) cover JSON, CLI and twenty standard I/O MCP tools. Both attach to the open Godot inspector over a current-user named pipe or acquire an exclusive file lease for a standalone command. The adapter uses the official C# SDK. The [legacy CLI](getting-started.md#use-without-a-window) still runs independent solver checks.

The table and repair example below are a proposed extended vocabulary. Use the project and drawing guides for runnable examples. Previews submit the same edits again against the original revision when approved.

## Capabilities

| Area | Representative operations | Observable result |
| --- | --- | --- |
| Session | `capabilities.list`, `project.open`, `project.inspect`, `project.save` | Available versions, targets, limits, revision, dirty state and dependencies |
| Design | `circuit.create`, `component.place`, `component.rotate`, `wire.connect`, `net.inspect` | Persistent IDs, changed terminals, connectivity diff and warnings |
| Assembly | `placement.propose`, `placement.lock`, `assembly.inspect`, `assembly.move_lead` | Contact map, constraints, conflicts, cost measures and unresolved parts |
| Views | `camera.focus`, `camera.flip`, `layer.set_visibility`, `layer.set_opacity`, `board.explode` | View ID, selected entities, pose, stack and saved preset |
| Blueprints | `library.search`, `blueprint.extract`, `blueprint.instantiate`, `blueprint.compare` | Versions, ports, dependencies, provenance and behavior differences |
| Simulation | `simulation.run`, `simulation.step`, `simulation.pause`, `simulation.cancel`, `simulation.sweep` | Run ID, simulated time, solver status, progress and result references |
| Bench | `supply.configure`, `generator.configure`, `meter.measure`, `scope.capture`, `spectrum.analyse` | Units, terminal pairs, time range, raw sample references and measurement settings |
| Logic | `logic.truth_table`, `logic.drive`, `logic.capture`, `logic.state_table` | Inputs, outputs, unknowns, timestamps and event history |
| Diagnosis | `diagnostics.compare_connectivity`, `diagnostics.check_ratings`, `fault.inject`, `run.compare` | Violations, affected entities, assumptions, alternative explanations and evidence |
| Bench OS | [`computer_lab`](system.md#automation) with `link`, `boot`, `launch`, `reboot` and `recover` | Prompt, active program, service history, return stack, input deliveries and linked source |
| Byte | [`computer_lab`](compiler.md#automation) with `compile`, `check` and a preview or apply batch with `seek` | Diagnostics, assembly, word-to-source map, evaluator and device transcripts, selected clock edge and logic probes |
| Computer | [`computer_lab`](computer.md#automation) with `clock`, `cycle`, `step`, `wire`, `keys`, `compare` and `fast` | Hardware and ROM identity, full register state, RAM, display, latch, adder gates and first mismatch |
| Programming | [`firmware_lab`](firmware.md#automation) with `build`, `break`, `step`, `run`, `cursor` and `inspect` | Binary identity, build log, CPU state, simulated time and pin events |
| Collaboration | `change.preview`, `change.apply`, `history.undo`, `history.redo`, `project.fork` | Diff, base revision, accepted operations, reversible transaction and conflict information |

Provide capability discovery at the level of tool, installed backend and current model. A batch-only solver cannot advertise live pause. A headless session can edit a saved view preset without claiming a camera has moved on a screen.

## Collaboration protocol

1. **Inspect.** Read the project revision, target build, selected objects and user locks. Resolve human names to immutable IDs. If a name maps to several objects, report candidates.
2. **Plan.** Build a typed sequence against a known base revision. Calculate connectivity changes, affected bindings, new placements and unresolved constraints. Present proposed geometry as a ghost overlay when appropriate.
3. **Commit.** Apply the authorized scope atomically. A preview is available for review. Routine user-authorized actions can execute directly. User locks are binding until explicitly changed.
4. **Resolve conflicts.** If a learner moves or locks an object while a plan is pending, reject a stale apply. Show what changed. Recompute against the new revision without silently discarding the user's edit.
5. **Verify.** Re-run the original test with the same conditions, compare results and report uncertainty. Keep a failed diagnosis available for review.
6. **Recover.** Undo a whole accepted transaction, or work on a separate variant and merge a reviewed subset. Revalidate dependencies when accepting only part of a proposal.

### Example repair preview

For the working M3 request format, see the [assembly plan and repair](assembly.md#automation). The example below illustrates a future expanded contract.

A jumper currently runs from B11 to C12. For this exercise, moving its first end to B10 reconnects the load. The preview should show the expected effect before any repair is applied.

~~~json
{
  "operation": "change.preview",
  "requestId": "repair-017",
  "projectId": "rc-bench",
  "baseRevision": 17,
  "target": { "kind": "assembly", "id": "breadboard-1" },
  "edits": [
    {
      "operation": "assembly.move_lead",
      "instanceId": "jumper-load",
      "lead": 1,
      "from": "B11",
      "to": "B10"
    }
  ]
}
~~~

~~~json
{
  "status": "preview",
  "proposalId": "proposal-017",
  "baseRevision": 17,
  "changedContacts": ["B11", "B10"],
  "restoredConnections": [["out", "R2.1"]],
  "lockConflicts": [],
  "unresolved": [],
  "requiresNewRun": true
}
~~~

An apply operation names the proposal, its base revision and a new idempotency key. Repeating a successful request with the same key and identical payload returns the prior result. Reusing the key for a different payload is an error. Undo creates a new revision. Historical runs keep their original inputs.

## Diagnosing rather than guessing

For the RC case, inspect the schematic and the actual conductive groups, capture the same stimulus on both builds, and check whether the measured output tends toward 2.5 V or 5 V. An open load and an incorrectly valued load might produce similar symptoms. The contact graph and an independent resistance check with sources disabled distinguish them. Report evidence separately from hypotheses.

A second example is a distorted amplifier. Record the source and load, inspect DC bias, inject a known signal and probe consecutive stages. Identify the first stage with clipping, propose a correction on a copy and show comparable before/after captures. Do not claim a fault solely from a visually flattened, undersampled trace.

## Service behavior

- Separate read-only queries, reversible edits, simulation jobs, view operations and external side effects. Scope each client to its project. Keep manual editing available if the assistant disconnects.
- Return structured diagnostics with a code, severity, entity IDs, explanation, recovery options and evidence references. Examples include `REVISION_CONFLICT`, `LOCKED`, `MODEL_MISSING`, `INVALID_MAPPING`, `NON_CONVERGENCE`, `UNSUPPORTED` and `CANCELLED`.
- Publish ordered events such as revision changes, job progress, trace readiness and worker exit. Support reconnection from a sequence number or a fresh snapshot. Use references and bounded queries for large traces.
- Treat imported scripts, firmware, model directives and external file references as untrusted. Validate paths, restrict worker access, limit CPU, memory and output, and prevent project text from issuing commands. Never put credentials into a blueprint or diagnostic bundle.
- Keep simulation separate from any eventual physical driver. Connecting real hardware requires explicit target selection, independent limits, clear live status and a tested stop path. Loading a project alone never activates hardware.

**Acceptance** — Run the same exercise via manual controls and headless automation. Compare final connectivity, run settings, numerical tolerances and diagnoses. Test a concurrent user edit, retry, undo, solver failure and assistant disconnect.
