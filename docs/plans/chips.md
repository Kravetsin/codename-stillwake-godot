# Chips: the list and where they drop

The content of the hero's build board: which chips exist, what they do, and where each comes from. The board itself, its
branches, cores and commands, is in [chip-board](../decisions/2026-12-06-chip-board.md) and `sim/Chips/README.md`; space layers in their own plan. This file is content
only: every number here is a first guess, data in `sim/Content`, tuned in playtests.

Marks: **(u)** the user decided it, **(t)** it is in the toy (`toy/triangle`) already, **(c)** Claude's proposal, open to
argue. T is a chip's tier.

## 1. Principles

1. **(u)** A chip reads at a glance: no formulas, no percent of other chips, no timers on it. A chip never destroys
   another of the player's chips.
2. **(u)** The hero stays fragile: every chip has a minus; a chip without one is very weak.
3. **(t)** A tier raises the plus and the minus together: the hero trades one weakness for another, never sheds them.
4. **(u)** The list designs what may be in the game, not what the toy does today.
5. **(u)** A chip is tested by one question: what does it give that the player cannot already get by moving cores? Nothing
   means it is no chip.

## 2. Slot chips, by branch

### Air
| Family | Plus | Minus | Moment |
|---|---|---|---|
| Tank (t) | +12×T air | −3×T% run | the long trip to a far wreck, but no outrunning breakers |
| Alveoli (t) | +6×T air, 1–2 places for other air chips | −2×T% run | a module others sit on |
| Bellows (c) | running costs no extra air | −5×T% work | sprinting in vacuum without watching the gauge |
| Nozzle (c) | the jetpack flies +15×T% further per unit | −4×T air | the jump to a wreck that was out of reach |
| Gulp (c) | canisters cool down faster | −5×T air | "canister style": a small tank and a bag of canisters |
| Filter (c) | a storm eats less air (I half, IV none) | −3×T% run | outside in a dust storm; a narrow chip for living conditions |

### Charge
| Family | Plus | Minus | Moment |
|---|---|---|---|
| Nerve node (t) | +3×T% run, 0–1 place | −5×T air | fast but short trips |
| Regen (t) | breath back for charge: up to T units a breath, 15 power-ticks a unit | −4×T air [mine, provisional] | the regen suit as a chip (chip-board): holds the air at rest while the belt lasts |
| Kinetics (t, words only today) | running charges the batteries | −5% run | a jog instead of a trip to the ship |
| Capacitor (c) | +N charge capacity | −2×T° to cold | the engineer freezes first |
| Charged blade (c) | +N melee damage to creatures | each hit costs 1 charge | mowing breakers while batteries last |
| Overclock (c) | +10×T% work | −N charge capacity | the farmer cuts wrecks faster |
| Lightning rod (c, rare) | a bolt strikes you and fills the batteries | bolts strike you | running to bolts in a storm; ties to the static-suit idea |

### Satiety (body, biohack)
The dishes' rates left food for these chips (u, 2026-12-05; satiety is one bar since PR 672). The first four take over
what meals gave.

| Family | Plus | Minus | Moment |
|---|---|---|---|
| Calm (c, from food) | a breath costs less | hunger faster | long calm work outside |
| Deep lungs (c, from food) | more units from a canister | −2×T% run | the canister style's other half |
| Workhorse (c, from food) | +work speed | hunger faster | building and cutting |
| Spare lung (c, from food) | +air capacity | −3×T% run | food's old lungs |
| Adrenaline (t) | +6×T% run | −8×T air | the dash to the hatch |
| Metabolism (t) | +15% run, 1 place | hunger faster | eat more to move faster |
| Hold breath (c) | the last breath lasts longer | hunger faster | crawling to the hatch |
| Thick skin (c) | ignores 5×T% of blows | −3×T% run | the tank fighter |
| Brown fat (c) | +3×T° to cold | hunger faster | a night on the planet without the best suit |
| Keen eye (u named, c numbers) | +10×T% loot from wrecks | the wanted meter fills faster | the farmer gets greedy and calls the catcher |
| Quiet (c) | the wanted meter fills slower | −5×T% loot | the quiet farmer, Keen eye's pair |

Dropped: converters that switch to another bar when one runs out (u: an extra gauge in disguise); a Stores chip with
no minus.

## 3. Living chips

A living chip lies anywhere on the board, roots into the nearest seated chip and acts on it under a condition. It eats
satiety only while it acts and sleeps while the hero is hungry (t).

**Actions:** the Amplifier multiplies its chip's numbers, plus and minus alike (t); the Muffler removes its chip's minuses
(t). Maybe later (u: "maybe"): a Waker that feeds a sleeping chip while the condition holds, and a Switch that puts one to
sleep and eats nothing.

