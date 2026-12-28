# Count from 0 to 9 with a 555

Press **Ctrl+O → Examples**, search for **4026**, then choose **Copy…** beside [555-CD4026-counter](555-CD4026-counter.mrlab). Choose a name and click **Save As**. Switch to **Breadboard**, then choose **Oscilloscope → Live**. Watch the red digit advance once on each rising edge of A. **Hold** pauses the trace and the digit together. The packaged example stays unchanged.

The source supplies steady 5 V. The NE555P charges and discharges a 1 µF capacitor through the 10 kΩ and 33 kΩ timing network. This makes about 19 pulses per simulated second. At the scope's 1/20 playback speed you see about one count per second. The first edge arrives quickly, so the first digit you notice may be 1. Watch for 9 to roll over to 0.

| Probe | Socket | What to look for |
|---|---|---|
| A | G11 | 555 output driving the counter clock |
| B | H15 | Carry out, high for 0–4 and low for 5–9. Its rising edge can clock a second counter. |
| C | A26 | Voltage at the display's middle bar g, after its resistor. Watch it turn off for 0, 1 and 7. |
| Reference | N2 | Supply return |

## Trace the build

The NE555P starts at F3 and its pin 3 drives CD4026BE pin 1. On the counter at F11, pin 16 and display enable pin 3 go to +5 V. Pins 8 (return), 2 (clock inhibit) and 15 (reset) go to ground. Raising inhibit holds the count. Raising reset returns it to zero. Taking enable low blanks the digit while the counter continues to count.

The SC56-11EWA starts at H26. Its common cathode at H28 connects to Q28. Pin 8 is joined internally to pin 3. Each row below has its own **1 kΩ** resistor. The decimal point is unused.

| Bar | CD4026BE pin | SC56-11EWA pin |
|---|---|---|
| a, top | 10 | 7 |
| b, upper right | 12 | 6 |
| c, lower right | 13 | 4 |
| d, bottom | 9 | 2 |
| e, lower left | 11 | 1 |
| f, upper left | 6 | 9 |
| g, middle | 7 | 10 |

### Wire the display on the breadboard

With pin 1 at **H26**, choose **Top view** and use **Jumpers** to click a free socket beside the case. The socket shares a metal strip with the corresponding pin. You can fit the jumper before or after the display.

| Free sockets, left to right | Display legs | Pins | Functions |
|---|---|---|---|
| C26–C30 | D26–D30 | 10, 9, 8, 7, 6 | g, f, common, a, b |
| I26–I30 | H26–H30 | 1, 2, 3, 4, 5 | e, d, common, c, decimal point |

The adjacent sockets have 0.635 mm from their centers to the case. The jumper collar uses a 0.36 mm radius in both the renderer and the placement check. Display legs still occupy their own holes. Larger supply plugs need more space. A jumper crossing the face rises over the housing.

The single SC56-11 and SA56-11 models use the [Kingbright drawing](https://www.kingbrightusa.com/images/catalog/SPEC/SC56-11EWA.pdf) for the 6.8 mm housing, 1.2 mm recess between the feet, 0.5 mm leads and slanted digit. The foot taper, unlit tint and dot lettering approximate the [DigiKey product photo](https://www.digikey.ca/en/products/detail/kingbright/SC56-11EWA/2163728). Reviewed 28 December 2026. Placement tests check all ten connections on both board types in both orientations and insertion orders.

## Choose parts

In **Components → Catalogue → Displays**, search by order code. Use **Datasheet** to open the exact part sheet. Common cathode (C) takes a positive drive on a segment and a return at the common. Common anode (A) takes a positive supply at the common and a driver that sinks current. Fit one series resistor per independently driven segment, including the decimal point if used.

### Kingbright LED packages

Pin numbers below run in the order a, b, c, d, e, f, g, decimal point. EWA is red, GWA green, YWA yellow. The two digits of the dual package have separate pins. The 39 series has side pins and sits a quarter turn from the 56 series. Try pin 1 in row F for the narrow package or H for a 56 series part in its initial orientation.

| Series and manufacturer drawing | Body in mm | Pin rows | Common | Segment pins |
|---|---|---|---|---|
| [SC39](https://www.kingbrightusa.com/images/catalog/spec/SC39-11EWA.pdf) / SA39-11, EWA | 10 × 13 × 7 | 7.62 mm | 3 and 8 | 10 9 7 5 4 2 1 6 |
| [SC56](https://www.kingbrightusa.com/images/catalog/spec/SC56-11EWA.pdf) / SA56-11, EWA, GWA, YWA | 12.7 × 19.05 × 8 | 15.24 mm | 3 and 8 | 7 6 4 2 1 9 10 5 |
| [DC56](https://www.kingbrightusa.com/images/catalog/spec/DC56-11GWA.pdf) / DA56-11, EWA, GWA | 25 × 19.05 × 8 | 15.24 mm | 14 left, 13 right | Left 16 15 3 2 1 18 17 4, right 11 10 8 6 5 12 7 9 |

### Texas Instruments PDIP-16 drivers

| Order codes and manufacturer reference | Operation |
|---|---|
| [CD4026BE, CD4033BE](https://www.ti.com/lit/ds/symlink/cd4026b.pdf) | Common cathode. Count clock pulses directly. 4026 has display enable, 4033 has ripple blanking and lamp test. |
| [CD4511BE](https://www.ti.com/lit/ds/symlink/cd4511b.pdf), [CD74HC4511E, CD74HCT4511E](https://www.ti.com/lit/ds/symlink/cd74hc4511.pdf) | Common cathode. Present a binary-coded decimal digit on D C B A, with A worth 1. Hold lamp test and blanking high. LE low follows inputs, high stores the digit. |
| [CD4543BE](https://www.ti.com/lit/ds/symlink/cd4543b.pdf) | Latched decimal decoder. Phase low for common cathode, high for common anode. |
| [SN7447AN, SN74LS47N, SN74LS48N](https://www.ti.com/lit/ds/symlink/sn74ls47.pdf) | 47 variants sink current through open collectors for common anode. LS48 uses internal 2 kΩ pull-ups for common cathode. These drivers and the 4511 family omit the top bar of 6 and the bottom bar of 9. The 4026, 4033 and 4543 include those bars. |

## Model and checks

Reviewed 28 December 2026 against the linked package drawings, logic diagrams and truth tables. The board and drawing share electrical pin names. Each bar is a diode branch with a nominal forward curve and a 10 Ω slope. The renderer follows current in each branch, including the decimal point. Inspect the live LED readings by ID, for example DS1.a, DS1.dp or DS1.2g on a dual display.

Logic uses 10 µs simulation steps with nominal output resistances. This model is for visible counting and low-speed logic. It omits propagation delays, thermal effects, calibrated light output and LCD glass. Use a reset pulse to establish a known starting digit on real hardware. The simulator initializes the counters at zero.

DisplayTests exercises individual bars and decimal points, all sixteen input combinations on the seven decoders, both counters' controls, and the saved board and drawing through rollover.

For a visual regression check, use the 555 counter with `--assembly --capture --lab-file <copy.mrlab> --live-tick <tick>`. Compare the rendered digit with the branch currents in the `BENCH_LIVE` log. At ticks 1, 1500, 7200, 13500 and 19000 the expected digits are 0, 1, 2, 3 and 4. Watch the middle bar on 0 and 1 especially. It should be dark at zero current. In the 28 December 2026 comparison, light spilling back onto the diffuser made that bar appear on. Excluding the diffuser from the display light fixed both digits while preserving illumination of nearby objects.
