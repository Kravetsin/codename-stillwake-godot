# Design: the keystone socket and «Одно дыхание» (board stage 3)

The board is [`board.md`](board.md), the content [`chips.md`](chips.md). Marks: **(u)** the user decided it, **[mine]**
Claude's choice, open to the user. Stage 3 of `board.md`: the socket ships with its first keystone and its source.

## Problem
A hero who reaches `frost` gets the same kinds of chips as in `rime`, only better rolls. Nothing they find changes a *rule* of
the body. Air is managed on every trip, and no build trades that worry for a different danger.

## Player experience
1. In `frost` the player breaks a derelict engine. The drop toast shows a keystone, in a frame no other chip has.
2. On V, an empty socket on a corner of the processor glows. The player drags «Одно дыхание» into it.
3. The air bar shrinks to one short notch that never drains. Air chips' air numbers are struck through. The player pulls the
   Tanks and moves their cores to Adrenaline and Nerve nodes, whose air minuses now cost nothing.
4. The hero runs, thrusts and stays out in vacuum as long as they like. Pods, canisters and room air no longer matter.

How it goes wrong: a breaker's bolt hits, and the hero passes out at once with the hurt flash and no last breath. They are
printed at the pod with the keystone still seated (the board survives death, u). Taking it out leaves the hero with one unit
in the lungs.

## Out of scope
- The other five keystones (chips.md §4), and keystones sold at the market: they drop in `frost` only (u).
- Keystone tiers, rolled amounts, tips. A keystone is its family and nothing more [mine].
- A cooldown, cost or pod-only rule for swapping the keystone.
- A second socket, ever (u: two would make the hero immortal).
- Selling, dismantling or destroying a keystone.
- Seeing another player's socket.

## Scale
- World: per awake hero, Crew asks once a tick whether One breath is seated; nothing else changes per tick.
- Players: each edits their own socket; drops go to the breaker.
- Frequency: `SetKeystone` a few times a session. The keystone roll runs only when a chip drops in `frost`.

## Approach
**Chips** owns the socket. A new module would duplicate storage, ids, drops and the tray, and Crew only reads the board.
- **Saved:** the board gains `Keystone`, a chip or null (null means "none yet", so no format bump).
- **Content:** a keystone is a `ChipFamily` with a `Keystone` flag [mine; not a fourth `Branch`, which every walk of branches
  would meet: cores, fuzz, merge, tray tabs, totals]. It has no rolls and no tips, so storage, ids, drops, the tray and the cards
  carry it unchanged.
- **What the board machinery does not cover:** cores, feeding and `Totals`. A keystone takes no core, because the cost is the
  broken rule, not a core [mine]. Its effect is not a stat: "air is exactly 1" and "a hurt kills" cannot be amounts summed in
  `Totals`.
- **Query** `KeystoneOf(peer)` returns the seated family's id or null. The module whose rule bends reads it. No events, no ops.
- **Command** `SetKeystone(chip?)` (see Commands).
- **Crew** reads `KeystoneOf` in its tick, `PartsOf`, `Shock` and the lava path. No new saved field.

**Where the socket is heading (principle 2).** Its named future users, all from chips.md §4, each adding its own reader when
it ships: Still breath (Crew's breath); Bare hands (melee and the charge branch); Infection, Donor, Fragile perfection (Chips'
own install, totals and minuses); Donor and Fragile perfection also touch Crew (food, a blow knocking a chip loose). The single
query serves all of them. Nothing is added for them now: no rule enum, no hooks.

### One breath, rule by rule (Crew)
**Breathing anywhere** (u). With One breath seated, Crew skips the breath step (pod, room, exertion, thin air, grit, regen),
thrust's and the hungry sprint's air, and holds air at `Keystones.OneBreathAir` = 1: capacity 1 whatever the air chips and
`AirFloor`. The pod and canisters have nothing to fill (`Refill` refused `crew.suitFull`, as at any full suit); a storm's
pace and chill stay.

**Any blow kills** (u). Every path that counts `Hero.Hurts` (a creature's blow or shot, an arc, poison, a resonator's zap, a
cradle dug, lightning, the hero's own blast's wave, and lava, whose burn today is paid inside the breath step) passes the hero
out that tick: air 0, no last breath (u, 2026-12-07). If a breath could end the last breath, one hit would never kill; if nothing could,
it would be ten seconds of waiting. The cape spares its share first, as today: a blow it spares whole does not land. Cold and
heat stay the client's `Succumb`; the sim has no fall damage.

**The lungs are not needed** (u, 2026-12-07). One breath ignores the lungs: dark or fed, air is 1, and their core is free for
another branch.

**Low air is never true** [mine]. Under One breath `SituationOf` reports low air false: a low-air living chip would otherwise eat
for an air effect the keystone ignores.

**Seating and taking out** (u: any time). `SetKeystone` is never refused for the hero's state (board rule). Seated during a last breath, the
next tick sets air to 1 and ends it. Taken out, the parts recut as today (`Kept`): the hero keeps 1 unit in the lungs and
refills from room air, the pod or a canister.

