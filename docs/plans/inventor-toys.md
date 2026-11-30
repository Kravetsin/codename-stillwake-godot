# Design: the inventor without a companion, step 1

## Problem
The hero's lamp, scanner and throw come from an alien drone: met in a cutscene, taught by lessons, gated on pairing. In an engineering game the player cannot build their own small tools or choose what the belt's charge pays for.

## Player experience
1. A new world starts in the old wreck, with no core. The bag is on the wrist screen and every tablet window opens from the first second.
2. The player holds each part once, the lamp drone's blueprint becomes known, and they craft it at the workbench.
3. They right-click it in the bag. A frame marks it, a segment appears round the energy dial, and a small drone hovers by the head, lighting where the pointer points.
4. They switch on the scanner and the reel too. A wreck's hit points show under the pointer, and a thrown axe comes home on a thread.
5. They click the lamp's segment and the lamp drone goes off.

Goes wrong: the belt runs dry. Every toy goes off at once, frames and segments vanish, and the bolt sputters. After charging, the player switches each toy on again. Without the reel there is no throw.

## Out of scope
- The magnet, robot, dash, double jump and shield: later toys, each its own design.
- Other energy sources (kinetic chargers), a weak and a strong lamp, and a cap on how many toys are on.
- The tracker bracelet: unchanged, and not a toy.
- Switching toys by a key or a wheel: F stays unbound.
- Friends seeing someone else's scan readout.

## Scale
- World: at most 3 toys on per hero (8 once the later toys exist), paid by one drain per tick.
- Players: 4+, each with their own toys.
- Frequency: switches a few times a minute; the drain runs every tick for each hero with a toy on.

## Approach
**Sim.** Items owns toys: they are items, and Items owns the belt.
- A toy is an item marked as one, with the `Draw` items already carry for running (sim/Items "Running", 0055); no parallel table. If tools' whole power-ticks a tick are too coarse for toys (a whole one empties a battery in 90 s), the unit becomes thousandths for both.
- The three toys are the lamp drone (the `lightDrone` id, reused), the scanner and the reel. They are Gear, made at the workbench, and understood by the existing rule.
- A saved `ItemsState.Toys` holds `(Peer, Item)` in peer order, then Content order. A toy is on per item id, so each one at most once.