**Conditions:**

| Group | Conditions |
|---|---|
| nearly always | always, in vacuum (most of the game is space) |
| broad | running, on a planet |
| narrow | low air, flying on the jetpack, in the cold, at work |
| rare | the last breath, while hunted |

**Price (c, open):** strength grows as the condition narrows, hunger by tier only.

| Group | Amplifier | Muffler (c, open) |
|---|---|---|
| nearly always | ×1.2 | a quarter of a numeric minus |
| broad | ×1.4 | half |
| narrow | ×1.8 | all; word minuses too |
| rare | ×2.5 | all; word minuses too |

"Always" costs more on its own: it eats all the time.

## 4. Keystones (the processor's socket)

One socket in the processor (u): a keystone breaks one rule of the game at a big cost; two at once would make the hero
immortal, so the socket allows one.

| Keystone | Breaks | Cost |
|---|---|---|
| One breath (u; built, [keystone-socket](../decisions/2026-12-08-keystone-socket.md)) | breathe anywhere, forever | air is exactly 1 whatever else: any blow kills |
| Bare hands (u) | strong melee | no charge branch (or a biohack chip instead) |
| Infection (u) | a branch takes chips of two kinds; the chip says which | hunger for every foreign chip that works |
| Donor (u) | every chip in the biohack branch, now a blank, raises pluses and minuses of the other two branches (c: +10% a chip) | biohack chips do nothing, living chips sleep, no stomach: never hungry, but food gives nothing |
| Still breath (c) | standing still costs no air | moving costs twice |
| Fragile perfection (c) | every minus on the board is gone | a blow knocks a random chip off, onto the ground as loot |

Rejected: Forgery and Hungry branch (unclear), Greed (repeats Keen eye), No stomach (the same as taking its cores away).

## 5. Merging

**(u)** Four chips in, one random chip out:
- Each chip is a 25% chance of its branch: four air chips stay air; three air and one charge are 75/25.
- The base tier is the average of the four, a half rounding down (c). Then 50/50 the same tier or one up (u).
- **(u)** The window shows no odds before the merge: what comes out is a surprise (2026-12-06).
- **(c)** Keystones never merge. **(u)** Living chips merge only with living chips (2026-12-06).

## 6. Where chips drop

Chips are never crafted (u, leaning): every one drops, straight into the board's storage. Two rolls run side by side (u):

**How good: the piece.** Built in the toy (f1cd83bd):
- the chance is the piece's hit points × 0.5%, so every unit of damage is worth the same, small or big pieces alike;
- the rarity is the best of one roll per 10 hit points, so a bigger piece is more generous;
- blasts count.

| Piece | HP | Chance | Rarity rolls |
|---|---|---|---|
| tank cluster | 7 | 3.5% | 1 |
| hull section | 15 | 7.5% | 2 |
| shield slab | 31 | 15.5% | 4 |
| derelict engine block | 180 | 90% | 19 |

**What: the place.** Each place has its own family weights (u):

| Place | Families |
|---|---|
| starting layer | air only, no biohack (u, 2026-12-07) |
| upper layers, once the jetpack makes charge matter | charge and biohack join (u); keystones only in `frost` (u, 2026-12-07) |
| layer ids | `home`, `rime`, `frost` ([space-layers](../decisions/2026-12-07-space-layers.md), `IDebrisQueries.LayerOf`) |
| a stretch (contraband drift, ice belt) | only its own unique chips, none of the usual (u: the player must notice the event is special) |
| debris cluster full of mobs, cleared then looted (u, later) | its own pool |

Better layers add rarity rolls (u: the higher, the better the reward): one a layer, `rime` 1, `frost` 2 (c). Built.

**Other sources:**
- **The catcher**, killed: something unique (u).
- **The black market** (u):
  - always: a chip of a chosen rarity, branch unknown;
  - now and then: a one-off lot with the branch, maybe the family, known.
- **Rock, soil**: no chips (c: they hold no machines).

## Open

- How a seal is broken (chip-board: seals never break yet).
- The regen chip's minus and tiers (section 2).
- How many tiers. Ships come about 20 hours in, and II–III are weak by then, so the scale is longer than IV.
- What makes a chip junk: a low tier with a poor plus-to-minus ratio? (c)
- The living chips' price (section 3).
- Co-op: who gets a chip when four break a piece — the one whose blow broke it, or everyone near (personal loot).
- Gadgets stay crafted things, and chips act on them (c, leaning: found means a chip, built means a thing).
