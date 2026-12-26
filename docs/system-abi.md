# Bench OS 1.0 · Programming interface

[System lab](system.md) · [Bench-8/1 ISA](bench8-isa.md) · [Stack measurements](system-results.md) · [Annotated ROM](bench-os.asm) · [Leaf demo](bench-leaf.asm)

## From one return address to eight

The [leaf demo](bench-leaf.asm) runs on the original Bench-8. Paste its entire text into **ASM**, build and run. Type `EAEBEC` to print three characters through the same entry points used by the later OS. The last character is also in the lamps and RAM E0. Address 00 still holds the sentinel `5A`. The program ends at the next input wait. Each leaf can return using LINK. The caller must return to the prompt with a jump because another call would overwrite LINK.

Bench-8/2 is selected by the linked ROM. It has a separate bank of eight one-byte return addresses and a stack pointer SP, the number of occupied slots. Reset zeros SP, LINK and all entries. Vectors and application addresses below are hex word addresses. The **ROM** and **ASM** views show the revision 2 image, which uses the keyboard status port. The standalone assembly editor still targets revision 1.

| Instruction | Bench-8/1 | Bench-8/2 |
| --- | --- | --- |
| `CALL n`, `1Bnn` | Replace LINK with the next PC | Push the next PC, expose it as LINK and jump to n. A ninth push stops with `STACK_OVERFLOW` |
| `RET`, `1C00` | Jump to LINK | Pop the PC, clear the vacated slot, expose the next address as LINK or zero if empty. An empty pop stops with `STACK_UNDERFLOW` |
| `IN 1`, `1101` | Wait for a key if empty | Same blocking behavior, with recorded arrival edges |
| `IN 2`, `1102` | Invalid port | A gets 1 when a key is ready and 0 otherwise. Updates Z, preserves C and consumes nothing |

For both revisions a successful instruction consumes two cycles, or four edges. Stack faults and empty reads leave the machine after the falling fetch edge. No return, push, pop, key consumption or other write commits on that failed instruction. A keyboard wait can resume. Inspect the offending instruction in ASM, then **Reboot** or **Recover** after a stack fault.

A ready test samples the queue at the rising execute transition. For an instruction starting at edge `4k`, deliveries through completed edge `4k+2` are visible. A key added at edge `4k+3` cannot change the pending result. The journal reconstructs a cumulative arrival count for each enqueue operation. The checked implementation and reference interpreter replay the same schedule. The original queue behavior remains in revision 1.

## Fixed entry words

All services run on the guest. A vector is one JMP word. Call the vector so an implementation can move without invalidating the caller. Enter programs and the prompt by jump with an empty return stack. Addresses 00–05 have the same roles in the leaf demo.

| Entry | Transfer | Input | Result |
| --- | --- | --- | --- |
| 00 Boot | Reset | None | Clear screen, print `B8/OS` and start the prompt |
| 01 Read | `CALL 1` | Keyboard | Return one byte in A. When empty, stop at `WAIT_KEY` inside the service |
| 02 Put | `CALL 2` | A | Send A to display port 1. A and flags survive |
| 03 Clear | `CALL 3` | None | A becomes 12, Z clears. Display and pen reset |
| 04 Lamps | `CALL 4` | A | Write A to output port 0. A and flags survive |
| 05 Prompt | `JMP 5` | No pending call | Print LF and `>`, sample ready into E1, read the next selector and dispatch. Does not return |
| 06 Ready | `CALL 6` | Keyboard | A gets the availability bit |
| 07 Publish | `CALL 7` | A | Call Lamps and Put with the same value. Uses two return slots including the caller. A and flags survive |
| 08 Newline | `CALL 8` | None | A becomes 10, Z clears. Calls Put to advance the pen |

Returning services preserve X, C, RAM and the caller's return depth. Read and Ready set Z from the returned A. The revision 2 LINK reflects the top surviving frame. Boot and Prompt are control transfers and make no register preservation guarantee. A failed device or stack operation has an explicit machine stop code. An unknown selector prints `?` and restarts the prompt. An unrecognized named launch request fails with `OS_PROGRAM` before any keystroke is enqueued.

## Memory map

| Resource | Addresses | Ownership |
| --- | --- | --- |
| ROM | 00–08 | Stable service vectors |
| ROM | 09–39 | Implementations, shell and dispatch |
| ROM | 3A, 3E, 60 | Echo, Monitor, Landing entry points |
| ROM | 80, 81 | Controlled overflow and underflow exercises |
| ROM | 82–FF | Up to 126 linked Byte words including the final jump to the prompt |
| RAM | 00–BF | User bytes. Monitor can read and write these addresses. A linked Byte program uses fixed locations in this same range |
| RAM | C0–DF | Compiler temporaries |
| RAM | E0–E2 | Last Echo key, ready sample at the prompt, Landing position |
| RAM | E3–FF | Reserved |
| Return bank | 0–7 | Eight separate bytes, outside RAM |

The prompt and services leave user RAM alone. Monitor writes and Byte assignments deliberately share it. Each launch runs the program's initialization instructions and leaves RAM in place on return. Landing and Echo use system scratch only. Reset and reboot clear all RAM. There is no hardware memory protection.

## Linking a client

The [Byte compiler](compiler.md) emits local labels and one source record per word. The linker retains those labels, places the client at `82` and reassembles the combined image. Each device instruction changes to one call and the final halt changes to one jump. This keeps local offsets intact. The client map holds **absolute** word addresses, with source coordinates unchanged. Selecting F1 on a print statement traces its CALL. The following service events show the actual device write and return in assembly.

| Standalone | Linked |
| --- | --- |
| `IN 1` | `CALL 1` |
| `OUT 1` | `CALL 2` |
| `OUT 0` | `CALL 4` |
| `HALT` | `JMP 5` |

The installed client and resident programs are immutable during execution. Linking validates syntax and the word budget before replacing the live image. `OS_ROM_FULL` identifies the first client word that will not fit. Recover the source workspace, shorten the program or select Compact, then boot again. The OS accepts compiler-generated clients only. The [annotated listing](bench-os.asm) is a reproducible default image, with PC and word in comments. The CI check reassembles it with revision 2 enabled and compares its exact text with the linker's output.
