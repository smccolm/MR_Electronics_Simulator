# Instruments and experiments

**Previous result** keeps the old graph and identifies its revision. **Now** shows current clip locations. Reconnect any missing clip and rerun before interpreting DC. F7 needs a step input for a project experiment. For a regulated source choose **Return and measure board**. A rack preset is a test setting.

[Run the workshop](getting-started.md) · [Connect an assistant](projects.md) · [Results and limits](m4-results.md)

Press **F7** or choose **Rack** in the schematic editor or on the 3D bench. The rack starts on that project surface. If it cannot capture, follow the diagnostic or explicitly choose **Try RC filter example**. The first two targets work on the open project. The other six use independent teaching fixtures. The plot identifies the captured source. Selecting a target restores its settings and takes a fresh capture. For a linked project the step voltage comes from the entire connected network. Press **F7** again to return.

## Exercises

### Watch C1 charge and discharge

Open the loaded RC exercise in **Schematic** and press **F5**. A measures the 5 V input. B measures the voltage across C1 relative to ground. The source steps up once and stays high. The two 1 kΩ resistors divide 5 V down to 2.5 V. The 10 µF capacitor charges toward that voltage. Current through the capacitor falls toward zero while the resistors still conduct.

At 5 ms the teal B trace should reach about 1.58 V, or 63% of its final value. The resistance seen by C1 is 1 kΩ in parallel with 1 kΩ, or 500 Ω. The time constant is 500 Ω × 10 µF = 5 ms. You can also work backward from the measured 63% time to check the capacitance.

To repeat the cycle on this same drawing, press **F7** and select **Schematic**. Click each numeric value, type its replacement and press **Enter**.

1. Under **Meter**, set **Record length** to **8192** points. Leave the sample rate at 32768 samples/s.
2. Under **Scope**, set **Time per division** to **10 ms**. Leave the rising trigger on A at 2.5 V.
3. Under **Source**, set **Frequency** to **20 Hz**, **DC offset** to **2.5 V**, **Peak amplitude** to **2.5 V** and **Square duty** to **50%**. Click **Step** twice to cycle through **Sine** to **Square**.
4. Press **F5** for a single capture. Each cycle lasts 50 ms. Orange A alternates between 0 and 5 V. Teal B rises toward 2.5 V for 25 ms and discharges toward zero through both resistors for 25 ms. The screen holds two cycles for inspection. Try changing the frequency to 100 Hz and watch the capacitor run out of time to settle.

Selecting **Breadboard** instead tests the actual wiring and clips. Selecting a target resets the rack, so select it before entering settings. The rack changes the stimulus for the measurement only.

### Find the missing capacitor

1. Choose **RC filter**. A is a 128 Hz sine wave with a peak of 1 V. B measures the output across a 1 µF capacitor after a 1 kΩ series resistor. Look at which crest arrives first.
2. Choose **Study → Add prediction**. Try “Without the capacitor B should follow A.” Type to replace the field, press Enter to apply or Esc to cancel. Choose **Save reference trace** to save the working version.
3. Click **Inject fault** once. The capacitor is now missing for this experiment. With Auto active, the rack acquires again. The reference remains dashed. The new A and B traces coincide. B now spans 2 V peak to peak.
4. Choose **Hint** up to three times, then **Diagnose**. The diagnosis tests the samples for agreement between the two channels. In a different circuit, matching channels could also mean both probes are on the same point.
5. Choose **Save** and **CSV**. The saved run includes a reference to the working record. Use **History** to cycle through recent captures. Return to **RC filter** for the normal defaults. Under **Study**, run the frequency sweep to see the output fall as frequency rises.

![An input and output comparison with the original filter shown dashed](figures/compare.jpg)

For the unloaded filter with an ideal source, the settled sine gain is 1 / √(1 + (2πfRC)²). The corner is approximately 159.15 Hz. At 128 Hz expect about 0.779 V peak. The full-record Vpp also includes startup. Use settled cycles for the formula comparison. See the [independent check](m4-results.md).

