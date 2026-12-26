# M9 · Verification of Bench-8

[Carry exercise](computer.md) · [Specification](bench8-isa.md) · [Acceptance criteria](../ROADMAP.md#m9) · [Hosted run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51917470062)

**26 December 2026 UTC.** The [engineering tests](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/Bench.Tests/ComputerTests.cs) and [comparison suite](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/Machine/Program.cs) run independently of Godot. The hosted workflow uses Ubuntu, .NET 10 and Godot 4.8 stable .NET. A separate Windows Server 2025 job checks the exported x64 archive. All 93 engineering tests passed in the linked run.

## Reproduce the visible event

| Edge | Detailed model | Independent interpreter |
| --- | --- | --- |
| 0 | Reset, A and latch zero | Same reset state |
| 4 | Word `010F` loads A with `0F` | A = 15 |
| 8 | Word `0201`. B3 gate `H2/Carry` sees `11`. C4 feeds B4. A = `10` and latch = `00` | A = 16 and latch = 0 |
| 11 | Word `0300`. OUT_WE high, output mux bit 4 selects one and the flip-flop still holds zero | No instruction boundary here |
| 12 | PC 2, source line 3. Latch changes 0 → 16. Only indicator 4 lights | Latch = 16 |
| 16 | Word `0400`. Halted, PC 4, latch unchanged | Four instructions retired, same registers, RAM, display and I/O |

Carry ROM SHA-256 is `7b98815db97dfb3e55f8f78923019fc4b7a04c0854e55b11be0c27ee60d1098b`. The same lamp event is asserted in the CLI and MCP test. The F12 trial uses the input controls to select a gate and cursor, open and reconnect C4, change the adder, operate the keyboard, play Landing, submit invalid assembly and recall a working blueprint. It inspects the latch immediately before and after the falling edge, then reopens the machine at edge 11. The packaged Lab C project also replays three separate slots on Windows.

**Fault sensitivity.** Opening C4 forces B4's carry-in to zero. The generated carry bit stays high. The detailed machine returns A = 0 while the interpreter returns 16. Comparison stops at retirement 2 with `DIVERGED` and field `A`. No incorrect LED write can occur before the mismatch is visible. Repair and reset reproduce the good trace. A separate test installs an intentionally incorrect learner-defined cell and observes the same stop.

## Comparison coverage

- **Adder inputs.** Two hardware designs × 256 left bytes × 256 right bytes × two carry-in values = **262,144 cases**. Compare the full nine-bit sum to integer addition.
- **First instruction.** All **65,536** possible words were disassembled and reassembled. Each was executed from reset with one K key available. All 32 opcodes were reached. **4,623** words retired and **60,913** gave the same invalid opcode, reserved operand or port error in the two models. The test checks behavior of the first instruction only. A valid branch can still lead to an absent word at the next fetch.
- **Execution.** Run the following eleven programs on both the Full and Direct adders. For each hardware design the suite checks 6,023 retirements, plus the blocking and fault cases. The fast interpreter also runs separately to check the final state and stop reason.

| Fixture | Stimulus | Retired per design | Stop | ROM hash prefix |
| --- | --- | ---: | --- | --- |
| Carry | `four Lab C words` | 4 | `HALT` | `7b98815db97d` |
| Monitor | `WA>WB<P?C>PWZP` | 138 | `WAIT_KEY` | `01bd87084581` |
| Landing | `DRAAAA` | 91 | `WAIT_KEY` | `c659aec1ee05` |
| Scroll | `eight copies of abcdef0123456789` | 384 | `WAIT_KEY` | `88d1aef57eca` |
| Subroutine | `CALL / RET and byte overflow` | 6 | `HALT` | `cd2c7fa891b0` |
| Flags | `ALU, flags, X and conditional branches` | 20 | `HALT` | `56e7ac7479fd` |
| Ram | `fill 256 bytes, read FF` | 1283 | `HALT` | `8e2b0900535a` |
| Loop | `ADDI, STOREX, LOADX, OUT, INCX, JMP` | 4096 | `TRACE_LIMIT` | `f544af38231c` |
| BadPort | `raw 0305` | 0 | `INVALID_PORT` | `67df21b268fa` |
| BadJump | `jump to absent word 42` | 1 | `FETCH_FAULT` | `aea2394de57c` |
| EmptyInput | `IN 1 with no keys` | 0 | `WAIT_KEY` | `8155675d2527` |

The test source contains the exact programs. The hosted log records the full SHA-256 values in `BENCH8_PAIR` lines. The [state map](bench8-isa.md#clock-and-state-map) identifies the fields compared after each write boundary.

## Timing trials

The [first comparison run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51916186184) used the same six-word Loop program, 4,096 retirements per run and 64 repeats per trial, in a Release build. Both paths received one warm-up trial. The checked path includes four clock edges, the reference step and complete state comparison at each instruction. The fast path runs only the independent interpreter. Both omit UI, disk and trace formatting.

| Trial | Fast instructions/s | Checked instructions/s |
| --- | ---: | ---: |
| 1 | 122,772,574 | 4,040,382 |
| 2 | 190,317,990 | 6,125,776 |
| 3 | 176,480,409 | 6,078,265 |

Use the fast path for an expected software result. Inspect the checked machine for wiring faults or gate probes. Hosted runner speed varies. These numbers describe execution throughput on one fixture. They give no clock frequency, physical propagation delay or frame rate guarantee.

## Follow-up probes

- [Compiler](roadmap-compiler.md) — 64 ordered pairs from 0, 1, 15, 16, 127, 128, 254 and 255. For each pair all three generated variants produced the expected low byte on the latch. Folded, immediate and RAM-temporary variants retired 3, 4 and 6 words respectively. This probe observes the output only across variants. A general compiler must preserve any live flags and memory.
- [System software](roadmap-system.md) — the monitor supports interactive RAM reads, writes, address changes and terminal output. The single-link CALL/RET fixture demonstrates a leaf routine. Nested calls, loading arbitrary programs from data RAM and multitasking remain open.
- [Original game](roadmap-game.md) — Landing accepts real or virtual keys. The regression inputs include docking, falling off the register and restarting. The guest makes every game decision.

## Reproduction and limits

From a clean checkout with the pinned SDK and a Godot 4.8 .NET executable on PATH

~~~sh
dotnet build Workshop.slnx
dotnet test tests/Bench.Tests --no-build
dotnet run -c Release --project tests/Machine
godot --headless --path src/GodotClient --import
godot --headless --path src/GodotClient -- --computer-test
~~~

The [workflow](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/.github/workflows/bench.yml) additionally uses a clean offline profile on Ubuntu, captures the actual interface under software OpenGL and tests the [shared-project CLI and MCP operations](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/session.py). Windows application checks run headlessly. The packaged [CLI exercise](computer.md#automation) requires no editor or SDK.

Differential testing covers the cases above. It cannot prove agreement for every program history. The models share the input image, state shape and device contract. Control-flow combinations and all possible RAM contents are not exhaustively enumerated. The structural adder and register-transfer model do not simulate transistor behavior, gate delays or electrical loading. A custom adder can diverge outside the tested inputs. The three slots are project-local. The ISA, memory layout and control sequencing are fixed in revision 1.
