# M4 · Measure and diagnose

[Instrument guide](instruments.md) · [Acceptance criteria](../ROADMAP.md#m4) · [Workshop CI](https://github.com/smccolm/MR_Electronics_Simulator/actions/workflows/bench.yml)

**25 December 2026.** The rack runs in Godot 4.8 stable .NET on .NET 10. The [hosted comparison](https://github.com/smccolm/MR_Electronics_Simulator/actions/runs/51799202326) checks the instrument library, independent AC solution, Godot input path, CLI and MCP tools. Ubuntu 24.04 runs ngspice 42 and renders the workshop with software OpenGL. A Windows Server 2025 runner exercises the exported application and packaged tools headlessly.

## Filter accuracy

A 1 V peak sine drives an unloaded 1 kΩ series resistor and 1 µF shunt capacitor. The [process test](../tests/session.py) computes the continuous-time gain, runs an independent ngspice AC analysis and measures the final cycles of a 62.5 ms rack capture. The analytic and ngspice gains agreed within 10⁻⁸. The rack values are half the settled peak-to-peak swing in volts for this input.

| Input | Analytical and ngspice | Rack at 32,768 Sa/s | Rack at 131,072 Sa/s |
| ---: | ---: | ---: | ---: |
| 64 Hz | 0.927796 | 0.925832 | 0.927303 |
| 128 Hz | 0.779252 | 0.774593 | 0.778087 |
| 192 Hz | 0.638182 | 0.632505 | 0.636742 |

The largest absolute errors were 5.68 mV and 1.44 mV. Limits were 7 mV and 2 mV respectively. The higher rate uses four times as many samples for the same duration. Backward Euler introduces numerical attenuation. Raise both rate and count when checking the settled gain of a faster filter. These bounds apply to this circuit and stimulus.

## Signals and displays

- **Trigger.** A 128 Hz sine at zero phase and zero threshold triggered on the rising edge at 7.8125 ms and the falling edge at 11.71875 ms with the requested 20% pre-trigger interval. The earlier falling edge lacked enough preceding samples. A phased 256 Hz input retained its crossing through a change of timebase and probe ratio. A gate with fewer than two edges reported no frequency.
- **Spectrum.** A 2 V peak sine gave 4 Vpp and √2 V RMS. Periodic Hann and rectangular windows recovered 2 V peak at 128 Hz with a 16 Hz bin spacing. At 32,768 Sa/s a requested 20 kHz tone appeared at 12,768 Hz and raised an alias warning. The square signal below also shows why the generator warns about upper harmonics.
- **Display.** The same envelope routine used in the rack retained adjacent +4 V and −3 V one-sample pulses in a million-point test across five zoom spans and three display widths. The interpolated midpoint was 0.5 V. This is a display reduction test. Interactive acquisition currently accepts up to 16,384 samples per record.

![Sampled square wave showing a 4096 Hz fundamental and an upper harmonic](figures/spectrum.jpg)

## Instrument and exercise checks

| Exercise | Expected result checked against samples |
| --- | --- |
| DC source and electronic load | 5 V into 1 kΩ gives 5 mA. Switching to 100 Ω reaches the 10 mA limit and 1 V. A separate 50 Ω source and 50 Ω load split 5 V equally |
| Multimeter | Powered resistance test rejected. De-energized Lab A gives 1 kΩ from B to Ref. A 20 Ω shunt closes the continuity check |
| LED | 9.412 mA with 330 Ω. Bypass yields 20 mA at 2 V in current limit |
| Transistor | 2 Vpp about 2.5 V for the nominal stage. Overdrive reaches 0.2 V and 5 V |
| Component tester | Inferred 2.2 kΩ and 4.7 µF from simulated current and voltage |
| Curve tracer | No current below the LED knee, then a rise to the configured 20 mA limit. The DC capacitor sweep is rejected |
| Study | Repeated seed gives identical realized R and C and raw output. Changing seed changes the realization. Three increasing test frequencies produce decreasing output spans |

## Reproduce the workflow

From a [built checkout](getting-started.md#build-from-a-checkout), run `dotnet test tests/Bench.Tests` and `godot --headless --path src/GodotClient -- --rack-test`. The [Godot trial](../src/GodotClient/StationTrial.cs) opens the rack, changes edge and source, moves a cursor, enters a prediction, pins a baseline and removes the capacitor. It then checks the clipped transistor, square-wave spectrum, LED curve, hold, single-shot and sweep. The input trial uses application events and the same controls exposed to a person.

The [library suite](../tests/Bench.Tests/InstrumentTests.cs) and CLI/MCP process test check that a virtual fault leaves the drawing unchanged. The [assembly trial](../src/GodotClient/AssemblyTrial.cs) compares the misplaced jumper with its intended schematic through the rack. On a persistent trial project, the process test reads the saved hypothesis, follows the baseline ID and compares all 2,048 exported B samples with the raw JSON. Look for `RACK_GAIN`, `RACK_INPUT_OK`, `RACK_BOARD_AND_SHEET_OK`, `RACK_RAW_AND_CSV_OK` and `INSTRUMENT_ARCHIVE_CLI_MCP_OK` in the [workflow](../.github/workflows/bench.yml).

The simulations are finite acquisitions. The LED, transistor, tester and tracer use the specific teaching models described in the [guide](instruments.md). The ngspice AC comparison covers the linear filter. It does not validate general semiconductor models, calibrated hardware, analog bandwidth or real-time streaming. Hosted rendering and input tests leave hands-on desktop usability and hardware GPU performance to be assessed separately.
