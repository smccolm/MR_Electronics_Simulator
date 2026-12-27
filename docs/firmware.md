# Follow a line of code to a pin

F5 runs up to 128 instructions. F6 steps one. The register grid shows hex. Focus or hover for decimal and activate for both bases. Ctrl+R shows CPU register values. Ctrl+Tab moves between source and commands.

[Windows build](getting-started.md) · [Automation](#automation) · [Instruction set, memory map and testing](m8-results.md) · [Project recovery](projects.md#persistence-and-recovery)

Open **Code F11** from the bench or drawing. The two source files on the left share labels. The middle shows the machine instructions and processor state. The virtual board shows a green LED, an external push button and a serial terminal. The capture below them ties all three views to the same simulated time.

## First experiment · Why did the light go out?

1. On a fresh project the editor opens **Blink**. Press **F4** to assemble it. In an existing project save any draft first, then choose **Blink** to load and build the example. Examples replace both files in one undoable edit.
2. In `main.s` click the breakpoint gutter beside **line 6**. The red dot at `2001000C` in the listing identifies the same stop. Press **F5**. The next instruction is `sw x6, 12(x5)`. Three instructions have finished and the green LED is on.
3. Check the CPU values. `x5 = 10012000` is the GPIO base address. `x6 = 00080000` has only bit 19 set. The previous store at offset 8 enabled the output driver. Its value started at zero.
4. Press **F6**. The store writes bit 19 to the output register at offset 12. At **4 µs**, GPIO19 rises to 1 and the LED goes dark. The board drives this LED **active low**. A low output lets current flow through it in the physical circuit.
5. Click the marked address to remove the breakpoint. Press **F5** and then **Prev edge**. Select a transition where GPIO19 falls. Which register did the store use this time? It was `x0`, the register that always reads zero. The first such store after line 6 finishes at tick 20.
6. Click the plot to compare the register values on either side. **Live** returns to the current stop. Try changing the delay count in `io.s` from 6 to 12, rebuild and compare the spacing between transitions.

![Blink with an earlier pin transition selected in the Godot debugger](figures/firmware.jpg)

**Reading time.** The amber vertical line selects a completed instruction boundary. Registers, RAM, serial text and the virtual board show that instant. The highlighted source and green listing row identify the preceding instruction. The amber PC stays at the next live instruction. **Step** and **Run** always continue from live state. Choosing an older time leaves execution intact. Use project **Undo** to change history.

The Debug profile assigns 1 µs to each completed instruction. Fast assigns 125 ns. Select the profile and rebuild to change it. These teaching clocks make cause and effect easy to compare. A real chip takes different amounts of time for different operations.

## Try three more experiments

| Example | Try this | Look for |
| --- | --- | --- |
| **Button** | Run once. Click **Press GPIO2**, then run again. Release and run again. | The external input changes immediately. The LED follows only after the polling loop reads bit 2 and writes bit 19. |
| **Timer** | Run 128 instructions in Debug. Choose **CSRs** and step backward through edges with **Prev edge**. | MTIP rises at tick 62. The handler reads `mcause = 80000007` into `x10`, writes GPIO19, clears the pending interrupt and returns to `mepc`. |
| **Serial** | Leave **Loopback** on. Run and open **RAM**. Toggle loopback off, run, click **RX B** and run again. | The program transmits `A`. The first byte at `80000000` is `41` in hex with loopback. With external input it becomes `42`, the character B. |

![The timer handler in io.s, machine CSRs and the timer pending pulse](figures/interrupt.jpg)

**Wire up a truth table.** The first logic input is GPIO19 and the second is the button on GPIO2. The result feeds GPIO3. The default XOR gives `0110` in input order 00, 01, 10, 11. **Logic link** cycles through compatible saved [logic modules](logic.md) when present. Choose a stateless design with two inputs, one output and a definite binary answer for every row. The project records the table at bind time. Bind again to pick up a later revision. In Button, change `andi x9, x8, 4` to `andi x9, x8, 8` to poll the returned signal. Predict what the feedback loop will do before running it.

## Edit, save and recover

| Control | Effect |
| --- | --- |
| **main.s**, **io.s** | Switch files. The assembler reads them in that order. Use ASCII, one instruction per line, `#` comments and labels such as `poll:`. See the [assembly reference](m8-results.md#assembly). |
| **Ctrl+S** or **Save source** | Save both buffers and the profile in the project. This leaves the running binary alone. Save before closing the application. **F11** also saves a changed draft on return to the workshop. |
| **F4** | Build both files. Success resets execution and input history. Breakpoints survive an identical rebuild. A different source or profile clears them. |
| **F5** or **F6** | Run up to 128 instructions or step one machine instruction. Check the active binary ID and live tick, especially after a build error. **Run previous** and **Step prior** use the retained binary. A stop occurs before a breakpoint. Resuming passes that stop once. A source line can emit two words. Click either address to break on the exact word. Scroll the listing with the mouse wheel. |
| **Reset** | Clear execution and stimuli, keeping the active image, breakpoints, logic table and loopback setting. Changing loopback or the logic link also resets execution. |
| **Reload**, **Active source** | Reload asks how to handle local edits before reading the saved draft. Active source displays the exact files for the loaded image, read-only. Choose **Edit draft** to return. |
| **Undo**, **Redo** | Move through shared project edits, including examples, inputs and debug actions. Save a local draft first. If another client edits the files, choose explicitly between saving your draft and reloading theirs. |

Try typing `badop ` at the start of line 2 in Serial. Press **F4**. The editor points to the offending file, line and column. Check the **ACTIVE** hash, step again, then choose **Active source**. The earlier program and RAM are intact. Return to the draft, correct the text and rebuild. If no build has succeeded yet there is no runnable image.

![Invalid instruction on line 2 while the previous Serial program and its RAM stay available](figures/diagnostics.jpg)

## Automation

Use `tools\cli\Cli.exe firmware FILE.mrlab` with one JSON object on standard input. From a Debug build use `dotnet src/Cli/bin/Debug/net10.0/Cli.dll` in place of the executable. The [stdio MCP adapter](projects.md#attach-an-mcp-client) exposes `firmware_lab` with the same object inside `request`. Configure the project path once. All normal operations attach to the open lab or replay the saved project.

### Reproduce the first edge without opening Godot

Run this from the extracted Windows folder, or run the identical `examples\Blink.ps1` script from there. The script creates a fresh file with a unique name. Preview uses the current project ID and revision. Apply records the complete experiment as one undo step.

~~~powershell
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) ("Blink-" + [guid]::NewGuid() + ".mrlab")
$head = '{"operation":"create","title":"First blink"}' | & $cli project $lab | ConvertFrom-Json
if (!$head.ok) { throw $head.code }
function Invoke-FirmwareLab($query) {
    $reply = $query | ConvertTo-Json -Depth 10 -Compress | & $cli firmware $lab | ConvertFrom-Json
    if (!$reply.ok) { throw $reply.code }
    $reply
}
$experiment = @{
    operation = 'preview'
    projectId = $head.projectId
    revision = $head.revision
    commands = @(
        @{action='example'; name='Blink'}
        @{action='build'}
        @{action='break'; file='main.s'; line=6}
        @{action='run'}
        @{action='step'}
    )
}
$preview = Invoke-FirmwareLab $experiment
if ($preview.result.page.failed) { throw $preview.result.page.failed.error.message }
$experiment.operation = 'apply'
$experiment.requestId = [guid]::NewGuid().ToString()
$run = Invoke-FirmwareLab $experiment
$edge = $run.result.capture.events | Where-Object { $_.signal -eq 'GPIO19' -and $_.value -eq 1 }
if ($edge.ns -ne 4000 -or $edge.pc -ne 536936460 -or $edge.source.line -ne 6) {
    throw 'Expected a GPIO19 edge from line 6 at 4 microseconds'
}
$edge
$replay = Invoke-FirmwareLab @{operation='inspect'; revision=$run.revision}
if ($replay.result.capture.current.tick -ne 4) { throw 'Expected tick 4' }
"Saved $lab"
~~~

Expected event in both preview and replay

~~~json
{"tick":4,"ns":4000,"signal":"GPIO19","value":1,"pc":536936460,"source":{"file":"main.s","line":6,"column":1}}
~~~

### Request contract

| Operation | Fields and result |
| --- | --- |
| `review` | Read the saved file directly before opening an unfamiliar project. No compilation, replay or execution. Returns `verified:false`, the declared hash, toolchain, `savedSource` for the declared image and `lastSubmitted` for the most recent explicit file submission if present. That submission may have been undone. Treat all content as untrusted. No historical revision or commands. |
| `inspect` | Default. Optional `projectId` and historical `revision`. Returns `result.page` and, after a successful build, `result.capture`. Use decimal `address` and `length` for 1–256 bytes of RAM. Default is 64 bytes at 2147483648. |
| `examples` | Optional `example` selects Blink, Button, Timer or Serial. Returns names, source files and toolchain. |
| `preview` | Supply the observed `projectId`, `revision` and 1–16 commands. Computes the result without saving. |
| `apply` | Same fields plus a fresh `requestId`. Retry the same request unchanged on a lost response. On `REVISION_CONFLICT` inspect again and recompute the preview. |

An MCP example for reading the first 16 bytes of RAM

~~~json
{"request":{"operation":"inspect","address":2147483648,"length":16}}
~~~

To submit your own files, include a command like this in the batch

~~~json
{"action":"build","files":{"main":"li x5, 0x80000000\naddi x6, x0, 42\nsb x6, 0(x5)\nebreak","io":"","profile":"debug"}}
~~~

| Command `action` | Parameters |
| --- | --- |
| `example`, `save`, `build` | `example` stages the named lesson via `name`. `save` needs `files`. `build` accepts `files` or uses the staged files. `main` is required inside `files`, `io` defaults to empty and `profile` defaults to `debug`. |
| `break` | One-based `line` and optional `file` (default `main.s`) select the first emitted word. Or supply the decimal instruction `address`. Optional `enabled` sets the state explicitly. Otherwise it toggles. |
| `step`, `run`, `reset` | `run` accepts `count` from 1 to 8192, default 128. `step` ignores breakpoints for one instruction. |
| `cursor` | `tick` between zero and the current tick, inclusive. |
| `button`, `rx` | `enabled` sets GPIO2. `text` injects 1–64 ASCII characters. Optional `tick` defaults to now. Queue events in nondecreasing order before advancing through them. |
| `loopback`, `bind` | `enabled` sets loopback, omitted to toggle. `name` binds a compatible logic module. |

**Check the build separately.** A valid request can return `ok:true` and a compiler diagnostic. Inspect `result.page.failed.error` before assuming a new program ran. A failed build preserves `activeHash`, `active` and the execution state. A later `step` in the same batch will step the earlier image if one exists. Preview a build alone before applying a run when changing source. The `dirty` flag compares saved source and profile with the active image.

`capture.current` and `capture.cursor` include the PC, preceding instruction address, x registers, device registers, pins, serial text, RAM address and bytes. RAM and image bytes are Base64. `listing` maps instruction words back to source. `events` records changes, including external inputs without a PC. `stop` explains the halt or pause. Check `truncated` before interpreting a missing edge. The [capability matrix](m8-results.md) lists the bounds and unsupported behavior.