**Creative** is unchanged: no hurts, and air at full capacity, here 1.

### The drop (Chips, on the layer pools)
**Frost only** (u), **a flat chance** (u, 2026-12-07). A chip that drops in `frost` is a keystone one time in twenty: one more draw,
`Keystones.PerDrop` = 50‰ [mine: the number]. The piece's size already sets whether a chip drops, so it is not counted twice.
`home` and `rime` draw nothing more, so their Rng streams do not change.

**Which family.** From the keystone families the peer does not already have (in storage or the socket) [mine]. When the peer
has them all, the keystone roll is void and the drop goes on as a slot chip. Today only One breath exists, so each peer finds
it once.

**Co-op.** The breaker's storage (existing rule), with `NextChip`.

## Commands (on the sender's board)
| Command | Refusals |
|---|---|
| `SetKeystone(chip)`: seats it | `chips.gone` (not in storage, not a keystone, or the socket full: swap ships with the second family) |
| `SetKeystone(null)`: back to storage | `chips.gone` (the socket is empty) |
| `Install`, `Plant` given a keystone | `chips.gone` (wrong kind, as today) |
| `Merge` with a keystone among the four | `chips.cannotMerge` (u) |

## Client
- **Socket:** the free corner of the package between the charge and satiety sides [mine]. Drag a keystone from the tray onto
  it to seat it; pull it out to remove it (as `Remove` does).
- **Tray:** keystones show under the "all" tab, in their own frame, with no tier marks.
- **Card:** states only guarantees: "Breathe anywhere. Air is 1: any hurt kills." Seated chips' air numbers
  are struck through while it sits.
- **HUD:** the air bar becomes one full notch with no drain motion. The low-air warnings stay quiet under One breath.
- **Text:** keys in `logic/Chips.En.cs` / `.Ru.cs`. No new refusal keys.

### Looks the user picks (pick pages)
The socket, empty and seated; the keystone chip's frame and One breath's mark on it; the air bar's one notch. Reused: the tray
card, drag and pull, the drop toast (keystone frame), the hurt flash, passing out.

## Determinism and co-op
- Every edit is a command stamped with `From`. The keystone roll uses the world's Rng, frost only, after the drop chance.
  Integers throughout; families drawn in Content order.
- A joining player receives the saved board, socket included. Nothing client-authoritative is added.
- The hurts are host-side ops (Creatures, Hazards, Building), as today, so the instant pass-out is the same on every peer.

## Trade-offs accepted
- **The emergency breath:** a player at the end of their air seats One breath, walks home and takes it out, one hit from death
  the whole way. Accepted (u: any time): the cost stays real, and a swap rule is machinery for a habit not yet seen in play.
- **Air minuses become free under One breath** (Adrenaline, Nerve node, Regen): the build the keystone exists for.
- **Thrust is free.** Space with One breath is cheap to cross; frost's cold still limits it.
- **Rooms with a One breath hero lose no air to them.** Too small to matter.
- **Only one keystone family exists,** so each peer finds one keystone ever, until the next family ships.

## Tests
- **Scenarios** (each command and refusal): seat; a second seat on a full socket refused `chips.gone`; take out; `SetKeystone(null)` on an empty
  socket refused `chips.gone`; a slot chip refused `chips.gone`; `Install` and `Plant` of a keystone refused `chips.gone`;
  `Merge` with one refused `chips.cannotMerge`; capacity 1 with Tanks seated; air stays 1 running, thrusting, in grit and in vacuum for a minute, the room's air
  untouched; `Refill` refused `crew.suitFull`; a 1-unit shock passes the hero out on that
  tick (proven to bite: drop the instant path and it gasps instead); a creature's blow kills; lava kills; a cape sparing a blow
  whole leaves the hero alive; regen draws no charge; dark lungs leave air at 1; seating during a
  last breath ends it; taking out leaves 1; death keeps the socket; the socket survives a save.
- **Scenarios** (the drop): keystones only from `frost`; no Rng drawn for them in `home` or `rime`; never a family the peer
  already has; the breaker's storage gets it.
- **Invariants (FsCheck):** each chip id once across storage, seated, living and the socket; the socket holds a keystone or
  nothing, a keystone never on a branch; with One breath seated, an awake hero's air is exactly 1.
- **Generic suites:** `Fuzz` draws `SetKeystone` on storage ids and null, any id one in eight.

## Cost
Chips (socket, command, query, drop) and Crew (One breath) changed; no new module, no `SaveFormat` bump. Content:
the `Keystone` flag, the `oneBreath` family, `Keystones.OneBreathAir`, `Keystones.PerDrop`. About 500 lines in sim and
tests, 400 in the client.

## Decided with the user (2026-12-07)
- The lungs are not needed under One breath; a hurt passes out at once; a flat chance in `frost`; seat and take out any time.
- Thrust free and grit harmless follow from "breathe anywhere" [mine, not asked].