### Limit LED current

Select **LED**. The positive supply feeds R1, then a simplified forward diode to the return. A reads the terminal voltage. B reads the diode voltage. The model has a 1.8 V knee, 10 Ω slope resistance and no reverse breakdown or heating. With 5 V and 330 Ω, expected current is (5 − 1.8) / (330 + 10) = 9.412 mA. The source allows 20 mA.

Save this result as a reference, then inject the resistor bypass under **Study**. The supply now limits at 20 mA and the terminal falls to 2 V. Try a 1 kΩ series resistor on a healthy run. Check the prediction against the source current. This exercise models current and voltage only.

### Recognize collector clipping

Select **Transistor**. A sine wave with 0.95 V bias and 0.1 V peak drives a grounded-emitter NPN through 10 kΩ. The collector has a 1 kΩ resistor to 5 V. The teaching model uses a fixed 0.7 V base threshold, current gain of 100 and a 0.2 V collector floor. It omits frequency response, charge storage, temperature and device spread beyond the two resistor tolerances.

B is inverted and centered around 2.5 V. Save the trace as a reference, then inject **Overdrive**. It multiplies the peak drive by six. Check the raw B minimum and maximum. The collector flattens at both limits even with a wider vertical scale. **Display clipped** means a trace exceeded the screen. **Collector clipping** comes from measured samples reaching the stage limits.

![Overdriven common-emitter stage with a sinusoidal drive and clipped output](figures/clipping.jpg)

## Project connections

**Schematic** uses the drawing's A, B and Ref bindings. **Breadboard** uses the actual occupied strips, jumpers and clips. Inspect missing connections in the original workspace. The source replaces the existing step stimulus on a frozen copy of that target. Its negative terminal stays at circuit ground. When entering through Godot, the initial supply voltage follows the project's step source. Scripted presets start at 5 V unless overridden. Changing a source setting, injecting a fault or sweeping a part leaves the project revision and wiring intact.

Only the linear R/C circuit family with one grounded source is available for project runs. The teaching LED and transistor are isolated models. They cannot yet be placed as general symbols. The F7 rack uses simultaneous, uniformly spaced samples and a backward Euler solver. Capacitors start discharged. Use **F5** or the optional **F6** outside the rack for the original step solver or independent ngspice measurement.

## Capture controls

| Control | Behavior |
| --- | --- |
| Auto | Reacquire a finite record when instrument settings change. Click again to acquire the latest project revision |
| Hold or Space | Freeze the last completed record. Further input changes wait for the next acquisition |
| Single or F5 | Acquire one finite record with the current settings, then hold it |
| Save reference trace or P | Compare using dashed or solid lines. With a persistent project this also saves the reference |
| Ref | Toggle the reference. Two triggers align at time zero. A missing trigger uses the record start |
| T1 and T2 | Click or drag the nearer cursor. Shift selects T2. The wheel changes time per division while retaining absolute cursor timestamps |
| Save or Ctrl+S | Save the displayed acquisition with its original settings, revision and hypothesis |
| History | Cycle through up to 100 most recent records of the current project. A recalled capture is held |
| CSV | Save the displayed record if necessary, then export every raw sample. Each export has a unique filename |

**Scope.** Select trigger source A or B, rising or falling edge, level in volts and pre-trigger percentage. The rack finds the first interpolated edge with enough data for the requested window. If no edge has enough history or tail it shows the first edge and flags the partial window. If no edge crosses the threshold it keeps the raw record, flags the missing trigger and displays time from the start. It does not wait indefinitely or synthesize additional samples.

Each channel has visibility, input volts per division, center offset in tip volts and a 1×, 10× or 100× probe ratio. The ratio attenuates the signal at the display input. The legend reports effective volts per division at the tip. Raw samples, cursor voltages, trigger levels and statistics remain in tip volts. Both probes are ideal high-impedance taps. The vertical grid numbers are divisions. Peak-to-peak and RMS use the entire record. Zooming preserves raw extrema within each column and interpolates between samples at high magnification.

