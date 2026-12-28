# A 555 that blinks on DC

Open [555 DC blinker](555-DC-blinker.mrlab) using **File → Open Project → Browse**. The project includes the board, generated schematic and three probes. It runs with one 5 V DC supply. Choose **Oscilloscope → Live** for a rolling trace. Leave the signal stimulus disconnected.

The LED follows the current through its branch. Watch **A** go high as the LED lights, **B** rise as the capacitor charges, and **C** go low as pin 7 starts discharging it. At the next lower threshold the LED lights again. The scope plays at 1/20 speed, so a 19 Hz signal gives just under one visible blink per second. Hold pauses playback. F5 takes a single 50 ms acquisition, shorter than one full cycle in this example.

## Wire it yourself

Start on a blank board. Use **Components → Catalogue** and type **NE555P**. Each rail runs from 1 to 30. For an alternative route to RESET, replace P15–J15 with P30–Q30 and Q15–G15. Pin 4 still receives 5 V and the blink timing stays the same.

| Part | Connections |
|---|---|
| DC supply | 5 V enabled, limit 0.2 A, positive P1, return N1 |
| NE555P | Pin 1 at F12, 0° across the gap |
| Supply and reset jumpers | P4–A12 to pin 8, N4–J12 to pin 1, P15–J15 to pin 4 |
| Timing resistor RA | 10 kΩ, P10–A13, from positive to pin 7 |
| Timing resistor RB | 33 kΩ, C13–C9 |
| Trigger and threshold jumpers | D9–D14 and A9–I13 join RB, pin 6 and pin 2 |
| Timing capacitor | 1 µF, positive at A14, negative at N13 |
| LED series resistor | 1 kΩ, H14–H9 from pin 3 |
| Green WP7113GC | Anode J9, cathode J8. Jumper G8–N8 |
| Scope | A at G14, B at H13, C at B13, reference at N2 |

Use **Save As** before experimenting. Double C to 2 µF and watch the period double. For a one-second period in simulated time try 19 µF. At 1/20 speed this takes about 20 seconds to watch. The first pulse lasts longer because the capacitor starts empty.

## What the solver does

The [TI xx555 datasheet](https://www.ti.com/lit/ds/symlink/ne555.pdf) gives the external timing relationships. For 10 kΩ, 33 kΩ and 1 µF the ideal high interval is ln(2) × (RA + RB) × C or 29.81 ms. The low interval is ln(2) × RB × C or 22.87 ms. The regression measured 29.8 and 22.9 ms after startup on 28 December 2026. These values emerge from the network solution. The timer has no configured frequency.

The built-in solver advances 10 µs at a time. It uses the previous solved voltages for trigger, threshold and reset. A resistive divider provides the control voltage. The trigger threshold is half the control voltage. RESET overrides both comparators. A latched output drives the load and switches the discharge path. Tie unused RESET high. An open reset defaults low in this model. Supply range, divider, output swing and drive resistance are family approximations. Omitted effects include process spread, propagation delay, leakage variation, thermal response and detailed current limiting. Avoid using periods near the sample interval. F6 does not verify the new stateful models.

The [dual 556](https://www.ti.com/lit/ds/symlink/ne556.pdf) uses two independent latches and shared power pins. Other variants use the [Renesas CMOS family](https://www.renesas.com/en/document/dst/icm7555-icm7556-datasheet) and [historic Signetics data](https://www.one-electron.com/Archives/Semi/Signetics/Signetics%201973%20555%20556%20Timers.pdf). The stateful digital models sample at mid-supply. Tie all control and unused inputs to defined levels. They model logical edges and register state with deterministic initialization. Setup time, metastability and real propagation delays are outside this model. The existing static logic families still require rail inputs. The tests include a [CD4017B](https://www.ti.com/lit/ds/symlink/cd4017b.pdf) driven by pin 3, reset dominance, doubled capacitance, LED current, identical board and schematic traces and power-up of all sequence packages.

## Catalogue support

[The audit](catalogue-audit.md) records each requested number once. Search by full part number or choose a type. The offline catalogue has 20,045 unique identifiers.

- **19,879 simulated** including [display drivers and LEDs](displays.md). Check each detail panel for the limits. Amplifier, comparator, regulator and optocoupler models are nominal static approximations. Check the selected pin order, especially for three-lead packages such as [MCP1700](https://ww1.microchip.com/downloads/en/DeviceDoc/MCP1700-Data-Sheet-20001826F.pdf).
- **117 pin layouts** support placement on the board and sheet, with nominal package envelopes and pin names. A layout on a circuit raises LAYOUT_ONLY when measured. Remove it to simulate the other parts. These entries include CPUs and memories without a validated device model.
- **49 references** preserve the exact search term and source or lookup link. These have no placement or electrical model. For example, [DRV8825](https://www.ti.com/product/DRV8825) is the surface-mount IC. A breadboard carrier would require its own footprint and wiring.

The part_catalogue API exposes placeable, simulated, fidelity and lookup. A lookup link searches the supplied identifier. A family page or archive can cover several variants. Listing a code does not certify availability, exact suffix or mechanical compatibility with real hardware.

Pin-map credits, reviewed 28 December 2026. The layout table in [DirectoryParts.cs](../src/Core/DirectoryParts.cs) adapts pin data from [KiCad Symbols 9.0.2](https://deb.debian.org/debian/pool/main/k/kicad-symbols/kicad-symbols_9.0.2.orig.tar.xz) by KiCad library contributors under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) with the [library exception](https://www.kicad.org/libraries/license/). The adapted pin table is distributed under the same terms. Names and active-low notation were normalized, family mappings added, selected pin labels corrected and grid offsets generated for this simulator. Archive SHA-256 5e29ebffd3af1311324f2f5eef17ca2737f75966ded9de5f36cae482a54b8377.
