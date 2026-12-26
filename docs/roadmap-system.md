# Bench-8 follow-up · From monitor to system software

[Return to the milestones](../ROADMAP.md#after-m9) · [Monitor exercise](computer.md#monitor) · [Target](bench8-isa.md)

**S1–S3 completed on 26 December 2026.** [Boot Bench OS](system.md), read the [programming interface](system-abi.md) or reproduce the [measurements](system-results.md).

The starting point was a revision 1 assembly monitor, a single LINK register and blocking input. The original ISA and [monitor](computer.md#monitor) remain available. Bench OS uses an explicit revision 2 ROM, a dedicated eight-entry return stack and a keyboard-ready port. Byte reserves E0–FF for the system. The combined image has room for 126 Byte words.

## S1 · Define a resident interface

- [x] The [28-word leaf demo](bench-leaf.asm) runs on Bench-8/1. The shared entry table and [full assembly listing](bench-os.asm) cover input, display, clear, lamps and return to the prompt.

Reserve a ROM entry table and a RAM scratch range. Specify the input registers, return values, preserved state and error convention for read key, write character, clear screen, output latch and return to prompt. Start with leaf routines. Keep the monitor and one client in one ROM image with fixed entry words.

**Exit.** From a prompt run a client that reads a key and writes it to RAM and the display, then returns. Compare every retirement, preserve the user's RAM region and restore the prompt after repeated runs. Publish the memory budget and the assembly listing.

## S2 · Reentrant calls and input

- [x] Compared a revision 1 software return stack with revision 2 hardware on the same nested calls. Added precise overflow and underflow stops, ready checks, arrival edges and saved-machine replay.

Prototype a bounded software stack and compare its word and cycle cost with adding a stack pointer to a separate hardware revision. Evaluate a keyboard-ready status port. Define overflow and underflow errors. Do not change revision 1 encodings in place.

**Exit.** Two nested services return correctly, an overfull stack produces an explicit fault, and an absent key cannot hang the host. An older saved machine still replays identically.

## S3 · A small operating environment

- [x] Delivered a static loader with program selectors, a suspended workspace, service history, shared CLI/MCP operations, a compiled Byte client, Monitor, Echo and Landing. Reboot restarts the installed image. Recover returns to the pre-boot workspace.

Introduce a loader only after specifying how program storage changes and how the previous image is recovered. Start with a named table of linked programs. Add one CLI/MCP launch and recovery contract and a visible service-call trace. Test a monitor, the [compiler](roadmap-compiler.md) client and [Landing](roadmap-game.md) against the same interface.

Processes, preemptive scheduling and memory protection need explicit hardware support and separate experiments. Compare the services-first approach in [Nand2Tetris Project 12](https://www.nand2tetris.org/project12) with the much broader scope of [MIT's xv6 teaching system](https://pdos.csail.mit.edu/6.1810/2024/xv6.html).