**Counter.** On **Meter**, select A or B for the counter and spectrum. The counter uses the configured slope and threshold over the requested gate starting at sample zero. Frequency is the number of complete periods divided by the time between the first and last qualifying edges. Fewer than two edges yield no frequency reading. The gate stops at the final sample. Sample spacing is 1 / rate. Interpolation estimates crossing time without adding bandwidth.

**Spectrum.** Choose **Spectrum** and select periodic Hann or rectangular weighting. The one-sided FFT uses the full uniform record. The frequency step is rate / count, the right edge is half the sample rate, and amplitudes are linear peak volts normalized by the window sum. Interior bins include both frequency signs. DC and Nyquist are counted once. The dominant bin includes DC. A non-bin-centered tone can spread across multiple bins. No anti-alias filter or noise floor is simulated.

Try **Generator** with a 20 kHz sine at 32,768 samples/s. It folds to 12,768 Hz. The display flags a known fundamental at or above Nyquist, fewer than ten samples per period, and the high harmonic content of square and triangle waves. An unknown aliased signal cannot be diagnosed from samples alone.

## Source, load and meter

- **Source** selects DC, step, sine, square or triangle. DC and step use supply volts. Step changes at one quarter of the record. Periodic modes use frequency, peak amplitude, offset and phase. Square duty is a percentage. The standalone generator shows open-circuit demand on A and loaded terminal voltage on B.
- **Output** enables or disables the source. Source impedance produces a series voltage drop. Current limit is symmetric on the linear source. On the transistor fixture the limiter applies to the collector supply. A limit warning records compliance events. The supply readback and voltage and current modes use the last sample. For AC measurements also inspect the RMS and peak values.
- **Load at B** is a constant resistance across B and Ref. **Load at halfway** replaces that resistance at the midpoint. Enter 0 for no initial load or no change, respectively. These are simplified electronic-load controls. Try Generator with 5 V DC, 10 mA limit, 1 kΩ initial and 100 Ω final load. The terminal goes from 5 V to 1 V. Constant-current and constant-power loads remain future work.
- **Voltage** reads B minus Ref with no loading. **Current** senses the source in series at zero added resistance. It reports total source current, which can include a shunt load. Turn the source off on a project or RC filter before selecting **Resistance** or **Continuity**. The calculation disconnects the supply, opens capacitors, includes the final resistive load and injects a mathematical test current from B to Ref. An open path reports OL. Continuity closes at 30 Ω or less.
- **Tester** uses a separate isolated resistor, capacitor or LED. Select the device on **Source**. The excitation passes through 100 Ω for a resistor or LED, or 1 kΩ for a capacitor, plus source impedance. The result uses V/I, integrated charge divided by voltage rise, or forward voltage at the measured current. The operator supplies the model type. There is no automatic device identification.
- **Curve tracer** steps the requested DC voltage from zero to the supply over the record. The horizontal axis is measured device voltage. The vertical axis is series current in mA. Only resistors and the forward LED have a DC sweep. In other modes the **I–V** tab plots sample pairs in acquisition order.

## Controlled studies

Set a **Hypothesis** before the run. **Tolerance** perturbs modeled component values independently within a uniform ± percentage band. A deterministic 32-bit sequence uses the specified seed and stable component order. A sweep keeps the seed fixed. Each record contains the realized values, so repeatability can be checked directly. The generator and fixed LED knee have no component variation.

| Target | Named virtual faults | What to look for |
| --- | --- | --- |
| RC filter | Missing capacitor, double frequency | Loss of lag or an unexpected count |
| Generator | Double frequency | Count versus requested frequency |
| LED | Resistor bypassed | Terminal droop, series current and limit flag |
| Transistor | Overdrive | Samples at cutoff or the saturation floor |
| Schematic or breadboard | Open load, double value | A specified resistor removed, or the selected R or C doubled. Defaults are R2 for an open and R1 for a doubled value |

