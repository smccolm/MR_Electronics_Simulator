# Bench-8 follow-up · Landing

[Return to the milestones](../ROADMAP.md#after-m9) · [Play the current program](computer.md#landing) · [Target](bench8-isa.md)

**System integration.** [Bench OS](system.md) includes a linked Landing client that uses the shared keyboard, screen and output services. Q, success or a miss returns to the system prompt. The standalone M9 program retains its original restart behavior. The additional levels below remain future work.

**Playable today.** Landing is an original keyboard puzzle written in [Bench-8 assembly](https://github.com/smccolm/MR_Electronics_Simulator/blob/main/src/Core/Bench8/Programs.cs). The LED register holds a single moving light. The target digit is on the screen. Shift left with A, right with D and restart with R. The machine itself recognizes docking and falling off the edge. The two implementations agree on winning, losing and restarting. A player can change the target by editing both the displayed digit and the comparison mask.

## G1 · Route puzzle

Replace the single target with a short sequence of docking positions, then introduce a damaged LED that must be jumped. Put position, target and obstacle masks in RAM. Show the route on the character screen. Every move should have a reason the player can discover by stepping an instruction.

**Exit.** One reachable route, one blocked move, one failed landing and a restart produce identical guest state on both adder designs. Save and restore mid-route. Keep all rules, input handling and feedback in the ROM. Remain within 256 words and 256 RAM bytes.

## G2 · Readable play and diagnosis

Show the current key bindings and a compact route diagram in the workshop. Pause at a failed move and take the learner to the mask comparison, flag and branch that caused it. Include a keyboard-only path, text feedback for color cues and a deterministic input fixture for the headless API.

**Exit.** A learner can replay a solution, explain a failed move and alter one route in assembly using the same saved computer. No host-side scoring, unlocks or random rewards.

## G3 · Optional timing experiment

Compare turn-based input against a separately versioned timer and nonblocking input design. A timed version must replay from simulated input times at different rendering frame rates. Preserve turn-based play. Revisit a graphical display only after measuring RAM cost, bus traffic and trace readability.
