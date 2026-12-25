# Reference labs and expected results

[Overview](../README.md) · [Roadmap](../ROADMAP.md) · [Verification](verification.md)

The values below are calculated expectations under stated assumptions. Compare [Lab A solver evidence](m0-results.md) or [run the bench](getting-started.md). Labs B and C are future specifications. No physical measurement is claimed.

## Instrument exercises

Open [the F7 rack](instruments.md#exercises) for an LED with and without series resistance, an RC filter with a missing capacitor and a transistor stage driven into clipping. Each exercise supports a written prediction, three hints, a diagnosis and export. Use the project targets for the separate misplaced-jumper circuit below.

<a id="rc-bench"></a>
## Lab A · A loaded RC circuit and a misplaced jumper

**Learning question.** Why does a circuit that should settle at half the source voltage climb almost to the full supply?

~~~text
              R1  1 kΩ
  VIN ───────/\/\/─────● OUT ───── J1 ─────● LOAD
   │                   │                   │
  0 → 5 V             C1  10 µF           R2  1 kΩ
   │                   │                   │
  GND ─────────────────┴───────────────────┘
~~~

Use an ideal step from 0 to 5 V at time zero, an initially discharged ideal capacitor and a common ground. The voltage probes have infinite input resistance. Record at least 50 ms of simulated time after the rising edge. For a finite numerical rise time, document the source definition and align the reference time to the edge. Keep rise time at or below 1 µs for this comparison.

### Assemble and exercise

Use the [M3 bench](assembly.md). A through E in each numbered row share a strip. F through J share another. Both sides of each long rail are isolated at 15/16. Use the left halves of P and N for this lab.

| Item | End 1 | End 2 |
| --- | --- | --- |
| Step generator | P1 | N1 |
| R1 | P5 | A10 |
| C1 | C10 | N8 |
| R2 | D12 | N15 |
| J1, healthy | B10 | C12 |
| J1, faulty alternative | B11 | C12 |

Only one J1 exists. Row 11 is otherwise empty. Clip channel A to P3 and B to D10, both relative to N2. Start from the same zero-voltage state for each capture. Trigger on the first rising edge of channel 1.

1. Draw the intended schematic with J1 connected. Predict the final voltage and time constant.
2. Assemble it manually or accept a placement preview. Check that row 10 and row 12 are bridged and run the healthy capture.
3. Move the B10 end of J1 to B11. Leave the intended schematic unchanged. Run the physical build again.
4. Locate the missing contact using the graph comparison and the two captures. Ask for a [repair preview](assembly.md#automation). Lock R1, R2 and C1 and verify that none move.
5. Accept the single lead change. Re-run the original measurement, undo the repair and save the fault as a separate exercise.

### Analytical test oracle

With J1 connected, the DC voltage is 5 × R2 / (R1 + R2) = 2.5 V. The resistance seen by C1 with the ideal voltage source set to zero is R1 in parallel with R2, or 500 Ω. With J1 misplaced, R2 is disconnected from OUT. The capacitor then charges through R1 alone toward 5 V.

For each state, use τ = R × C and V(t) = Vfinal × (1 − exp(−t / τ)).

| Build | Final voltage | Time constant | At 5 ms | At 10 ms | At 50 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Healthy or repaired | 2.5 V | 5 ms | 1.580301 V | 2.161662 V | 2.499887 V |
| Misplaced J1 | 5 V | 10 ms | 1.967347 V | 3.160603 V | 4.966310 V |

**Proposed acceptance.** For the ideal fixture, use a maximum time step of 10 µs and interpolate at the specified timestamps. Require absolute error ≤ 5 mV at each sample and a fitted time constant within 1%. Compare the analytical final value with a separate post-step DC operating point. The 50 ms sample is finite, especially in the faulty case. These thresholds do not apply to arbitrary component models.

**Important distinction.** A 5 V steady reading alone cannot prove which lead moved. The expected diagnosis combines the probe evidence with an open between OUT and R2.1 and the actual J1 socket pair.

<a id="xor-and-four-layer-board"></a>
## Lab B · Four NAND gates, one XOR and one package

**Available in F8.** [Run Lab B](logic.md) and inspect A, B, P, Q, R and Y in the truth table, timing diagram and package pin list. Press **F9** to [inspect the physical packages and copper](pcb.md). The [M6 checks](m6-results.md) cover the routes, layer contacts and deliberate faults.

**Learning question.** How does a logical wire become a package pin, a copper path and a physical test point?

![Schematic, chip and layer relationship](figures/xor-route.svg)

Set P = NAND(A, B), Q = NAND(A, P), R = NAND(P, B) and Y = NAND(Q, R). Y is high exactly when A and B differ.

| A | B | P | Q | R | Y |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 0 | 0 | 1 | 1 | 1 | 0 |
| 0 | 1 | 1 | 1 | 0 | 1 |
| 1 | 0 | 1 | 0 | 1 | 1 |
| 1 | 1 | 0 | 1 | 1 | 0 |

Use the 14-pin SN74HC00 arrangement in the [Texas Instruments datasheet, sections 3 and 5](https://www.ti.com/lit/ds/symlink/sn74hc00.pdf). The signal names and gate allocation below belong to this exercise.

| Unit | Input A | Input B | Output |
| --- | --- | --- | --- |
| U1A | A at 1 | B at 2 | P at 3 |
| U1B | A at 4 | P at 5 | Q at 6 |
| U1C | P at 9 | B at 10 | R at 8 |
| U1D | Q at 12 | R at 13 | Y at 11 |

Connect pin 14 to the model supply and pin 7 to ground. The teaching board uses +5 V. Model supply pins and input sources explicitly in the physical implementation. An ideal truth-table test ignores propagation time. A timing exercise must record its delay model and sample after settling.

| Orderable family example | Package | Mounting | Nominal body length × width |
| --- | --- | --- | --- |
| SN74HC00N | PDIP-14 | Through-hole | 19.30 × 6.40 mm |
| SN74HC00D | SOIC-14 | Surface mount | 8.70 × 3.90 mm |
| SN74HC00PW | TSSOP-14 | Surface mount | 5.00 × 4.40 mm |

These are body sizes. The land pattern, lead geometry, pin pitch and clearance rules require the applicable package drawings. An SMD device on a conventional solderless breadboard needs an appropriate adapter or a different implementation.

### Interaction test

- Select each truth-table row and check all intermediate probes. A probe on P must illuminate pins 3, 5 and 9. With A and B high, probe Y at pin 11 and observe logic 0.
- Keep the schematic and probe selection while switching package variants. Recompute footprint compatibility. Explain which physical placement is invalidated.
- In the illustrative PCB variant, route Y from U1.11 along L1, through a plated via, then on L4 to TP1. L2 is a ground plane and L3 is a +5 V plane. Both require clearance around this signal via. The drawing shows only this route.
- Hide the top layer from the schematic, rotate the board 180°, separate the layers fully and flip underneath. The same net, test point and logical result remain selected. Inspect the cross-section. Restore the original camera and verify stored geometry is unchanged.
- Introduce a deliberate contact between the via and L2 on a disposable variant. Report a Y-to-ground short even when L2 is hidden. Do not treat a successful truth-table calculation on the intended graph as evidence that this build works.

The package mapping is sourced. The route, layer choices and exercises are original illustrative designs. They are not a fabrication package.

<a id="programmable-machine"></a>
## Lab C · Follow a program into hardware

**Later specification.** Reserve a small eight-bit accumulator, an output latch and a visible indicator as the first custom CPU exercise. The exact instruction encoding remains open. The following is illustrative assembly.

~~~text
LOADI 0x0F
ADDI  0x01
OUT   0x00
HALT
~~~

Reset the accumulator and output latch to zero. After the load, the accumulator is 0x0F. After addition it is 0x10. Only OUT copies that value to port 0. Output bit 4 becomes high, with the other seven bits low. HALT leaves the port unchanged.

Single-step through the addition, locate the carry from bit 3 to bit 4 and inspect the write-enable signal for the output latch. Compare the architectural state at each retired instruction with a separate reference interpreter. Capture the output event and replay it after saving the computer as a blueprint.

The interpreter checks logical results. Gate delays, analog voltages and transient hazards require corresponding detailed models.