The **Part multiplier** uses the selected project ID or R1. The ID must identify an existing modeled component. **Run sweep** accepts 2–32 comma-separated settings in the displayed order. A sweep can vary frequency, amplitude, supply, R, C, load or part multiplier when applicable. Each point gets its own saved capture in a persistent project. A flat DC series uses final magnitude on the plot, while varying traces use peak-to-peak voltage. The horizontal spacing represents sweep order. Consult the numerical settings below the plot.

The diagnosis uses signal measurements, nominal settings and actual contact differences. It can identify a symptom without uniquely identifying its cause. Check the three hints, change one variable and rerun. No diagnostic edits the circuit.

## Automation

Use the [CLI and local MCP setup](projects.md). Run `Cli.exe instruments FILE.mrlab` with a JSON request on stdin, or call `instrument_study` with the same object under `request`. The current project path is fixed by the host. Run and sweep require `setup.target`. Send `{"operation":"run","setup":{"target":"assembly"}}` to inherit the connected step source. Use `drawing` for the schematic. Omit both drive and scope to inherit the voltage and half-height trigger. Use `presets` for full, explicit experimental settings. Choose `filter` explicitly for the RC example, including frequency sweeps.

~~~powershell
$cli = Join-Path $PWD 'tools\cli\Cli.exe'
$lab = Join-Path $PWD 'examples\Loaded-RC.mrlab'
function Invoke-Study($Request) {
    $Request | ConvertTo-Json -Depth 20 -Compress | & $cli instruments $lab | ConvertFrom-Json
}
$kit = (Invoke-Study @{operation='presets'}).setups
$filter = $kit | Where-Object { $_.target -eq 'filter' }
$filter.hypothesis = 'Without C1, the two voltages coincide.'
$before = Invoke-Study @{operation='run'; setup=$filter; save=$true}
$filter.fault = 'missingCap'
$after = Invoke-Study @{
    operation='run'
    revision=$before.result.revision
    projectId=$before.result.projectId
    setup=$filter
    baseline=$before.record
    save=$true
}
$after.result.diagnosis
$after.comparison
Invoke-Study @{operation='cursor'; id=$before.record; timeMs=1.953125}
Invoke-Study @{operation='export'; id=$after.record}
~~~

| Operation | Fields and result |
| --- | --- |
| `presets` | Eight resolved setups |
| `run` | Optional `projectId`, `revision`, `setup`, `baseline` and `save`. Returns settings, bindings, realized components, trigger, statistics, warnings, measured evidence and diagnosis |
| `sweep` | Add `axis` and `values`. For example, use `frequency` and `[64,128,256]`. Save includes a record ID per point |
| `list`, `read` | List recent record IDs or read one summary by `id` |
| `samples`, `spectrum` | Read raw measurements or frequency bins by `id`, zero-based `start` and `length` of 1–512 |
| `cursor` | Read interpolated raw values at `timeMs` relative to the trigger, or relative to record start when untriggered |
| `compare` | Use `id` and a saved `baseline` ID. Returns final B, B span and peak current differences with both revisions |
| `replay` | Reacquire from the recorded revision and settings. An optional save creates a new ID |
| `export` | Write a new CSV for `id` alongside the JSON evidence |

Sample rate is 1,024–1,048,576 Sa/s. Record length is a power of two from 512 to 16,384. The default is 2,048 points at 32,768 Sa/s. The `.mrlab.studies` directory beside the project holds the JSON runs and CSV exports. Keep it with the project when moving a lab. If only the current JSON file survives, History and `read` can still open it. A missing reference disables comparison and raises `BASELINE_MISSING` on read. Generated studies are excluded from Git by default. Raw data contains simultaneous A and B voltages, source current in mA and actual source terminal voltage. Times start at zero and advance by 1,000 / rate milliseconds. Archive files remain independent of project undo. Failed or cancelled sweeps can leave completed point records. The original F5/F6 capture folder remains separate.
