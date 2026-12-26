# Byte compiler results · 26 December 2026

[Hands-on exercise](compiler.md) · [Milestones](roadmap-compiler.md) · [Research](research.md) · [Machine verification](m9-results.md)

**Decision.** Keep Learn as the first profile. It makes `+` a real instruction that a learner can inspect at the carry wire. Compact is available for exploring optimization and fitting more code. Both run on the same Bench-8/1 hardware. This completes C1, C2 and the C3 comparison.

## What was compared

The [qualification program](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/Compiler/Program.cs) uses the compiler API, the existing assembler and two M5 adder designs. Its [first full run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51927445509/job/160548582102) is the source of the observations below. Search the log for `BYTE_`. To repeat with .NET 10, run from a checkout

~~~sh
dotnet test tests/Bench.Tests
dotnet run --configuration Release --project tests/Compiler
~~~

1. The statement evaluator executes the original syntax tree with named variables and byte arithmetic. It shares the scanner and parser with both profiles. It does its own arithmetic, control flow and device calls.
2. The clocked machine runs assembled words with the selected circuit. An instruction interpreter independently checks architectural state at each retirement. This layer catches a broken carry wire even if the final output is never written.
3. At HALT or an input wait, the compiler check compares the stop, consumed keys, named RAM values and **ordered writes** to both ports. Two identical writes count twice. Comparing only the final screen, lamp transitions or last register value would miss them.

The arithmetic matrix uses all ordered pairs from `0, 1, 15, 16, 127, 128, 254, 255`. Each of the 64 pairs ran both addition and subtraction in both profiles on Full and Direct. All 256 executions agreed, including explicit expected values for both writes. Another 384 runs checked all six unsigned comparisons for those pairs in Learn on Full. These boundary samples supplement the [M9 machine tests](m9-results.md). They do not exhaust all programs or byte pairs.

## Program comparison

Ten fixtures ran in both profiles on both circuits for 40 executions. Both the evaluator comparison and the cross-profile device transcripts agreed. Paired counts are Learn / Compact. Writes count both ports. All halted except Waiting, which paused for another key.

| Program and input | ROM words | Scratch bytes | Instructions retired | Writes |
| --- | ---: | ---: | ---: | ---: |
| Carry | 4 / 3 | 0 / 0 | 4 / 3 | 1 |
| Counter | 15 / 15 | 0 / 0 | 102 / 102 | 16 |
| Echo, LAB then LF | 13 / 13 | 0 / 0 | 36 / 36 | 6 |
| Waiting, AAAA | 13 / 13 | 0 / 0 | 39 / 39 | 8 |
| Spill, ZY | 17 / 17 | 2 / 2 | 17 / 17 | 2 |
| Nested branch and loop | 18 / 18 | 0 / 0 | 81 / 81 | 6 |
| Fold, two constant expressions | 10 / 5 | 1 / 0 | 10 / 5 | 2 |
| Empty blocks and definite assignment | 15 / 15 | 0 / 0 | 12 / 12 | 1 |
| Ordered reads, ABC01 | 18 / 18 | 3 / 3 | 18 / 18 | 2 |
| Scroll, 96 characters | 13 / 13 | 0 / 0 | 966 / 966 | 96 |

Compact converts each expression to postfix terms, then reconstructs it with pure constant subtrees reduced. Dynamic reads retain their order. Both strategies share statement emission and assembly. Compact saved six words across this corpus (136 to 130). All savings came from Carry and Fold. The latter also avoided one scratch location.

### Cost on the hosted Linux runner

One warm-up per profile, then three Release batches per profile in alternating order. Each batch compiled all ten inputs 128 times for 1,280 builds, including maps, hashing and assembly. Allocation counts come from the current thread. Timings exclude machine execution and are observations on a shared runner.

| Profile | Batch times in microseconds | Median per compile | Managed bytes per batch |
| --- | --- | ---: | ---: |
| Learn | 21,064 / 20,648 / 20,615 | 16.13 µs | 16,271,360 |
| Compact | 22,530 / 22,554 / 22,407 | 17.60 µs | 17,936,384 |

The smaller ROM came with additional compiler allocations. There is no speed threshold or claim about other machines. A folded instruction can change carry and zero flags, timing, scratch contents and which physical paths are exercised. Byte programs cannot read CPU flags directly. The output contract concerns the language's observable behavior on a working machine.

## Integration and limits

- [Unit tests](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/Bench.Tests/CompilerTests.cs) exercise source positions, the gate and lamp timing, repeated seeks, input order, wrapped values, definite assignment, storage and parser limits, a cut wire, project migration and replay rejection. A failed build keeps the earlier running image.
- The [Godot input trial](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/src/GodotClient/ComputerCompilerTrial.cs) exercises F1, the actual highlighted text, generated assembly, profile switching, Counter, Echo, invalid edits, competing edits and blueprint recall. The [session checks](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/session.py) cover CLI and MCP, preview vs apply, historical replay, all three portable slots and reopening the exported application’s file.
- [Workshop CI](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml) runs the compiler suite, software-rendered screenshots, an isolated input test and the exported Windows app. The headless guide sample is run from the package. The Windows executable remains unsigned.
- Bounds and syntax are in the [language guide](compiler.md). A comparison that exhausts its budget is inconclusive. An input wait certifies only the observed prefix. A bug in the shared parser could affect both sides. The assembly interpreter and circuit model validate different aspects of execution.
- The compiler emits a standalone ROM. Upper RAM remains free for the [Bench OS services](system-abi.md) when linking a client. A system ABI, stack, loader, general C compiler and native code execution are outside this delivery.