**Command.** Reuse `Run(Item, On)`. It already means "this item draws from my belt while on" and owns `items.flat`. A toy differs only in being carried anywhere in the hero's own slots, and in several running at once.
- Switching on is refused with `items.notCarried` (new key: not in the hero's own open slots) or `items.flat` (the belt cannot pay one tick of every toy on plus this one).
- Switching off is never refused.
- `Shine` and `Cast` go: Shine mirrored the drone's one mode, and Cast paid the core.

**Drain.** In the simulation phase, in `Runs()`, after the held tool and before Crew's regen suit:
- Each peer's toys pay their sum through the same `Drain` tools use. When the belt cannot pay the tick, all that peer's toys go off, as a tool stops today.
- A toy that leaves the hero's own slots goes off.
- `StopRunning` (passing out, leaving) clears toys too.
- Moving between surfaces (`Depart`/`Arrive`) keeps toys on.
- The only query is `ToysOn(peer)`. There are no events.

**Client.**
- Bag: a right-click on a toy with nothing picked sends `Run` to switch it; `SlotBox` frames toys that are on.
- Energy dial: an outer arc for each toy on, in Content order, each `Draw / Σ all toys' Draw` of a full turn. A click on an arc sends `Run(item, false)`.
- Lamp drone: a view hovering by the head that carries `HeadLamps`' light, drawn for every hero with it on and aimed by `Seen.Look`.
- Scanner: `Scan` and `ScanDots` are gated on it, with the dots in place and the `ScannerInk` crest shown.
- Throw: the throw is the reel's ability. With the reel on, right mouse with an axe, sledgehammer or spear throws it and the thread hauls it back to the hand; the haul finishes even if the reel goes off meanwhile. Without the reel, right mouse with a weapon throws nothing, as today without a drone.
- Wire: `Seen.Drone` and `Seen.Projects` are removed.

## Determinism and co-op
- Inputs enter only as `Run` and the throw's existing commands.
- Integers only, nothing divided in the sim. The arc fraction is a client float.
- Order: peers by id; within a peer the held tool, then toys in Content order, then the regen suit.
- A player joining mid-session gets `Toys` in the save.
- The cell where a thrown weapon lies is the client's word, as a hero's position is (0002).

## Trade-offs accepted
- Toys go off when the belt cannot pay a tick, which by `Drain` may be a little before every battery reads zero. Tools work the same way.
- Passing out switches toys off, like a running tool (`StopRunning`).
- Step B tries toys on stand-in art; it ships only together with C (picked art ships whole).
- With two lamp drones carried, only one flies (toys are on per item id).
- After the belt runs dry, the player switches each toy on again (the user's rule: otherwise toys flicker as charge trickles back).
- Each later toy shrinks every arc on the dial, but a full turn always means every toy at once, so the ring never overflows.
- Saves break. `World.SaveFormat` is bumped; its step drops `Players.Drones` and `Cores`, the heroes' `Shining` and `Meets`, `CoreLost`, the Lessons slice and any `alienCore` machine. The old wreck appears only in new worlds.

## Steps and tests
- **A. Removal, the old wreck, the windows.** The confirmed removal list; Wreck as at 54222565; Tablet as at 02c42766^; the bag rows open without `HasDrone`; right mouse with a weapon throws nothing until step B brings the reel (the throw's physics stay for B). Tried alone, shipped with B, because A leaves no lamp or scanner. Delete the drone, core, meeting and lessons tests. Scenarios: a fresh hero's own slots are `Inventory.Start` plus upgrades; the wreck has no `alienCore`. The format bump and its step are kept but not tested (saves break).
- **B. Toys on stand-in art.** Scenarios, one each: switched on from the bag; two toys drain their sum; the tool pays first; a short belt switches all off and they stay off after charging; off; moved to a crate, then dropped: off; passing out: off; creative: free; refused with `notCarried` and `flat`. game.tests: the dial's arcs from the draws; the right-click switches a toy; `WeaponThrow` with the reel throws and hauls back; without it, no throw.
- **C. Picked art.** One pick page per subject (the lamp drone with lens and hover frames; the scanner on each helmet; the reel and its thread; three bag icons). Frames checked; no sim tests.
- **Invariant (FsCheck):** a toy that is on is in its peer's own open slots, on once, and paid this tick (or the peer is in creative). Items' `Fuzz` draws toys.

## Cost
- Modules: Items changed. Crew and Players shrink. Lessons removed; Knowledge `Did` too if Lessons was its only reader. Core's `SaveFormat` and `Migrations`.
- Content: `Toys.cs` new; three items, their crafts and a workbench row added; `LightDrone.cs` and `Lessons.cs` go; `Abilities` keeps only the throws; `Wreck` restored.
- Diff: A about −6 000/+700 lines, B about +800, C the art plus about 150.

## Decisions from the plan review (2026-11-29), binding for step B
- **Terms.** A toy is an item listed in the toys list in `Toys.cs`. Content order means its index in that list, never a string sort. A hero's own open slots are the hotbar, the bag rows and the belt slots open to that hero; a crate or machine is never one. The reel is the throw-reel toy.
- **Toys and the tool are independent.** `Run` on a toy touches only the saved `Toys` list; `Run` on a tool only `Running`, chosen by the toy mark. `ApplyRun` no longer calls `StopRunning` for a toy. Passing out and leaving clear both, through separate calls. Scenario: tool on, then a toy on, both stay on.
- **Unit.** Draw becomes thousandths of a power-tick a tick for every runner; tools' `Draw` are multiplied by 1000 in the same change, so tool behaviour is unchanged.
- **`flat`.** The check is one tick of the running tool plus every toy on plus this one.
- **Paying.** Toys pay after the tool, through the same `Drain`. With two stacks of the same toy, the first in slot order pays. Toys take no modules. Creative: toys draw nothing.
- **Leaving the slots.** The per-tick check in `Runs()` covers every way out (drop on G, crate, sort, death, fitting into a machine). Scenarios: dropped from the bag, the death drop.
- **Surfaces and saves.** `Carried` gains the toys; `Arrive` puts them back in Content order. Toys that are on stay on after a load.
- **When everything goes off**, the dial's arcs blink once as they vanish (proposal; the user has not seen it yet).
- **The throw is client-authoritative** (0002, like a swing's reach): the client gates it on its own `ToysOn(own id)` in `ThrowHands`, not in `HeroView`, so game.tests cover it. Hits reach the sim as swing hits, as today. The weapon never leaves its slot in the sim, so passing out or leaving mid-flight loses nothing; the drawn flight just ends. Other peers' threads come only from `Seen.Busy`.
- **Content test:** every toy has `Draw` > 0. The dial divides by the sum over all toys in the list, which is never 0.
- Three toys exist; that is not a cap.

## Open questions
None left. Passing out is settled above. The throw exists only with the reel (the user, 2026-11-29: a throw and a drop on G are different things).
