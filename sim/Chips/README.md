# Chips

## Files

| File | Purpose |
| --- | --- |
| `Chips.cs` | The module: its commands, queries, the drop, feeding, grips and the keystone socket. |
| `State.cs` | The saved slice: `Chip`, `Board`, `ChipsState`. |
| `Fuzz.cs` | The commands the desync suite draws. |

Each hero's chip board, its *processor* ([chip-board](../../docs/decisions/2026-12-06-chip-board.md)): chips seated on
three branches change the body's air, run, hunger and breath; living chips lying beside them bend their chips. Content,
numbers and families in `Content.Chips` ([chips.md](../../docs/plans/chips.md)).

- **World-wide**, as `Players` and `Knowledge`: one per world, made by the ship's registry (`ship?.Chips ?? new`) and
  shared by every surface's, saved last on the ship's list only. Its commands reach it from any surface (`IWorldWide`):
  `Sim.Step` applies them without the `world.elsewhere` check, so an edit sent before a landing stands.
- **Depends on:** nothing but `Content`. No systems. Crew, Items and Debris read it.
- **State** (`ChipsState`, members internal): `NextChip`, the next id for the world, only growing; `Boards`, by peer,
  sorted, each its `Cores` (air, charge, satiety), `Storage` by id, `Seated` in install order, `Living` in plant order,
  `Keystone` in the socket or null (not written: older saves load as they were). A
  chip: `Id`, `Family`, `Tier`, its rolled `Effects` (`ChipStat`, amount), `Tips`, a living chip's `When`; seated, its
  `Host` (a chip, or none for a pin) and board position `X`, `Y`. **Derived:** `Fed`, a living chip's `Grip`, each board's
  `Version`. A peer with no board has the starting one, read from `Content.Chips` and never saved until a command or a
  drop writes it: the organs (`lungs`, `battery`, `stomach`, ids 1–3) seated and fed, 1/1/1 cores, 1 spare.
- **The overseers** (`Content.Chips.Overseers`, negative ids): 3 keepers and 9 seals on the processor's top, always
  fed, 12 of the 16 cores. Seals' effects always apply; keepers only speak. Never saved, removed, gripped or hosts.

## Rules

- **Cores:** the player has `Cores - OverseerCores` (4) to share among the three branches.
- **Places:** a chip goes on its branch's side, on a pin (`Pins` a side) or a free tip of a seated chip of its branch. The
  client picks the place and sends it; the sim counts pins and tips.
- **Feeding:** a branch feeds its organ first, the chips it hangs from before it, then its chips in install order, one
  core each. A host always comes before its children, so a child is never fed while its host is dark.
- **Removing** takes the chip's whole subtree back to storage, sorted by id.
- **Grip:** a living chip grips the nearest seated chip of the player's branches within `Reach`, squared distances, ties
  by the lower id, recomputed on every change; with none in reach it sleeps.
- **A living chip acts** while its grip is fed, the hero is not hungry and its `When` holds (always, running, vacuum, on a
  planet, air under `LowAir`). On one chip the strongest amplifier acts (`Amplify` ‰, rounding half away from zero),
  then the strongest muffler takes its share of the minuses (`Muffle` ‰, the part taken rounded toward zero); ties by
  the lower id. Every acting living chip eats (`AppetiteOf`), the outdone ones too.
- **Totals** (`TotalsOf(peer, situation)`): the seals' and fed chips' effects as they work now, by stat, the eaters'
  hunger added, and which organs are fed. Crew passes the `Situation` in, so Chips never reads Crew.
- **Drops** (`Drop(peer, item, hp, layer)`, Debris' for the breaker, the piece's `LayerOf`, null off the layers): none for
  `Nobody` or an item with no pool (`PoolOf`: rock, soil, ice, contraband crates), and then no Rng drawn. The pool by layer:
  `home` air only (the user: no charge, no biohack), `rime` and `frost` and a surface without layers every family. Else
  chance `min(1000, DropPerHp × hp)` ‰; the best of `1 + hp / RollEveryHp + RollsIn(layer)` tier rolls (`TierOdds`; a
  layer above adds one each: `rime` 1, `frost` 2); a family from the pool; each amount its base × tier ×
  0.8–1.2, at least 1, unless `Fixed`; tips and a living chip's `When` rolled. Into storage with `NextChip`.
