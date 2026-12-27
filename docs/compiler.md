# Byte · From a plus sign to a carry wire

[Open the workshop](getting-started.md) · [Computer controls](computer.md) · [Bench-8 instructions](bench8-isa.md) · [Automation](#automation) · [Tests and measurements](compiler-results.md)

Where does the `+` in `out(15 + 1)` go? Try predicting which of these changes first — the carry wire between bits 3 and 4, the accumulator, or the lamp.

## Follow one addition

1. Press **F12** from the bench or schematic. Choose **Byte** in the top bar, then **Carry**. The language buttons load that language's Carry example when you switch. Save your draft first. **Undo** recovers the previous program.
2. Keep **Learn** selected. Press **F5** to run. The computer halts with lamp 4 on. Place the caret immediately before `+` or select it and press **F1**. The amber cursor moves back to edge 8. Select bit **3** and use the gate arrows to find `ALU/B3/H2/Carry` on the Full adder.
3. Look at the two displays of time. The top status describes the live computer at edge 16. The source, assembly highlight, registers, wires, variables and lamps describe the selected edge. Here A already holds `10` in hex. The lamps still read zero.
4. Click edges 7, 8, 11 and 12 on the timeline. At edge 7 the carry is present in the adder. At 8 the accumulator takes the sum. At 11 the output write is enabled. At 12 the latch changes. **Live** takes you back to the end.

![The plus sign selected at edge 8, the emitted ADDI instruction and the carry inside the adder](figures/compiler.jpg)

| PC | ROM word | Generated instruction | What changes at retirement |
| --- | --- | --- | --- |
| 00 | 010F | `LOADI 0x0F` | Edge 4 loads 15 into A |
| 01 | 0201 | `ADDI 0x01` | Edge 8 captures the sum. The carry through C4 does not reach the final carry flag |
| 02 | 0300 | `OUT 0` | Edge 12 copies A to the lamps |
| 03 | 0400 | `HALT` | Edge 16 stops the machine |

Use the **ASM** tab inside the left panel for the full read-only assembly. The **ASM** button beside the Bench-8 logo switches languages. **ROM** shows encoded words, **Trace** lists executed instructions, and **Active** displays the source that produced the running ROM. Select **Source** to edit.

### Try a fault the compiler can hide

With **Learn** selected, click bit 4, **Open C4**, then **Check**. The source evaluator expects 16. The actual CPU disagrees with the reference machine at the addition. Press **F5** to inspect the divergence. Click **Learn ↻** to rebuild in **Compact** mode and check again. A single `LOADI 0x10` has replaced the addition. The lamps can now be correct even with C4 disconnected. F1 on the plus sign leads to a word marked `folded`. Reconnect C4 and return to Learn.

**Check** runs a separate comparison from reset using your draft, the current hardware and the keys recorded so far. It compares every output write, including duplicates, input consumption, variable values and the stop reason. It leaves the live computer and history alone. A match describes that input and execution. It cannot certify unused hardware.

## Two more experiments

### Counter

Choose **Counter**, then **F5**. Both `out` and `print` write a byte. Why is the display showing `7` while the variable is already `8`?

~~~text
n = 0
while n < 8 {
    out(n)
    print(48 + n)
    n = n + 1
}
~~~

The value sent to the display is the character code for `0` plus the count. After the last write, the increment runs once more before the test fails. **Values** shows the RAM address, hex and decimal at the selected edge. **RAM** opens all four memory pages. To see one iteration at a time, reset, place the caret on `out` and press **F1** repeatedly.

![The counter after the loop with the display, variable and output latch in view](figures/byte-counter.jpg)

### Echo

Choose **Echo** and **F5**. Click **H** then **I** on the on-screen keyboard. Each key resumes execution until the next read. **LF** sends byte 10 to finish. With the editor unfocused, Enter does the same. The on-screen space key is marked **_**.

~~~text
ch = key()
while ch != 10 {
    out(ch)
    print(ch)
    ch = key()
}
~~~

The Windows example `examples\Byte.mrlab` stores Carry in slot 1, Counter in slot 2 and Echo waiting after `HI` in slot 3. Click **Slot** to choose, then **Recall**. Use **Store** to overwrite that slot with a built program, hardware, input and time cursor. Keep a copy of the example if you want the original three experiments.

## Run a Byte client under Bench OS

Save the draft, then choose **OS**. The [system lab](system.md#bring-your-own-byte-client) links a client of up to 126 words into the resident ROM and redirects device operations to guest calls. Choose **Byte** in Desk to launch it. Use **Client** and **F1** to follow relocated instructions. **Recover** restores your standalone Byte session.

## Write your own

~~~text
a = key()
b = key()
if a < b {
    gap = b - a
} else {
    gap = a - b
}
out(gap)
~~~

Try `A` and `D` in either order. Both light bits 0 and 1. Remove one assignment to `gap` and build again. The diagnostic points to the read because that name no longer has a value on every path.

- A byte holds 0 through 255. Use decimal or hex (`0xFF`). Addition and subtraction associate left to right, with parentheses for grouping. Each operation wraps, so `0 - 1` is 255. Reads happen left to right even inside nested expressions.
- Names are case sensitive. Start with an ASCII letter or underscore, then use letters, digits or underscores up to 16 characters total. Assign before use. A `while` body may execute zero times. An `if` can introduce a name for use afterward if both paths assign it.
- Use `if` with optional `else`, or `while`. Braces enclose blocks. Conditions accept a single unsigned comparison (`==`, `!=`, `<`, `<=`, `>`, `>=`) or a byte expression where zero means false.
- `key()` reads port 1 and waits on an empty queue. `out(value)` writes the lamp latch on port 0. `print(value)` sends a character code to port 1. See [device behavior](bench8-isa.md). These six keywords are reserved.
- Use ASCII. Start each statement on a new line or separate statements with a semicolon. Keep each expression on one line. `#` and `//` start line comments. The compiler supplies the final `HALT`.

**Ctrl+S** saves a draft. **F4** builds, resets the CPU and clears queued input on success. Switching the profile also builds. A failed build saves the diagnostic and draft while retaining the last working ROM, hardware, input and cursor. Try `out(256)`. Use **Active** to inspect the earlier version, **Undo** to go back or fix the draft and build again. An external source edit opens a comparison on Save or Reload. Return and window close also protect local edits. With a mismatched ROM, F5 and F6 are blocked. **Run previous ROM** deliberately runs the retained program. **Listing** displays its generated assembly. **Load Byte** and **Load ASM** switch languages by loading the Carry example.

![An invalid byte selected in the source while the earlier assembly and timeline are retained](figures/compiler-error.jpg)

| Resource | Bound |
| --- | --- |
| Program | 256 words including HALT. Branches use absolute ROM addresses |
| Data | 192 named bytes at 00–BF, 32 compiler temporaries at C0–DF, E0–FF reserved for Bench OS |
| Input | Up to 256 printable ASCII characters or line feeds |
| Front end | 8,192 characters, 512 lines, 2,048 tokens including separators, 32 levels of parentheses or blocks, arithmetic tree height up to 64 |
| Verification | 4,096 CPU instructions, 32,768 evaluator steps, 4,096 reference writes. A limit is inconclusive |

Byte targets Bench-8. It has no functions, pointers, arrays, stack, imports or host execution. The [F11 firmware lab](firmware.md) has a separate instruction set and toolchain.

## Automation

Send a JSON object on stdin to `tools\cli\Cli.exe computer FILE.mrlab` or use [stdio MCP](projects.md) tool `computer_lab` with that object under `request`. The CLI and MCP access the same project as Godot. All positions are one-based lines and columns. ROM addresses are zero-based. With no request fields you get the current state, project ID and revision.

### Preview the operator and gate

From the extracted Windows directory run `.\examples\Byte.ps1` or paste the following. The preview leaves the file unchanged.

~~~powershell
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'examples\Byte.mrlab'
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
        @{action='compile'; source='out(15 + 1)'; profile='learn'}
        @{action='run'}
        @{action='seek'; line=1; column=8}
    )
}
$reply = $query | ConvertTo-Json -Depth 8 -Compress | & $cli computer $lab | ConvertFrom-Json
if (!$reply.ok) { throw $reply.code }
$board = $reply.result.page.live.board
$at = $reply.result.capture.cursor
$gate = $at.slice.gates | Where-Object { $_.path -eq 'ALU/B3/H2/Carry' }
if ($at.edge -ne 8 -or $gate.value -ne 1) { throw 'Missing carry at edge 8' }
if ($board.compiled.map[1].at.column -ne 8) { throw 'Missing source operator' }
if ($reply.result.capture.current.registers.leds -ne 16) { throw 'Expected LED 4' }
$board.program.source
$board.compiled.map[1]
$gate
~~~

