# Bench-8 · Machine specification, revision 1

[Run Lab C](computer.md) · [Boundary tests](m9-results.md) · [Source](https://github.com/smccolm/MR_Electronics_Simulator/tree/main/src/Core/Bench8)

Bench-8 is an original teaching architecture. **One instruction occupies one ROM word.** Addresses, the data bus, accumulator, index, link and LED latch are eight bits. The instruction register and ROM bus are sixteen bits. The upper byte is the opcode, the lower byte is the operand. For example, `0x0201` adds one to A.

This document specifies the original standalone CPU. The [Bench OS extension](system-abi.md) selects revision 2 only for a linked image. It adds a return stack and a ready port and leaves the revision 1 instruction words and behavior intact.

## State and reset

| State | Meaning |
| --- | --- |
| PC | Word address of the next instruction to fetch. Advances at retirement. After `FF` it wraps to `00`. |
| IR | Last word fetched. Unloaded before the first falling edge. |
| A, X, LINK | Accumulator, RAM index and a single return address. All three start at zero. A second CALL overwrites LINK. |
| Z, C | Reset to 1 and 0 respectively. A write to A sets Z from the new value. CMPI updates both flags with A unchanged. X writes leave flags alone. |
| ROM | Up to 256 populated words. PC 0 is the entry point. The high byte comes first in the byte sequence used for the ROM digest. There is no run-time ROM write. |
| RAM | Separate data space, 256 bytes, initially zero. Every address from `00` to `FF` is valid. Immediate operands select direct addresses. X selects an indexed address. |
| OUT 0 | Eight latched indicator bits. Bit 7 is at the left, bit 0 at the right. A one lights the corresponding indicator. Reset clears the latch. |
| IN 1 | Consumes the next ASCII key from the queue. Empty input holds at the end of fetch with `WAIT_KEY`. No spin loop occurs. |
| OUT 1 | Writes to a 16 × 4 character screen. Reset leaves 64 spaces and pen 0. LF moves to the next row and form feed clears. Other nonprinting bytes render as a dot. Advancing past the end scrolls one row and clears the bottom row. |

Reset clears execution state and the keyboard transcript. It preserves the active ROM, hardware revision, source draft and saved slots. The queue accepts printable ASCII and LF. Up to 64 characters fit in a single `keys` command, with up to 256 per execution. The transcript is replayed in consumption order. The precise wall-clock time when a user pressed a key is immaterial to a blocking read.

## Clock and state map

Each cycle comprises a rising and a falling edge. Instruction `k` starts after `4k` edges for zero-based `k`. One retirement takes exactly four successful edges. The computer starts with clock low. Stepping uses edge numbers rather than physical nanoseconds.

| Edge | Phase | Control and state |
| --- | --- | --- |
| `4k + 1` | FETCH, clock high | PC drives the ROM address, IR write enable rises. An unpopulated address stops before this edge. |
| `4k + 2` | IR LOAD, clock low | IR takes the addressed word. The PC and data registers still hold their earlier values. |
| `4k + 3` | EXECUTE, clock high | Decode and settle the operand mux, adder, address, data and write enables. Instructions that fault or need a key stop before this edge. |
| `4k + 4` | RETIRE, clock low | Clock selected registers and outputs together, commit one memory or I/O operation and update PC. Compare architectural state with the reference. HALT retires. |

The register strip, latch Q, RAM and display show the state **after** the selected edge. During RETIRE the datapath panel retains the transfer that just committed, including its pre-edge enable values and old latch Q. The trace plots the clocked levels, so OUT_WE is high from edge 11 to 12 and low after edge 12 in Carry. The live PC stays in the top status strip.

**State comparison.** The interpreter and the register-transfer machine each start with independent registers, RAM and display buffers. They consume the same program and key sequence. At every retirement compare PC, A, X, LINK, Z, C, the LED latch, consumed character count, display pen, halted state, all 256 RAM bytes and all 64 display characters. Invalid fetch, invalid decode and waiting input must agree on the stop reason without retiring a word. IR, gate nodes, clock and temporary buses exist only on the detailed machine.

## Assembly

Mnemonics and labels are case insensitive. Write one instruction per line, optionally preceded by a label followed by a colon. Labels start with an ASCII letter and contain up to 32 letters, digits or underscores. Decimal integers, hex with a `0x` prefix and labels are accepted. Both `;` and `#` begin a comment. Operands are separated from the mnemonic by whitespace. A label resolves to the next instruction's **word** address. There is no implicit HALT, padding or stack.

| Hex opcode | Instruction | Transfer at retirement |
| --- | --- | --- |
| 00 | `NOP` | Advance PC |
| 01 | `LOADI n` | A ← n |
| 02 | `ADDI n` | A ← A + n |
| 03 | `OUT p` | Output A to port 0 or 1 |
| 04 | `HALT` | Advance PC and stop, retaining outputs |
| 05, 06 | `LOAD n`, `STORE n` | A ← RAM[n] or RAM[n] ← A |
| 07 | `SUBI n` | A ← A − n |
| 08, 09, 0A | `ANDI n`, `ORI n`, `XORI n` | Apply the bitwise operator between A and n and write A |
| 0B, 0C | `SHL`, `SHR` | Shift A left or right by one with zero fill. C takes the outgoing bit |
| 0D | `JMP n` | PC ← n |
| 0E, 0F | `JZ n`, `JNZ n` | Jump when Z is set or clear |
| 10 | `JC n` | Jump when C is set |
| 11 | `IN 1` | A ← next keyboard byte |
| 12, 13 | `ADD n`, `SUB n` | Add or subtract RAM[n] and write A |
| 14 | `LDXI n` | X ← n |
| 15, 16 | `TAX`, `TXA` | X ← A or A ← X |
| 17, 18 | `INCX`, `DECX` | Increment or decrement X with wraparound |
| 19, 1A | `LOADX`, `STOREX` | A ← RAM[X] or RAM[X] ← A |
| 1B, 1C | `CALL n`, `RET` | Save the following PC in LINK and branch to n, or branch to LINK |
| 1D | `CMPI n` | Set Z if A equals n and C if A ≥ n, unsigned |
| 1E | `JNC n` | Jump when C is clear |
| 1F | `NOT` | Complement all eight bits of A |

All arithmetic wraps modulo 256. Add sets C on overflow. Subtract and compare use `A + (~B & 255) + 1` and set C when there is no borrow. C is preserved by other operations except shifts. Instructions with no operand encode a zero low byte.

## Hardware a learner can change

Eight instances of one combinational cell form the ripple adder. Each row consumes `left, right, carry-in` in that order and returns `sum, carry-out`. The built-in **Full** cell expands two M5 half adders, each using a four-NAND XOR and an AND. A final OR merges their carries. **Direct** uses two XOR gates, two AND gates and one OR. On the same inputs they produce the same sum and carry.

A custom cell in the [logic lab](logic.md) must have three inputs, two outputs, a single driver per net, no storage or tri-states, no combinational cycles and no floating inputs. Bind by module name. The model settles all eight rows using the M5 primitive evaluator and records the output of every internal gate. Each probe maps an actual node, such as `ALU/B3/H2/Carry`, to its input and output levels. Gate evaluation uses the selected row. Timing is at register-transfer granularity.

C0 is the operation's initial carry. C1 through C7 are editable links. Opening a link forces that input low, even if the preceding cell generated a one. C8 is the final carry. `bus.adder.generated` contains produced carry bits at positions 1–8. `carries` includes the initial bit and the connected levels. Only ADD, SUB and compare operations consume the adder result. Other instructions bypass the adder even if its internal values change.

The output latch uses the two nibbles of the M5 Register design. Each mux chooses old Q or the data bit according to OUT_WE. The falling execute edge samples the selection into the corresponding flip-flop. Other state, the controller, memory and I/O are modeled by register transfers. The instruction decoder and memory map are fixed. Changing a carry wire or adder resets execution to keep each recording tied to a single hardware revision.

## Diagnostics and bounds

- Source is limited to 8,192 characters, 512 lines and 256 emitted words, with printable ASCII, tabs and line endings. Compilation never invokes a host shell, script, external assembler or native code generator. A failed build retains the last valid ROM.
- `.WORD 0xNNNN` places a raw word in ROM for diagnosis. Unknown opcodes give `ILLEGAL_OPCODE`. A nonzero reserved operand gives `RESERVED_OPERAND`. An unsupported input or output gives `INVALID_PORT`. Reaching an unpopulated address gives `FETCH_FAULT`. Disassembly preserves malformed encodings with `.WORD`.
- `DIVERGED` identifies the first architectural difference. Inspect the comparison, fix the circuit and replay. The maximum run is 4,096 instructions or 16,384 edges, ending with `TRACE_LIMIT` if still running. Reset starts a new trace.
- The API exposes up to 64 retirements around the cursor and the first 256 LED transitions. `truncated` marks a limited response. Move the cursor to inspect another window. A project can replay the entire bounded run from its ROM, hardware, edge and input sequence.
