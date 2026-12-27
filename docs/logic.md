# Digital logic and memory

From the PCB, F8 opens a temporary XOR view. F8 again leaves it. Use **Use XOR in project** and confirm to keep the test and selected probe. The regular logic kit controls below edit the project.

[Install and run](getting-started.md) · [Project files](projects.md) · [Lab B](labs.md#xor-and-four-layer-board) · [Measured results](m5-results.md)

## Find a pulse the truth table leaves out

Open **Logic** or press **F8** from the schematic or 3D bench. Choose **XOR → Load demo** for a fresh stimulus. A change of module loads its demo and replaces the active experiment. **Undo** recovers the previous one. Custom block definitions remain in **My blocks**.

![The XOR circuit and its intermediate values in Godot](figures/logic.jpg)

1. Read the last two vectors, **00** and **11**. Predict Y after each settles. Both answers are 0.
2. With **Timed logic** at **2 ns / gate**, look at Y just after **200 ns**. A and B rise together. P takes one gate delay to fall. Q and R briefly go low, and Y goes high at **204 ns** and low at **206 ns**. Equal steady outputs can hide a pulse.
3. Select **P**. The highlighted branches share U1 pins **3, 5 and 9**. The probe shows its final value and the values at the two cursor positions. Drag on the lower plot to move the nearer cursor. Right-click or Shift-click to move T2.
4. Click **Timed logic** to switch to **Ideal logic**. Changes at one time now settle in ordered evaluation rounds. There is no two-nanosecond pulse. The ideal table always shows settled results.
5. Select row **1 0** and choose **Append inputs**. P, Q, R and Y settle at **1 0 1 1**. Toggle either input, then try a right-click to cycle through **0**, **1**, **X** and **Z**. Use **Gates** to follow individual equations.

The yellow selection marks the probe. On the timing plot a shaded center band means an unknown value, **X**. A dashed center line means high impedance, **Z**. Short marks along the top indicate when input vectors start. Select a signal label to probe it. Times reported by the engine are integer nanoseconds. The graph fits the entire run, so events closer than one pixel can overlap. For exact times query the events through [automation](#automation).

## Build up from gates

| Module | Try this | What to check |
| --- | --- | --- |
| Half adder | Set A and B high | Sum 0, carry 1 |
| Full adder | Set A, B and Cin high | Sum 1, carry 1. The two half adders have separate internal nets |
| Latch | Raise EN, change D, then lower EN | Q follows D while enabled and holds after EN falls |
| D flip-flop | Set D, step the clock, change D again | Only a rising CLK edge copies D to Q |
| Counter | Press Space eight times from the demo | With EN high the four-bit count wraps from 15 to 0 |
| Register | Set D3 through D0, enable and step. Disable and repeat with new data | The stored word holds on the disabled edge |
| Bus drivers | Inspect the five vectors in order | Y reads Z, 0, X, 1, Z. At the middle vector two enabled sources disagree |
| Floating | Toggle A | Loose is Z. A low forces Y low, A high leaves Y unknown |
| Feedback | Enable the self-connected NAND after driving EN low | The engine stops an unsettled network and reports where to look |

![A four-bit counter after one more clock pulse](figures/counter.jpg)

**Clock** or **Space** appends a rising edge and a return to low on modules with CLK. **Initial** sets one 0, 1 or X per storage cell. The state table varies prior memory and external inputs, then applies a rising edge or a latch level. Select a row to inspect it. **Start new test from state** replaces the sequence after showing the affected count. **Append inputs** adds a combinational vector. Undo restores the previous test. Press **I** to cycle inputs and Alt+0, Alt+1, Alt+X or Alt+Z to append a level. The display groups D and Q into hexadecimal words, most significant bit first. Page through signals to see individual bits and internal nets.

**Gates** lists the flattened primitive instances. The full adder has two copies of the half adder, each with a four-NAND XOR. Select the output of the first NAND to trace `H1/X/P`. The other copy has its own `H2/X/P`.

![Two levels of nested full-adder gates with an internal probe](figures/gates.jpg)

## Save a block and test it

Choose **+ Boolean expression**, type `Parity = A ^ B ^ C` and press Enter. A new name creates a reusable project definition. Pick a different name for a variant. **My blocks** cycles through saved definitions.

Inputs follow first appearance. Y is the output. Use parentheses, constants 0 and 1, unary `!` or `~`, AND `&`, XOR `^` and OR `|`, in decreasing precedence. Input identifiers begin with an ASCII letter. Reserve Y and the `Tmp_` prefix for the compiler. A formula needs at least one variable.

In **Vectors** choose **+ Vector** and enter `350 010 1`. The first field is absolute time in ns, the next is the entire input word in port order and the optional third field is the expected output word. The example follows the eight default parity vectors. Edit the expected result to 0 and check the mismatch. **Keep last** reduces the stimulus to one vector at time zero. The first row always starts at zero. Later times must strictly increase.

Edits, including probe selection and the active stimulus, join the same project history as the drawing and physical build. Undo with **Z**, redo with **Y** and save with **Ctrl+S**. A definition and its first use form one edit group. **F8** or **Esc** returns to the previous view.

## See how a voltage becomes a bit

Open the **F7** rack and run **RC filter**. After acquisition, press **F8**. In **Threshold settings** enter `-0.3 0.3 1`. Change between channels A and B. Compare how long the filtered signal spends in the uncertain region. Drag a marker on the lower trace. Return to the scope to inspect that instant. F8 uses time from capture start, while F7 labels times relative to its trigger. A marker can lie outside the current scope window.

![Scope samples classified into low, unknown and high regions](figures/thresholds.jpg)

The converter works from raw samples. Its default teaching thresholds are 0.8 V and 2 V. Values at or below the low threshold are 0. Values at or above the high threshold are 1. The interval between them is X. The initial level appears at 0 ns. For later changes, linearly interpolate adjacent samples, take the first integer ns in the new region and add the selected delay (default 1 ns). Only the final state at a given ns survives. Settings and cursors are view controls. For reproducibility keep the study and the settings together.

This is a one-way classification of an existing waveform. It cannot recover a pulse absent from the samples. It models no output drive, analog feedback, hysteresis or package-specific thresholds. Select a signal in the four-NAND XOR and press **F9** to trace it through the [PCB studio](pcb.md). Copper diagnostics and the intended digital result are reported separately.

<a id="automation"></a>
## Automation

Use `tools\cli\Cli.exe logic FILE.mrlab` with one JSON request on standard input, or call the stdio MCP tool `logic_lab` with the same object as its `request` argument. The configured project must exist. These operations are read-only. A successful response has `ok`, `projectId`, `revision` and `result`. Supply a project ID or revision to pin a request. Omitting the page uses the current digital workspace, with XOR as the fallback.

~~~powershell
$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'Logic.mrlab'
'{"operation":"create","title":"Logic lab"}' | & $cli project $lab
'{"operation":"table","page":{"module":"Full","probe":"H1/X/P"}}' | & $cli logic $lab
'{"operation":"run","page":{"module":"Xor"},"timeNs":204}' | & $cli logic $lab
~~~

| Operation | Example request or option | Result |
| --- | --- | --- |
| `catalog` | `{"operation":"catalog"}` | Built-ins, project definitions and active page |
| `inspect` | `{"operation":"inspect","page":{"module":"Full"}}` | Port order, gate paths, nets, memory order, pin map, equations |
| `table` | `{"operation":"table","expression":"(A & B) ^ C"}` | A preview table with no project mutation |
| `run` | `{"operation":"run","page":{"module":"Counter","initial":"1111","vectors":[{"ns":0,"bits":"10"},{"ns":40,"bits":"11","expect":"0000"}]},"timeNs":45}` | Event history, optional sample, settled words, diagnostics and completion flag |
| `bridge` | `{"operation":"bridge","record":"STUDY_ID","channel":"a","low":-0.3,"high":0.3,"delayNs":1,"timeNs":1953125}` | A saved [instrument study](instruments.md#automation), its measured revision and the derived transitions |

For a direct voltage input omit `record` and supply `points`, for example `[{"ns":0,"volts":0},{"ns":100,"volts":3}]`. Use exactly one source. A record's measured revision can precede the current project revision. An explicitly requested revision must match the record. Page event lists and tables with zero-based `start` and `length` from 1 to 256. The default length is 128.

To save a reusable definition and drive it, pass this edit array to [project_edit](projects.md) with the current project ID, base revision and a fresh request ID. Preview first, then submit the accepted group with `preview` false and a new request ID. CLI clients use `project` with operations `preview` and `apply`.

~~~json
[
  {"kind":"defineLogic","target":"Parity","text":"A ^ B ^ C"},
  {"kind":"logic","target":"workspace","logic":{
    "module":"Parity","timed":true,"delayNs":2,"probe":"Y",
    "vectors":[{"ns":0,"bits":"000","expect":"0"},{"ns":40,"bits":"111","expect":"1"}]
  }}
]
~~~

For a structural definition supply a `block` instead of expression text. Pins are positional with inputs followed by outputs. The example reuses two instances of the built-in four-NAND XOR.

~~~json
{
  "kind":"defineLogic","target":"ParityPair",
  "block":{"name":"ParityPair","inputs":["A","B","C"],"outputs":["Y"],"cells":[
    {"id":"Left","type":"Xor","pins":["A","B","Mid"]},
    {"id":"Right","type":"Xor","pins":["Mid","C","Y"]}
  ]}
}
~~~

Primitive names are `Buf`, `Not`, `And`, `Or`, `Nand`, `Nor`, `Xor2`, `Tri` (data, enable), `Mux` (input 0, input 1, select), `Dff` (D, CLK) and `Dlatch` (D, enable). A cell may also name any existing module. Each output is a driver. Multiple enabled drivers with conflicting binary values resolve to X. Disabled drivers release to Z. Logic inputs generally read Z as unknown. Controlling inputs such as 0 on an AND gate can still determine the output.

## Timing and limits

- All inputs in one word change simultaneously. The queue orders by time, evaluation round and insertion order. Drivers update as a group, nets resolve and each affected gate reads that snapshot once. Clocked devices sample on a definite 0 to 1 change. Ambiguous edges can leave memory unknown.
- Ideal gates propagate in another evaluation round at the same time. Timed gates use a common transport delay of 1–1,000 ns. Short pulses can propagate. A vector's result is read just before the next input time, or after the last vector settles. A query at a specific time includes all processed changes through that time.
- Demos start storage at zero. Custom vectors without initial memory start at X. Tables vary binary prior state and data over up to ten bits combined. A flip-flop table needs one common CLK input. Larger or differently clocked experiments use explicit vectors.
- A page accepts up to 256 vectors through 10¹² ns. The project supports 64 custom blocks with 1–12 inputs and 1–12 outputs each. Expansion allows 12 levels, 256 instances, 128 gates, 256 nets and 16 storage cells. Recursive definitions are rejected.
- An unstable run returns `complete: false` and partial evidence. The engine guards at 256 evaluation rounds, a 32,768-drive budget and a final settling interval of the greater of 40 ns or (gate count + 3) gate delays. Check diagnostics before interpreting the final values.
