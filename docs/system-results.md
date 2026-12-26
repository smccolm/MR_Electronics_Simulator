# Bench OS results · 26 December 2026

[Run the lab](system.md) · [Fixed entries and memory budget](system-abi.md) · [S1–S3](roadmap-system.md) · [Research](research.md)

The resident program executes inside Bench-8. The shell, program selection, nested calls and device effects all retire real guest instructions. The chosen design uses a separate Bench-8/2 image for nested services. Original standalone programs continue to run with revision 1 semantics.

## Reproduce the comparison

From a checkout with .NET 10, run

~~~sh
dotnet test tests/Bench.Tests
dotnet run --configuration Release --project tests/SystemLab -- docs/bench-os.asm docs/bench-leaf.asm
~~~

The [comparison program](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/SystemLab/Program.cs) runs each case on Full and Direct. The independent interpreter checks registers, the return bank, RAM and display against the clocked model on every retirement. The test also compares the final state with a separate fast replay. The second command checks the published listings. Omit both paths to print a fresh annotated ROM. See the [hosted run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51932913576/job/160565785789) for `OS_TRIAL`, `OS_RUN` and `OS_IMAGE`.

## S1 · Start with one return address

The [leaf demo](bench-leaf.asm) occupies 28 words. On revision 1, `EAEBEC` produced `>A>B>C>`. RAM 00 kept the sentinel 90, RAM E0 held 67, and the lamps displayed 67. The program retired 93 instructions, took 186 complete cycles for those instructions and reached edge 374. The two additional edges fetched the next blocking read. The prompt was restored after each key.

## S2 · Compare two return mechanisms

The same task enters an outer routine, calls an inner routine to print A, resumes the outer routine to print B and returns to the caller to halt. Output was `AB` in both designs.

| Implementation | ROM words | Retired | Cycles | Edges | Return storage |
| --- | ---: | ---: | ---: | ---: | --- |
| Revision 1 software stack | 35 | 37 | 74 | 148 | X points into E0–E7, EF records errors |
| Revision 2 hardware stack | 9 | 9 | 18 | 36 | Dedicated SP and eight bytes separate from RAM |

The software prototype pushes known continuation addresses and dispatches returns through comparisons with two labels. Its 35 words include checks and fault handlers. It cannot implement arbitrary indirect returns with the existing ISA. The hardware implementation spends additional modeled storage and control logic to free X, support general return addresses and reduce guest code. The comparison measures guest instructions. It does not estimate circuit area, propagation delay, power or host execution time.

| Test | Outcome |
| --- | --- |
| Software stack at capacity or empty | Writes 1 or 2 respectively to EF and halts |
| Self-call on revision 2 | Eight calls retired. The ninth stops at edge 34 with `STACK_OVERFLOW` and all eight frames intact |
| Empty return on revision 2 | No retirement. `STACK_UNDERFLOW` at edge 2 |
| Empty blocking read | No retirement. `WAIT_KEY` at edge 2 |
| Poll, conditionally read, halt | Empty queue takes three instructions, a ready key takes four and is consumed once |

The arrival test adds a key at edges 0, 1, 2, 3, 4 and 10 of the same four-word program. The first ready test sees only the first three schedules. The later blocking input receives the character in all six trials. Adding a key after a rising execute edge cannot alter the already prepared transfer.

## S3 · Link and launch

The [default listing](bench-os.asm) uses 130 resident words and 15 words for Counter. That leaves 111 words free out of 256. Replacing Counter allows a client of at most 126 words. The ROM digest covers word bytes in instruction order. The saved blueprint also records the revision, service table, source, compiler metadata and client map.

Both adders followed the same sequence without an unexpected divergence. Each row includes all prior instructions since boot. The shell waits at the input instruction after each row.

| Action | Edge | Retired and checked | Service events | Lamp value |
| --- | ---: | ---: | ---: | ---: |
| Boot | 206 | 51 | 21 | 0 |
| Monitor, WZPQ | 566 | 141 | 53 | 90 |
| Echo, A | 734 | 183 | 73 | 65 |
| Counter | 1458 | 364 | 117 | 7 |
| Landing, AAAA | 2010 | 502 | 153 | 16 |

[System tests](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/Bench.Tests/SystemTests.cs) cover valid and failed links, service depth, a waiting client, repeated launch, Monitor bounds, both Landing outcomes, ready timing, explicit faults and a nonterminating Byte client. A schema 10 Byte program with a stored slot and a historical cursor is replayed before and after an OS session. The test compares the serialized captures and checks that altered OS metadata is rejected.

The [Godot trial](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/src/GodotClient/ComputerSystemTrial.cs) clicks the real program cards, inspects a previous call, uses F1 on relocated source, stores a game, exercises both faults, recovers Carry and recalls Landing. [Shared-session tests](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/session.py) compare CLI and MCP results, test read-only previews and repeated requests, reopen the exported app's project and verify all three example slots. The [Windows workflow](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml) also runs the guide's PowerShell example from the package.

## Boundaries

The stack is modeled at register-transfer level. This experiment adds no separate gate-level memory chip or physical timing model. The kernel runs one foreground program with a static ROM, shared data and a finite input history. There are no process, storage or security boundaries between applications. Programs can intentionally change user RAM. The suspended workspace is a simulator recovery feature outside guest memory.