### Read-only requests

~~~json
{"operation":"examples","language":"byte","example":"Counter"}
~~~

~~~json
{"operation":"compile","source":"out(15 + 1)","profile":"learn"}
~~~

Look under `result.program` for `source` (assembly), `words`, `lines` (assembly lines) and ROM `hash`. `result.info` includes target, compiler version, source and hash, profile, name-to-RAM addresses, peak spill bytes and a `map` entry per word. Each entry has an address, primary `at` span, `role` and `related` spans, including immediate operands and folded inputs. A span contains `line`, `column` and `length`. An accepted request may return `result.error` with a source diagnostic. Inspect it before using the image.

The following MCP arguments ask for two reads. They should produce a single write of 3 to port 0.

~~~json
{"request":{"operation":"check","source":"a = key()\nb = key()\nout(b - a)","keys":"AD","profile":"learn"}}
~~~

Check returns `build`, `expected`, `actual`, `retired` and, for a completed comparison, `matched`. Both outcomes include `stop`, `consumed`, `variables` and the ordered `transcript` of port/value pairs. `WAIT_KEY` can be a successful match. A discrepancy names `HARDWARE`, `STOP`, `INPUT`, `OUTPUT` or `VARIABLES` in `difference`. A failed build or exhausted budget gives `BUILD_FAILED` or `LIMIT` with no match verdict. Omit source to use a saved Byte draft and its recorded keys. Explicit source defaults to no keys. Supply `profile` for repeatability, otherwise it follows the current page.

