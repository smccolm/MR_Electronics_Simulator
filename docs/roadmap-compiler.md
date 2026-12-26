# Bench-8 follow-up · A byte compiler

[Return to the milestones](../ROADMAP.md#after-m9) · [Target](bench8-isa.md) · [Experiment](m9-results.md)

**Question.** Can a learner write a small expression and still see exactly which gates implement it?

The first [compiler experiment](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/Machine/Program.cs) compares three ways to emit `out(15 + 1)` on the current instruction set. They are emitter probes for a known expression. The workshop currently accepts assembly.

| Strategy | Words | Tradeoff |
| --- | --- | --- |
| Fold to `LOADI 16`, OUT, HALT | 3 | Correct output for a constant expression. Removes the carry demonstration and can change flags. |
| LOADI, ADDI, OUT, HALT | 4 | No scratch memory. Preserves the visible operation. Best first teaching target. |
| Save the right operand to RAM, load the left, ADD from RAM, OUT, HALT | 6 | Needs a reserved byte. Applicable to more expressions when the right operand is computed. |

## C1 · Expressions with a source map

- Parse unsigned byte constants, identifiers, assignment, addition, subtraction, parentheses and output. Keep source spans. Define wraparound and refuse unknown variables or out-of-range constants.
- Implement a small independent evaluator. Emit readable Bench-8 assembly with a map from each input span to its words. Retain arithmetic in the default profile. Reuse the existing assembler and bound compilation effort.
- **Exit.** Compile the Carry expression, step from its plus sign to C4 in F12 and match the evaluator on the published 64 input pairs. Return source diagnostics and the map through CLI and MCP.

## C2 · Values and control flow

Allocate fixed RAM locations for variables and a bounded spill area. Reserve system locations through the [monitor contract](roadmap-system.md). Add branch labels and a structured loop. Reject a program exceeding 256 words or its data budget before replacing the active ROM.

**Exit.** Compile a keyboard loop and a counter, compare complete output transcripts against the evaluator and report line-level overflow errors. Save source, emitted assembly, map, target and tool version with the blueprint.

## C3 · Evaluate larger targets

Measure direct emission against a small intermediate representation on the same examples. Revisit a general compiler backend only after a calling convention, stack, memory model and relocation rules exist. [LLVM's backend guide](https://llvm.org/docs/WritingAnLLVMBackend.html) describes the register, instruction and calling-convention work a general target entails. A C ABI, dynamic allocation and native execution are outside C1 and C2.
