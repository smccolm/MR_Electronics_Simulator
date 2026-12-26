# Bench-8 follow-up · From monitor to system software

[Return to the milestones](../ROADMAP.md#after-m9) · [Monitor exercise](computer.md#monitor) · [Target](bench8-isa.md)

**RAM agreement with [Byte 1.0](compiler.md).** On Bench-8/1, the compiler owns 00–BF for named bytes and C0–DF for scratch use. E0–FF stays unused by generated code for a possible monitor. This is a provisional reservation. There are no resident services or reserved ROM entry points yet. A combined image will need a smaller code budget and a versioned service contract. Handwritten assembly can still use all 256 bytes.

**Current baseline.** The monitor is ordinary guest code. It accepts commands, reads and writes RAM through X, drives the output latch and waits on the keyboard. It occupies the ROM as a standalone program. The [subroutine fixture](m9-results.md) exercises a single return address.

The current machine has one LINK register and a read-only instruction space. A second CALL discards the first return address. A blocking IN cannot poll other devices. RAM contains data only. These constraints favor a small single-task service library linked with the application.

## S1 · Define a resident interface

Reserve a ROM entry table and a RAM scratch range. Specify the input registers, return values, preserved state and error convention for read key, write character, clear screen, output latch and return to prompt. Start with leaf routines. Keep the monitor and one client in one ROM image with fixed entry words.

**Exit.** From a prompt run a client that reads a key and writes it to RAM and the display, then returns. Compare every retirement, preserve the user's RAM region and restore the prompt after repeated runs. Publish the memory budget and the assembly listing.

## S2 · Reentrant calls and input

Prototype a bounded software stack and compare its word and cycle cost with adding a stack pointer to a separate hardware revision. Evaluate a keyboard-ready status port. Define overflow and underflow errors. Do not change revision 1 encodings in place.

**Exit.** Two nested services return correctly, an overfull stack produces an explicit fault, and an absent key cannot hang the host. An older saved machine still replays identically.

## S3 · A small operating environment

Introduce a loader only after specifying how program storage changes and how the previous image is recovered. Start with a named table of linked programs. Add one CLI/MCP launch and recovery contract and a visible service-call trace. Test a monitor, the [compiler](roadmap-compiler.md) client and [Landing](roadmap-game.md) against the same interface.

Processes, preemptive scheduling and memory protection need explicit hardware support and separate experiments. Compare the services-first approach in [Nand2Tetris Project 12](https://www.nand2tetris.org/project12) with the much broader scope of [MIT's xv6 teaching system](https://pdos.csail.mit.edu/6.1810/2024/xv6.html).