### Edit and trace

Use the [computer batch contract](computer.md#automation). Replace the example ID and revision with the values returned by inspect.

~~~json
{"operation":"preview","projectId":"00000000-0000-0000-0000-000000000000","revision":0,"bit":3,"outputBit":4,"commands":[{"action":"compile","source":"out(15 + 1)","profile":"learn"},{"action":"seek","line":1,"column":8}]}
~~~

- Change `preview` to `apply` and supply a fresh `requestId` for the approved edit. Both use one revision-checked batch. Use `save` with `language:"byte"` for a draft, `build` to rebuild, or `example` with `language:"byte"` and `name` set to Carry, Counter or Echo. `compile` explicitly targets Byte. Profiles are `learn` and `compact`.
- Check `result.page.error` before tracing. A failed build by itself retains the draft. A following invalid command can reject an entire batch. Inspect `page.live.board.compiled` and `page.live.board.program` for the active pair. The editable text lives at `page.source`.
- `seek` resolves the first matching primary span, then related spans. Omit `column` for the first matching word on a line. It finds the next execution after the cursor, using existing history first, then stepping if necessary. A stopped machine can show a prior occurrence. Inspect `result.capture.cursor`, `current` and `stop` to distinguish an earlier selection from a wait, fault, halt or limit. An unbuilt draft requires `COMPILE_FIRST`. Unmapped locations report `NO_SOURCE_WORD`. An unreachable word may report `SOURCE_NOT_REACHED`.
- Use `check` for a source comparison, `compare` for an ISA comparison, and [the trace](computer.md#automation) to diagnose the first mismatching register or gate. A successful compilation alone says nothing about a modified circuit's behavior.