- **Merging** (`Merge`, chips.md §5): four chips of storage give one new chip, rolled as a drop is, with `NextChip`; the
  four are gone. Its branch is one of the four's, drawn alike; its tier `(sum + 1) / 4`, a half rounding down, then half
  the time one up, never past `Tiers`; its family drawn from that branch's slot pool (`MergePoolOf`). Living chips merge
  only with living chips, into a living family; organs never. The window shows no odds: the result is a surprise (user).
- **Keystones** ([keystone-socket](../../docs/decisions/2026-12-08-keystone-socket.md)): a `Keystone` family (`oneBreath`), never on a
  branch: no core, tier or rolls. One socket (the user: two make the hero immortal): `SetKeystone(chip)` seats it,
  `SetKeystone(null)` takes it back, any time; a full socket refuses a second until a swap ships with the second family.
  `KeystoneOf(peer)` is read by the module whose rule it bends. Death leaves the socket as it is.
- **The keystone drop:** in `Keystones.Layer` (`frost`) only, one more draw after the tiers: `PerDrop` ‰ for a keystone
  the peer has in neither storage nor socket, else a slot chip. `home` and `rime` draw nothing more.
- A command is never refused for the hero's state: a gasping hero can still put a core back.

## How the chips reach the game

- **Crew:** air past the lungs as its own part (`AirPart.Chips`), never under `AirFloor`; `RunOf`, never under
  `RunFloor`; the satiety drain shortened by `Hunger` percent; the regen chip's breath for charge (`RegenCost`). Dark
  lungs: no air and the last breath anywhere, `crew.noLungs`; dark stomach: `crew.noStomach`, the bar drains. One
  breath: air is 1, any hurt passes the hero out (Crew README).
- **Items:** `Drain`, `CanDrain` fail with a dark battery, as with flat batteries.
- **Client:** `game/features/chips` reads the board by its `Version`, sends every edit, multiplies speed by `RunOf`.

## API

- **Queries** (`IChipsQueries`): `BoardOf(peer)`, `TotalsOf(peer, situation)`, `On(peer, organ)`,
  `WorkingOf(peer, situation)` (each fed chip's effects now, amplified, muffled), `Acts(peer, chip, situation)`;
  `KeystoneOf(peer)`; `AppetiteOf(chip)`.
- **Operations** (`IChipsOps`): `Drop(peer, item, hp, layer)`.
- **Commands:** `SetCores(Branch, N)` — `chips.noFreeCore` (below none, the overseers', past the spare); `Install(Chip,
  Host, X, Y)` — `chips.gone` (not in storage, living, no such host), `chips.wrongBranch` (a host of another branch or an
  overseer's), `chips.noPlace` (pins or tips taken); `Remove(Chip)` — `chips.sealed` (an overseer's), `chips.gone`;
  `Plant(Chip, X, Y)`, also moving a planted one, and `Uproot(Chip)` — `chips.gone` (not a living chip there);
  `Merge(A, B, C, D)` — `chips.gone` (one not in storage, or twice), `chips.cannotMerge` (an organ, a keystone, living with
  slot chips); `SetKeystone(Chip?)` — `chips.gone` (not a stored keystone, the socket full, or empty for null).
- **Fuzz:** every command, refused ones too; one in eight on any id.

## Invariants

- Fed chips a branch = min(its cores, its seated chips); a host fed whenever its child is; cores never below none and
  never past the player's four; each chip id once on a board and below `NextChip`; a living chip grips the nearest in
  reach; a merge takes four and gives one; the socket holds a keystone or nothing, a keystone never on a branch, its id
  counted with the board's (`ChipsTests.AnyEditsKeepTheBoardWhole`).
- Overseers' chips are content: nothing the player sends changes them.

## Deliberately not handled

- Seals never break. One keystone family so far: each peer finds one keystone ever; no swap, sale or dismantling.
- Storage has no cap. Boards are keyed by peer id: after a load, whoever joins a slot gets its board.
- In co-op the breaker gets the chip; nobody else sees another player's board.
- `chargeLeaks` and `gadgetsWeaker` seals are words only until their stats exist.
