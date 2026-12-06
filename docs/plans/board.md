# Design: the chip board (port of the triangle toy)

Content (the chips, living chips, keystones, merging, drops) is in [`chips.md`](chips.md); this file is the board itself:
its module, state, commands and client. Lines marked **[mine]** are Claude's choices the user has not made yet.

## Problem
The hero's body never changes. Breaking wreckage only gives materials, and nothing the player finds changes how far they
can go on a breath, how fast they run or how quickly they get hungry. The triangle toy (`toy/triangle`) showed that a board
of chips fixes this. Today it exists only in the client, for one player, and is lost on restart.

## Player experience
1. The player breaks a hull section. A toast says a chip dropped; it is in the board's storage.
2. The player presses V (user, 2026-12-06; it was the regen suit's mode, which leaves, see Stage 1). The processor «Под стеклом» fills the screen, with
   the air, charge and satiety branches on three sides and the overseers (надзиратели) above.
3. The player drags a Tank II from the tray onto the air side. Its trace draws itself from the nearest free place. The
   player raises air cores with +, the chip lights up: the air bar is longer and the run slower.
4. The player drops an Amplifier next to it. Its roots grip the Tank; in vacuum its plus and minus grow, and the hero gets
   hungry faster.
5. Later stages (user, 2026-12-06: port, then merge, then the socket): the player merges four weak chips into one; sets a keystone in the processor's socket.

How it goes wrong: the player takes every core out of air. The lungs go dark, the last breath runs and the hero passes
out. The board keeps everything; the player puts a core back.

## Out of scope
- How a seal gets broken (open): seals stay fixed, so their set is not saved yet (a field added later needs no bump).
- Pools by space layer, stretch, black market or catcher: one seam, filled by those plans.
- Gadgets gated by a chip (open).
- Stats no stage-one chip uses (work, canister, jetpack, charge capacity, cold, blows, loot, wanted, last breath, melee):
  each is wired by the module that reads it when its chip ships.
- Seeing another player's board.

## Module
**Name.** "The board" already means `BoardPage` (research). The module is **Chips** (`sim/Chips`, id `chips`), its
window the *processor*. Glossary: плата, процессор, чипы, ядра, пломба → Chips.

**Placement.** Chips is world-wide, like Players and Knowledge (`ship?.Chips ?? new`, made before Items, saved last on
the ship's list only): a board belongs to a peer, not a surface, so nothing is carried between surfaces. Debris on any
surface calls its ops as it calls Knowledge's. It is the first world-wide module with commands: `Sim.Step` looks up
handlers only on the sender's surface, so it gains a fallback to the ship's handlers, tested from a planet. A command
found by that fallback skips the `world.elsewhere` check: it reads no cells, so an edit sent just before a landing stands.
`ModulesTests` fuzzes the world-wide modules' commands from every surface. Chips sits after its readers in the run order
(saved last for the save step); that is safe because it has no systems and no module reads `Totals` in its `Rebuild`.

It cannot live in an existing module: Items holds stacks in slots, while a chip is a unique rolled record with a place
on the board and chips under it; Crew owns the body's rates and reads the chips' totals rather than holding the board.
Chips depends on nothing but Content and has no systems.

**Words.** The *processor* has 16 cores. Four *branches*: air, charge and satiety (the player's), and the *overseers'*
(надзиратели) on top. Each seated chip takes one core of its branch while fed. The overseers' branch holds 3 *keepers* and
9 *seals* (the keepers' tips), always fed: 12 cores the player never gets; seals carry the debuffs, keepers only words.
That leaves 4 cores for the player's branches, 1/1/1 to the organs at the start and 1 spare (the toy's numbers). A
*board position* is a point `(X, Y)` in integer board units, the toy's board pixels, the processor's middle at `(0, 0)`.

**Saved** (one list of boards sorted by peer, as Crew's `Heroes`):
- `NextChip`: the next chip id, one counter for the world (initializer 1, "none yet");
- per peer: cores per player branch; storage sorted by chip id, each chip's id, family, tier, rolled amounts, tips and,
  for a living chip, its condition; seated chips in install order, each with its host (a chip, or none for a processor
  pin) and board position; living chips with their board position.

A peer with no board has the starting board, read from Content: the organs seated and fed 1/1/1, the keepers and seals.
The first command or drop for that peer writes it. So the save step only adds an empty `chips` slice.

**Derived** (`[JsonIgnore]`, rebuilt after each command and drop and in `Rebuild`): which chips are fed; each living
chip's grip; the base sums; `Version(peer)`, counting changes from 0 on each peer, for the client to redraw by.

## Rules
**Feeding (user, 2026-12-06):** a branch feeds its organ first, then its seated chips in install order. A host always precedes its
children, so a child is never fed while its host is dark. A fixed order, never trace length. The organ is a seated chip
like the rest: it takes a core; pulled out, the branch's cores go to its other chips.

**Places:** a processor side has 7 pins [mine: the toy's number, Content]; a chip has the tips its roll gave (0–2). A chip
goes only onto its own branch's pin or a free tip of a chip of its branch. The client picks the place, as the toy does
(the nearest free one to where the chip is dropped), and sends it: `host` none for a pin, else the host chip; `at` the
chip's board position. The sim counts pins and tips, not which pin: `chips.noPlace` when the side's 7 pins or the host's
tips are all taken.

**Removing** takes the chip's whole subtree back to storage (the toy's rule). The overseers' chips cannot be removed.

**Grip (user, 2026-12-06):** a living chip grips the nearest seated chip of the three player branches within reach (Content, the
toy's 150 board units), ties by chip id, recomputed whenever the board changes: a nearer chip seated later takes the grip.
Distance is compared squared (`dx² + dy²` against reach²), no root taken. With none in reach it lies asleep. It never
grips the overseers' chips [mine: else a muffler would undo a seal without breaking it].

**Effects:** one record, `(Stat, Amount)`, integers; stage 1 has three stats: `Air` in units, `Run` in percent of the
body's speed, `Hunger` in percent of the satiety drain. Content says for each stat which sign is a minus.
- An amplifier multiplies all its chip's amounts by its factor in permille, rounding half away from zero.
- A muffler then takes away a share of its chip's minuses (permille), rounding the part taken toward zero.
- On one chip, the strongest amplifier and the strongest muffler act, ties by chip id; every acting living chip eats,
  the outdone ones too (the toy's).
- Stage 1 uses the toy's numbers: an amplifier ×1.3/1.5/1.75/2 by tier I–IV, a muffler takes all; hunger 10 + 10×tier
  percent an amplifier, 20 a muffler. chips.md §3's grading by condition waits for the user.
- Seals always apply. A living chip acts only while its grip is fed, its condition holds and the hero is not hungry.

**Conditions** (stage 1, the toy's five): always; running (Crew's exertion on); vacuum (no air at the hero's cell); on a
planet (the hero's surface is a planet); low air (air under a Content number of units [mine], so capacity cannot feed
back into it). The rest in chips.md come with the stats that need them.

**Totals.** `Totals(peer, situation)`: the base sums plus the acting living chips, which organs are on, and the hunger
share. Crew passes the situation in (running, vacuum, planet, low air, hungry), so Chips never reads Crew. Crew asks when
it needs a number and keeps no copy. Chips never refuses a command for the hero's state: a gasping hero can still put a
core back.

## How effects reach the game
- **Air:** the air total is a part of its own in `PartsOf` (`AirPart.Chips`, after the lungs; helmets hold no air any
  more, Stage 1 step 4a); capacity never below a Content floor [mine]. Crew already trims air to
  capacity.
- **Run:** a Crew query, `max(300, 1000 + 10 × Run)` permille, that the client's `HeroView` multiplies the body's speed
  by (the toy's floor, 30%).
- **Hunger [mine]:** the satiety drain's interval (`IntervalOf`) becomes `max(Diet.ShortestDrain, interval × 100 /
  (100 + Hunger))`, rounded down; a negative total counts as 0. No new saved field; a share that changes mid-interval
  makes one lumpy step.
- **Organs:** lungs dark: every air part 0 and the last breath runs everywhere, helmet or not, in an aired room and by
  the pod too (user, 2026-12-06, as in the toy): no breath, the room's or the pod's, ends it; `Refill` refused
  `crew.noLungs`. Stomach dark: `Eat` refused `crew.noStomach`, the bar keeps draining (user, 2026-12-06; the toy emptied
  the meals). Battery dark: Items' `Drain` and `CanDrain` fail as with flat batteries: tools and toys stop, refused
  `items.flat` as today [mine: the belt still looks charged; the processor shows why].
- Creative mode keeps air and satiety full whatever is dark, and skips dark lungs' zero capacity.

## Commands (on the sender's board)

| Command | Refusals |
|---|---|
| `SetCores(branch, n)` | `chips.noFreeCore` |
| `Install(chip, host?, at)` | `chips.gone`, `chips.wrongBranch` (host on another branch), `chips.noPlace` |
| `Remove(chip)` | `chips.gone`, `chips.sealed` (an overseer's chip) |
| `Plant(chip, at)` | `chips.gone` |
| `Uproot(chip)` | `chips.gone` |
| `Merge(a, b, c, d)` (stage 2) | `chips.gone`, `chips.cannotMerge` (a keystone) |
| `SetKeystone(chip?)` (stage 3) | `chips.gone` |

`chips.gone`: the chip is not where the command needs it (a double click, a merge and a drag in one lag). A command of
the wrong kind for its chip (a living chip to `Install`, a slot chip to `Plant`) is refused with `chips.gone` too: no
player makes it, but the fuzz must not throw. `SetCores` with `n` below 0 or a branch not the player's is refused
`chips.noFreeCore` the same way.

**Drops (op `Drop(peer, item, hp)`):** Debris `Hit` calls it after `LootOf`, for the peer whose hit broke the piece
(open in co-op). No breaker (`FloorStack.Nobody`: a creature's shot, a meteor) or an empty pool: no drop and no Rng drawn,
so rock, soil and ice keep today's Rng stream. Otherwise the toy's rule: chance `min(1000, 5 × hp)` permille; then
`1 + hp / 10` (rounded down) tier rolls, the best wins; the family from the pool Content gives for the piece and the
place. Today one pool, none for rock, soil, ice and contraband crates; the space-layers plan fills the lookup. The
world's Rng. The chip goes into storage with `NextChip`.

**Merge (stage 2):** each of the four is a quarter of the chance for its branch; the base tier is their average, a half
rounding down: `(sum + 1) / 4`, integer division (2,2,3,3 → 2; 2,3,3,3 → 3); then 50/50 one tier up; the family random
from that branch's pool [mine].

**Keystone socket (stage 3):** one socket in the processor holds one keystone; its family lists rule switches, and the
module a rule bends reads it. It ships with its first keystone and that keystone's source (chips.md: high layers and the
market). None is designed here.

## Client
`game/features/chips/` ports the toy as played: the window on V, «Под стеклом», «Выводы QFP», 45° traces with shaded
crossings, twigs «Табло» (number and icon, name on hover), no names under chips, living chips «Медуза», the tray with
tabs and wheel scroll, pull to remove, the seal's shock, the drop toast. It reads the board on a timer and when the
board's version changes. The still board renders into a SubViewport only on a change; moving parts are batched into one
triangle array at 60 Hz; the board never costs the frame. Trace routes and meanders are seeded by chip id and stay in the
client; the sim checks no overlaps, the client prevents them. A drop toast comes from an id in storage the client has
never seen since the world loaded [mine]: a subtree back from the board or a load raises none. The window opens during
the last breath too. Text in `logic/Chips.En.cs` and `.Ru.cs`.

## Determinism and co-op
- Every edit is a command stamped with `From`; each peer edits only its own board.
- Rolls use the world's Rng; amounts are integers, rounding as written; ties by chip id; positions integer board units.
- A hero leaving keeps its board; death changes nothing; a surface change carries nothing (world-wide).
- Run speed is applied by the client, as hero movement already is.

## Trade-offs accepted
- Chips reorder only by pulling and reseating, the subtree coming out too: a fixed order reads easily.
- A seated chip shows a few ticks after the drag; no prediction (0002).
- Storage has no cap [mine]; until merge ships it only grows.
- Dark lungs kill anywhere, a reborn hero too: the board survives death, so the player puts a core back in the last
  breath (the window opens then). The player's choice.
- Seals cannot break until their source is designed: the toy's seal-break moment waits.
- Boards are keyed by peer id, as heroes are: after a load, whoever joins a slot gets its board (Crew's README).
- A dark battery refuses with the flat batteries' words; the processor, not the refusal, says why.

## Tests
- Scenarios: each command and refusal; feed order with fewer cores than chips; removing a subtree; the grip, nearest
  and moved by a nearer chip; amplifier strongest-wins, the muffler; each condition, asleep while hungry; each dark
  organ; drop chance, none from rock, none and no Rng drawn for `Nobody`; a command from a planet, and one sent before a
  landing; a helmet change leaves air alone; the regen chip gives a breath back for charge; death keeps the board; `NextChip` across a save. Stage 2: merge's
  tier rounding.
- Invariants: fed chips per branch = min(cores, seated chips, the organ counted); a host is fed whenever its child is;
  cores add up to 16; each chip id once across storage, seated and living, and below `NextChip`; a merge takes four and
  gives one.

## Cost
- New Chips; changed Crew, Items, Debris, Registry, Sim (the handler fallback). `SaveFormat` 77 → 78, an empty slice, `SuitOn` and the helmet's air part dropped, two items mapped
  to the basic ones.
- Content from [`chips.md`](chips.md): families, effects, tiers, organs, overseers, pools.
- About 2,000 lines in stage 1, most of it the client port.

## Open questions (the user's)
- How a seal is broken.
- How many tiers; the living chips' price; whether living chips merge only with living chips.
- Who gets a chip in co-op.
- Where keystones drop; whether the starting layer drops biohack chips.
- Whether gadgets are gated by a chip.
- The regen chip's minus and tiers.

## Plan

Three stages, each its own branch and PR, each tried by the user in the plain game before it ships (CLAUDE.md, Workflow).
Stage 1 needs [`chips.md`](chips.md) on `main` first (branch `docs/chips-list`): it is the content's source.

### Stage 1: the board in the game (`feat/chips`)

The toy as played, in the sim, for every hero, saved. Seals fixed, no merge, no socket.

1. **Content** `sim/Content/Chips.cs`: the branches; stats `Air`, `Run`, `Hunger` with their minus sign; the toy's five
   conditions; tiers and the tier roll; the slot families whose stats stage 1 wires (Tank, Alveoli, Nerve node,
   Adrenaline, Metabolism, from chips.md) and the two living families (Amplifier, Muffler); the organs; the 3 keepers and
   9 seals with the toy's debuffs that `Air`, `Run` and `Hunger` can carry [mine: the toy's words-only seals, "gadgets
   weaker" and "charge leaks", wait for their stats]; 16 cores, 7 pins a side, reach 150, low air, the air and run floors,
   the drop numbers, and `PoolOf(item, place)`, one pool today, none for rock, soil, ice and contraband crates.
2. **Module** `sim/Chips` (`new-module` skill): state, the five commands and their refusals, `Rebuild` (fed set, grips,
   base sums), `Totals(peer, situation)`, the starting board for a peer without one, op `Drop`; its `Fuzz` override; its
   README.
3. **Wiring:** `Sim.Step` falls back to the ship's handlers for a world-wide module's command; `Registry` makes Chips with
   `ship?.Chips ?? new` before Items and lists it last on the ship; `SaveFormat` 78 with a `Migrations` step that adds the
   empty slice.
4. **Effects:** Crew passes the situation and reads `Totals`: `CapacityOf` (air, floor, dark lungs at 0), the last breath
   with dark lungs, `EatProblem` `crew.noStomach`, `IntervalOf` by the hunger share, a run query; creative keeps air and
   satiety full. Items: `Drain`, `CanDrain` pay nothing with a dark battery. Debris `Hit` calls `Drop` for the breaker.
4a. **Suits keep only temperature** (user, 2026-12-06: "suits give only resistance to temperature; air volume and the
   like move to chips"). Helmets and bodies keep `Low`, `High` and the bare body's cold; everything else leaves them:
   - Helmets lose `Tank`: the helmet's air part goes, air is the lungs plus chips. `Crew.Lungs` 20 → 45, the basic
     helmet's 25 folded in, so a new hero breathes as long as today [mine].
   - The heavy helmet goes: it differed from the basic only in air [mine]. The regen suit goes; its breath for charge
     becomes a chip with a fourth stat `Regen` (a breath back up to `Suit.RegenMost`, `Suit.RegenCost` power-ticks a
     unit, as the suit today), acting while fed [mine: the charge branch; its minus open, chips.md principle 2; its row
     goes to chips.md]. Their rows leave Items, Debris loot, Market, Research and the client's cards, looks and strings.
   - `SuitMode`, `Hero.SuitOn`, `SuitModeProblem`, `Bind.Suit` and the mode's HUD go; V goes to the board.
   - The bump to 78 also: drops `SuitOn` and the saved `Shape`'s helmet part, turns a held heavy helmet into a basic one
     and a regen suit into a basic body [mine; saves break at release anyway]. `RegenSuitTests` move to Chips.
5. **Tests** (`tools/test.ps1 Chips`, then `Crew`, `Debris`): every scenario and invariant in Tests above, the invariant
   proven to bite once; a command from a planet; a save of format 77 loaded.
6. **Client** `game/features/chips/`: the toy's window ported, reading the board on a timer and its version, every edit a
   command; `Bind.Chips` on V, which `Bind.Suit` frees (step 4a); `HeroView` multiplies the body's speed by the run query; `Main` opens and
   closes it with the other windows; strings in `logic/Chips.En.cs`, `.Ru.cs`; the toy's look picks kept whole; frame
   cost measured with the board open (the toy's 240 fps the bar).
7. **Try:** build, the touched tests green, commits on the branch; the room launched for the user, plain game, one Godot.
8. **Ship, after the user's yes:** `dotnet test Stillwake.sln`; format; docs once: Chips README, Crew, Items and Debris
   README lines, map, glossary, `docs/concept.md`, an ADR `YYYY-MM-DD-chip-board.md` (the board's rules, the feed order,
   the grip, the dark organs, world-wide placement); PR, merge on green; delete `toy/triangle` and its worktree once no
   game runs from it.

### Stage 2: merge four into one (`feat/chips-merge`)

`Merge(a, b, c, d)` with `chips.gone` and `chips.cannotMerge`; the roll as in Rules; a merge place in the tray. Open for
the user before it starts: whether the window shows the odds first (chips.md §5), whether living chips merge only with
living chips. Tests: tier rounding (2,2,3,3 → 2 or 3; 1,1,1,2 → 1 or 2), the branch odds over many seeds, four in, one
out. Try, then ship with a README line.

### Stage 3: the processor's socket

Starts only when the first keystone and its source are designed (chips.md §4: high layers, the market's one-off lots).
`SetKeystone`, the socket on the processor, and the hooks that keystone's rule needs. Until then nothing is built for it.

### Deleted when

Stage 2 ships and stage 3 has its own plan: what stays true moves into the Chips README and the ADR.
