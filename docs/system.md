# Bench OS · Run software on the computer you built

[Get the workshop](getting-started.md) · [Service table and memory map](system-abi.md) · [Automation](#automation) · [Tests and limits](system-results.md)

Bench OS is a single-task operating system for the [Bench-8 computer](computer.md). A small resident program reads commands, launches applications and provides shared keyboard, display and lamp routines. You can stop on a call, follow it into the hardware and see which address will take you back.

## Boot and recover

1. Press **F12** from the bench or schematic. Choose **ASM**, then **Carry**, and press **F5**. The machine halts with LED 4 on. Click edge 8 on the timeline.
2. Choose **OS** beside Byte. The OS starts a separate machine state and keeps your current workspace suspended. The guest prints `B8/OS` and a `>` prompt. **WAIT_KEY** at the prompt is normal. The status strip shows **PROMPT**.
3. Choose **Echo**, then press **Z** on the virtual keyboard. You should see `>Z` and a new prompt. The lamps show `5A` in hexadecimal. Find the same byte at address E0 in the RAM panel.
4. Choose **Byte** in the program list. From an assembly workspace the default client counts from 0 to 7. Its final lamp value is 7. Click a row in **Services** to see a past call. Click **Live** to return to the most recent edge.
5. Click **Resume previous workspace**. You are back in Carry at edge 8, with the live machine still halted at edge 16. Reopen the OS whenever you like.

![The Bench OS launcher after Echo and a compiled counter, beside the actual display and service history](figures/system.jpg)

A boot from a **Byte** workspace links your saved draft as the Byte application. Save edits with **Ctrl+S** first. An invalid draft or an oversized client prevents boot and leaves the old machine in place. Start from ASM to use the bundled Counter. Boot retains the selected adder and carry links. An open carry wire can therefore cause a mismatch even during startup.

| Control | Effect |
| --- | --- |
| **Desk** or **OS** while running | Show applications, stack tests, resident ROM usage and the return stack |
| **ASM**, **ROM**, **Trace** | Inspect linked assembly, machine words or recent instructions. Select an instruction to inspect its edge in Trace |
| **Client** | Inspect the linked Byte source. After running it, select an operator and press **F1** for its relocated instruction |
| **Services** and **RAM** | Switch between the service history and four RAM pages. The service arrows move to the preceding or following event |
| **Reset** | Reset registers, RAM, display, input and stack. Stop at PC 00 to step through startup |
| **Restart OS** | Reset the installed image and run to the prompt. Suspended work and slots survive |
| **Resume previous workspace** | Leave the OS and restore the original draft, diagnostic, hardware, ROM, keys and both time positions |
| **Store** and **Recall** | Save or reopen an OS session including the linked client, input arrivals and selected edge. The three slots are shared. Recover before recalling a standalone slot |
| **F12** | Close or reopen the computer view. The OS session stays in the project |

### What is that address on the stack?

The first wait at the prompt already has **one** saved address. The shell called Read and must resume at `2B`, where it checks the command. It is safe to leave the workshop here. An empty input queue pauses execution.

When Echo receives Z it calls Publish. Publish calls Lamps and then Put. Look back through **Services** for a `call` to Put with A = `5A` and SP = 2. The left stack box holds the address back in Echo. The next box holds the address back in Publish. Each `RET` removes one entry. Follow the **ASM** tab to see the instruction at the selected edge. The register strip shows the PC after that transfer. The highlighted word is the instruction that executed.

**Services** records calls, returns, launches and exits. A row shows the retirement edge, stack depth after the transfer, action, target name, old and new PC, and accumulator in hex. Selecting history leaves the live program and input queue alone. The [programming interface](system-abi.md) lists every entry point and the exact register effects.

## Run the programs

The program cards send the same selector bytes as typing at the prompt. Use the on-screen keyboard or type with the editor unfocused. The desktop maps letters to uppercase. Each application runs until it returns, waits for input, faults or reaches the instruction budget.

| Key | Program | Experiment |
| --- | --- | --- |
| **E** | Echo | Reads one more key. Stores the byte at E0 and sends it to both ports. Try `A` and compare the lamps with `Z` |
| **M** | Monitor | Starts at RAM address 00. **W** followed by a key writes a byte. **P** reads it. **<** and **>** move within 00–BF. **C** clears the screen. **Q** returns to the prompt |
| **B** | Byte | Runs the linked client from its first word. Its final jump returns to the prompt. A client waiting on `key()` consumes the next key as data |
| **L** | Landing | **A** shifts left, **D** shifts right, **R** restarts and **Q** returns. Dock on LED 4 or fall off the edge to finish. The screen shows `4+` or `4-` |

![Landing waiting for another move with LED 2 lit, the executing program and the saved return address](figures/os-landing.jpg)

Try `MWA>WB<PQ` at the prompt. Monitor writes A and B, moves back and displays A. Now run Echo. The first two user bytes remain intact. Run the default Byte counter and look again. Its variable `n` uses address 00, so A has been replaced by 8. The programs share RAM. A return to the prompt preserves that RAM.

### Bring your own Byte client

In the Byte editor save this program, then choose **OS**. Choose **Client** to check which text was linked. Return to **Desk**, choose **Byte**, type **A**, then inspect the display and lamps.

~~~text
letter = key()
print(letter)
out(letter + 1)
~~~

The display receives A, the lamps receive `42`, and control returns to the shell. Try tracing the plus sign in **Client**. The [linker](system-abi.md#linking-a-client) replaces the input and output instructions with service calls. The addition still executes on your circuit. Return to the suspended source with **Resume previous workspace** before editing and relinking.

## Deliberately exhaust the stack

From the prompt choose **Overflow** (**O**). The guest calls itself until all eight slots are full. The ninth call stops before it can overwrite a return address. Click through the last events, then press **Restart OS**. Choose **Underflow** (**U**) to attempt a return with no saved address. **Resume previous workspace** also works from either fault.

![The ninth call blocked with the eight saved return addresses and the recursive calls on the service timeline](figures/os-fault.jpg)

These are diagnostic programs. Normal clients use at most two nested service calls. The virtual machine executes at most 4,096 instructions per reset and accepts at most 256 queued characters across that execution. A loop that exhausts the trace stops at `TRACE_LIMIT`. Reboot to start another run or recover the original program. Unknown selectors print `?`. Neither invalid input nor an empty keyboard queue needs a host-side busy loop.

## Saved exercises

From the extracted Windows directory run

~~~powershell
.\MRLab.exe -- --lab-file "$PWD\examples\Bench-OS.mrlab"
~~~

Press **F12** and choose a slot followed by **Recall**. Slot 1 has finished Echo and Counter. Slot 2 is partway through Landing. Press A twice to dock. Slot 3 shows stack overflow. Recover restores the standalone Carry program selected at edge 8. The example is editable, so keep a copy to retain the original three saves.

## Automation

Use `tools\cli\Cli.exe computer FILE.mrlab` with a JSON request on stdin. The stdio MCP tool `computer_lab` accepts the same request inside `request`. Both use the [project revision and replay rules](projects.md). Inspect with `{}` for the current project ID and revision. Reads can select a historical revision.

### Link without booting

~~~json
{"operation":"link","source":"v=key()\nprint(v)\nout(v+1)","profile":"learn"}
~~~

Inspect `result.program` for linked assembly, words, assembly line numbers, revision and ROM hash. `result.image` holds the version, target, vectors, named program entries, client start and the relocated Byte source map. A diagnostic is under `result.error`. With no source, link uses the active OS client, saved Byte draft or bundled Counter, in that order. Profiles are `learn` and `compact`.

### Preview a complete run

Example MCP arguments follow. Supply the current ID and revision. To commit the batch use `apply` and a fresh `requestId`. Preview makes no changes.

~~~json
{"request":{"operation":"preview","projectId":"00000000-0000-0000-0000-000000000000","revision":0,"commands":[{"action":"boot","source":"v=key()\nprint(v)\nout(v+1)"},{"action":"launch","name":"Byte","text":"A"}]}}
~~~

| Command | Contract |
| --- | --- |
| `boot` | Optional `source` and `profile`. Suspend the existing standalone workspace, link and run the new image. Building or booting over an active OS reports `OS_ACTIVE` |
| `launch` | Requires a guest prompt. Use the exact name Echo, Monitor, Byte, Landing, Overflow or Underflow. Optional `text` appends up to 63 characters after the selector. A busy guest returns `OS_BUSY` |
| `keys` then `run` | Resume an application. Use `text` up to 64 printable ASCII characters or line feeds and `count` up to 4096. For a single instruction use `step` |
| `cursor`, `seek` | Select an absolute `edge` or a one-based Byte source `line` and optional `column`. To follow a past occurrence, launch the client before seeking |
| `reboot`, `recover` | Restart the installed OS or restore the suspended workspace. Both require an OS session |
| `store`, `recall` | Use `slot` 1–3. Recalling an OS slot from a standalone program suspends that program. Recalling another OS slot keeps the existing recovery point |

Read `result.capture.system` for `prompt`, live `program`, `atCursor`, `ready` (queued count at the cursor), `frames` (return addresses), `events`, `eventCount` and a mapped `source` when applicable. Up to 128 events surround the cursor. Move the cursor to inspect other intervals. `result.page.live` contains the board, key transcript, arrival schedule and times. `result.page.suspended` contains the recovery point. `operation:"compare"` with `count:4096` checks the same key arrivals on the interpreter and circuit. Read `capture.stop` even when the command succeeded, since a simulated guest fault is an inspectable result.

### Reproduce the nested call from PowerShell

Run `.\examples\Bench-OS.ps1` from the extracted root or paste this preview. It exercises Echo and Landing without modifying the example.

~~~powershell
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'examples\Bench-OS.mrlab'
$head = '{}' | & $cli computer $lab | ConvertFrom-Json
if (!$head.ok) { throw $head.code }
$query = @{
    operation = 'preview'
    projectId = $head.projectId
    revision = $head.revision
    commands = @(
        @{action='recall'; slot=1}
        @{action='reboot'}
        @{action='launch'; name='Echo'; text='Z'}
        @{action='launch'; name='Landing'; text='AAAA'}
    )
}
$reply = $query | ConvertTo-Json -Depth 8 -Compress | & $cli computer $lab | ConvertFrom-Json
if (!$reply.ok) { throw $reply.code }
$cap = $reply.result.capture
$write = $cap.system.events | Where-Object { $_.kind -eq 'call' -and $_.name -eq 'Put' -and $_.a -eq 90 }
if ($write.depth -ne 2) { throw 'Expected a nested character service' }
if (!$cap.system.prompt -or !$cap.current.display.StartsWith('4+')) { throw 'Expected a successful docking and prompt' }
if ($cap.current.registers.leds -ne 16) { throw 'Expected LED 4' }
$write
$cap.system.events | Select-Object -Last 8 | Format-Table
$cap.current.display
~~~

The scope is a single foreground program and a resident command loop. There is no scheduler, memory isolation, writable executable storage or filesystem. Linking a new client requires another boot. No program runs on host hardware outside the simulator.
