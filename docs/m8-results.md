# M8 · Firmware capability and evidence

[Exercise and API](firmware.md) · [Exit criteria](../ROADMAP.md#m8) · [Hosted engineering run](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51888418661) · [Model and tool selection](research.md)

**26 December 2026 UTC.** The target is a teaching model of the **SiFive HiFive1 Rev B, FE310-G002**. It executes real 32-bit RISC-V encodings. Use it to explain source, a binary image, memory-mapped I/O and the order of pin events. Use measurements from a physical device for real-time deadlines, signal quality or power consumption.

## Exit demonstration

| Checkpoint | Observed result |
| --- | --- |
| Build Blink | 48 bytes, SHA-256 `87978df4b8e7c51fd7b2b14e7b533c3553650b37509fa0908256facc813a97b7` |
| Run to `main.s` line 6 | Tick 3, PC `0x2001000c`, GPIO19 low, LED on |
| Step one word | `sw x6, 12(x5)` writes `0x00080000` to `0x1001200c`. GPIO19 rises and the LED turns off at tick 4, 4,000 ns in Debug |
| Move the cursor to tick 3 | The old pin reads low while live state remains high. Continue to an instruction breakpoint at `0x20010014` at tick 19 |
| Break a working program | Adding `badop ` to Serial reports `ASM10` at `main.s` line 2 column 1. Its original image, output and tick 128 survive. It steps to tick 129 and reopens with the failed draft intact |
| Reproduce from another client | Godot, CLI and stdio MCP use one journal. Preview leaves the open session unchanged. Applying, requesting an earlier revision and reopening yield the expected event and image ID |

The [source and headless exercise](firmware.md#automation) requires no hardware, token or AI service. To trace a failure, compare the saved files and profile against `page.active.source` and check `page.failed.error`, `capture.stop` and `capture.truncated`.

## Capability matrix

| Area | Implemented behavior | Boundaries |
| --- | --- | --- |
| Reset | Start at `0x20010000` with integer registers, RAM, GPIO controls, UART and modeled CSRs zeroed. `mtime` starts at zero, `mtimecmp` at all ones. LED off. | Deterministic lesson start. Boot ROM, startup code, stack initialization and hardware reset sequencing are skipped. |
| CPU | One hart, 32 integer registers, `x0` hardwired to zero. Machine-mode subset with 32-bit wraparound. Word-aligned fetch. | No compressed, multiply/divide, atomic, floating-point, virtual memory, operating system, native plug-in, ELF loader or arbitrary binary import. |
| Memory | Little-endian. Up to 4 KiB of read-only program words from `0x20010000`. 16 KiB DTIM at `0x80000000–0x80003fff`. | Only loaded flash bytes exist. Byte or aligned word accesses. Unsupported addresses or widths stop the guest. No cache or wait-state model. |
| GPIO | `0x10012000` + 0/4/8/12 bytes for input value, input enable, output enable and output value. Input reads are gated by enable bits. GPIO19 idles high when undriven, sinks the green LED when low. External button on GPIO2. GPIO3 reads linked logic. | The button and feedback path are workshop wiring. Other pin functions, drive strengths, electrical loads, pull-up configuration, multiplexing, bounce and GPIO interrupts are outside this model. |
| Logic | GPIO19 and GPIO2 select one of four Boolean rows. Default XOR. A compatible M5 module supplies a frozen replacement table. | Zero-delay, combinational, two inputs, one output. No X/Z, memory, analog loading or full breadboard coupling. |
| UART0 | `0x10013000` + 0/4/8/12/24 bytes for TX, RX, TX enable, RX enable and divisor. Eight-byte RX FIFO. Empty read sets bit 31. Loopback and external ASCII injection. | Instantaneous bytes. TX always ready, divisor stored, no baud-dependent timing, serial bit waveform, watermark or UART interrupt. Disabled or full RX emits `RX_DROP`. |
| Timer | Little-endian low/high word pairs at `0x0200bff8` for `mtime` and `0x02004000` for `mtimecmp`. MTIP is high at or after the compare value. | Ideal 32,768 Hz. No oscillator drift, prescaler effects or synchronization latency. |
| Interrupt | Machine timer cause `0x80000007`, gated by `mstatus.MIE` and `mie.MTIE`. Direct `mtvec`, saved `mepc`, `mcause`, MIE/MPIE and `mret`. | No vectored mode, PLIC, other interrupts, full privileges or architectural fault handlers. Invalid accesses pause with a diagnostic. |
| Time | Debug 1 MHz, Fast 8 MHz. Integer nanoseconds per instruction. At each boundary apply queued inputs, check the timer and select the next PC. A store event identifies the retiring PC. | No cycle accuracy. An MTIP transition can be a clock crossing at the end of an instruction. External stimuli have no issuing instruction. |
| Debugger | Source and address breakpoints, step, bounded run, reset, registers, RAM, CSRs, disassembly, serial and a synchronized capture. | No watchpoints, remote GDB, source-level C debugger, continuous wall-clock execution or reverse execution. Cursor inspection replays a prefix. |
| Other targets and services | One built-in board. Wasmtime ships with the app and CLI/MCP tools. GNU, Renode and Verilator checks run on fixed repository examples. | No Wokwi adapter, other MCU, arbitrary HDL, external compiler or hosted requirement for a learner. |

## Assembly

Enter one instruction per line. Use `x0` through `x31` or aliases `zero ra sp t0 t1 t2 a0 a1`. Registers and opcodes are lowercase. Immediates are decimal or hexadecimal. Labels start with a letter or underscore. A `#` begins a comment. Both files share one label table. There are no includes, macros, data directives, external paths or linker scripts.

| Family | Accepted forms |
| --- | --- |
| Upper and register | `lui auipc add sub sll srl sra slt sltu xor or and` |
| Immediate | `addi slli srli srai slti sltiu xori ori andi`. Shift counts 0–31, other I-immediates signed 12-bit. |
| Memory | `lw lb lbu sw sb` with `offset(base)`. Peripherals require aligned words. |
| Control | `beq bne blt bge bltu bgeu` with a label, `jal rd, label`, `jalr rd, offset(rs1)` |
| System | `csrr rd, csr` and `csrw csrs csrc` with CSR then register. CSR names `mstatus mie mtvec mepc mcause`. `mret` returns and `ebreak` halts the lesson. |
| Pseudo-instructions | `li` and `la` always emit an absolute LUI/ADDI pair. `j` and `call` emit JAL to x0 and x1 respectively. `ret` emits JALR and `nop` emits ADDI. |

## Resource limits and trust

- The fixed [assembler source](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/workers/Firmware/assembler.c) builds with Clang and LLD 18 using `bash scripts/build-assembler.sh /tmp/assembler.wasm` on Ubuntu 24.04. CI compares the result byte for byte to the embedded worker. SHA-256 is `a78203fb4310e6dee418057e1cf3febdb4d634fad1e78f1faf3b7da48edb71ec`.
- Wasmtime .NET 51.0.2 creates a fresh store for each compilation. The module has no imports or WASI. Maximum linear memory is 262,144 bytes and fuel is 8,000,000 units per build. These are WebAssembly limits within the process. They do not limit all host allocations or the total cost of replaying a long project history.
- Source accepts printable ASCII, tab, CR and LF. Up to 16,384 characters including the joining newline, fewer than 2,048 newline characters across the input buffers, 192 labels, 47 characters per token and 1,024 output words. Errors report source location. A deliberately expensive common-prefix symbol fixture exhausts fuel. The previous program and the next valid build remain usable.
- Each execution history stops at 8,192 instructions. Up to 64 breakpoints and 128 scheduled inputs. Up to 2,048 events and 1,024 serial output characters are retained. Check `truncated` before relying on a complete trace. Reset for a fresh capture. Unsupported memory, exhausted trace time or leaving the program ends a run with a stop reason.
- Schema 8 stores the active binary, original files, per-word line map and tool record alongside the project journal. SHA-256 of the code identifies the bytes. The separate source digest includes the target tag, profile and exact files. Replay verifies the complete image including its toolchain. Recover the source via `review` if a different compiler or a changed image prevents reopening. A hash alone establishes no authorship.

## Independent comparisons

The [hosted check](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/tests/firmware.py) uses fixed examples only. The linked engineering run records the following observations.

| Tool | Comparison | Result |
| --- | --- | --- |
| GNU binutils 2.42 | RV32I plus Zicsr, ILP32, relaxation off, text at `0x20010000`. Expand `call` and `la` to match the workshop's chosen encodings. | Byte matches for Blink 48 B, Button 48 B, Timer 80 B, Serial 44 B and the separate 42-word instruction fixture 168 B. The latter tests encoding only. |
| Renode 1.17.1 | Load the exact four byte arrays into the release FE310 platform with the default boot setup omitted. Step Blink at instructions 3, 4 and 20. | Output register 0, 524288, 0. Timer produced 524288 and `x10 = 0x80000007`. Serial emitted `A`. Reinjecting 65 through UART0 placed 65 in DTIM. Compare state and ordering only. The platform clocks differ. |
| Renode button | Raw GPIO2 external injection with only input enabled, then a separate staged run | Raw input read 0, output stayed at 524288. Temporarily enabling the pin for injection with the CPU stopped, then restoring direction before guest execution, produced input 4 and outputs 524288 → 0 → 524288. This qualifies the polling code with staged input. **Native input-only injection failed** on this release. |
| Verilator 5.020 | Compile the trusted [SystemVerilog harness](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/fixtures/firmware/harness.sv) and compare LED inversion and XOR feedback for Button ticks 0–19 | 20 of 20 samples matched. This is a two-state logic check with fixed vectors. |

## Reproduction and regression tests

The [Workshop workflow](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/.github/workflows/bench.yml) records dependencies, checksums and exact commands. From a clean checkout use the repository .NET SDK and Godot 4.8 stable .NET. The worker is checked in. A normal source build requires no Clang or GNU RISC-V toolchain.

~~~sh
dotnet build Workshop.slnx
dotnet test tests/Bench.Tests --no-build --filter FullyQualifiedName~FirmwareTests
godot --headless --path src/GodotClient --import
godot --headless --path src/GodotClient -- --firmware-test
~~~

Use a temporary Godot profile for automated exercises. The hosted workflow runs the input trial with networking disabled on Ubuntu, captures the editor with software OpenGL, shares a project with CLI and MCP, then tests the exported x64 build on Windows Server 2025. The full engineering suite has 78 tests. The automation tests also verify a failed build, historical inspection, source review of an altered image, rejection on normal open, clean restart and file recovery. Screenshots come from the Ubuntu renderer. The Windows tests are headless.
