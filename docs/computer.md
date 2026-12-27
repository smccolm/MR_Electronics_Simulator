# Lab C · Follow a program into hardware

Ctrl+Tab switches between a visible source editor and tool commands. Tab and Shift+Tab move between commands. Use Enter or Space to activate the focused control.

[Windows build](getting-started.md) · [Instruction reference](bench8-isa.md) · [CLI and MCP](#automation) · [Evidence and limits](m9-results.md)

Press **F12** from the bench or drawing. Bench-8 is a small computer you can take apart while it runs. Begin with one question. **If the accumulator holds 16, why are all eight lamps dark?**

## Carry

Choose **Carry**. This loads and assembles four instructions, returning the processor to reset. For the expected results start with the **Full** adder and all seven carry links connected. An example replaces the active ROM while keeping the hardware. Save your own source first. Project **Undo** reverses an example change.

~~~text
LOADI 0x0F
ADDI  0x01
OUT   0x00
HALT
~~~

The numbers in the registers are hexadecimal. The eight boxes in the center are one-bit adders. B0 is on the right. Follow the arrows to the left.

| Action from reset | What changed |
| --- | --- |
| **F6** once | Edge 4. A reads `0F`, binary `00001111`. The latch is still zero. |
| **F6** again | Edge 8. A is `10`, binary `00010000`. C1, C2, C3 and C4 carried a one. The CPU carry flag C is zero because no carry left bit 7. |
| Select **B3** and click the previous gate arrow | In the Full design the second half adder's AND gate takes T = 1 and Cin = 1. Its C2 output goes high. The final OR passes this into bit 4. |
| **F3** once, then **F2** once | Edge 11. The output instruction has been fetched and decoded. OUT_WE is high. At **lamp 4** the mux selects one, while the old flip-flop Q is still zero. |
| **F2** once more | Edge 12. The falling edge loads the latch. Lamp 4 lights. |
| **F6** once | Edge 16. HALT retires. The latch holds its value. |

![The selected B3 AND gate, ripple carries and control trace at edge 8](figures/computer.jpg)

**The accumulator and output latch are separate registers.** ADDI writes the first. OUT enables a write to the second. The LEDs read the latch. The signal trace lets you see the delay between instructions.

![The output instruction retires and the fifth lamp lights](figures/output-latch.jpg)

Click an earlier edge in the plot or a completed instruction in **Trace**. The source arrow, registers, RAM, adder, latch and display follow the cursor. The PC in the top bar and the checked count describe the live machine. Choose **Live** to return. Stepping always advances live execution. The bit boxes select an adder stage. The lamps select an independent latch probe and trace channel.

## Find and repair a broken wire

1. Select **B4**, then **Open C4**. The input between bits 3 and 4 is forced low. Rewiring resets the processor and keeps its program.
2. Press **F5**. The run stops at the first difference, on instruction 2. The hardware returns `00` and the independent interpreter expects `10`. Neither has reached OUT.
3. Select **B3**. Its carry output is still one. Select **B4** again. Its carry input is zero. The interrupted connection explains the result.
4. Choose **Connect C4** and run again. All four instructions agree. Click **Adder** to cycle to **Direct**. Compare the five primitive gates with the eleven in **Full**.

![Bench-8 stopped at the first mismatch with the carry into bit four open](figures/carry-fault.jpg)

**Try your own circuit.** Define a module in the same project with the [logic API](logic.md#automation). Input positions are left, right and carry-in. Output positions are sum and carry-out. Choose the module with **Adder** or bind it by name. An incorrect but electrically definite cell is a valid experiment. The [structural checks](bench8-isa.md#hardware-a-learner-can-change) reject cycles, storage and undriven pins.

## Monitor

Choose **Monitor**, then **F5**. The `>` character is a prompt. WAIT KEY means the processor is blocked on an input instruction. Click a virtual key or type with focus outside the source editor. Each key queues a byte and resumes up to 128 instructions. The on-screen underscore key enters a space. Physical letters are uppercased.

| Sequence | Effect |
| --- | --- |
| **W A** | Store the ASCII byte `41` at RAM address X, initially zero. Display A and copy the byte to the lamps. |
| **> W B** | Advance X to 1, then store `42`. The RAM window shows `41 42`. |
| **< P** | Return X to zero and read it. The display now reads `>ABA`. |
| **?** | Print a reminder of available commands. |
| **C** | Clear the display and print the prompt again. RAM and X survive. **Reset CPU** clears them. |

The four pages of the RAM window cover all 256 bytes. The highlighted position is X when its address is visible. The two arrows beside RAM change the page.

![The monitor waiting at IN after two writes and a read, with the RAM and trace visible](figures/monitor.jpg)

## Landing

Choose **Landing**. The digit 4 on the terminal names the docking position. A single light starts at bit 0. **A** moves left, **D** moves right and **R** restarts. Four presses of A dock at bit 4. The display reads `4+`. Moving right from bit 0 drops the light off the register and yields `4-`. Press R to try again.

The guest program performs the shifts, checks the result, drives the lamps and prints the outcome. Change the destination to bit 5 by changing the first `LOADI 52` to `LOADI 53` and `CMPI 16` to `CMPI 32`. Build and rerun. The first number controls the displayed character. The second is the mask for the target bit.

## Source, controls and blueprints

**OS** boots the [Bench OS desk](system.md). The [revision 2 image](system-abi.md) uses an eight-entry return stack and scheduled input. **Resume previous workspace** restores the standalone workspace. The assembly instructions and examples in this guide continue to use revision 1.

The **ASM** and **Byte** buttons beside the logo select a language and load its Carry example when you switch. This guide uses ASM. The [Byte guide](compiler.md) covers programming with variables, loops, F1 source tracing, generated assembly and [source checks over CLI and MCP](compiler.md#automation). Both languages use the same adder, devices, trace and three slots. Saving a draft keeps the active ROM available.

| Control | Effect |
| --- | --- |
| **Source**, **Save** or **Ctrl+S** | Edit or save assembly. Saving a draft leaves the active ROM alone. **Reload** offers to save or discard local typing, or cancel. If another client saved different source, choose explicitly which version to keep. |
| **Build F4** | Assemble the draft. Success replaces the active image and resets execution. Failure identifies the line while preserving the running program. |
| **Active**, **ROM**, **Trace** | Inspect the running source, disassembly or recent retirements. Scroll long listings with the wheel. Click a trace row to move the cursor. |
| **Clock F2**, **Cycle F3**, **Step F6** | Advance by one edge, finish the next falling edge, or finish the next instruction. |
| **Run F5**, **Reset CPU** | Run up to 128 instructions, or clear execution state. A run stops for input, HALT, a fault, a mismatch or the 4,096-instruction trace limit. |
| **Slot**, **Store**, **Recall** | Cycle slots 1–3. Store the current hardware, built source, ROM, input transcript and both edge positions. Recall replays that snapshot. An occupied slot requires confirmation. Compare both ROM identities and edges, cancel or choose an empty slot if available. Undo restores a replaced slot. Build a changed draft first. |
| **Undo**, **Redo**, **Return F12** | Step through project history or return to the bench. Return and window close ask how to handle local edits. Reopen F12 to check a recovered draft. |

The Windows package includes `examples\Bench-8.mrlab`. [Open it in the workshop](getting-started.md#build-a-computer), then press F12. Slot 1 is Carry at edge 8 with the run complete. Slot 2 is the monitor after `WA>WB<P`. Slot 3 is Landing after `AA`. Press A twice more to dock. The three slots travel in this project. They are separate from the F10 catalogue of reusable circuit blocks.

## Automation

The [project lease and revision contract](projects.md) applies to both `tools\cli\Cli.exe computer FILE.mrlab` and the stdio MCP tool `computer_lab`. The CLI accepts a single JSON request on standard input. MCP wraps that object in `request`. From a Debug build use `dotnet src/Cli/bin/Debug/net10.0/Cli.dll` in place of the executable. A project with no previous computer commands presents Carry at reset.

### Reproduce the carry with no window

Run in the extracted Windows directory or use `examples\Carry.ps1` from that directory. This preview leaves the example untouched.

~~~powershell
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'examples\Bench-8.mrlab'
$head = '{}' | & $cli computer $lab | ConvertFrom-Json
if (!$head.ok) { throw $head.code }
$query = @{
    operation = 'preview'
    projectId = $head.projectId
    revision = $head.revision
    bit = 3
    outputBit = 4
    commands = @(
        @{action='recall'; slot=1}
        @{action='reset'}
        @{action='run'}
        @{action='cursor'; edge=8}
    )
}
$reply = $query | ConvertTo-Json -Depth 8 -Compress | & $cli computer $lab | ConvertFrom-Json
if (!$reply.ok) { throw $reply.code }
$gate = $reply.result.capture.cursor.slice.gates | Where-Object { $_.path -eq 'ALU/B3/H2/Carry' }
$lamp = $reply.result.capture.outputs[0]
if ($gate.levels -ne '11' -or $gate.value -ne 1) { throw 'Expected a carry from bit 3' }
if ($lamp.edge -ne 12 -or $lamp.after -ne 16) { throw 'Expected LED 4 at edge 12' }
$gate
$lamp
~~~

The gate inputs read `11`. The transition is

~~~json
{"edge":12,"pc":2,"line":3,"before":0,"after":16}
~~~

### Operations

| Operation | Request and result |
| --- | --- |
| `inspect` | Default. Optional `projectId` and historical `revision`. Set `bit` to the adder stage, default 4. `outputBit` selects an independent lamp and defaults to `bit`. Both range from 0 to 7. |
| `examples` | Optional `example` selects Carry, Monitor or Landing. Returns the source, names and opcode order. |
| `preview` | Use current `projectId`, `revision` and 1–16 commands. The server evaluates the batch without writing. |
| `apply` | Add a unique `requestId` to a preview request and change the operation to apply. The whole batch is one undo step. Retry a lost reply with the identical request. On `REVISION_CONFLICT` inspect the new revision and preview again. |
| `fast` | Read-only interpreter run from reset with the active ROM and recorded input. `count` defaults to 128 and accepts 1–4096. It computes the intended ISA behavior independent of wiring. |
| `compare` | Run both models from reset for the requested count. Returns `matched`, the standalone `fast` result and the checked `capture`. A wiring fault can cause checked execution to stop earlier. |

Example MCP call arguments for independent replay

~~~json
{"request":{"operation":"compare","count":128,"bit":3,"outputBit":4}}
~~~

### Commands

| `action` | Parameters |
| --- | --- |
| `example` | `name` selects and assembles a lesson with the current hardware. |
| `save`, `build` | `source` is required for save. Build uses the supplied source or the saved draft. |
| `adder`, `wire` | `name` selects Full, Direct or a compatible project logic block. `bit` 1–7 selects a carry input. `enabled` true connects it, false opens it, omitted toggles it. |
| `clock`, `cycle`, `step`, `run` | Optional `count`, 1–4096. Default one, except run defaults to 128. |
| `keys` | `text` queues 1–64 printable ASCII characters or LF. Use a subsequent run to consume them. The GUI combines these two actions. |
| `cursor`, `reset` | `edge` selects a completed edge from zero to the current live edge. Reset has no parameters. |
| `store`, `recall` | `slot` from 1 to 3. The selected snapshot includes its input history. |

Use this command array in a preview to demonstrate the fault

~~~json
[{"action":"example","name":"Carry"},{"action":"wire","bit":4,"enabled":false},{"action":"run"}]
~~~

**Reading a reply.** Check `ok` first, then `result.page.error` for assembly failure and `result.capture.stop` for the machine stop reason. A diagnostic can be saved successfully. A following run still executes the previous image. `page.live.board` identifies the hardware and program including hashes, ROM words, line numbers and adder wiring. `capture.current` and `capture.cursor` include registers, Base64 RAM, a 64-character display, bus, gate and latch details. The bus and gate details are present during execute and retire. `comparison.mismatch` names the first difference if any. `history` and `outputs` are bounded. Check `truncated` and inspect other cursor positions as needed.

For a cross-workspace transaction use a project edit such as

~~~json
{"kind":"computer","target":"workspace","cpu":{"action":"adder","name":"Full"}}
~~~
